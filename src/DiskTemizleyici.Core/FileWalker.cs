namespace DiskTemizleyici.Core;

/// <summary>
/// Klasördeki dosyaları gezer. Bağlantı (junction / sembolik bağlantı) olan klasörlerin içine girmez:
/// örneğin %TEMP% içindeki bir bağlantı Belgeler klasörünü gösteriyorsa, Belgeler'deki dosyalar listelenmez.
/// Erişilemeyen klasörler sessizce atlanır.
/// </summary>
public static class FileWalker
{
    private static readonly EnumerationOptions Options = new()
    {
        IgnoreInaccessible = true,
        AttributesToSkip = 0,
        RecurseSubdirectories = false,
        MatchType = MatchType.Win32,
    };

    public static IEnumerable<FileInfo> Enumerate(string folder, string pattern, bool recursive, CancellationToken ct = default)
    {
        var pending = new Stack<DirectoryInfo>();
        pending.Push(new DirectoryInfo(folder));
        while (pending.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            var current = pending.Pop();

            List<FileInfo> files;
            List<DirectoryInfo> subfolders;
            try
            {
                files = current.EnumerateFiles(pattern, Options).ToList();
                subfolders = recursive ? current.EnumerateDirectories("*", Options).ToList() : [];
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                continue;
            }

            foreach (var file in files)
            {
                if (!file.Attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    yield return file;
                }
            }

            foreach (var sub in subfolders)
            {
                if (!sub.Attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    pending.Push(sub);
                }
            }
        }
    }
}
