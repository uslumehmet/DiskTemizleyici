using System.Globalization;
using DiskTemizleyici.Core;

namespace DiskTemizleyici;

/// <summary>"Büyük Dosyalar" sekmesi: seçilen klasördeki en büyük dosyalar; işaretliler Geri Dönüşüm Kutusu'na gider.</summary>
internal sealed class BigFilesPage : UserControl
{
    private readonly AppSettings _settings;
    private readonly SettingsStore _store;
    private readonly Font _headerFont;
    private readonly Label _introLabel;
    private readonly Label _folderLabel;
    private readonly TextBox _folderBox;
    private readonly Button _browseButton;
    private readonly Label _countLabel;
    private readonly ComboBox _countBox;
    private readonly Button _scanButton;
    private readonly Button _stopButton;
    private readonly CheckedList _list;
    private readonly Label _summaryLabel;
    private readonly Label _statusLabel;
    private readonly Button _recycleButton;
    private readonly HashSet<string> _marked = new(StringComparer.OrdinalIgnoreCase);

    private List<BigFile> _files = [];
    private CancellationTokenSource? _cts;
    private bool _busy;

    public BigFilesPage(AppSettings settings, SettingsStore store)
    {
        _settings = settings;
        _store = store;
        Dock = DockStyle.Fill;
        Padding = new Padding(8);
        _headerFont = new Font(Font.FontFamily, 9.75f, FontStyle.Bold);

        _introLabel = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 0, 8) };
        _folderLabel = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 4, 0) };
        _folderBox = new TextBox { Width = 320, Anchor = AnchorStyles.Left | AnchorStyles.Right };
        _folderBox.Text = settings.BigFileRoot.Length > 0 ? settings.BigFileRoot : KnownFolders.FromEnvironment().SystemDrive;
        _browseButton = new Button { AutoSize = true, Anchor = AnchorStyles.Left };
        _browseButton.Click += (_, _) => Browse();
        _countLabel = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(16, 6, 4, 0) };
        _countBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110, Anchor = AnchorStyles.Left };
        _scanButton = new Button { AutoSize = true, MinimumSize = new Size(100, 28), Font = _headerFont, Anchor = AnchorStyles.Left, Margin = new Padding(16, 2, 3, 3) };
        _scanButton.Click += async (_, _) => await ScanAsync();
        _stopButton = new Button { AutoSize = true, MinimumSize = new Size(0, 28), Enabled = false, Anchor = AnchorStyles.Left };
        _stopButton.Click += (_, _) => _cts?.Cancel();

        var top = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 7, Margin = new Padding(0, 0, 0, 8) };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 5; i++)
        {
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        }

        top.Controls.Add(_folderLabel, 0, 0);
        top.Controls.Add(_folderBox, 1, 0);
        top.Controls.Add(_browseButton, 2, 0);
        top.Controls.Add(_countLabel, 3, 0);
        top.Controls.Add(_countBox, 4, 0);
        top.Controls.Add(_scanButton, 5, 0);
        top.Controls.Add(_stopButton, 6, 0);

        _list = new CheckedList { Dock = DockStyle.Fill };
        _list.MarksChanged += (_, _) => UpdateSummary();
        _list.RowActivated += (_, row) => WindowsActions.ShowInExplorer(row.Key);

        _summaryLabel = new Label { AutoSize = true, Font = _headerFont, Anchor = AnchorStyles.Left, Margin = new Padding(0, 9, 12, 0) };
        _statusLabel = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 9, 12, 0), ForeColor = SystemColors.GrayText };
        _recycleButton = new Button { AutoSize = true, MinimumSize = new Size(0, 30), Font = _headerFont, Enabled = false };
        _recycleButton.Click += (_, _) => SendToRecycleBin();
        var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3, Margin = new Padding(0, 8, 0, 0) };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottom.Controls.Add(_summaryLabel, 0, 0);
        bottom.Controls.Add(_statusLabel, 1, 0);
        bottom.Controls.Add(_recycleButton, 2, 0);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(_introLabel, 0, 0);
        layout.Controls.Add(top, 0, 1);
        layout.Controls.Add(_list, 0, 2);
        layout.Controls.Add(bottom, 0, 3);
        Controls.Add(layout);

        ApplyTexts();
    }

    /// <summary>Dosyalar Geri Dönüşüm Kutusu'na gönderilince; Gereksiz Dosyalar sekmesindeki kutu yeniden taranır.</summary>
    public event EventHandler? FilesRecycled;

    public void Cancel() => _cts?.Cancel();

    /// <summary>Uzun giriş metni sayfanın genişliğinde alt satıra geçsin.</summary>
    protected override void OnClientSizeChanged(EventArgs e)
    {
        base.OnClientSizeChanged(e);
        _introLabel.MaximumSize = new Size(Math.Max(100, ClientSize.Width - Padding.Horizontal - 8), 0);
    }

    public void ApplyTexts()
    {
        _introLabel.Text = Lang.T(
            "Seçtiğiniz yerdeki en büyük dosyalar. İşaretledikleriniz Geri Dönüşüm Kutusu'na gönderilir, gerekirse oradan geri alabilirsiniz. Windows'un ve kurulu programların dosyaları listede görünür ama işaretlenemez. Bir dosyayı görmek için çift tıklayın.",
            "The largest files in the place you choose. Ticked files are sent to the Recycle Bin, so you can restore them if needed. Files of Windows and installed programs are listed but cannot be ticked. Double-click a file to see it.");
        _folderLabel.Text = Lang.T("Taranacak yer:", "Location:");
        _browseButton.Text = Lang.T("Gözat…", "Browse…");
        _countLabel.Text = Lang.T("Gösterilecek:", "Show:");
        int selected = Math.Max(0, AppSettings.BigFileCounts.ToList().IndexOf(_settings.BigFileCount));
        _countBox.Items.Clear();
        _countBox.Items.AddRange(AppSettings.BigFileCounts.Select(n => (object)Lang.T($"{n} dosya", $"{n} files")).ToArray());
        _countBox.SelectedIndex = selected;
        _scanButton.Text = Lang.T("Tara", "Scan");
        _stopButton.Text = Lang.T("Durdur", "Stop");
        _recycleButton.Text = Lang.T("İşaretlileri Geri Dönüşüm Kutusu'na gönder", "Send ticked files to the Recycle Bin");
        _list.SetColumns(
            (Lang.T("Ad", "Name"), 0, false),
            (Lang.T("Boyut", "Size"), 80, true),
            (Lang.T("Klasör", "Folder"), 0, false),
            (Lang.T("Tür", "Type"), 60, false),
            (Lang.T("Değiştirilme", "Modified"), 125, false),
            (Lang.T("Not", "Note"), 0, false));
        if (_files.Count > 0)
        {
            // Notlar dile bağlı olduğu için yeniden sınıflandırılır.
            _files = _files.Select(f =>
            {
                var (protection, note) = BigFileRules.Classify(f.Path);
                return f with { Protection = protection, Note = note };
            }).ToList();
            ShowFiles();
        }

        if (!_busy)
        {
            _statusLabel.Text = _files.Count == 0 ? Lang.T("Taramak için Tara'ya basın.", "Press Scan to start.") : "";
        }

        UpdateSummary();
    }

    private void Browse()
    {
        using var dialog = new FolderBrowserDialog { SelectedPath = _folderBox.Text, ShowNewFolderButton = false };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _folderBox.Text = dialog.SelectedPath;
        }
    }

    private async Task ScanAsync()
    {
        string root = _folderBox.Text.Trim();
        if (!Directory.Exists(root))
        {
            MessageBox.Show(this, Lang.T("Bu klasör bulunamadı.", "This folder was not found."), FindForm()?.Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        int count = AppSettings.BigFileCounts[Math.Max(0, _countBox.SelectedIndex)];
        _settings.BigFileRoot = root;
        _settings.BigFileCount = count;
        _store.Save(_settings);

        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        SetBusy(true);
        var progress = new Progress<long>(n => _statusLabel.Text = Lang.T($"{n:N0} dosya tarandı…", $"{n:N0} files scanned…"));
        try
        {
            _files = (await Task.Run(() => BigFileScanner.FindLargest(root, count, progress, token), token)).ToList();
            _statusLabel.Text = "";
        }
        catch (OperationCanceledException)
        {
            _statusLabel.Text = Lang.T("Tarama durduruldu.", "Scan stopped.");
        }

        if (IsDisposed)
        {
            return;
        }

        _marked.Clear();
        ShowFiles();
        SetBusy(false);
    }

    private void ShowFiles()
    {
        var rows = _files.Select(f => new ListRow(
            f.Path,
            [
                f.Name,
                SizeText.Format(f.Size),
                f.Folder,
                Path.GetExtension(f.Path).TrimStart('.').ToUpperInvariant(),
                f.LastWriteTime.ToString("g", CultureInfo.CurrentCulture),
                f.Note ?? "",
            ],
            Checkable: f.Protection != BigFileProtection.Windows,
            Tooltip: f.Note is null ? f.Path : f.Path + "\n" + f.Note,
            Warning: f.Protection == BigFileProtection.Program)).ToList();
        _list.SetRows(rows, _marked);
        UpdateSummary();
    }

    private void UpdateSummary()
    {
        var marked = _files.Where(f => _marked.Contains(f.Path)).ToList();
        _summaryLabel.Text = Lang.T(
            $"Seçili: {SizeText.Count(marked.Count)} dosya, {SizeText.Format(marked.Sum(f => f.Size))}",
            $"Selected: {SizeText.Count(marked.Count)} files, {SizeText.Format(marked.Sum(f => f.Size))}");
        _recycleButton.Enabled = !_busy && marked.Count > 0;
    }

    private void SendToRecycleBin()
    {
        var marked = _files.Where(f => _marked.Contains(f.Path) && f.Protection != BigFileProtection.Windows).ToList();
        if (marked.Count == 0)
        {
            return;
        }

        string question = Lang.T(
            $"{SizeText.Count(marked.Count)} dosya ({SizeText.Format(marked.Sum(f => f.Size))}) Geri Dönüşüm Kutusu'na gönderilecek.",
            $"{SizeText.Count(marked.Count)} files ({SizeText.Format(marked.Sum(f => f.Size))}) will be sent to the Recycle Bin.");
        if (marked.Any(f => f.Protection == BigFileProtection.Program))
        {
            question += "\n\n" + Lang.T(
                "Seçtikleriniz arasında bir programa ya da projeye ait dosya var; silinirse o program bozulabilir.",
                "Your selection includes files that belong to a program or project; deleting them may break that program.");
        }

        question += "\n\n" + Lang.T("Devam edilsin mi?", "Continue?");
        if (MessageBox.Show(this, question, FindForm()?.Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
        {
            return;
        }

        SetBusy(true);
        int sent = 0;
        long size = 0;
        var skipped = new List<SkippedFile>();
        foreach (var file in marked)
        {
            if (WindowsActions.SendToRecycleBin(file.Path) is { } error)
            {
                skipped.Add(new SkippedFile(file.Path, error));
            }
            else
            {
                sent++;
                size += file.Size;
                _marked.Remove(file.Path);
                _files.Remove(file);
            }
        }

        SetBusy(false);
        ShowFiles();
        FilesRecycled?.Invoke(this, EventArgs.Empty);
        using var report = new ReportForm(new DeleteResult(sent, size, skipped, Cancelled: false), false, null, recycled: true);
        report.ShowDialog(this);
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        _scanButton.Enabled = !busy;
        _stopButton.Enabled = busy;
        _browseButton.Enabled = !busy;
        _folderBox.Enabled = !busy;
        _countBox.Enabled = !busy;
        UpdateSummary();
    }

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
