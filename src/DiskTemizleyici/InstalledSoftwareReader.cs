using System.Diagnostics;
using DiskTemizleyici.Core;
using Microsoft.Win32;

namespace DiskTemizleyici;

/// <summary>
/// Bu bilgisayarda kurulu sayılan programları ve artıkların aranacağı yerleri okur: kayıt defterindeki kurulu
/// programlar, Steam ve Epic oyunları, Başlat menüsü ve masaüstü kısayolları, çalışan programlar.
/// Okunamayan her kaynak sessizce atlanır.
/// </summary>
internal static class InstalledSoftwareReader
{
    private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    public static (LeftoverPlaces Places, InstalledSoftware Installed) ReadMachine()
    {
        var folders = KnownFolders.FromEnvironment();
        var names = new List<string>();
        var paths = new List<string>();

        var steam = SteamLibrary.Read(SteamPath());
        foreach (var app in steam.Games.Concat(EpicLibrary.Read(folders.ProgramData)))
        {
            names.Add(app.Name);
            if (app.InstallPath is { } path)
            {
                paths.Add(path);
            }
        }

        ReadUninstallEntries(names, paths);
        ReadShortcuts(names);
        ReadRunningPrograms(paths);

        var programFiles = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            }
            .Where(p => p.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var places = LeftoverPlaces.Create(
            folders,
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            programFiles,
            steam.CommonFolders);

        return (places, new InstalledSoftware(names, paths));
    }

    private static string? SteamPath()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            return key?.GetValue("SteamPath") as string;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }

    /// <summary>Denetim Masası'ndaki "Programlar ve Özellikler" listesi: 64 bit, 32 bit ve kullanıcıya özel kayıtlar.</summary>
    private static void ReadUninstallEntries(List<string> names, List<string> paths)
    {
        var sources = new[]
        {
            (RegistryHive.LocalMachine, RegistryView.Registry64),
            (RegistryHive.LocalMachine, RegistryView.Registry32),
            (RegistryHive.CurrentUser, RegistryView.Default),
        };
        foreach (var (hive, view) in sources)
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                using var uninstall = baseKey.OpenSubKey(UninstallKey);
                if (uninstall is null)
                {
                    continue;
                }

                foreach (string subName in uninstall.GetSubKeyNames())
                {
                    try
                    {
                        using var entry = uninstall.OpenSubKey(subName);
                        if (entry is null)
                        {
                            continue;
                        }

                        AddText(names, entry.GetValue("DisplayName"));
                        AddText(names, entry.GetValue("Publisher"));
                        AddText(paths, entry.GetValue("InstallLocation"));
                        AddText(paths, InstalledSoftware.ExeFolder(entry.GetValue("DisplayIcon") as string));
                        AddText(paths, InstalledSoftware.ExeFolder(entry.GetValue("UninstallString") as string));
                    }
                    catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
                    {
                    }
                }
            }
            catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
            {
            }
        }
    }

    /// <summary>
    /// Başlat menüsündeki kısayolların ve klasörlerin adları, masaüstündeki kısayolların adları. Kurulum kaydı
    /// bırakmayan başlatıcılar böyle tanınır. <c>.url</c> kullanılmaz: Steam, oyun kaldırılınca masaüstündeki
    /// <c>.url</c>'yi bırakır ve oyun kurulu sanılırdı.
    /// </summary>
    private static void ReadShortcuts(List<string> names)
    {
        foreach (var folder in new[] { Environment.SpecialFolder.StartMenu, Environment.SpecialFolder.CommonStartMenu })
        {
            string root = Environment.GetFolderPath(folder);
            foreach (string link in SafeEnumerate(root, "*.lnk", recursive: true))
            {
                names.Add(Path.GetFileNameWithoutExtension(link));
                string? parent = Path.GetDirectoryName(link);
                while (parent is not null && parent.Length > root.Length)
                {
                    names.Add(Path.GetFileName(parent));
                    parent = Path.GetDirectoryName(parent);
                }
            }
        }

        foreach (var folder in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory })
        {
            names.AddRange(SafeEnumerate(Environment.GetFolderPath(folder), "*.lnk", recursive: false).Select(Path.GetFileNameWithoutExtension).OfType<string>());
        }
    }

    /// <summary>Çalışan programların klasörleri: kurulum kaydı olmasa da kullanılıyorlar.</summary>
    private static void ReadRunningPrograms(List<string> paths)
    {
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    AddText(paths, Path.GetDirectoryName(process.MainModule?.FileName));
                }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException)
                {
                    // Yönetici olarak çalışan ya da tam o sırada kapanan program.
                }
            }
        }
    }

    private static IEnumerable<string> SafeEnumerate(string folder, string pattern, bool recursive)
    {
        try
        {
            return folder.Length > 0 && Directory.Exists(folder)
                ? Directory.EnumerateFiles(folder, pattern, new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = recursive }).ToList()
                : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return [];
        }
    }

    private static void AddText(List<string> list, object? value)
    {
        if (value is string { Length: > 0 } text)
        {
            list.Add(Environment.ExpandEnvironmentVariables(text.Trim().Trim('"')));
        }
    }
}
