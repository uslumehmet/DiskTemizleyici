namespace DiskTemizleyici.Core;

/// <summary>
/// Silinecek bir dosyanın gerçekten kendi kategorisinin klasöründe olduğunu denetler.
/// Bir dosya ancak bu iki denetimden geçerse silinir.
/// </summary>
public static class PathGuard
{
    /// <summary>
    /// Dosya kökün içindeyse (ya da kökün kendisiyse, tek dosyalık köklerde olduğu gibi) true.
    /// <c>..</c> gibi parçalar önce çözülür; <c>C:\a\..\x.txt</c> <c>C:\a</c> içinde sayılmaz.
    /// </summary>
    public static bool IsInside(string path, string root)
    {
        string full = Normalize(path);
        string fullRoot = Normalize(root);

        // Sürücü kökü (C:\) ayırıcıyla biter; ikinci bir ayırıcı eklenirse hiçbir yol eşleşmezdi.
        string prefix = Path.EndsInDirectorySeparator(fullRoot) ? fullRoot : fullRoot + Path.DirectorySeparatorChar;
        return full.Equals(fullRoot, StringComparison.OrdinalIgnoreCase)
            || full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Kök ile dosya arasındaki klasörlerden biri bağlantı (junction ya da sembolik bağlantı) ise true.
    /// Böyle bir yoldan silmek, bağlantının gösterdiği başka bir klasördeki dosyayı silmek olurdu.
    /// Dosya kökün dışındaysa da güvenli tarafta kalıp true döner.
    /// </summary>
    public static bool CrossesReparsePoint(string path, string root)
    {
        if (!IsInside(path, root))
        {
            return true;
        }

        string fullRoot = Normalize(root);
        string? folder = Path.GetDirectoryName(Normalize(path));
        while (folder is not null && folder.Length > fullRoot.Length)
        {
            try
            {
                if (File.GetAttributes(folder).HasFlag(FileAttributes.ReparsePoint))
                {
                    return true;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Klasör artık yoksa ya da okunamıyorsa bir üstüne bakılır; dosyanın kendisi zaten silinemez.
            }

            folder = Path.GetDirectoryName(folder);
        }

        return false;
    }

    private static string Normalize(string path) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
}
