using System.IO.Enumeration;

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
        bool matchAll = pattern is "*" or "*.*";
        var pending = new Stack<DirectoryInfo>();
        pending.Push(new DirectoryInfo(folder));
        while (pending.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            var current = pending.Pop();

            // Klasör tek seferde okunur; dosyalar ve alt klasörler aynı listeden ayrılır.
            List<FileSystemInfo> entries;
            try
            {
                entries = current.EnumerateFileSystemInfos("*", Options).ToList();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                continue;
            }

            foreach (var entry in entries)
            {
                if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    continue;
                }

                if (entry is FileInfo file)
                {
                    if (matchAll || FileSystemName.MatchesWin32Expression(pattern, file.Name))
                    {
                        yield return file;
                    }
                }
                else if (recursive && entry is DirectoryInfo sub)
                {
                    pending.Push(sub);
                }
            }
        }
    }
}
