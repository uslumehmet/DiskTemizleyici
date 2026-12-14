namespace DiskTemizleyici.Core;

/// <summary>Kurulu sayılan bir program: adı ve (biliniyorsa) kurulduğu klasör.</summary>
public sealed record InstalledApp(string Name, string? InstallPath);

/// <summary>
/// Bilgisayarda kurulu sayılan programların adları ve klasörleri. Artık klasör aranırken, bunlardan biriyle
/// eşleşen klasör "hâlâ kullanılıyor" sayılır ve listelenmez. Eşleştirme cömerttir: yanlışlıkla gizlemek,
/// kurulu bir programı artık diye göstermekten iyidir.
/// </summary>
public sealed class InstalledSoftware
{
    /// <summary>Bundan kısa adlar eşleştirmeye katılmaz ("Go" her şeyle eşleşirdi).</summary>
    public const int MinimumNameLength = 3;

    private readonly HashSet<string> _names;
    private readonly List<string> _paths;

    public InstalledSoftware(IEnumerable<string> names, IEnumerable<string> paths)
    {
        _names = names.Select(Normalize).Where(n => n.Length >= MinimumNameLength).ToHashSet(StringComparer.Ordinal);
        _paths = paths.Select(FullPath).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Normalleşmiş adlar (en az <see cref="MinimumNameLength"/> karakter).</summary>
    public IReadOnlyCollection<string> Names => _names;

    /// <summary>Tam yollar, sonda ayırıcı olmadan.</summary>
    public IReadOnlyCollection<string> Paths => _paths;

    /// <summary>Küçük harfe çevirir, harf ve rakam dışındakileri atar: "Hogwarts Legacy" → "hogwartslegacy".</summary>
    public static string Normalize(string name) =>
        string.Concat(name.ToLowerInvariant().Where(char.IsLetterOrDigit));

    /// <summary>Klasörün adı kurulu bir adı içeriyorsa ya da onun içinde geçiyorsa true.</summary>
    public bool MatchesName(string folderName)
    {
        string name = Normalize(folderName);
        return name.Length >= MinimumNameLength && _names.Any(n => name.Contains(n, StringComparison.Ordinal) || n.Contains(name, StringComparison.Ordinal));
    }

    /// <summary>Kurulu bir yol klasörün içindeyse ya da klasör kurulu bir yolun içindeyse true.</summary>
    public bool MatchesPath(string folderPath) =>
        _paths.Any(p => PathGuard.IsInside(p, folderPath) || PathGuard.IsInside(folderPath, p));

    /// <summary>
    /// Bakılan yerlerden birine eşit olan ya da onu içeren kurulu yolları atar. Kurulum yeri olarak
    /// <c>C:\Program Files</c> ya da <c>C:\</c> yazan bozuk bir kayıt, yoksa her klasörü kurulu saydırırdı.
    /// </summary>
    public InstalledSoftware WithoutPathsAbove(IEnumerable<string> bases)
    {
        var baseList = bases.ToList();
        return new InstalledSoftware(_names, _paths.Where(p => !baseList.Any(b => PathGuard.IsInside(b, p))));
    }

    /// <summary>
    /// Kayıt defterindeki <c>DisplayIcon</c> ya da <c>UninstallString</c> değerinden exe'nin klasörü:
    /// <c>"C:\Oyun\unins000.exe" /SILENT</c> → <c>C:\Oyun</c>. Tam yol değilse (ör. <c>MsiExec.exe /X{...}</c>) null.
    /// </summary>
    public static string? ExeFolder(string? commandLine)
    {
        string value = commandLine?.Trim() ?? "";
        if (value.Length == 0)
        {
            return null;
        }

        string path;
        if (value[0] == '"')
        {
            int end = value.IndexOf('"', 1);
            path = end > 0 ? value[1..end] : value[1..];
        }
        else
        {
            int exe = value.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            path = exe >= 0 ? value[..(exe + 4)] : value.Split(',')[0];
        }

        try
        {
            return Path.IsPathFullyQualified(path) ? Path.GetDirectoryName(Path.GetFullPath(path)) : null;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    private static string? FullPath(string path)
    {
        try
        {
            return Path.IsPathFullyQualified(path) ? Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)) : null;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }
}
