using System.Globalization;
using DiskTemizleyici.Core;

namespace DiskTemizleyici;

/// <summary>
/// "Gereksiz Dosyalar", "Öneriler" ve "Artık Klasörler" sekmeleri. Solda kategoriler, sağda seçili kategorinin dosyaları,
/// altta seçili toplam ve Temizle düğmesi. Artık Klasörler'de kategoriler katalogdan değil bulucudan gelir ve
/// dosyalar silinmek yerine Geri Dönüşüm Kutusu'na gönderilir.
/// </summary>
internal sealed class CleanupPage : UserControl
{
    private readonly CleanupSection _section;
    private readonly Label _introLabel;
    private readonly CategoryList _categoryList;
    private readonly Label _detailHeader;
    private readonly Label _detailNote;
    private readonly Button _markAllButton;
    private readonly Button _unmarkAllButton;
    private readonly CheckedList _fileList;
    private readonly Panel _filePanel;
    private readonly Panel _hibernationPanel;
    private readonly Label _hibernationLabel;
    private readonly Button _hibernationButton;
    private readonly Label _summaryLabel;
    private readonly ProgressBar _progressBar;
    private readonly Button _analyzeButton;
    private readonly Button _cleanButton;
    private readonly Button _stopButton;
    private readonly Font _headerFont;

    private List<CategoryItem> _items = [];
    private CancellationTokenSource? _cts;
    private bool _busy;
    private bool _analyzed;
    private bool _scanStopped;

