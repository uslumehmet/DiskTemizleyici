using DiskTemizleyici.Core;

namespace DiskTemizleyici.Tests;

public class DeleterTests
{
    private static readonly DateTime Now = new(2026, 12, 11, 12, 0, 0, DateTimeKind.Utc);

    private static CategoryScan ScanFolder(string folder, bool recent = false, CategoryKind kind = CategoryKind.Files) =>
        CategoryScanner.Scan(ScannerTests.Category(kind, recent, new CategoryRoot(folder)));

    [Fact]
    public void Recent_temp_files_start_unmarked()
    {
        using var dir = new TempDir();
        string fresh = dir.File(@"temp\fresh.msi", 1, Now.AddHours(-2));
        string old = dir.File(@"temp\old.tmp", 1, Now.AddDays(-3));

        var withRule = new CategoryState(ScanFolder(Path.Combine(dir.Path, "temp"), recent: true), Now);
        var withoutRule = new CategoryState(ScanFolder(Path.Combine(dir.Path, "temp"), recent: false), Now);

        Assert.DoesNotContain(fresh, withRule.Marked);
        Assert.Contains(old, withRule.Marked);
        Assert.Contains(fresh, withoutRule.Marked);
        Assert.Contains(old, withoutRule.Marked);
        Assert.True(withRule.Included);
    }

    [Fact]
    public void Unmarked_and_excluded_are_kept()
    {
        using var dir = new TempDir();
        string keep = dir.File(@"temp\keep.tmp", 10);
        string delete = dir.File(@"temp\delete.tmp", 20);
        var state = new CategoryState(ScanFolder(Path.Combine(dir.Path, "temp")), Now);

        state.Marked.Remove(keep);
        Assert.Equal(1, state.MarkedCount);
        Assert.Equal(20, state.MarkedSize);
        Assert.Equal([delete], state.FilesToDelete().Select(f => f.Path));

        state.Included = false;
        Assert.Empty(state.FilesToDelete());
    }

    [Fact]
    public void Hibernation_state_never_yields_files()
    {
        using var dir = new TempDir();
        string hiberfil = dir.File("hiberfil.sys", 5);
        var scan = CategoryScanner.Scan(ScannerTests.Category(CategoryKind.Hibernation, false, new CategoryRoot(hiberfil, IsFile: true)));

        var state = new CategoryState(scan, Now) { Included = true };

        Assert.Empty(state.FilesToDelete());
    }

    [Fact]
    public void Only_marked_files_are_deleted_and_bytes_counted()
    {
        using var dir = new TempDir();
        string keep = dir.File(@"temp\keep.tmp", 10);
        dir.File(@"temp\a.tmp", 20);
        dir.File(@"temp\sub\b.tmp", 30);
        var state = new CategoryState(ScanFolder(Path.Combine(dir.Path, "temp")), Now);
        state.Marked.Remove(keep);

        var result = SafeDeleter.DeletePermanently(state.FilesToDelete());

        Assert.Equal(2, result.Deleted);
        Assert.Equal(50, result.FreedBytes);
        Assert.Empty(result.Skipped);
        Assert.False(result.Cancelled);
        Assert.True(File.Exists(keep));
        Assert.Single(Directory.EnumerateFiles(Path.Combine(dir.Path, "temp"), "*", SearchOption.AllDirectories));
    }

    [Fact]
    public void Outside_root_is_refused()
    {
        using var dir = new TempDir();
        string outside = dir.File(@"outside\x.docx", 10);
        var forged = new FoundFile(outside, 10, Now, Path.Combine(dir.Path, "temp"));

        var result = SafeDeleter.DeletePermanently([forged]);

        Assert.True(File.Exists(outside));
        Assert.Equal(0, result.Deleted);
        Assert.Equal(outside, Assert.Single(result.Skipped).Path);
    }

    [Fact]
    public void Junction_created_after_scan_is_refused()
    {
        using var dir = new TempDir();
        string root = Path.Combine(dir.Path, "temp");
        dir.File(@"temp\sub\x.txt", 10);
        var scan = ScanFolder(root);

        Directory.Delete(Path.Combine(root, "sub"), recursive: true);
        string precious = dir.File(@"outside\x.txt", 10);
        TempDir.Junction(Path.Combine(root, "sub"), Path.Combine(dir.Path, "outside"));

        var result = SafeDeleter.DeletePermanently(scan.Files);

        Assert.True(File.Exists(precious));
        Assert.Equal(0, result.Deleted);
        Assert.Single(result.Skipped);
    }

    [Fact]
    public void Readonly_file_is_deleted()
    {
        using var dir = new TempDir();
        string file = dir.File(@"cache\pkg.zip", 10);
        File.SetAttributes(file, FileAttributes.ReadOnly);

        var result = SafeDeleter.DeletePermanently(ScanFolder(Path.Combine(dir.Path, "cache")).Files);

        Assert.Equal(1, result.Deleted);
        Assert.False(File.Exists(file));
    }

