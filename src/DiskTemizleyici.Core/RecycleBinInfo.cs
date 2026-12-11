using System.Buffers.Binary;
using System.Text;

namespace DiskTemizleyici.Core;

/// <summary>Geri Dönüşüm Kutusu'ndaki bir girdinin asıl adı, boyutu ve silinme zamanı.</summary>
public sealed record RecycleBinEntryInfo(string OriginalPath, long Size, DateTime DeletedUtc);

/// <summary>
/// Windows bir dosyayı Geri Dönüşüm Kutusu'na atınca iki dosya oluşturur: içeriği taşıyan <c>$R…</c> ve
/// dosyanın asıl yolunu, boyutunu, silinme zamanını tutan <c>$I…</c>. Bu sınıf <c>$I</c> dosyasını okur.
/// </summary>
public static class RecycleBinInfo
{
    private const int HeaderSize = 24;

    public static RecycleBinEntryInfo? Parse(ReadOnlySpan<byte> data)
    {
        if (data.Length < HeaderSize)
        {
            return null;
        }

        long version = BinaryPrimitives.ReadInt64LittleEndian(data);
        long size = BinaryPrimitives.ReadInt64LittleEndian(data[8..]);
        long fileTime = BinaryPrimitives.ReadInt64LittleEndian(data[16..]);
        ReadOnlySpan<byte> name;

        if (version == 1)
        {
            // Vista / 7 / 8: yol için sabit 260 karakterlik alan.
            if (data.Length < HeaderSize + 520)
            {
                return null;
            }

            name = data.Slice(HeaderSize, 520);
        }
        else if (version == 2)
        {
            // Windows 10 / 11: önce karakter sayısı (sondaki NUL dahil), sonra yol.
            if (data.Length < HeaderSize + 4)
            {
                return null;
            }

            int chars = BinaryPrimitives.ReadInt32LittleEndian(data[HeaderSize..]);
            if (chars <= 0 || chars > 32_768 || data.Length < HeaderSize + 4 + chars * 2)
            {
                return null;
            }

            name = data.Slice(HeaderSize + 4, chars * 2);
        }
        else
        {
            return null;
        }

        string path = Encoding.Unicode.GetString(name);
        int end = path.IndexOf('\0');
        if (end >= 0)
        {
            path = path[..end];
        }

        if (path.Length == 0 || size < 0)
        {
            return null;
        }

        DateTime deleted;
        try
        {
            deleted = DateTime.FromFileTimeUtc(fileTime);
        }
        catch (ArgumentOutOfRangeException)
        {
            deleted = DateTime.MinValue;
        }

        return new RecycleBinEntryInfo(path, size, deleted);
    }
}

/// <summary>Bir kullanıcının Geri Dönüşüm Kutusu klasöründeki ($Recycle.Bin\&lt;SID&gt;) girdileri listeler.</summary>
internal static class RecycleBinScanner
{
    private static readonly EnumerationOptions Options = new()
    {
        AttributesToSkip = 0,
        IgnoreInaccessible = true,
        MatchType = MatchType.Win32,
    };

    /// <param name="folder">Kullanıcının klasörü (<c>C:\$Recycle.Bin\S-1-5-21-…</c>).</param>
    public static IEnumerable<FoundFile> Scan(string folder, CancellationToken ct)
    {
        if (!Directory.Exists(folder))
        {
            return [];
        }

        var found = new List<FoundFile>();
        List<FileInfo> infos;
        try
        {
            infos = new DirectoryInfo(folder).EnumerateFiles("$I*", Options).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }

        foreach (var info in infos)
        {
            ct.ThrowIfCancellationRequested();
            string content = Path.Combine(folder, "$R" + info.Name[2..]);
            RecycleBinEntryInfo? entry = null;
            try
            {
                entry = RecycleBinInfo.Parse(File.ReadAllBytes(info.FullName));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }

            DateTime deleted = entry?.DeletedUtc ?? info.LastWriteTimeUtc;
            if (File.Exists(content))
            {
                found.Add(new FoundFile(content, new FileInfo(content).Length, deleted, folder, entry?.OriginalPath, info.FullName));
            }
            else if (Directory.Exists(content))
            {
                // Bağlantı (junction) ise gösterdiği klasör sayılmaz; silinince yalnızca bağlantı gider.
                bool isLink = File.GetAttributes(content).HasFlag(FileAttributes.ReparsePoint);
                long size = isLink ? 0 : FileWalker.Enumerate(content, "*", recursive: true, ct).Sum(f => f.Length);
                found.Add(new FoundFile(content, size, deleted, folder, entry?.OriginalPath, info.FullName, IsDirectory: true));
            }
        }

        return found;
    }
}