    public CleanupPage(CleanupSection section)
    {
        _section = section;
        Dock = DockStyle.Fill;
        Padding = new Padding(8);
        _headerFont = new Font(Font.FontFamily, 9.75f, FontStyle.Bold);

        _introLabel = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 0, 8) };

        _categoryList = new CategoryList { Dock = DockStyle.Fill };
        _categoryList.SelectedIndexChanged += (_, _) => ShowSelected();
        _categoryList.IncludedChanged += (_, _) => UpdateSummary();

        _detailHeader = new Label { AutoSize = true, Font = _headerFont, Margin = new Padding(0, 0, 0, 2) };
        _detailNote = new Label { AutoSize = true, ForeColor = Color.FromArgb(190, 95, 0), Margin = new Padding(0, 0, 0, 4) };
        _markAllButton = new Button { AutoSize = true };
        _markAllButton.Click += (_, _) => _fileList!.SetAll(true);
        _unmarkAllButton = new Button { AutoSize = true };
        _unmarkAllButton.Click += (_, _) => _fileList!.SetAll(false);
        _fileList = new CheckedList { Dock = DockStyle.Fill };
        _fileList.MarksChanged += (_, _) => { _categoryList.Invalidate(); UpdateSummary(); };
        _fileList.RowActivated += (_, row) => WindowsActions.ShowInExplorer(row.Key);

        var detailTop = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = Padding.Empty };
        detailTop.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        detailTop.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var headerStack = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = Padding.Empty };
        headerStack.Controls.AddRange([_detailHeader, _detailNote]);
        var listButtons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty, Anchor = AnchorStyles.Right | AnchorStyles.Bottom };
        listButtons.Controls.AddRange([_markAllButton, _unmarkAllButton]);
        detailTop.Controls.Add(headerStack, 0, 0);
        detailTop.Controls.Add(listButtons, 1, 0);

        var fileLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, Margin = Padding.Empty };
        fileLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        fileLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        fileLayout.Controls.Add(detailTop, 0, 0);
        fileLayout.Controls.Add(_fileList, 0, 1);
        _filePanel = new Panel { Dock = DockStyle.Fill };
        _filePanel.Controls.Add(fileLayout);

        _hibernationLabel = new Label { AutoSize = true, MaximumSize = new Size(520, 0), Margin = new Padding(0, 0, 0, 12) };
        _hibernationButton = new Button { AutoSize = true, MinimumSize = new Size(0, 30) };
        _hibernationButton.Click += (_, _) => ToggleHibernationNow();
        var hibernationFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(4) };
        hibernationFlow.Controls.AddRange([_hibernationLabel, _hibernationButton]);
        _hibernationPanel = new Panel { Dock = DockStyle.Fill, Visible = false };
        _hibernationPanel.Controls.Add(hibernationFlow);

        var split = new SplitContainer { Dock = DockStyle.Fill, SplitterWidth = 6, FixedPanel = FixedPanel.Panel1 };
        split.Panel1.Controls.Add(_categoryList);
        split.Panel2.Controls.Add(_filePanel);
        split.Panel2.Controls.Add(_hibernationPanel);
        split.Panel2.Padding = new Padding(4, 0, 0, 0);
        split.HandleCreated += (_, _) => split.SplitterDistance = Math.Min(LogicalToDeviceUnits(400), Math.Max(100, split.Width / 2));

        _summaryLabel = new Label { AutoSize = true, Font = _headerFont, Anchor = AnchorStyles.Left, Margin = new Padding(0, 9, 12, 0) };
        _progressBar = new ProgressBar { Width = 200, Height = 18, Visible = false, Anchor = AnchorStyles.Left, Margin = new Padding(0, 10, 12, 0) };
        _analyzeButton = new Button { AutoSize = true, MinimumSize = new Size(0, 30) };
        _analyzeButton.Click += (_, _) => Analyze();
        _stopButton = new Button { AutoSize = true, MinimumSize = new Size(0, 30), Visible = false };
        _stopButton.Click += (_, _) => _cts?.Cancel();
        _cleanButton = new Button { AutoSize = true, MinimumSize = new Size(120, 30), Font = _headerFont };
        _cleanButton.Click += async (_, _) => await CleanAsync();

        var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 5, Margin = new Padding(0, 8, 0, 0) };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 3; i++)
        {
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        }

        bottom.Controls.Add(_summaryLabel, 0, 0);
        bottom.Controls.Add(_progressBar, 1, 0);
        bottom.Controls.Add(_analyzeButton, 2, 0);
        bottom.Controls.Add(_stopButton, 3, 0);
        bottom.Controls.Add(_cleanButton, 4, 0);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(_introLabel, 0, 0);
        layout.Controls.Add(split, 0, 1);
        layout.Controls.Add(bottom, 0, 2);
        Controls.Add(layout);

        ApplyTexts();
    }

    /// <summary>Temizlik ya da hazırda bekletme değişikliği yer açınca; sürücü çubuğu güncellenir.</summary>
    public event EventHandler? SpaceChanged;

    /// <summary>Artık Klasörler'de dosyalar Geri Dönüşüm Kutusu'na gönderilince; Gereksiz Dosyalar yeniden taranır.</summary>
    public event EventHandler? FilesRecycled;

    public bool IsBusy => _busy;

    /// <summary>Sayfa en az bir kez taranmaya başladıysa true. Artık Klasörler sekmesi ilk açılınca taranır.</summary>
    public bool HasAnalyzed => _analyzed;

    private bool IsLeftover => _section == CleanupSection.Leftover;

    public void Cancel() => _cts?.Cancel();

    // ------------------------------------------------------------------ metinler

    /// <summary>Uzun giriş metni sayfanın genişliğinde alt satıra geçsin.</summary>
    protected override void OnClientSizeChanged(EventArgs e)
    {
        base.OnClientSizeChanged(e);
        _introLabel.MaximumSize = new Size(Math.Max(100, ClientSize.Width - Padding.Horizontal - 8), 0);
    }

    public void ApplyTexts()
    {
        _introLabel.Text = _section switch
        {
            CleanupSection.Junk => Lang.T("Silinmesi güvenli geçici dosyalar. İşaretlediğiniz dosyalar kalıcı olarak silinir; bir kategoriye tıklayınca silinecek dosyaları tek tek görebilir, istemediklerinizin tikini kaldırabilirsiniz.",
                                          "Temporary files that are safe to delete. Ticked files are deleted permanently; click a category to see every file it will delete and untick the ones you want to keep."),
            CleanupSection.Leftover => Lang.T("Kaldırdığınız programlardan kalmış görünen klasörler. Hiçbiri baştan işaretli değil; altındaki açıklamayı okuyup karar verin. İşaretledikleriniz Geri Dönüşüm Kutusu'na gönderilir, gerekirse geri alabilirsiniz.",
                                              "Folders that appear to be left over from programs you uninstalled. None is ticked to start with; read the explanation under each one and decide. Ticked items are sent to the Recycle Bin, so you can restore them if needed."),
            _ => Lang.T("Bunlar yer açar ama her birinin bir bedeli var. Hiçbiri baştan işaretli değil; altındaki açıklamayı okuyup karar verin.",
                        "These free up space, but each has a cost. None is ticked to start with; read the explanation under each one and decide."),
        };
        _markAllButton.Text = Lang.T("Tümünü işaretle", "Tick all");
        _unmarkAllButton.Text = Lang.T("Tümünün tikini kaldır", "Untick all");
        _analyzeButton.Text = IsLeftover ? Lang.T("Yeniden tara", "Scan again") : Lang.T("Yeniden analiz et", "Analyze again");
        _stopButton.Text = Lang.T("Durdur", "Stop");
        _cleanButton.Text = IsLeftover ? Lang.T("Geri Dönüşüm Kutusu'na gönder", "Send to the Recycle Bin") : Lang.T("Temizle", "Clean");
        var columns = new List<(string Text, int Width, bool RightAlign)>
        {
            (Lang.T("Dosya", "File"), 0, false),
            (Lang.T("Boyut", "Size"), 80, true),
            (Lang.T("Değiştirilme", "Modified"), 125, false),
        };
        if (IsLeftover)
        {
            columns.Add((Lang.T("Not", "Note"), 90, false));
        }

        _fileList.SetColumns([.. columns]);

        if (IsLeftover)
        {
            // Grup metinleri yeni dilde yeniden oluşturulur; tarama sonuçları korunur.
            foreach (var item in _items.Where(i => i.Leftover is not null))
            {
                item.Category = item.Leftover!.ToCategory();
            }

            _categoryList.Remeasure();
        }
        else if (_items.Count > 0)
        {
            // Kategori metinleri katalogdan yeni dilde alınır; tarama sonuçları korunur.
            var fresh = CategoryCatalog.Build(KnownFolders.FromEnvironment()).ToDictionary(c => c.Id);
            foreach (var item in _items)
            {
                if (fresh.TryGetValue(item.Category.Id, out var category))
                {
                    item.Category = category with { Roots = item.Category.Roots };
                }
            }

            _categoryList.Remeasure();
        }

        ShowSelected();
        UpdateSummary();
    }

    // ------------------------------------------------------------------ tarama

    public async void Analyze()
    {
        if (_busy)
        {
            return;
        }

        _analyzed = true;
        if (IsLeftover)
        {
            AnalyzeLeftovers();
            return;
        }

        var folders = KnownFolders.FromEnvironment();
        _items = CategoryCatalog.Build(folders)
            .Where(c => c.Section == _section)
            .Select(c => new CategoryItem(c))
            .ToList();
        foreach (var item in _items.Where(i => i.Category.Kind == CategoryKind.Hibernation))
        {
            item.HibernationEnabled = WindowsActions.IsHibernationEnabled();
        }

        _categoryList.SetItems(_items);
        ShowSelected();

        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        int done = 0;
        SetBusy(true, _items.Count);
        _summaryLabel.Text = Lang.T("Taranıyor…", "Scanning…");
        var now = DateTime.UtcNow;
        try
        {
            await Parallel.ForEachAsync(_items, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = token }, (item, ct) =>
            {
                CategoryScan scan;
                try
                {
                    scan = CategoryScanner.Scan(item.Category, ct);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Tarama sırasında silinen ya da kilitlenen bir dosya: kategori boş gösterilir, uygulama çökmez.
                    scan = new CategoryScan(item.Category, []);
                }

                var state = new CategoryState(scan, now);

                // Sekme henüz hiç açılmadıysa bu sayfanın kendi penceresi yoktur; BeginInvoke o zaman ana pencereyi kullanır.
                // Yalnızca pencere kapanmışsa güncelleme atlanır.
                if (IsDisposed)
                {
                    return ValueTask.CompletedTask;
                }

                try
                {
                    BeginInvoke(() =>
                    {
                        item.State = state;
                        _progressBar.Value = Math.Min(_progressBar.Maximum, ++done);
                        _categoryList.Invalidate();
                        if (_categoryList.SelectedCategory == item)
                        {
                            ShowSelected();
                        }
                    });
                }
                catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException)
                {
                    // Pencere tam bu sırada kapandı.
                }

                return ValueTask.CompletedTask;
            });
        }
        catch (OperationCanceledException)
        {
        }

        // BeginInvoke ile sıraya giren son güncellemeler işlensin.
        await Task.Yield();
        if (IsDisposed)
        {
            return;
        }

        SetBusy(false, 0);
        if (_section == CleanupSection.Suggestion)
        {
            // Öneriler en çok yer açandan en aza doğru sıralanır.
            _items = _items.OrderByDescending(i => i.CanInclude).ThenByDescending(i => i.Size).ToList();
            _categoryList.SetItems(_items);
            _categoryList.SelectFirst();
        }
        else
        {
            _categoryList.Remeasure();
        }

        ShowSelected();
        UpdateSummary();
    }

    /// <summary>Artık klasörleri bulur. Kurulu programları okumak ve klasörleri gezmek arka planda yapılır.</summary>
    private async void AnalyzeLeftovers()
    {
        _items = [];
        _categoryList.SetItems(_items);
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _scanStopped = false;
        SetBusy(true, 1);
        ShowSelected();
        _summaryLabel.Text = Lang.T("Taranıyor…", "Scanning…");
        var now = DateTime.UtcNow;
        var progress = new Progress<(int Done, int Total)>(p =>
        {
            if (_busy)
            {
                _progressBar.Maximum = Math.Max(1, p.Total);
                _progressBar.Value = Math.Min(_progressBar.Maximum, p.Done);
            }
        });

        IReadOnlyList<LeftoverGroup> groups = [];
        try
        {
            groups = await Task.Run(() =>
            {
                var (places, installed) = InstalledSoftwareReader.ReadMachine();
                return LeftoverFinder.Find(places, installed, now, progress, token);
            }, token);
        }
        catch (OperationCanceledException)
        {
            _scanStopped = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            // Bulucu bunları kendisi yutar; yine de bir kaynak okunamazsa sekme boş gösterilir, uygulama çökmez.
        }

        if (IsDisposed)
        {
            return;
        }

        _items = groups
            .Select(g => new CategoryItem(g.ToCategory()) { Leftover = g, State = new CategoryState(g.ToScan(), now) })
            .ToList();
        SetBusy(false, 0);
        _categoryList.SetItems(_items);
        _categoryList.SelectFirst();
        ShowSelected();
        UpdateSummary();
    }

    // ------------------------------------------------------------------ sağ taraf

    private void ShowSelected()
    {
        var item = _categoryList.SelectedCategory;
        bool hibernation = item?.Category.Kind == CategoryKind.Hibernation;
        _hibernationPanel.Visible = hibernation;
        _filePanel.Visible = !hibernation;

        if (item is null)
        {
            bool nothingFound = IsLeftover && _analyzed && !_busy;
            _detailHeader.Text = !IsLeftover ? ""
                : _busy ? Lang.T("Taranıyor…", "Scanning…")
                : _scanStopped ? Lang.T("Tarama durduruldu.", "The scan was stopped.")
                : nothingFound ? Lang.T("Artık klasör bulunamadı.", "No leftover folders found.")
                : "";
            _detailNote.Text = nothingFound && !_scanStopped
                ? Lang.T("Son 30 gün içinde kullanılan ve 1 MB'tan küçük klasörler gösterilmez.",
                         "Folders used in the last 30 days and folders under 1 MB are not shown.")
                : "";
            _fileList.SetRows([], new HashSet<string>());
            return;
        }

        if (hibernation)
        {
            ShowHibernation(item);
            return;
        }

        if (item.State is not { } state)
        {
            _detailHeader.Text = item.Category.Name;
            _detailNote.Text = Lang.T("Taranıyor…", "Scanning…");
            _fileList.SetRows([], new HashSet<string>());
            return;
        }

        _detailHeader.Text = Lang.T(
            $"{item.Category.Name} · {SizeText.Count(state.Scan.Files.Count)} dosya, {SizeText.Format(state.Scan.TotalSize)}",
            $"{item.Category.Name} · {SizeText.Count(state.Scan.Files.Count)} files, {SizeText.Format(state.Scan.TotalSize)}");
        _detailNote.Text = state.Scan.Files.Count == 0 || state.Included ? ""
            : IsLeftover ? Lang.T("Grubun kutusu işaretli değil; bu dosyalar gönderilmez.", "The group is not ticked; these files will not be sent.")
            : Lang.T("Kategorinin kutusu işaretli değil; Temizle bu dosyalara dokunmaz.", "The category is not ticked; Clean will not touch these files.");

        var now = DateTime.UtcNow;
        string recentTip = Lang.T(
            "Son 24 saatte değişti; o an çalışan bir program ya da kurulum kullanıyor olabilir. Bu yüzden baştan işaretsiz.",
            "Changed in the last 24 hours; a running program or installer may be using it, so it starts unticked.");
        string saveNote = Lang.T("Oyun kaydı", "Game save");
        string saveTip = Lang.T("Oyun kaydı; bu yüzden baştan işaretsiz.", "A game save, so it starts unticked.");
        var rows = state.Scan.Files
            .OrderByDescending(f => f.Size)
            .Select(f =>
            {
                string modified = f.LastWriteTimeUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
                if (IsLeftover)
                {
                    bool save = SaveFiles.IsSave(f.Path, f.Root);
                    return new ListRow(
                        f.Path,
                        [f.ShownPath, SizeText.Format(f.Size), modified, save ? saveNote : ""],
                        Checkable: true,
                        Tooltip: save ? f.ShownPath + "\n" + saveTip : f.ShownPath,
                        Warning: save);
                }

                return new ListRow(
                    f.Path,
                    [f.ShownPath, SizeText.Format(f.Size), modified],
                    Checkable: true,
                    Tooltip: state.Category.UncheckRecentFiles && DefaultMarks.IsRecent(f, now) ? f.ShownPath + "\n" + recentTip : f.ShownPath);
            })
            .ToList();
        _fileList.SetRows(rows, state.Marked);
    }

    private void ShowHibernation(CategoryItem item)
    {
        long size = item.State?.Scan.TotalSize ?? 0;
        bool? enabled = item.HibernationEnabled;
        _hibernationLabel.Text = enabled switch
        {
            true => Lang.T(
                $"Hazırda bekletme açık. hiberfil.sys dosyası {SizeText.Format(size)} yer kaplıyor.\n\n{item.Category.WhatHappens}\n\nKutusunu işaretleyip Temizle'ye basabilir ya da hemen kapatabilirsiniz.",
                $"Hibernation is on. The hiberfil.sys file takes up {SizeText.Format(size)}.\n\n{item.Category.WhatHappens}\n\nTick it and press Clean, or turn it off right away."),
            false => Lang.T(
                "Hazırda bekletme kapalı, hiberfil.sys dosyası yok.\n\nHazırda bekletmeyi ya da Hızlı Başlatma'yı yeniden kullanmak isterseniz buradan açabilirsiniz.",
                "Hibernation is off and there is no hiberfil.sys file.\n\nIf you want to use hibernation or Fast Startup again, you can turn it back on here."),
            null => Lang.T("Hazırda bekletmenin durumu okunamadı.", "The hibernation state could not be read."),
        };
        _hibernationButton.Text = enabled == false
            ? Lang.T("Hazırda bekletmeyi yeniden aç", "Turn hibernation back on")
            : Lang.T("Hazırda bekletmeyi şimdi kapat", "Turn off hibernation now");
        _hibernationButton.Enabled = enabled is not null && !_busy;
    }

    private void ToggleHibernationNow()
    {
        var item = _categoryList.SelectedCategory;
        if (item?.HibernationEnabled is not { } enabled)
        {
            return;
        }

        string question = enabled
            ? Lang.T("Hazırda bekletme kapatılsın mı?\n\n", "Turn off hibernation?\n\n") + item.Category.WhatHappens
            : Lang.T("Hazırda bekletme yeniden açılsın mı? hiberfil.sys dosyası yeniden oluşturulur ve yer kaplar.",
                     "Turn hibernation back on? The hiberfil.sys file is created again and takes up space.");
        if (MessageBox.Show(this, question, Title(), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
        {
            return;
        }

        if (WindowsActions.SetHibernation(!enabled) is { } error)
        {
            MessageBox.Show(this, error, Title(), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        SpaceChanged?.Invoke(this, EventArgs.Empty);
        Analyze();
    }

    // ------------------------------------------------------------------ toplam ve temizlik

    private void UpdateSummary()
    {
        if (_busy)
        {
            return;
        }

        var included = _items.Where(i => i.Included).ToList();
        int count = included.Where(i => i.Category.Kind != CategoryKind.Hibernation).Sum(i => i.State!.MarkedCount);
        long size = included.Where(i => i.Category.Kind != CategoryKind.Hibernation).Sum(i => i.State!.MarkedSize);
        var hibernation = included.FirstOrDefault(i => i.Category.Kind == CategoryKind.Hibernation);

        string text = Lang.T($"Seçili: {SizeText.Count(count)} dosya, {SizeText.Format(size)}", $"Selected: {SizeText.Count(count)} files, {SizeText.Format(size)}");
        if (hibernation is not null)
        {
            text += Lang.T(
                $" + hazırda bekletme ({SizeText.Format(hibernation.State!.Scan.TotalSize)})",
                $" + hibernation ({SizeText.Format(hibernation.State!.Scan.TotalSize)})");
        }

        _summaryLabel.Text = text;
        _cleanButton.Enabled = count > 0 || hibernation is not null;
    }

    private async Task CleanAsync()
    {
        if (_busy)
        {
            return;
        }

        if (IsLeftover)
        {
            await RecycleLeftoversAsync();
            return;
        }

        var included = _items.Where(i => i.Included).ToList();
        var files = included.SelectMany(i => i.State!.FilesToDelete()).ToList();
        bool turnOffHibernation = included.Any(i => i.Category.Kind == CategoryKind.Hibernation);
        if (files.Count == 0 && !turnOffHibernation)
        {
            return;
        }

        string question = files.Count > 0
            ? Lang.T(
                $"{SizeText.Count(files.Count)} dosya ({SizeText.Format(files.Sum(f => f.Size))}) kalıcı olarak silinecek. Bu işlem geri alınamaz.",
                $"{SizeText.Count(files.Count)} files ({SizeText.Format(files.Sum(f => f.Size))}) will be deleted permanently. This cannot be undone.")
            : "";
        if (turnOffHibernation)
        {
            question += (question.Length > 0 ? "\n\n" : "") + Lang.T("Hazırda bekletme kapatılacak.", "Hibernation will be turned off.");
        }

        question += "\n\n" + Lang.T("Devam edilsin mi?", "Continue?");
        if (MessageBox.Show(this, question, Title(), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
        {
            return;
        }

        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        SetBusy(true, Math.Max(1, files.Count));
        _summaryLabel.Text = Lang.T("Siliniyor…", "Deleting…");
        var progress = new Progress<int>(done => _progressBar.Value = Math.Min(_progressBar.Maximum, done));
        var roots = included
            .Where(i => i.Category.Kind == CategoryKind.Files)
            .SelectMany(i => i.Category.Roots.Where(r => !r.IsFile).Select(r => r.Path))
            .ToList();

        var result = await Task.Run(() =>
        {
            var deleted = SafeDeleter.DeletePermanently(files, progress, token);
            SafeDeleter.RemoveEmptyFolders(roots);
            return deleted;
        });

        if (IsDisposed)
        {
            return;
        }

        string? hibernationError = null;
        bool hibernationDone = false;
        if (turnOffHibernation && !result.Cancelled)
        {
            hibernationError = await Task.Run(() => WindowsActions.SetHibernation(false));
            hibernationDone = hibernationError is null;
        }

        SetBusy(false, 0);
        SpaceChanged?.Invoke(this, EventArgs.Empty);
        using (var report = new ReportForm(result, hibernationDone, hibernationError))
        {
            report.ShowDialog(this);
        }

        Analyze();
    }

    /// <summary>
    /// İşaretli grupların tikli dosyalarını Geri Dönüşüm Kutusu'na gönderir. Bütün dosyaları tikli klasörler tek parça
    /// gider. Her parça göndermeden hemen önce yeniden denetlenir. Windows'un pencereleri açık kalır: Geri Dönüşüm
    /// Kutusu'na sığmayan bir şey için Windows kalıcı silmeyi sorar.
    /// </summary>
    private async Task RecycleLeftoversAsync()
    {
        var included = _items.Where(i => i.Included).ToList();
        int count = included.Sum(i => i.State!.MarkedCount);
        long size = included.Sum(i => i.State!.MarkedSize);
        if (count == 0)
        {
            return;
        }

        bool saves = included.Any(i => i.State!.Scan.Files.Any(f => i.State.Marked.Contains(f.Path) && SaveFiles.IsSave(f.Path, f.Root)));
        string question = Lang.T(
            $"{SizeText.Count(count)} dosya ({SizeText.Format(size)}) Geri Dönüşüm Kutusu'na gönderilecek.",
            $"{SizeText.Count(count)} files ({SizeText.Format(size)}) will be sent to the Recycle Bin.");
        if (saves)
        {
            question += "\n\n" + Lang.T("Seçtikleriniz arasında oyun kayıtları var.", "Your selection includes game saves.");
        }

        question += "\n\n" + Lang.T("Devam edilsin mi?", "Continue?");
        if (MessageBox.Show(this, question, Title(), MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
        {
            return;
        }

        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        SetBusy(true, count);
        _summaryLabel.Text = Lang.T("Gönderiliyor…", "Sending…");
        var plans = included
            .Select(i => (Roots: i.Category.Roots.Select(r => r.Path).ToList(), Marked: new HashSet<string>(i.State!.Marked, StringComparer.OrdinalIgnoreCase)))
            .ToList();

        bool cancelled = false;
        List<RecycleBatch> batches = [];
        try
        {
            batches = await Task.Run(() => plans.SelectMany(p => RecycleBatches.Plan(p.Roots, p.Marked, token)).ToList(), token);
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
        }

        int sent = 0;
        long sentSize = 0;
        int done = 0;
        var skipped = new List<SkippedFile>();
        foreach (var batch in batches)
        {
            if (token.IsCancellationRequested || IsDisposed)
            {
                cancelled = true;
                break;
            }

            string? error = !RecycleBatches.IsStillSafe(batch)
                ? Lang.T("Güvenlik: dosya izin verilen klasörün dışında ya da bir bağlantının arkasında, dokunulmadı.",
                         "Safety: the file is outside the allowed folder or behind a link, so it was left alone.")
                : batch.IsDirectory ? WindowsActions.SendFolderToRecycleBin(batch.Path) : WindowsActions.SendToRecycleBin(batch.Path);
            if (error is null)
            {
                sent += batch.FileCount;
                sentSize += batch.Size;
            }
            else
            {
                skipped.Add(new SkippedFile(batch.Path, error));
            }

            done += batch.FileCount;
            _progressBar.Value = Math.Min(_progressBar.Maximum, done);

            // Durdur düğmesine basılabilsin.
            await Task.Delay(1);
        }

        var roots = plans.SelectMany(p => p.Roots).ToList();
        await Task.Run(() => SafeDeleter.RemoveEmptyFolders(roots, includeRoots: true));
        if (IsDisposed)
        {
            return;
        }

        SetBusy(false, 0);
        FilesRecycled?.Invoke(this, EventArgs.Empty);
        using (var report = new ReportForm(new DeleteResult(sent, sentSize, skipped, cancelled), false, null, recycled: true))
        {
            report.ShowDialog(this);
        }

        Analyze();
    }

    private void SetBusy(bool busy, int maximum)
    {
        _busy = busy;
        _progressBar.Visible = busy;
        _progressBar.Maximum = Math.Max(1, maximum);
        _progressBar.Value = 0;
        _stopButton.Visible = busy;
        _analyzeButton.Enabled = !busy;
        _cleanButton.Enabled = !busy;
        _hibernationButton.Enabled = !busy && _categoryList.SelectedCategory?.HibernationEnabled is not null;
        _categoryList.Enabled = true;
        if (!busy)
        {
            UpdateSummary();
        }
    }

    private string Title() => FindForm()?.Text ?? "";

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cts?.Cancel();
            _headerFont.Dispose();
        }

        base.Dispose(disposing);
    }
}
