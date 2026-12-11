using System.Text;
using DiskTemizleyici.Core;

namespace DiskTemizleyici.Tests;

public class RecycleBinTests
{
    private static readonly DateTime Deleted = new(2026, 11, 30, 14, 5, 0, DateTimeKind.Utc);

    /// <summary>Windows 10/11'in yazdığı $I dosyası (sürüm 2).</summary>
    internal static byte[] InfoV2(string originalPath, long size, DateTime deletedUtc)
    {
        var name = Encoding.Unicode.GetBytes(originalPath + "\0");
        var data = new byte[28 + name.Length];
        BitConverter.GetBytes(2L).CopyTo(data, 0);
        BitConverter.GetBytes(size).CopyTo(data, 8);
        BitConverter.GetBytes(deletedUtc.ToFileTimeUtc()).CopyTo(data, 16);
        BitConverter.GetBytes(originalPath.Length + 1).CopyTo(data, 24);
        name.CopyTo(data, 28);
        return data;
    }

    /// <summary>Vista / 7 / 8'in yazdığı $I dosyası (sürüm 1, yol için sabit 520 bayt).</summary>
    private static byte[] InfoV1(string originalPath, long size, DateTime deletedUtc)
    {
        var data = new byte[24 + 520];
        BitConverter.GetBytes(1L).CopyTo(data, 0);
        BitConverter.GetBytes(size).CopyTo(data, 8);
        BitConverter.GetBytes(deletedUtc.ToFileTimeUtc()).CopyTo(data, 16);
        Encoding.Unicode.GetBytes(originalPath).CopyTo(data, 24);
        return data;
    }

    [Fact]
    public void Parses_version_2()
    {
        var info = RecycleBinInfo.Parse(InfoV2(@"C:\Users\Ali\Desktop\rapor.docx", 12345, Deleted));

        Assert.NotNull(info);
        Assert.Equal(@"C:\Users\Ali\Desktop\rapor.docx", info.OriginalPath);
        Assert.Equal(12345, info.Size);
        Assert.Equal(Deleted, info.DeletedUtc);
    }

    [Fact]
    public void Parses_version_1()
    {
        var info = RecycleBinInfo.Parse(InfoV1(@"D:\eski\not.txt", 7, Deleted));

        Assert.NotNull(info);
        Assert.Equal(@"D:\eski\not.txt", info.OriginalPath);
        Assert.Equal(7, info.Size);
    }

    [Fact]
    public void Truncated_returns_null()
    {
        var full = InfoV2(@"C:\a.txt", 1, Deleted);

        Assert.Null(RecycleBinInfo.Parse(full.AsSpan(0, 20)));
        Assert.Null(RecycleBinInfo.Parse(full.AsSpan(0, full.Length - 4)));
        Assert.Null(RecycleBinInfo.Parse([]));
        var unknownVersion = (byte[])full.Clone();
        unknownVersion[0] = 9;
        Assert.Null(RecycleBinInfo.Parse(unknownVersion));
    }

    [Fact]
    public void Scanner_pairs_I_and_R()
    {
        using var dir = new TempDir();
        string sid = dir.Dir(@"$Recycle.Bin\S-1-5-21-test");
        File.WriteAllBytes(Path.Combine(sid, "$IABC123.docx"), InfoV2(@"C:\Users\Ali\rapor.docx", 100, Deleted));
        dir.File(@"$Recycle.Bin\S-1-5-21-test\$RABC123.docx", 100);
        File.WriteAllBytes(Path.Combine(sid, "$IDEF456"), InfoV2(@"C:\Users\Ali\Eski klasör", 30, Deleted));
        dir.File(@"$Recycle.Bin\S-1-5-21-test\$RDEF456\a.txt", 10);
        dir.File(@"$Recycle.Bin\S-1-5-21-test\$RDEF456\alt\b.txt", 20);
        dir.File(@"$Recycle.Bin\S-1-5-21-test\$RORPHAN.txt", 5);
        dir.File(@"$Recycle.Bin\S-1-5-21-test\desktop.ini", 1);

        var category = ScannerTests.Category(CategoryKind.RecycleBin, false, new CategoryRoot(sid));
        var files = CategoryScanner.Scan(category).Files.OrderBy(f => f.Path).ToList();

        Assert.Equal(2, files.Count);
        Assert.Equal(@"C:\Users\Ali\rapor.docx", files[0].ShownPath);
        Assert.Equal(Path.Combine(sid, "$IABC123.docx"), files[0].Companion);
        Assert.Equal(100, files[0].Size);
        Assert.False(files[0].IsDirectory);
        Assert.Equal(Deleted, files[0].LastWriteTimeUtc);
        Assert.Equal(@"C:\Users\Ali\Eski klasör", files[1].ShownPath);
        Assert.True(files[1].IsDirectory);
        Assert.Equal(30, files[1].Size);
        Assert.All(files, f => Assert.Equal(sid, f.Root));
    }

    [Fact]
    public void Catalog_uses_only_current_users_recycle_bin()
    {
        using var dir = new TempDir();
        var folders = CatalogTests.FakeFolders(dir) with { UserSid = "S-1-5-21-me" };

        var root = Assert.Single(CategoryCatalog.Build(folders).Single(c => c.Id == "recycle-bin").Roots);

        Assert.Equal(Path.Combine(dir.Path, "Drive", "$Recycle.Bin", "S-1-5-21-me"), root.Path);
    }
}
