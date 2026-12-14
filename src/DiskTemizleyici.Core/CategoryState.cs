namespace DiskTemizleyici.Core;

/// <summary>Bir dosyanın uygulama açıldığında işaretli gelip gelmeyeceği.</summary>
public static class DefaultMarks
{
    /// <summary>Bundan daha yeni geçici dosyalar baştan işaretsizdir; o an çalışan bir kurulum kullanıyor olabilir.</summary>
    public static readonly TimeSpan RecentWindow = TimeSpan.FromHours(24);

    /// <summary>Artık klasörlerde oyun kayıtları baştan işaretsizdir; diğer kategorilerde yeni dosyalar (ayarlıysa).</summary>
    public static bool IsMarked(CleanupCategory category, FoundFile file, DateTime nowUtc) =>
        category.Kind == CategoryKind.Leftover
            ? !SaveFiles.IsSave(file.Path, file.Root)
            : !(category.UncheckRecentFiles && IsRecent(file, nowUtc));

    public static bool IsRecent(FoundFile file, DateTime nowUtc) => nowUtc - file.LastWriteTimeUtc < RecentWindow;
}

/// <summary>
/// Bir kategorinin ekrandaki durumu: kategori kutusu işaretli mi, hangi dosyaların tiki duruyor.
/// Silinecekler yalnızca kategori işaretliyken ve dosyanın tiki duruyorken silinir.
/// </summary>
public sealed class CategoryState
{
    public CategoryState(CategoryScan scan, DateTime nowUtc)
    {
        Scan = scan;
        Included = scan.Category.IncludedByDefault;
        Marked = new HashSet<string>(
            scan.Files.Where(f => DefaultMarks.IsMarked(scan.Category, f, nowUtc)).Select(f => f.Path),
            StringComparer.OrdinalIgnoreCase);
    }

    public CategoryScan Scan { get; }

    public CleanupCategory Category => Scan.Category;

    /// <summary>Kategorinin kutusu işaretli mi.</summary>
    public bool Included { get; set; }

    /// <summary>Tiki duran dosyaların yolları (<see cref="FoundFile.Path"/>).</summary>
    public HashSet<string> Marked { get; }

    public int MarkedCount => Scan.Files.Count(f => Marked.Contains(f.Path));

    public long MarkedSize => Scan.Files.Where(f => Marked.Contains(f.Path)).Sum(f => f.Size);

    /// <summary>
    /// Temizle'ye basılınca silinecek dosyalar. Kategori işaretsizse ya da hazırda bekletme kategorisiyse boştur
    /// (hiberfil.sys silinmez; hazırda bekletme powercfg ile kapatılır).
    /// </summary>
    public IReadOnlyList<FoundFile> FilesToDelete() =>
        Included && Category.Kind != CategoryKind.Hibernation
            ? Scan.Files.Where(f => Marked.Contains(f.Path)).ToList()
            : [];
}
