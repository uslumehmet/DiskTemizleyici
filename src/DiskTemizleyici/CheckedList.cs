using System.Windows.Forms.VisualStyles;

namespace DiskTemizleyici;

/// <summary>Listedeki bir satır.</summary>
/// <param name="Key">İşaret kümesindeki anahtar (dosyanın yolu).</param>
/// <param name="Cells">Sütunlardaki metinler.</param>
/// <param name="Checkable">False ise onay kutusu çizilmez ve satır gri yazılır.</param>
/// <param name="Tooltip">Fareyle üzerine gelince görünen açıklama.</param>
/// <param name="Warning">True ise son sütun uyarı rengiyle yazılır.</param>
internal sealed record ListRow(string Key, string[] Cells, bool Checkable, string? Tooltip, bool Warning = false);

/// <summary>
/// Onay kutulu dosya listesi. On binlerce satırda da akıcı kalsın diye yalnızca ekranda görünen satırları çizer
/// (sanal liste). İşaretler dışarıdan verilen kümede tutulur; tik kaldırılan satırın anahtarı kümeden çıkar.
/// </summary>
internal sealed class CheckedList : ListView
{
    private static readonly Color MarkedBack = Color.FromArgb(255, 238, 236);
    private static readonly Color WarningColor = Color.FromArgb(190, 95, 0);

    private const TextFormatFlags CellFlags =
        TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;

    private readonly List<(int Width, bool Stretch)> _widths = [];
    private IReadOnlyList<ListRow> _rows = [];
    private ISet<string> _marked = new HashSet<string>();
    private bool _mouseDownOnCheckBox;
    private Size _glyphSize;
    private int _hoverIndex = -1;

    public CheckedList()
    {
        VirtualMode = true;
        View = View.Details;
        OwnerDraw = true;
        FullRowSelect = true;
        MultiSelect = false;
        HideSelection = false;
        ShowItemToolTips = true;
        DoubleBuffered = true;
    }

    /// <summary>Bir satırın tiki değişince.</summary>
    public event EventHandler? MarksChanged;

    /// <summary>Satıra çift tıklanınca ya da Enter'a basılınca.</summary>
    public event EventHandler<ListRow>? RowActivated;

    public IReadOnlyList<ListRow> Rows => _rows;

    /// <param name="columns">Width: sabit genişlik (mantıksal piksel); 0 ise kalan genişliği paylaşır.</param>
    public void SetColumns(params (string Text, int Width, bool RightAlign)[] columns)
    {
        if (Columns.Count != columns.Length)
        {
            Columns.Clear();
            _widths.Clear();
            foreach (var c in columns)
            {
                Columns.Add(new ColumnHeader { TextAlign = c.RightAlign ? HorizontalAlignment.Right : HorizontalAlignment.Left });
                _widths.Add((c.Width, c.Width == 0));
            }
        }

        for (int i = 0; i < columns.Length; i++)
        {
            Columns[i].Text = columns[i].Text;
        }

        ResizeColumns();
    }

    public void SetRows(IReadOnlyList<ListRow> rows, ISet<string> marked)
    {
        SelectedIndices.Clear();
        _rows = rows;
        _marked = marked;
        _hoverIndex = -1;
        VirtualListSize = rows.Count;
        if (rows.Count > 0 && IsHandleCreated)
        {
            EnsureVisible(0);
        }

        Invalidate();
    }

    /// <summary>İşaretlenebilen bütün satırları işaretler ya da tiklerini kaldırır.</summary>
    public void SetAll(bool mark)
    {
        foreach (var row in _rows.Where(r => r.Checkable))
        {
            if (mark)
            {
                _marked.Add(row.Key);
            }
            else
            {
                _marked.Remove(row.Key);
            }
        }

        Invalidate();
        MarksChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Toggle(ListRow row)
    {
        if (!row.Checkable)
        {
            return;
        }

        if (!_marked.Remove(row.Key))
        {
            _marked.Add(row.Key);
        }

        Invalidate();
        MarksChanged?.Invoke(this, EventArgs.Empty);
    }

    private ListRow? FocusedRow => FocusedItem is { Index: var i } && i < _rows.Count ? _rows[i] : null;

    protected override void OnRetrieveVirtualItem(RetrieveVirtualItemEventArgs e)
    {
        var row = _rows[e.ItemIndex];
        e.Item = new ListViewItem(row.Cells) { ToolTipText = row.Tooltip ?? row.Cells[0] };
        base.OnRetrieveVirtualItem(e);
    }

    // ------------------------------------------------------------------ çizim

    protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e)
    {
        e.DrawDefault = true;
        base.OnDrawColumnHeader(e);
    }

    protected override void OnDrawItem(DrawListViewItemEventArgs e)
    {
        // Ayrıntılar görünümünde her şey sütun sütun OnDrawSubItem'da çizilir.
    }

    protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e)
    {
        if (e.ItemIndex < 0 || e.ItemIndex >= _rows.Count || e.Item is null)
        {
            return;
        }

        var g = e.Graphics;
        var rowBounds = e.Item.Bounds;
        int left = rowBounds.Left;
        for (int c = 0; c < e.ColumnIndex; c++)
        {
            left += Columns[c].Width;
        }

        var cell = new Rectangle(left, rowBounds.Top, Columns[e.ColumnIndex].Width, rowBounds.Height);
        var row = _rows[e.ItemIndex];
        bool selected = e.Item.Selected;
        bool marked = row.Checkable && _marked.Contains(row.Key);

        using (var brush = new SolidBrush(selected ? SystemColors.Highlight : marked ? MarkedBack : BackColor))
        {
            g.FillRectangle(brush, cell);
        }

        var textArea = cell;
        if (e.ColumnIndex == 0)
        {
            var box = CheckBoxBounds(cell);
            if (row.Checkable)
            {
                CheckBoxRenderer.DrawCheckBox(g, box.Location, marked ? CheckBoxState.CheckedNormal : CheckBoxState.UncheckedNormal);
            }

            textArea = Rectangle.FromLTRB(box.Right + LogicalToDeviceUnits(2), cell.Top, cell.Right, cell.Bottom);
        }

        bool last = e.ColumnIndex == Columns.Count - 1;
        var color = selected ? SystemColors.HighlightText
            : row.Warning && last ? WarningColor
            : row.Checkable ? ForeColor
            : SystemColors.GrayText;
        var flags = CellFlags | (Columns[e.ColumnIndex].TextAlign == HorizontalAlignment.Right ? TextFormatFlags.Right : TextFormatFlags.Left);
        textArea.Inflate(-LogicalToDeviceUnits(4), 0);
        if (e.ColumnIndex == 0)
        {
            // Uzun yollar ortadan kısaltılır; dosyanın adı hep görünür kalır.
            flags = (flags & ~TextFormatFlags.EndEllipsis) | TextFormatFlags.PathEllipsis;
        }

        string text = e.ColumnIndex < row.Cells.Length ? row.Cells[e.ColumnIndex] : "";
        TextRenderer.DrawText(g, text, Font, textArea, color, flags);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int index = GetItemAt(e.X, e.Y)?.Index ?? -1;
        if (index != _hoverIndex)
        {
            InvalidateRow(_hoverIndex);
            InvalidateRow(index);
            _hoverIndex = index;
        }
    }

    private void InvalidateRow(int index)
    {
        if (index >= 0 && index < _rows.Count)
        {
            Invalidate(GetItemRect(index));
        }
    }

    private Rectangle CheckBoxBounds(Rectangle firstCell)
    {
        if (_glyphSize.IsEmpty)
        {
            using var g = CreateGraphics();
            _glyphSize = CheckBoxRenderer.GetGlyphSize(g, CheckBoxState.UncheckedNormal);
        }

        int leftEdge = firstCell.Left + LogicalToDeviceUnits(6);
        int top = firstCell.Top + (firstCell.Height - _glyphSize.Height) / 2;
        return new Rectangle(leftEdge, top, _glyphSize.Width, _glyphSize.Height);
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        _glyphSize = Size.Empty;
        base.OnDpiChangedAfterParent(e);
    }

    // ------------------------------------------------------------------ fare ve klavye

    protected override void OnMouseDown(MouseEventArgs e)
    {
        _mouseDownOnCheckBox = false;
        if (e.Button == MouseButtons.Left && GetItemAt(e.X, e.Y) is { } item)
        {
            var cell = new Rectangle(item.Bounds.Left, item.Bounds.Top, Columns[0].Width, item.Bounds.Height);
            var box = CheckBoxBounds(cell);
            box.Inflate(LogicalToDeviceUnits(4), LogicalToDeviceUnits(2));
            if (box.Contains(e.Location))
            {
                _mouseDownOnCheckBox = true;
                Toggle(_rows[item.Index]);
            }
        }

        base.OnMouseDown(e);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (!_mouseDownOnCheckBox && GetItemAt(e.X, e.Y) is { } item)
        {
            RowActivated?.Invoke(this, _rows[item.Index]);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Space && FocusedRow is { } row)
        {
            Toggle(row);
            e.Handled = e.SuppressKeyPress = true;
            return;
        }

        if (e.KeyCode == Keys.Enter && FocusedRow is { } activated)
        {
            RowActivated?.Invoke(this, activated);
            e.Handled = e.SuppressKeyPress = true;
            return;
        }

        base.OnKeyDown(e);
    }

    // ------------------------------------------------------------------ sütunlar

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        ResizeColumns();
    }

    /// <summary>Esnek sütunlar pencereyle birlikte genişler.</summary>
    public void ResizeColumns()
    {
        if (Columns.Count == 0)
        {
            return;
        }

        int fixedWidth = _widths.Where(w => !w.Stretch).Sum(w => LogicalToDeviceUnits(w.Width));
        int stretchCount = Math.Max(1, _widths.Count(w => w.Stretch));
        int rest = Math.Max(LogicalToDeviceUnits(200), ClientSize.Width - fixedWidth - SystemInformation.VerticalScrollBarWidth);
        for (int i = 0; i < Columns.Count; i++)
        {
            Columns[i].Width = _widths[i].Stretch ? rest / stretchCount : LogicalToDeviceUnits(_widths[i].Width);
        }
    }
}
