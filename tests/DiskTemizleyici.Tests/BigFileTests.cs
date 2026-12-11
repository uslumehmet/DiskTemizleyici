using DiskTemizleyici.Core;

namespace DiskTemizleyici.Tests;

public class BigFileTests
{
    [Fact]
    public void Returns_top_n_descending()
    {
        using var dir = new TempDir();
        dir.File("a.bin", 5);
        dir.File(@"sub\b.bin", 50);
        dir.File(@"sub\deep\c.bin", 20);
        dir.File("d.bin", 40);

        var top = BigFileScanner.FindLargest(dir.Path, 2);

        Assert.Equal([50L, 40L], top.Select(f => f.Size));
        Assert.EndsWith("b.bin", top[0].Path);
    }

    [Fact]
    public void Count_below_one_returns_single_largest()
    {
        using var dir = new TempDir();
        dir.File("a.bin", 5);
        dir.File("b.bin", 9);

        Assert.Equal(9, Assert.Single(BigFileScanner.FindLargest(dir.Path, 0)).Size);
    }

    [Fact]
    public void Junction_not_followed()
    {
        using var dir = new TempDir();
        string scanned = dir.Dir("scan");
        dir.File(@"scan\small.bin", 1);
        dir.File(@"outside\huge.bin", 1000);
        TempDir.Junction(Path.Combine(scanned, "link"), Path.Combine(dir.Path, "outside"));

        var top = BigFileScanner.FindLargest(scanned, 10);

        Assert.Equal(1, Assert.Single(top).Size);
    }

    [Theory]
    [InlineData(@"C:\pagefile.sys", BigFileProtection.Windows)]
    [InlineData(@"C:\hiberfil.sys", BigFileProtection.Windows)]
    [InlineData(@"D:\swapfile.sys", BigFileProtection.Windows)]
    [InlineData(@"C:\Windows\System32\x.dll", BigFileProtection.Windows)]
    [InlineData(@"D:\Windows\x.dll", BigFileProtection.Windows)]
    [InlineData(@"C:\Program Files\App\app.exe", BigFileProtection.Windows)]
    [InlineData(@"C:\ProgramData\x\data.bin", BigFileProtection.Windows)]
    [InlineData(@"C:\proj\node_modules\a.bin", BigFileProtection.Program)]
    [InlineData(@"C:\Users\a\AppData\Local\Docker\disk.img", BigFileProtection.Program)]
    [InlineData(@"C:\vm\disk.vhdx", BigFileProtection.Program)]
    [InlineData(@"C:\Users\a\film.mkv", BigFileProtection.None)]
    [InlineData(@"C:\Users\a\Windows\notes.txt", BigFileProtection.None)]
    [InlineData(@"C:\Users\a\pagefile.sys", BigFileProtection.None)]
    public void Classify(string path, BigFileProtection expected)
    {
        var (protection, note) = BigFileRules.Classify(path);

        Assert.Equal(expected, protection);
        Assert.Equal(expected != BigFileProtection.None, note is not null);
    }

    [Fact]
    public void Hiberfil_note_points_to_suggestions()
    {
        using var _ = Lang.Use(AppLanguage.Turkish);

        Assert.Contains("Öneriler", BigFileRules.Classify(@"C:\hiberfil.sys").Note);
        Assert.Contains("Sanal bellek", BigFileRules.Classify(@"C:\pagefile.sys").Note);
    }

    [Fact]
    public void Found_files_carry_their_classification()
    {
        using var dir = new TempDir();
        dir.File(@"node_modules\pkg.bin", 10);

        var file = Assert.Single(BigFileScanner.FindLargest(dir.Path, 5));

        Assert.Equal(BigFileProtection.Program, file.Protection);
        Assert.NotNull(file.Note);
    }

    [Theory]
    [InlineData(null, 1, true, true)]    // Bu bilgisayardaki durum: HibernateEnabled yok, varsayılan açık, dosya var
    [InlineData(null, null, true, true)] // Kayıt defterinde bilgi yok ama hiberfil.sys var
    [InlineData(1, null, false, true)]
    [InlineData(0, 1, false, false)]     // Açıkça kapatılmış
    [InlineData(0, null, true, true)]    // Dosya duruyorsa yer kaplıyordur, kapatılabilir
    [InlineData(null, 0, false, false)]
    [InlineData(null, null, false, null)]
    public void Hibernation_state_is_resolved(int? enabled, int? enabledDefault, bool fileExists, bool? expected) =>
        Assert.Equal(expected, PowerCfg.IsHibernationOn(enabled, enabledDefault, fileExists));

    [Fact]
    public void PowerCfg_args()
    {
        Assert.Equal("/h on", PowerCfg.Arguments(true));
        Assert.Equal("/h off", PowerCfg.Arguments(false));
    }
}