    [Fact]
    public void Locked_file_is_skipped_with_reason()
    {
        using var dir = new TempDir();
        string locked = dir.File(@"temp\locked.tmp", 10);
        string free = dir.File(@"temp\free.tmp", 10);
        var scan = ScanFolder(Path.Combine(dir.Path, "temp"));

        DeleteResult result;
        using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None))
        using (Lang.Use(AppLanguage.Turkish))
        {
            result = SafeDeleter.DeletePermanently(scan.Files);
        }

        Assert.Equal(1, result.Deleted);
        Assert.False(File.Exists(free));
        var skipped = Assert.Single(result.Skipped);
        Assert.Equal(locked, skipped.Path);
        Assert.StartsWith("Kullanımda ya da erişilemiyor", skipped.Reason);
    }

    [Fact]
    public void Freed_bytes_use_size_at_delete_time()
    {
        using var dir = new TempDir();
        string grows = dir.File(@"temp\grows.log", 10);
        string vanishes = dir.File(@"temp\gone.tmp", 10);
        var scan = ScanFolder(Path.Combine(dir.Path, "temp"));
        File.WriteAllBytes(grows, new byte[50]);
        File.Delete(vanishes);

        var result = SafeDeleter.DeletePermanently(scan.Files);

        Assert.Equal(1, result.Deleted);
        Assert.Equal(50, result.FreedBytes);
        Assert.Empty(result.Skipped);
    }

    [Fact]
    public void Empty_folders_removed_root_kept()
    {
        using var dir = new TempDir();
        string root = Path.Combine(dir.Path, "temp");
        dir.File(@"temp\a\b\x.tmp", 1);
        string stays = dir.File(@"temp\full\y.tmp", 1);
        string target = dir.File(@"outside\z.txt", 1);
        string emptyOutside = dir.Dir(@"outside\empty");
        TempDir.Junction(Path.Combine(root, "link"), Path.Combine(dir.Path, "outside"));
        File.Delete(Path.Combine(root, @"a\b\x.tmp"));

        SafeDeleter.RemoveEmptyFolders([root]);

        Assert.True(Directory.Exists(root));
        Assert.False(Directory.Exists(Path.Combine(root, "a")));
        Assert.True(File.Exists(stays));
        Assert.True(Directory.Exists(Path.Combine(root, "link")));
        Assert.True(Directory.Exists(emptyOutside));
        Assert.True(File.Exists(target));
    }

    [Fact]
    public void Recycle_entry_deletes_R_and_I()
    {
        using var dir = new TempDir();
        string sid = dir.Dir(@"$Recycle.Bin\S-1-5-21-test");
        string info = Path.Combine(sid, "$IAAA.txt");
        File.WriteAllBytes(info, RecycleBinTests.InfoV2(@"C:\a.txt", 10, Now));
        string content = dir.File(@"$Recycle.Bin\S-1-5-21-test\$RAAA.txt", 10);
        string folderInfo = Path.Combine(sid, "$IBBB");
        File.WriteAllBytes(folderInfo, RecycleBinTests.InfoV2(@"C:\klasör", 15, Now));
        dir.File(@"$Recycle.Bin\S-1-5-21-test\$RBBB\c.txt", 15);
        File.SetAttributes(Path.Combine(sid, @"$RBBB\c.txt"), FileAttributes.ReadOnly);

        var result = SafeDeleter.DeletePermanently(ScanFolder(sid, kind: CategoryKind.RecycleBin).Files);

        Assert.Equal(2, result.Deleted);
        Assert.Equal(25, result.FreedBytes);
        Assert.Empty(Directory.EnumerateFileSystemEntries(sid));
        Assert.False(File.Exists(content) || File.Exists(info) || File.Exists(folderInfo));
    }

    [Fact]
    public void Recycled_junction_is_removed_without_touching_its_target()
    {
        using var dir = new TempDir();
        string sid = dir.Dir(@"$Recycle.Bin\S-1-5-21-test");
        string target = dir.File(@"Belgeler\tez.docx", 50);
        File.SetAttributes(target, FileAttributes.ReadOnly);
        File.WriteAllBytes(Path.Combine(sid, "$IJJJ"), RecycleBinTests.InfoV2(@"C:\kisayol", 0, Now));
        TempDir.Junction(Path.Combine(sid, "$RJJJ"), Path.Combine(dir.Path, "Belgeler"));
        var entry = Assert.Single(ScanFolder(sid, kind: CategoryKind.RecycleBin).Files);
        Assert.Equal(0, entry.Size); // Bağlantının gösterdiği klasörün boyutu sayılmaz.

        var result = SafeDeleter.DeletePermanently([entry]);

        Assert.True(File.Exists(target));
        Assert.True(File.GetAttributes(target).HasFlag(FileAttributes.ReadOnly));
        Assert.False(Directory.Exists(Path.Combine(sid, "$RJJJ")));
        Assert.Equal(1, result.Deleted);
        Assert.Equal(0, result.FreedBytes);
    }

    [Fact]
    public void Cancel_stops_and_reports()
    {
        using var dir = new TempDir();
        string file = dir.File(@"temp\a.tmp", 1);
        var scan = ScanFolder(Path.Combine(dir.Path, "temp"));
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var result = SafeDeleter.DeletePermanently(scan.Files, ct: cts.Token);

        Assert.True(result.Cancelled);
        Assert.Equal(0, result.Deleted);
        Assert.True(File.Exists(file));
    }
}
