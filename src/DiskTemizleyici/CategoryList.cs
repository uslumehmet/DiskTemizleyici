using System.Windows.Forms.VisualStyles;
using DiskTemizleyici.Core;

namespace DiskTemizleyici;

/// <summary>Kategori listesindeki bir satır. Tarama bitene kadar <see cref="State"/> boştur.</summary>
internal sealed class CategoryItem(CleanupCategory category)
{
    /// <summary>Metinleri o anki dilde olan kategori; dil değişince yenisiyle değiştirilir.</summary>
    public CleanupCategory Category { get; set; } = category;

    public CategoryState? State { get; set; }

    /// <summary>Artık Klasörler satırı için: grubun kendisi; dil değişince kategori bundan yeniden oluşturulur.</summary>
    public LeftoverGroup? Leftover { get; init; }

    /// <summary>Hazırda bekletme satırı için: açık mı (null = bilinmiyor).</summary>
    public bool? HibernationEnabled { get; set; }

    /// <summary>Satırın kutusu işaretlenebilir mi: tarandıysa, silinecek bir şey varsa ve hazırda bekletme zaten kapalı değilse.</summary>
    public bool CanInclude =>
        State is { } state && (Category.Kind == CategoryKind.Hibernation
            ? HibernationEnabled == true && state.Scan.Files.Count > 0
            : state.Scan.Files.Count > 0);

    public bool Included => CanInclude && State!.Included;

    /// <summary>Kategori seçilirse açılacak yer (hazırda bekletmede hiberfil.sys, diğerlerinde işaretli dosyalar).</summary>
    public long Size => State is not { } state ? 0
        : Category.Kind == CategoryKind.Hibernation ? state.Scan.TotalSize
        : state.MarkedSize;
}

/// <summary>
/// Sol taraftaki kategori listesi. Her satırda onay kutusu, ad, boyut ve altında
/// "Ne siler" / "Silersem ne olur" açıklamaları bulunur. Satırlar metin ne kadar uzunsa o kadar yüksek olur.
/// </summary>
internal sealed class CategoryList : ScrollableControl
{
    private static readonly Color SizeColor = Color.FromArgb(0, 84, 166);
    private static readonly Color LabelColor = Color.FromArgb(90, 90, 90);
    private static readonly Color SeparatorColor = Color.FromArgb(225, 228, 232);
    private static readonly Color SelectedBack = Color.FromArgb(229, 241, 251);
    private static readonly Color SavingsColor = Color.FromArgb(16, 110, 60);
    private const TextFormatFlags WrapFlags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;
    private const TextFormatFlags LineFlags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;

    private readonly Font _boldFont;
    private readonly Font _smallFont;
    private readonly Font _savingsFont;
    private List<CategoryItem> _items = [];
    private List<Rectangle> _rows = [];
    private int _selected = -1;
    private Size _glyphSize;

