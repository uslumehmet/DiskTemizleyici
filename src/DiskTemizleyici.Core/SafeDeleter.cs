namespace DiskTemizleyici.Core;

/// <summary>Silinemeyen bir dosya ve nedeni.</summary>
public sealed record SkippedFile(string Path, string Reason);

/// <param name="Deleted">Silinen dosya (ya da Geri Dönüşüm Kutusu girdisi) sayısı.</param>
/// <param name="FreedBytes">Açılan yer; silme anındaki boyuttan hesaplanır.</param>
/// <param name="Skipped">Kullanımda olduğu, erişilemediği ya da güvenlik denetiminden geçemediği için silinmeyenler.</param>
/// <param name="Cancelled">Kullanıcı yarıda durdurduysa.</param>
public sealed record DeleteResult(int Deleted, long FreedBytes, IReadOnlyList<SkippedFile> Skipped, bool Cancelled);

/// <summary>
/// Dosyaları kalıcı olarak siler. Geçici dosyaları Geri Dönüşüm Kutusu'na göndermek yer açmazdı.
/// Her dosya silinmeden hemen önce yeniden denetlenir: hâlâ kendi kategorisinin klasöründe mi,
/// arada sonradan oluşmuş bir bağlantı (junction) var mı.
/// </summary>
public static class SafeDeleter
{
    public static DeleteResult DeletePermanently(
        IReadOnlyList<FoundFile> files,
        IProgress<int>? progress = null,
        CancellationToken ct = default)
    {
        int deleted = 0;
        long freed = 0;
        var skipped = new List<SkippedFile>();
        int done = 0;

        try
        {
            foreach (var file in files)
            {
                ct.ThrowIfCancellationRequested();
                if (!IsSafe(file.Path, file.Root) || (file.Companion is { } companion && !IsSafe(companion, file.Root)))
                {
                    skipped.Add(new SkippedFile(file.ShownPath, Lang.T(
                        "Güvenlik: dosya izin verilen klasörün dışında ya da bir bağlantının arkasında, dokunulmadı.",
                        "Safety: the file is outside the allowed folder or behind a link, so it was left alone.")));
                }
                else
                {
                    try
                    {
                        long? size = file.IsDirectory ? DeleteFolder(file.Path, ct) : DeleteFile(file.Path);
                        if (size is { } bytes)
                        {
                            deleted++;
                            freed += bytes;
                        }

                        if (file.Companion is { } info && File.Exists(info))
                        {
                            DeleteFile(info);
                        }
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        skipped.Add(new SkippedFile(file.ShownPath,
                            Lang.T("Kullanımda ya da erişilemiyor: ", "In use or not accessible: ") + ex.Message));
                    }
                }

                progress?.Report(++done);
            }
        }
        catch (OperationCanceledException)
        {
            return new DeleteResult(deleted, freed, skipped, Cancelled: true);
        }

        return new DeleteResult(deleted, freed, skipped, Cancelled: false);
    }

    /// <summary>
    /// Köklerin altında boş kalmış klasörleri alttan üste doğru siler. Bağlantılar silinmez, içlerine de girilmez.
    /// </summary>
    /// <param name="includeRoots">True ise boş kalan kökün kendisi de silinir (artık klasörlerde); değilse kök durur.</param>
    public static void RemoveEmptyFolders(IEnumerable<string> roots, bool includeRoots = false)
    {
        foreach (string root in roots)
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            var folder = new DirectoryInfo(root);
            RemoveEmptyChildren(folder);
            if (includeRoots && !folder.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                try
                {
                    if (!folder.EnumerateFileSystemInfos().Any())
                    {
                        folder.Delete(recursive: false);
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                }
            }
        }
    }

    private static void RemoveEmptyChildren(DirectoryInfo folder)
    {
        IEnumerable<DirectoryInfo> children;
        try
        {
            children = folder.EnumerateDirectories("*", new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = true }).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (var child in children)
        {
            if (child.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                continue;
            }

            RemoveEmptyChildren(child);
            try
            {
                if (!child.EnumerateFileSystemInfos().Any())
                {
                    child.Delete(recursive: false);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private static bool IsSafe(string path, string root) =>
        PathGuard.IsInside(path, root) && !PathGuard.CrossesReparsePoint(path, root);

    /// <summary>Dosyayı siler ve boyutunu döner; dosya zaten yoksa null.</summary>
    private static long? DeleteFile(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists)
        {
            return null;
        }

        long size = info.Length;
        if (info.Attributes.HasFlag(FileAttributes.ReadOnly))
        {
            info.Attributes &= ~FileAttributes.ReadOnly;
        }

        info.Delete();
        return size;
    }

    /// <summary>Klasörü içindekilerle birlikte siler ve toplam boyutu döner; klasör zaten yoksa null.</summary>
    private static long? DeleteFolder(string path, CancellationToken ct)
    {
        if (!Directory.Exists(path))
        {
            return null;
        }

        if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
        {
            // Geri Dönüşüm Kutusu'na atılmış bir bağlantı: yalnızca bağlantının kendisi silinir, gösterdiği klasöre dokunulmaz.
            Directory.Delete(path, recursive: false);
            return 0;
        }

        long size = 0;
        foreach (var file in FileWalker.Enumerate(path, "*", recursive: true, ct))
        {
            size += file.Length;
            if (file.Attributes.HasFlag(FileAttributes.ReadOnly))
            {
                file.Attributes &= ~FileAttributes.ReadOnly;
            }
        }

        // .NET, içteki bağlantıları (junction) hedeflerine inmeden yalnızca bağlantı olarak siler.
        Directory.Delete(path, recursive: true);
        return size;
    }
}
