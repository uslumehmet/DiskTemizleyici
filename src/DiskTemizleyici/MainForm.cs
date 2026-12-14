using DiskTemizleyici.Core;

namespace DiskTemizleyici;

/// <summary>Ana pencere: üstte sistem sürücüsünün doluluğu ve dil seçimi, altında sekmeler.</summary>
internal sealed class MainForm : Form
{
    private readonly SettingsStore _store;
    private readonly AppSettings _settings;
    private readonly Icon? _appIcon;
    private readonly Font _headerFont;
    private readonly Label _driveLabel;
    private readonly DriveBar _driveBar;
    private readonly Label _driveText;
    private readonly ComboBox _languageBox;
    private readonly TabControl _tabs;
    private readonly TabPage _junkTab;
    private readonly TabPage _suggestionTab;
    private readonly CleanupPage _junkPage;
    private readonly CleanupPage _suggestionPage;
    private readonly TabPage _bigFilesTab;
    private readonly BigFilesPage _bigFilesPage;
    private readonly TabPage _leftoverTab;
    private readonly CleanupPage _leftoverPage;

    public MainForm(SettingsStore store, AppSettings settings)
    {
        _store = store;
        _settings = settings;

        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1100, 720);
        MinimumSize = new Size(860, 560);
        Padding = new Padding(12);
        _appIcon = Environment.ProcessPath is { } exe ? Icon.ExtractAssociatedIcon(exe) : null;
        Icon = _appIcon;
        _headerFont = new Font(Font.FontFamily, 9.75f, FontStyle.Bold);

        _driveLabel = new Label { AutoSize = true, Font = _headerFont, Anchor = AnchorStyles.Left, Margin = new Padding(0, 4, 8, 0) };
        _driveBar = new DriveBar { Width = 260, Height = 14, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 10, 0) };
        _driveText = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 4, 0, 0) };
        var languageLabel = new Label { AutoSize = true, Text = "Dil / Language:", Anchor = AnchorStyles.Right, Margin = new Padding(3, 4, 3, 0) };
        _languageBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110, Anchor = AnchorStyles.Right };
        _languageBox.Items.AddRange(["Türkçe", "English"]);
        _languageBox.SelectedIndex = (int)Lang.Current;
        _languageBox.SelectedIndexChanged += (_, _) => ChangeLanguage((AppLanguage)_languageBox.SelectedIndex);

        var header = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 6, Margin = new Padding(0, 0, 0, 8) };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.Controls.Add(_driveLabel, 0, 0);
        header.Controls.Add(_driveBar, 1, 0);
        header.Controls.Add(_driveText, 2, 0);
        header.Controls.Add(languageLabel, 4, 0);
        header.Controls.Add(_languageBox, 5, 0);

        _junkPage = new CleanupPage(CleanupSection.Junk);
        _suggestionPage = new CleanupPage(CleanupSection.Suggestion);
        _junkPage.SpaceChanged += (_, _) => UpdateDrive();
        _suggestionPage.SpaceChanged += (_, _) => UpdateDrive();
        _junkTab = new TabPage { UseVisualStyleBackColor = true };
        _junkTab.Controls.Add(_junkPage);
        _suggestionTab = new TabPage { UseVisualStyleBackColor = true };
        _suggestionTab.Controls.Add(_suggestionPage);
        _bigFilesPage = new BigFilesPage(settings, store);
        _bigFilesPage.FilesRecycled += (_, _) =>
        {
            // Geri Dönüşüm Kutusu'nun boyutu değişti; Gereksiz Dosyalar sekmesi yeniden taranır.
            if (!_junkPage.IsBusy)
            {
                _junkPage.Analyze();
            }
        };
        _bigFilesTab = new TabPage { UseVisualStyleBackColor = true };
        _bigFilesTab.Controls.Add(_bigFilesPage);
        _leftoverPage = new CleanupPage(CleanupSection.Leftover);
        _leftoverPage.FilesRecycled += (_, _) =>
        {
            // Geri Dönüşüm Kutusu'nun boyutu değişti; Gereksiz Dosyalar sekmesi yeniden taranır.
            if (!_junkPage.IsBusy)
            {
                _junkPage.Analyze();
            }
        };
        _leftoverTab = new TabPage { UseVisualStyleBackColor = true };
        _leftoverTab.Controls.Add(_leftoverPage);
        _tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(14, 5) };
        _tabs.TabPages.AddRange([_junkTab, _suggestionTab, _bigFilesTab, _leftoverTab]);

        // Artık Klasörler açılışta taranmaz (diğer sekmeleri yavaşlatmasın); sekme ilk açılınca taranır.
        _tabs.SelectedIndexChanged += (_, _) =>
        {
            if (_tabs.SelectedTab == _leftoverTab && !_leftoverPage.HasAnalyzed)
            {
                _leftoverPage.Analyze();
            }
        };

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(header, 0, 0);
        layout.Controls.Add(_tabs, 0, 1);
        Controls.Add(layout);

        ApplyTexts();
        UpdateDrive();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _junkPage.Analyze();
        _suggestionPage.Analyze();
    }

    private void ApplyTexts()
    {
        Text = Lang.T("Disk Temizleyici", "Disk Cleaner");
        _junkTab.Text = Lang.T("Gereksiz Dosyalar", "Junk Files");
        _suggestionTab.Text = Lang.T("Öneriler", "Suggestions");
        _bigFilesTab.Text = Lang.T("Büyük Dosyalar", "Large Files");
        _leftoverTab.Text = Lang.T("Artık Klasörler", "Leftover Folders");
        _junkPage.ApplyTexts();
        _suggestionPage.ApplyTexts();
        _bigFilesPage.ApplyTexts();
        _leftoverPage.ApplyTexts();
        UpdateDrive();
    }

    private void ChangeLanguage(AppLanguage language)
    {
        if (Lang.Current == language)
        {
            return;
        }

        Lang.Current = language;
        _settings.Language = language;
        _store.Save(_settings);
        ApplyTexts();
    }

    /// <summary>Sistem sürücüsünün doluluk çubuğu: "C: 412 GB / 476 GB dolu · 64 GB boş".</summary>
    private void UpdateDrive()
    {
        try
        {
            var drive = new DriveInfo(KnownFolders.FromEnvironment().SystemDrive);
            long used = drive.TotalSize - drive.TotalFreeSpace;
            _driveLabel.Text = drive.Name.TrimEnd('\\');
            _driveBar.Fraction = (double)used / Math.Max(1, drive.TotalSize);
            _driveText.Text = Lang.T(
                $"{SizeText.Format(used)} / {SizeText.Format(drive.TotalSize)} dolu · {SizeText.Format(drive.TotalFreeSpace)} boş",
                $"{SizeText.Format(used)} / {SizeText.Format(drive.TotalSize)} used · {SizeText.Format(drive.TotalFreeSpace)} free");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            _driveText.Text = "";
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _junkPage.Cancel();
        _suggestionPage.Cancel();
        _bigFilesPage.Cancel();
        _leftoverPage.Cancel();
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _appIcon?.Dispose();
            _headerFont.Dispose();
        }

        base.Dispose(disposing);
    }
}