    public CategoryList()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
            | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        AutoScroll = true;
        BackColor = SystemColors.Window;
        TabStop = true;
        _boldFont = new Font(Font.FontFamily, 9.75f, FontStyle.Bold);
        _smallFont = new Font(Font.FontFamily, 8.25f);
        _savingsFont = new Font(Font.FontFamily, 8.25f, FontStyle.Bold);
    }

    /// <summary>Seçili kategori değişince.</summary>
    public event EventHandler? SelectedIndexChanged;

    /// <summary>Bir kategorinin kutusu değişince.</summary>
    public event EventHandler? IncludedChanged;

    public CategoryItem? SelectedCategory => _selected >= 0 && _selected < _items.Count ? _items[_selected] : null;

    /// <summary>Listenin başına döner ve ilk kategoriyi seçer.</summary>
    public void SelectFirst()
    {
        AutoScrollPosition = Point.Empty;
        Select(_items.Count > 0 ? 0 : -1, force: true);
    }

    public void SetItems(IReadOnlyList<CategoryItem> items)
    {
        string? selectedId = SelectedCategory?.Category.Id;
        _items = items.ToList();
        int index = _items.FindIndex(i => i.Category.Id == selectedId);
        Remeasure();
        Select(_items.Count == 0 ? -1 : Math.Max(0, index), force: true);
    }

    /// <summary>Satır yüksekliklerini metne ve genişliğe göre yeniden hesaplar.</summary>
    public void Remeasure()
    {
        _rows = [];
        if (!IsHandleCreated)
        {
            return;
        }

        using var g = CreateGraphics();
        int y = 0;
        int width = Math.Max(LogicalToDeviceUnits(160), ClientSize.Width);
        foreach (var item in _items)
        {
            int height = MeasureRow(g, item, width);
            _rows.Add(new Rectangle(0, y, width, height));
            y += height;
        }

        AutoScrollMinSize = new Size(0, y);
        Invalidate();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Remeasure();
    }

    protected override void OnClientSizeChanged(EventArgs e)
    {
        base.OnClientSizeChanged(e);
        if (_rows.Count == 0 || _rows[0].Width != Math.Max(LogicalToDeviceUnits(160), ClientSize.Width))
        {
            Remeasure();
        }
    }

    // ------------------------------------------------------------------ metinler

    private static string SizeLine(CategoryItem item)
    {
        if (item.State is not { } state)
        {
            return Lang.T("Taranıyor…", "Scanning…");
        }

        if (item.Category.Kind == CategoryKind.Hibernation && item.HibernationEnabled == false)
        {
            return Lang.T("Kapalı", "Off");
        }

        return state.Scan.Files.Count == 0 ? Lang.T("Boş", "Empty") : SizeText.Format(item.Size);
    }

    private static string Description(CategoryItem item) =>
        Lang.T("Ne siler: ", "What it deletes: ") + item.Category.WhatItDeletes + "\n"
        + Lang.T("Silersem ne olur: ", "What happens: ") + item.Category.WhatHappens;

    /// <summary>
    /// Adın altında öne çıkan yeşil satır. Önerilerde: "npm önbelleğini silerseniz 1,9 GB yer açılır."
    /// Artık Klasörler'de: "Son kullanım: 11.03.2026".
    /// </summary>
    private static string? Savings(CategoryItem item) =>
        item.Category.Section is CleanupSection.Suggestion or CleanupSection.Leftover && item.CanInclude ? item.Category.Savings(item.Size) : null;

    // ------------------------------------------------------------------ ölçme ve çizme

    private Size GlyphSize
    {
        get
        {
            if (_glyphSize.IsEmpty)
            {
                using var g = CreateGraphics();
                _glyphSize = CheckBoxRenderer.GetGlyphSize(g, CheckBoxState.UncheckedNormal);
            }

            return _glyphSize;
        }
    }

    private int Pad => LogicalToDeviceUnits(8);

    private int TextLeft => GlyphSize.Width + LogicalToDeviceUnits(16);

    private int TitleHeight(IDeviceContext g) => TextRenderer.MeasureText(g, "Ag", _boldFont).Height;

    private int MeasureRow(Graphics g, CategoryItem item, int width)
    {
        int textWidth = Math.Max(LogicalToDeviceUnits(100), width - TextLeft - Pad);
        int body = TextRenderer.MeasureText(g, Description(item), _smallFont, new Size(textWidth, int.MaxValue), WrapFlags).Height;
        if (Savings(item) is { } savings)
        {
            body += TextRenderer.MeasureText(g, savings, _savingsFont, new Size(textWidth, int.MaxValue), WrapFlags).Height + LogicalToDeviceUnits(2);
        }

        return Pad + TitleHeight(g) + LogicalToDeviceUnits(3) + body + Pad;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (_rows.Count != _items.Count)
        {
            return;
        }

        int scroll = AutoScrollPosition.Y;
        for (int i = 0; i < _items.Count; i++)
        {
            var bounds = _rows[i];
            bounds.Offset(0, scroll);
            if (bounds.Bottom < e.ClipRectangle.Top || bounds.Top > e.ClipRectangle.Bottom)
            {
                continue;
            }

            DrawRow(g, _items[i], bounds, i == _selected);
        }
    }

    private void DrawRow(Graphics g, CategoryItem item, Rectangle bounds, bool selected)
    {
        if (selected)
        {
            using var back = new SolidBrush(SelectedBack);
            g.FillRectangle(back, bounds);
        }

        var boxState = !item.CanInclude ? CheckBoxState.UncheckedDisabled
            : item.Included ? CheckBoxState.CheckedNormal : CheckBoxState.UncheckedNormal;
        CheckBoxRenderer.DrawCheckBox(g, new Point(bounds.Left + Pad, bounds.Top + Pad + LogicalToDeviceUnits(2)), boxState);

        int left = bounds.Left + TextLeft;
        string size = SizeLine(item);
        int sizeWidth = TextRenderer.MeasureText(g, size, _boldFont).Width;
        int titleHeight = TitleHeight(g);
        var titleArea = new Rectangle(left, bounds.Top + Pad, Math.Max(10, bounds.Right - left - sizeWidth - Pad * 2), titleHeight);
        TextRenderer.DrawText(g, item.Category.Name, _boldFont, titleArea, item.CanInclude ? ForeColor : SystemColors.GrayText, LineFlags);
        var sizeArea = new Rectangle(bounds.Right - sizeWidth - Pad, bounds.Top + Pad, sizeWidth, titleHeight);
        TextRenderer.DrawText(g, size, _boldFont, sizeArea, item.CanInclude ? SizeColor : SystemColors.GrayText, LineFlags);

        int top = titleArea.Bottom + LogicalToDeviceUnits(3);
        if (Savings(item) is { } savings)
        {
            var savingsArea = Rectangle.FromLTRB(left, top, bounds.Right - Pad, bounds.Bottom);
            TextRenderer.DrawText(g, savings, _savingsFont, savingsArea, SavingsColor, WrapFlags);
            top += TextRenderer.MeasureText(g, savings, _savingsFont, new Size(savingsArea.Width, int.MaxValue), WrapFlags).Height + LogicalToDeviceUnits(2);
        }

        var bodyArea = Rectangle.FromLTRB(left, top, bounds.Right - Pad, bounds.Bottom - Pad + 2);
        TextRenderer.DrawText(g, Description(item), _smallFont, bodyArea, LabelColor, WrapFlags);

        using var line = new Pen(SeparatorColor);
        g.DrawLine(line, bounds.Left, bounds.Bottom - 1, bounds.Right, bounds.Bottom - 1);
        if (selected && Focused)
        {
            ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(bounds, -1, -1));
        }
    }

    // ------------------------------------------------------------------ seçim, fare ve klavye

    private void Select(int index, bool force = false)
    {
        if (index == _selected && !force)
        {
            return;
        }

        _selected = index;
        if (index >= 0 && index < _rows.Count)
        {
            var row = _rows[index];
            int top = -AutoScrollPosition.Y;
            if (row.Top < top)
            {
                AutoScrollPosition = new Point(0, row.Top);
            }
            else if (row.Bottom > top + ClientSize.Height)
            {
                AutoScrollPosition = new Point(0, Math.Max(0, row.Bottom - ClientSize.Height));
            }
        }

        Invalidate();
        SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
    }

    private int IndexAt(Point point)
    {
        int y = point.Y - AutoScrollPosition.Y;
        return _rows.FindIndex(r => y >= r.Top && y < r.Bottom);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        int index = IndexAt(e.Location);
        if (e.Button != MouseButtons.Left || index < 0)
        {
            return;
        }

        Select(index);
        var row = _rows[index];
        int top = row.Top + AutoScrollPosition.Y;
        var box = new Rectangle(0, top, TextLeft, Pad + GlyphSize.Height + LogicalToDeviceUnits(10));
        if (box.Contains(e.Location))
        {
            Toggle(_items[index]);
        }
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Up or Keys.Down or Keys.Space or Keys.Home or Keys.End || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.Up when _selected > 0:
                Select(_selected - 1);
                break;
            case Keys.Down when _selected < _items.Count - 1:
                Select(_selected + 1);
                break;
            case Keys.Home when _items.Count > 0:
                Select(0);
                break;
            case Keys.End when _items.Count > 0:
                Select(_items.Count - 1);
                break;
            case Keys.Space when SelectedCategory is { } item:
                Toggle(item);
                break;
            default:
                base.OnKeyDown(e);
                return;
        }

        e.Handled = true;
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        Invalidate();
    }

    protected override void OnScroll(ScrollEventArgs se)
    {
        base.OnScroll(se);
        Invalidate();
    }

    private void Toggle(CategoryItem item)
    {
        if (!item.CanInclude)
        {
            return;
        }

        item.State!.Included = !item.State.Included;
        Remeasure();
        IncludedChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        _glyphSize = Size.Empty;
        base.OnDpiChangedAfterParent(e);
        Remeasure();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _boldFont.Dispose();
            _smallFont.Dispose();
            _savingsFont.Dispose();
        }

        base.Dispose(disposing);
    }
}
