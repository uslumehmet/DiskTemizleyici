using DiskTemizleyici.Core;

namespace DiskTemizleyici.Tests;

public class ScannerTests
{
    internal static CleanupCategory Category(CategoryKind kind, bool recent, params CategoryRoot[] roots) =>
        new("test", CleanupSection.Junk, kind, "Test", "d", "h", "{0}", roots, IncludedByDefault: true, UncheckRecentFiles: recent);

    internal static CleanupCategory Category(params CategoryRoot[] roots) => Category(CategoryKind.Files, false, roots);

    [Fact]
    public void Scans_recursively_and_sums()
    {
        using var dir = new TempDir();
        dir.File(@"temp\a.tmp", 10);
        dir.File(@"temp\sub\b.tmp", 20);
        dir.File(@"temp\sub\deeper\c.log", 30);

        var scan = CategoryScanner.Scan(Category(new CategoryRoot(Path.Combine(dir.Path, "temp"))));

        Assert.Equal(3, scan.Files.Count);
        Assert.Equal(60, scan.TotalSize);
        Assert.All(scan.Files, f => Assert.Equal(Path.Combine(dir.Path, "temp"), f.Root));
    }

    [Fact]
    public void Junction_is_not_followed()
    {
        using var dir = new TempDir();
        dir.File(@"temp\a.tmp", 10);
        string outside = dir.Dir("outside");
        dir.File(@"outside\important.docx", 99);
        TempDir.Junction(Path.Combine(dir.Path, @"temp\link"), outside);

        var scan = CategoryScanner.Scan(Category(new CategoryRoot(Path.Combine(dir.Path, "temp"))));

        var file = Assert.Single(scan.Files);
        Assert.EndsWith("a.tmp", file.Path);
    }

    [Fact]
    public void Pattern_and_non_recursive()
    {
        using var dir = new TempDir();
        dir.File(@"explorer\thumbcache_32.db", 5);
        dir.File(@"explorer\iconcache_32.db", 5);
        dir.File(@"explorer\sub\thumbcache_x.db", 5);

        var scan = CategoryScanner.Scan(Category(
            new CategoryRoot(Path.Combine(dir.Path, "explorer"), Pattern: "thumbcache_*.db", Recursive: false)));

        var file = Assert.Single(scan.Files);
        Assert.Equal(Path.Combine(dir.Path, @"explorer\thumbcache_32.db"), file.Path);
    }

    [Fact]
    public void File_root_is_found_and_missing_file_root_is_empty()
    {
        using var dir = new TempDir();
        string dump = dir.File("MEMORY.DMP", 42);

        var found = CategoryScanner.Scan(Category(new CategoryRoot(dump, IsFile: true)));
        var missing = CategoryScanner.Scan(Category(
            new CategoryRoot(Path.Combine(dir.Path, "yok.dmp"), IsFile: true),
            new CategoryRoot(Path.Combine(dir.Path, "yok-klasor"))));

        var file = Assert.Single(found.Files);
        Assert.Equal(42, file.Size);
        Assert.Equal(dump, file.Root);
        Assert.Empty(missing.Files);
    }

    [Fact]
    public void Hibernation_file_is_reported_with_its_size()
    {
        using var dir = new TempDir();
        string hiberfil = dir.File("hiberfil.sys", 64);

        var scan = CategoryScanner.Scan(Category(CategoryKind.Hibernation, false, new CategoryRoot(hiberfil, IsFile: true)));

        Assert.Equal(64, Assert.Single(scan.Files).Size);
    }

    [Fact]
    public void Cancelled_scan_throws()
    {
        using var dir = new TempDir();
        dir.File(@"temp\a.tmp", 1);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            CategoryScanner.Scan(Category(new CategoryRoot(Path.Combine(dir.Path, "temp"))), cts.Token));
    }

    [Theory]
    [InlineData(@"C:\a\b\c.txt", @"C:\a", true)]
    [InlineData(@"c:\A\b.txt", @"C:\a\", true)]
    [InlineData(@"C:\ab\c.txt", @"C:\a", false)]
    [InlineData(@"C:\a\..\x.txt", @"C:\a", false)]
    [InlineData(@"C:\a\b\..\..\x.txt", @"C:\a", false)]
    [InlineData(@"C:\MEMORY.DMP", @"C:\MEMORY.DMP", true)]
    [InlineData(@"C:\a", @"C:\a\b", false)]
    [InlineData(@"C:\Program Files", @"C:\", true)]
    [InlineData(@"D:\x", @"C:\", false)]
    public void PathGuard_rules(string path, string root, bool expected) =>
        Assert.Equal(expected, PathGuard.IsInside(path, root));

    [Fact]
    public void CrossesReparsePoint_detects_junction_inside_root()
    {
        using var dir = new TempDir();
        string root = dir.Dir("temp");
        string outside = dir.Dir("outside");
        string target = dir.File(@"outside\x.txt", 1);
        string normal = dir.File(@"temp\real\y.txt", 1);
        TempDir.Junction(Path.Combine(root, "link"), outside);

        Assert.True(PathGuard.CrossesReparsePoint(Path.Combine(root, @"link\x.txt"), root));
        Assert.False(PathGuard.CrossesReparsePoint(normal, root));
        Assert.True(File.Exists(target));
    }
}
