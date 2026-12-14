using DiskTemizleyici.Core;

namespace DiskTemizleyici.Tests;

public class GameLibraryTests
{
    private static string Vdf(string path) => path.Replace(@"\", @"\\");

    [Fact]
    public void Steam_libraries_and_games_are_read()
    {
        using var dir = new TempDir();
        string steam = dir.Dir("Steam");
        string lib2 = dir.Dir("SteamLibrary");
        dir.Dir(@"Steam\steamapps\common");
        System.IO.File.WriteAllText(Path.Combine(steam, @"steamapps\libraryfolders.vdf"),
            $"\"libraryfolders\"\n{{\n\t\"0\"\n\t{{\n\t\t\"path\"\t\t\"{Vdf(steam)}\"\n\t}}\n\t\"1\"\n\t{{\n\t\t\"path\"\t\t\"{Vdf(lib2)}\"\n\t}}\n}}");
        string manifest = dir.File(@"SteamLibrary\steamapps\appmanifest_990080.acf", 0);
        System.IO.File.WriteAllText(manifest,
            "\"AppState\"\n{\n\t\"appid\"\t\t\"990080\"\n\t\"name\"\t\t\"Hogwarts Legacy\"\n\t\"installdir\"\t\t\"Hogwarts Legacy\"\n}");

        var library = SteamLibrary.Read(steam);

        Assert.Equal([steam, lib2], library.Libraries);
        Assert.Equal([new InstalledApp("Hogwarts Legacy", Path.Combine(lib2, @"steamapps\common\Hogwarts Legacy"))], library.Games);
        Assert.Equal([Path.Combine(steam, @"steamapps\common")], library.CommonFolders);
    }

    [Fact]
    public void Missing_steam_is_empty()
    {
        Assert.Empty(SteamLibrary.Read(null).Libraries);
        Assert.Empty(SteamLibrary.Read(@"Z:\nowhere\Steam").Games);
    }

    [Fact]
    public void Epic_games_are_read_and_broken_files_skipped()
    {
        using var dir = new TempDir();
        System.IO.File.WriteAllText(dir.File(@"Epic\UnrealEngineLauncher\LauncherInstalled.dat", 0),
            """{ "InstallationList": [ { "InstallLocation": "C:\\Games\\Fortnite", "AppName": "Fortnite" } ] }""");
        System.IO.File.WriteAllText(dir.File(@"Epic\EpicGamesLauncher\Data\Manifests\a.item", 0),
            """{ "DisplayName": "Hades", "InstallLocation": "D:\\Epic\\Hades" }""");
        System.IO.File.WriteAllText(dir.File(@"Epic\EpicGamesLauncher\Data\Manifests\b.item", 0), "{ bozuk");

        var apps = EpicLibrary.Read(dir.Path);

        Assert.Contains(new InstalledApp("", @"C:\Games\Fortnite"), apps);
        Assert.Contains(new InstalledApp("Hades", @"D:\Epic\Hades"), apps);
        Assert.Equal(2, apps.Count);
    }
}
