namespace DiskTemizleyici.Core;

/// <summary>Geri Dönüşüm Kutusu'na tek seferde gönderilecek bir dosya ya da klasör.</summary>
/// <param name="Root">Parçanın ait olduğu artık klasör; göndermeden önce parçanın hâlâ bunun içinde olduğu denetlenir.</param>
/// <param name="FileCount">Parçadaki dosya sayısı (dosyaysa 1).</param>
public sealed record RecycleBatch(string Path, bool IsDirectory, string Root, int FileCount, long Size);

/// <summary>
/// Tikli dosyaları Geri Dönüşüm Kutusu'na gönderilecek parçalara toplar. Bir klasörün altındaki her şey tikliyse
/// klasör tek parça gider; binlerce dosyalık bir oyun klasörü tek tek değil, birkaç parça hâlinde gönderilir.
/// </summary>
public static class RecycleBatches
{
    /// <summary>
    /// <c>IgnoreInaccessible</c> bilerek kapalı: okunamayan bir alt klasör boş sanılırsa, üstü içindeki görülmemiş
    /// dosyalarla birlikte tek parça gönderilirdi. Böyle bir klasör hata verir ve aşağıda yakalanır.
    /// </summary>
    private static readonly EnumerationOptions Options = new() { AttributesToSkip = 0, IgnoreInaccessible = false };

    /// <summary>
    /// Diski şimdi gezer; tarama listesine bakmaz. Böylece taramadan sonra eklenmiş, kullanıcının görmediği bir dosya
    /// klasörü "tamamen tikli" yapmaz ve klasörle birlikte gitmez. İçinde bağlantı olan klasör tek parça gönderilmez,
    /// bağlantıların içine de girilmez.
    /// </summary>
    /// <param name="roots">Artık klasörler.</param>
    /// <param name="marked">Tikli dosyaların yolları.</param>
    public static IReadOnlyList<RecycleBatch> Plan(IEnumerable<string> roots, ISet<string> marked, CancellationToken ct = default)
    {
        var batches = new List<RecycleBatch>();
        foreach (string root in roots)
        {
            if (IsPlainFolder(root))
            {
                batches.AddRange(Visit(new DirectoryInfo(root), root, marked, ct).Batches);
            }
        }

        return batches;
    }

    /// <summary>
    /// Bir klasör parçasını göndermeden hemen önce yeniden hesaplar: plandan sonra içine görülmemiş bir dosya eklendiyse
    /// ya da bir bağlantı oluştuysa klasör artık tek parça değildir ve parçaları döner. Hâlâ tamsa güncel hâliyle kendisi
    /// döner, artık yoksa boş. Dosya parçaları olduğu gibi döner.
    /// </summary>
    public static IReadOnlyList<RecycleBatch> Recheck(RecycleBatch batch, ISet<string> marked, CancellationToken ct = default) =>
        !batch.IsDirectory ? [batch]
        : IsPlainFolder(batch.Path) ? Visit(new DirectoryInfo(batch.Path), batch.Root, marked, ct).Batches
        : [];

    /// <summary>Klasör var ve bağlantı değil. Tam o sırada silinen ya da okunamayan klasörde false (hata fırlatmaz).</summary>
    private static bool IsPlainFolder(string path)
    {
        try
        {
            return Directory.Exists(path) && !File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Gönderilmeden hemen önce: parça hâlâ kendi kökünün içinde mi, arada ya da kendisi bir bağlantı mı.</summary>
    public static bool IsStillSafe(RecycleBatch batch)
    {
        if (!PathGuard.IsInside(batch.Path, batch.Root) || PathGuard.CrossesReparsePoint(batch.Path, batch.Root))
        {
            return false;
        }

        try
        {
            return !batch.IsDirectory || !File.GetAttributes(batch.Path).HasFlag(FileAttributes.ReparsePoint);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <param name="Whole">Klasörün altındaki her dosya tikli, bağlantı yok ve en az bir dosya var.</param>
    /// <param name="Empty">Klasörde (alt klasörler dahil) hiç dosya ve bağlantı yok; üstünün tam sayılmasını engellemez.</param>
    /// <param name="Batches">Tamsa klasörün kendisi, değilse içindeki parçalar.</param>
    private sealed record Result(bool Whole, bool Empty, int FileCount, long Size, List<RecycleBatch> Batches);

    private static Result Visit(DirectoryInfo folder, string root, ISet<string> marked, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        List<FileSystemInfo> entries;
        try
        {
            entries = folder.EnumerateFileSystemInfos("*", Options).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            // Okunamayan klasör tek parça gönderilmez; içindekiler de bilinmediği için hiçbir şey gönderilmez.
            return new Result(false, false, 0, 0, []);
        }

        bool allMarked = true;
        bool hasLink = false;
        int count = 0;
        long size = 0;
        var batches = new List<RecycleBatch>();
        foreach (var entry in entries)
        {
            if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                hasLink = true;
            }
            else if (entry is FileInfo file)
            {
                count++;
                size += file.Length;
                if (marked.Contains(file.FullName))
                {
                    batches.Add(new RecycleBatch(file.FullName, false, root, 1, file.Length));
                }
                else
                {
                    allMarked = false;
                }
            }
            else if (entry is DirectoryInfo sub)
            {
                var child = Visit(sub, root, marked, ct);
                count += child.FileCount;
                size += child.Size;
                batches.AddRange(child.Batches);
                if (!child.Whole && !child.Empty)
                {
                    allMarked = false;
                }
            }
        }

        if (!hasLink && allMarked && count > 0)
        {
            return new Result(true, false, count, size, [new RecycleBatch(folder.FullName, true, root, count, size)]);
        }

        return new Result(false, !hasLink && count == 0, count, size, batches);
    }
}
