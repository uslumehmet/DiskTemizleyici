namespace DiskTemizleyici.Core;

/// <summary>
/// Bir dosyanın oyun kaydı olup olmadığı. Kayıtlar artık klasörlerde listelenir ama baştan işaretsiz gelir:
/// silinirse oyuna döndüğünde baştan başlanır.
/// </summary>
public static class SaveFiles
{
    /// <summary>
    /// Bu adlı bir klasörün altındaki her şey kayıt sayılır. <c>Saved</c> tek başına sayılmaz: Unreal oyunlarında
    /// içinde günlükler ve önbellek de durur.
    /// </summary>
    private static readonly HashSet<string> SaveFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "SaveGames", "SaveGame", "Saves", "Save", "Saved Games", "SavedGames", "SaveData",
    };

    /// <summary>Bu klasörlerin altındaki oyun klasörlerinde genelde yalnızca kayıt ve ayar bulunur.</summary>
    private static readonly HashSet<string> SaveParents = new(StringComparer.OrdinalIgnoreCase) { "My Games", "Saved Games" };

    /// <param name="path">Dosyanın tam yolu.</param>
    /// <param name="root">Dosyanın ait olduğu artık klasör.</param>
    public static bool IsSave(string path, string root)
    {
        string extension = Path.GetExtension(path);
        if (extension.Equals(".sav", StringComparison.OrdinalIgnoreCase) || extension.Equals(".save", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        string? parentFolder = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(root));
        string? parent = Path.GetFileName(parentFolder);
        if (parent is not null && SaveParents.Contains(parent))
        {
            return true;
        }

        // Unity oyunları kayıtlarını çoğu zaman doğrudan LocalLow\Şirket\Oyun içine yazar (ör. Hollow Knight'ın user1.dat'ı);
        // hangi dosyanın kayıt olduğu adından anlaşılmaz, bu yüzden oradaki her şey kayıt sayılır.
        if (Path.GetFileName(Path.GetDirectoryName(parentFolder ?? "")) is { } grandparent
            && grandparent.Equals("LocalLow", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        string? folder = Path.GetDirectoryName(Path.GetRelativePath(root, path));
        return !string.IsNullOrEmpty(folder)
            && folder.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(SaveFolders.Contains);
    }
}
