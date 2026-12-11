namespace DiskTemizleyici.Core;

/// <summary>Taramada bulunan, silinmeye aday bir dosya.</summary>
/// <param name="Path">Silinecek dosyanın (Geri Dönüşüm Kutusu'nda $R girdisinin) tam yolu.</param>
/// <param name="Root">Dosyanın bulunduğu kategori kökü; silmeden önce dosyanın hâlâ bunun içinde olduğu denetlenir.</param>
/// <param name="DisplayPath">Listede gösterilecek yol; boşsa <paramref name="Path"/> gösterilir (Geri Dönüşüm Kutusu'nda asıl yol).</param>
/// <param name="Companion">Dosyayla birlikte silinecek eş dosya (Geri Dönüşüm Kutusu'ndaki $I bilgi dosyası).</param>
/// <param name="IsDirectory">Girdi bir klasörse (Geri Dönüşüm Kutusu'na atılmış klasörler).</param>
public sealed record FoundFile(
    string Path,
    long Size,
    DateTime LastWriteTimeUtc,
    string Root,
    string? DisplayPath = null,
    string? Companion = null,
    bool IsDirectory = false)
{
    public string ShownPath => DisplayPath ?? Path;
}

/// <summary>Bir kategorinin tarama sonucu.</summary>
public sealed record CategoryScan(CleanupCategory Category, IReadOnlyList<FoundFile> Files)
{
    public long TotalSize { get; } = Files.Sum(f => f.Size);
}

/// <summary>Kategorinin köklerini tarar ve silinmeye aday dosyaları listeler. Hiçbir şey silmez.</summary>
public static class CategoryScanner
{
    public static CategoryScan Scan(CleanupCategory category, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var files = new List<FoundFile>();
        foreach (var root in category.Roots)
        {
            if (category.Kind == CategoryKind.RecycleBin)
            {
                files.AddRange(RecycleBinScanner.Scan(root.Path, ct));
            }
            else if (root.IsFile)
            {
                if (SingleFile(root.Path) is { } file)
                {
                    files.Add(new FoundFile(file.FullName, file.Length, file.LastWriteTimeUtc, root.Path));
                }
            }
            else if (Directory.Exists(root.Path))
            {
                foreach (var file in FileWalker.Enumerate(root.Path, root.Pattern, root.Recursive, ct))
                {
                    files.Add(new FoundFile(file.FullName, file.Length, file.LastWriteTimeUtc, root.Path));
                }
            }
        }

        return new CategoryScan(category, files);
    }

    /// <summary>
    /// Tek bir dosyanın bilgisi. hiberfil.sys gibi Windows'un kilitli tuttuğu dosyalar doğrudan sorgulanamadığı için
    /// bilgi, dosyanın bulunduğu klasörün listesinden okunur.
    /// </summary>
    private static FileInfo? SingleFile(string path)
    {
        try
        {
            string? folder = Path.GetDirectoryName(path);
            if (folder is null || !Directory.Exists(folder))
            {
                return null;
            }

            var options = new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = true, MatchType = MatchType.Win32 };
            return new DirectoryInfo(folder).EnumerateFiles(Path.GetFileName(path), options).FirstOrDefault();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}

/// <summary>Geri Dönüşüm Kutusu taraması; Task 4'te dolduruluyor.</summary>
internal static class RecycleBinScanner
{
    public static IEnumerable<FoundFile> Scan(string recycleBinFolder, CancellationToken ct) => [];
}
