using System.Text.Json;
using System.Text.RegularExpressions;

namespace DiskTemizleyici.Core;

/// <summary>
/// Steam'in kütüphane klasörleri ve kurulu oyunları. Steam bir oyunu kaldırınca kayıt defterine iz bırakmayabilir;
/// hangi oyunların kurulu olduğunu yalnızca kendi dosyaları söyler.
/// </summary>
/// <param name="Libraries">Kütüphane klasörleri (Steam'in kendi klasörü dahil).</param>
/// <param name="Games">Kurulu oyunlar; yolları <c>kütüphane\steamapps\common\installdir</c>.</param>
public sealed partial record SteamLibrary(IReadOnlyList<string> Libraries, IReadOnlyList<InstalledApp> Games)
{
    public static SteamLibrary Empty { get; } = new([], []);

    /// <summary>Var olan <c>steamapps\common</c> klasörleri: oyunların kurulduğu yerler.</summary>
    public IEnumerable<string> CommonFolders =>
        Libraries.Select(l => Path.Combine(l, "steamapps", "common")).Where(Directory.Exists);

    /// <summary>Steam'in klasöründen kütüphaneleri ve oyunları okur. Steam yoksa ya da dosyalar bozuksa boş döner.</summary>
    public static SteamLibrary Read(string? steamPath)
    {
        if (string.IsNullOrWhiteSpace(steamPath) || FullPath(steamPath) is not { } steam || !Directory.Exists(steam))
        {
            return Empty;
        }

        var libraries = new List<string> { steam };
        string? folders = ReadText(Path.Combine(steam, "steamapps", "libraryfolders.vdf"));
        if (folders is not null)
        {
            foreach (var (key, value) in Pairs(folders))
            {
                if (key.Equals("path", StringComparison.OrdinalIgnoreCase) && FullPath(value) is { } library && Directory.Exists(library))
                {
                    libraries.Add(library);
                }
            }
        }

        libraries = libraries.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var games = new List<InstalledApp>();
        foreach (string library in libraries)
        {
            string apps = Path.Combine(library, "steamapps");
            foreach (string manifest in SafeFiles(apps, "appmanifest_*.acf"))
            {
                if (ReadText(manifest) is not { } text)
                {
                    continue;
                }

                var values = Pairs(text).GroupBy(p => p.Key, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First().Value, StringComparer.OrdinalIgnoreCase);
                if (values.TryGetValue("installdir", out string? installDir) && installDir.Length > 0)
                {
                    string name = values.TryGetValue("name", out string? n) ? n : installDir;
                    games.Add(new InstalledApp(name, Path.Combine(apps, "common", installDir)));
                }
            }
        }

        return new SteamLibrary(libraries, games);
    }

    /// <summary><c>.vdf</c> / <c>.acf</c> dosyalarındaki <c>"anahtar"  "değer"</c> çiftleri; <c>\\</c> → <c>\</c>.</summary>
    private static IEnumerable<(string Key, string Value)> Pairs(string text) =>
        PairPattern().Matches(text).Select(m => (Unescape(m.Groups[1].Value), Unescape(m.Groups[2].Value)));

    private static string Unescape(string value) => value.Replace(@"\\", @"\").Replace("\\\"", "\"");

    [GeneratedRegex("\"((?:[^\"\\\\]|\\\\.)*)\"[ \\t]+\"((?:[^\"\\\\]|\\\\.)*)\"")]
    private static partial Regex PairPattern();

    internal static string? FullPath(string path)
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

    internal static string? ReadText(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return null;
        }
    }

    internal static IEnumerable<string> SafeFiles(string folder, string pattern)
    {
        try
        {
            return Directory.Exists(folder)
                ? Directory.EnumerateFiles(folder, pattern, new EnumerationOptions { IgnoreInaccessible = true }).ToList()
                : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return [];
        }
    }
}

/// <summary>Epic Games Launcher'ın kurulu saydığı oyunlar.</summary>
public static class EpicLibrary
{
    /// <summary>
    /// <c>ProgramData\Epic</c> altındaki listelerden oyunları okur. <c>LauncherInstalled.dat</c> yalnızca yolları verir
    /// (oradaki AppName bir kod adıdır, ad olarak kullanılmaz); <c>Manifests\*.item</c> ad ve yol verir.
    /// Bozuk dosyalar atlanır.
    /// </summary>
    public static IReadOnlyList<InstalledApp> Read(string programData)
    {
        var apps = new List<InstalledApp>();
        if (Parse(Path.Combine(programData, "Epic", "UnrealEngineLauncher", "LauncherInstalled.dat")) is { } installed
            && installed.TryGetProperty("InstallationList", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in list.EnumerateArray())
            {
                if (Text(entry, "InstallLocation") is { } location)
                {
                    apps.Add(new InstalledApp("", location));
                }
            }
        }

        string manifests = Path.Combine(programData, "Epic", "EpicGamesLauncher", "Data", "Manifests");
        foreach (string item in SteamLibrary.SafeFiles(manifests, "*.item"))
        {
            if (Parse(item) is { } manifest)
            {
                string? location = Text(manifest, "InstallLocation");
                string name = Text(manifest, "DisplayName") ?? "";
                if (location is not null || name.Length > 0)
                {
                    apps.Add(new InstalledApp(name, location));
                }
            }
        }

        return apps;
    }

    private static JsonElement? Parse(string path)
    {
        if (SteamLibrary.ReadText(path) is not { } text)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(text);
            return document.RootElement.ValueKind == JsonValueKind.Object ? document.RootElement.Clone() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? Text(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text
            ? text
            : null;
}
