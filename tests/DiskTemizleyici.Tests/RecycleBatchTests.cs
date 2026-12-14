using DiskTemizleyici.Core;

namespace DiskTemizleyici.Tests;

public class RecycleBatchTests
{
    private static HashSet<string> Marked(params string[] paths) => new(paths, StringComparer.OrdinalIgnoreCase);

    [Fact]
    public void Fully_marked_folder_goes_whole()
    {
        using var dir = new TempDir();
        string g = dir.Dir("g");
        var files = new[] { dir.File(@"g\a.bin", 10), dir.File(@"g\sub\b.bin", 20), dir.File(@"g\sub\c.bin", 30) };

        var batch = Assert.Single(RecycleBatches.Plan([g], Marked(files)));

        Assert.Equal(new RecycleBatch(g, IsDirectory: true, Root: g, FileCount: 3, Size: 60), batch);
    }

    [Fact]
    public void Unmarked_saves_stay_behind()
    {
        using var dir = new TempDir();
        string g = dir.Dir("g");
        dir.File(@"g\Saved\SaveGames\s.sav", 10);
        string crash = dir.File(@"g\Saved\Crashes\c.dmp", 10);
        string cache = dir.File(@"g\cache\a.bin", 10);

        var batches = RecycleBatches.Plan([g], Marked(crash, cache));

        Assert.Equal(
            [Path.Combine(g, "cache"), Path.Combine(g, @"Saved\Crashes")],
            batches.Select(b => b.Path).Order(StringComparer.OrdinalIgnoreCase));
        Assert.All(batches, b => Assert.True(b.IsDirectory));
        Assert.DoesNotContain(batches, b => b.Path.Contains("SaveGames"));
    }

    [Fact]
    public void New_file_after_scan_keeps_folder_from_going_whole()
    {
        using var dir = new TempDir();
        string g = dir.Dir("g");
        string a = dir.File(@"g\a.bin", 10);
        dir.File(@"g\new.bin", 10);

        var batch = Assert.Single(RecycleBatches.Plan([g], Marked(a)));

        Assert.Equal(a, batch.Path);
        Assert.False(batch.IsDirectory);
    }

    [Fact]
    public void Folder_with_link_is_not_sent_whole()
    {
        using var dir = new TempDir();
        string g = dir.Dir("g");
        string a = dir.File(@"g\a.bin", 10);
        string keep = dir.File(@"outside\keep.bin", 10);
        TempDir.Junction(Path.Combine(g, "link"), Path.Combine(dir.Path, "outside"));

        var batch = Assert.Single(RecycleBatches.Plan([g], Marked(a, Path.Combine(g, @"link\keep.bin"))));

        Assert.Equal(a, batch.Path);
        Assert.False(batch.IsDirectory);
        Assert.True(File.Exists(keep));
    }

    [Fact]
    public void Unreadable_subfolder_keeps_folder_from_going_whole()
    {
        using var dir = new TempDir();
        string g = dir.Dir("g");
        string a = dir.File(@"g\a.bin", 10);
        dir.File(@"g\S\secret.bin", 10);
        string locked = Path.Combine(g, "S");
        TempDir.DenyList(locked, deny: true);
        try
        {
            var batch = Assert.Single(RecycleBatches.Plan([g], Marked(a)));

            Assert.Equal(a, batch.Path);
            Assert.False(batch.IsDirectory);
        }
        finally
        {
            TempDir.DenyList(locked, deny: false);
        }
    }

    [Fact]
    public void Is_still_safe()
    {
        using var dir = new TempDir();
        string g = dir.Dir("g");
        string a = dir.File(@"g\a.bin", 10);
        dir.File(@"outside\x.bin", 10);
        TempDir.Junction(Path.Combine(g, "link"), Path.Combine(dir.Path, "outside"));

        Assert.True(RecycleBatches.IsStillSafe(new RecycleBatch(a, false, g, 1, 10)));
        Assert.False(RecycleBatches.IsStillSafe(new RecycleBatch(Path.Combine(dir.Path, @"outside\x.bin"), false, g, 1, 10)));
        Assert.False(RecycleBatches.IsStillSafe(new RecycleBatch(Path.Combine(g, @"link\x.bin"), false, g, 1, 10)));
        Assert.False(RecycleBatches.IsStillSafe(new RecycleBatch(Path.Combine(g, "link"), true, g, 1, 10)));
    }

    [Fact]
    public void Remove_empty_folders_can_remove_root()
    {
        using var dir = new TempDir();
        string g = dir.Dir(@"g\a\b");
        g = Path.Combine(dir.Path, "g");

        SafeDeleter.RemoveEmptyFolders([g], includeRoots: false);
        Assert.True(Directory.Exists(g));
        Assert.False(Directory.Exists(Path.Combine(g, "a")));

        SafeDeleter.RemoveEmptyFolders([g], includeRoots: true);
        Assert.False(Directory.Exists(g));
    }
}
