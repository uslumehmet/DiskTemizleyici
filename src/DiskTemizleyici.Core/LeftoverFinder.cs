using System.Globalization;

namespace DiskTemizleyici.Core;

/// <summary>
/// Artıkların biriktiği yerler. Yerlerin kendisi asla aday değildir; yalnızca doğrudan alt klasörleri.
/// Testlerde bunların yerine geçici klasörler verilir.
/// </summary>
/// <param name="Folders">Doğrudan alt klasörleri aday olan yerler (AppData, ProgramData, Program Files ...).</param>
/// <param name="PublisherFolders">Unity oyunlarının <c>Şirket\Oyun</c> biçiminde kaydettiği yerler (LocalLow): aday <c>Şirket\Oyun</c>'dur.</param>
/// <param name="SteamCommonFolders">Steam kütüphanelerindeki <c>steamapps\common</c> klasörleri.</param>
public sealed record LeftoverPlaces(
    IReadOnlyList<string> Folders,
    IReadOnlyList<string> PublisherFolders,
    IReadOnlyList<string> SteamCommonFolders)
{
    public IEnumerable<string> All => Folders.Concat(PublisherFolders).Concat(SteamCommonFolders);

    /// <summary>Bu bilgisayarın yerleri.</summary>
    /// <param name="documents">Belgeler klasörü.</param>
    /// <param name="programFiles"><c>Program Files</c> ve <c>Program Files (x86)</c>.</param>
    public static LeftoverPlaces Create(KnownFolders f, string documents, IReadOnlyList<string> programFiles, IEnumerable<string> steamCommonFolders)
    {
        var folders = new List<string>
        {
            f.LocalAppData,
            Path.Combine(f.LocalAppData, "Programs"),
            f.RoamingAppData,
            f.ProgramData,
        };
        folders.AddRange(programFiles);
        folders.AddRange(programFiles.Select(p => Path.Combine(p, "Epic Games")));
        folders.Add(Path.Combine(documents, "My Games"));
        folders.Add(Path.Combine(f.UserProfile, "Saved Games"));

        return new LeftoverPlaces(
            folders.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            [Path.Combine(f.UserProfile, "AppData", "LocalLow")],
            steamCommonFolders.ToList());
    }
}

/// <summary>Kurulu sayılmasa bile listelenmeyen klasör adları.</summary>
public static class LeftoverRules
{
    /// <summary>
    /// Windows'un ve Microsoft'un klasörleri, diğer sekmelerin zaten temizlediği önbellekler ve uygulamanın kendi klasörü.
    /// </summary>
    private static readonly HashSet<string> Excluded = new(StringComparer.OrdinalIgnoreCase)
    {
        // Windows
        "Packages", "Temp", "Programs", "VirtualStore", "Package Cache", "SoftwareDistribution", "Start Menu",
        "Common Files", "WindowsApps", "ModifiableWindowsApps", "Internet Explorer", "Uninstall Information",
        "Reference Assemblies", "MSBuild", "dotnet", "Comms", "ConnectedDevicesPlatform", "D3DSCache", "CrashDumps",
        "PlaceholderTileLogoFolder", "Publishers", "IsolatedStorage", "History", "Application Data",
        "Temporary Internet Files", "ElevatedDiagnostics", "Diagnostics", "Desktop", "Documents", "Favorites",
        "Templates", "regid.1991-06.com.microsoft", "ssh", "USOShared", "USOPrivate", "Application Verifier",
        "Hyper-V",

        // Kurulum kaydı olmadan kullanılan geliştirici araçları: npm'in global paketleri (Node.js'e aittir)
        "npm",

        // Diğer sekmelerin temizlediği önbellekler
        "pip", "npm-cache", "Yarn", "NuGet",

        // Bu uygulama
        "DiskTemizleyici",
    };

    /// <summary>
    /// Sürücüler ve Windows bileşenleri çoğu zaman açık bir kurulum kaydı bırakmaz. Playwright'ın tarayıcıları
    /// (<c>ms-playwright</c>, <c>ms-playwright-go</c>) araçların kullandığı, kurulum kaydı olmayan bir önbellektir.
    /// </summary>
    private static readonly string[] ExcludedPrefixes = ["Microsoft", "Windows", "Intel", "NVIDIA", "AMD", "Realtek", "ms-playwright"];

    public static bool IsExcluded(string folderName) =>
        folderName.Length == 0
        || folderName.StartsWith('.')
        || Excluded.Contains(folderName)
        || ExcludedPrefixes.Any(p => folderName.StartsWith(p, StringComparison.OrdinalIgnoreCase))
        || LooksLikeGuid(folderName);

    /// <summary>Kime ait olduğu belli olmayan adlar: GUID'ler ve uzun onaltılık diziler.</summary>
    private static bool LooksLikeGuid(string name) =>
        Guid.TryParse(name.Trim('{', '}'), out _)
        || (name.Length >= 16 && name.All(Uri.IsHexDigit));
}

/// <summary>Artık olabilecek bir klasör.</summary>
/// <param name="Name">Gösterilecek ad; LocalLow'da "Oyun (Şirket)".</param>
/// <param name="Key">Gruplama anahtarı: normalleşmiş klasör (ya da oyun) adı.</param>
/// <param name="IsSteamCommon">Steam'in <c>steamapps\common</c> klasöründe mi.</param>
public sealed record LeftoverCandidate(string Path, string Name, string Key, bool IsSteamCommon);

/// <summary>Ölçülmüş ve listelenecek bir artık klasör.</summary>
/// <param name="LastUsedUtc">İçindeki en yeni dosyanın değiştirilme zamanı.</param>
/// <param name="HasExe">İçinde bir .exe var mı (kurulumsuz çalışan bir program olabilir).</param>
public sealed record LeftoverFolder(LeftoverCandidate Candidate, IReadOnlyList<FoundFile> Files, long Size, DateTime LastUsedUtc, bool HasExe);

/// <summary>Aynı programdan kalan klasörler: <c>Local\Hogwarts Legacy</c> ve <c>ProgramData\HogwartsLegacy</c> birlikte.</summary>
public sealed record LeftoverGroup(string Key, string Name, IReadOnlyList<LeftoverFolder> Folders)
{
    public long Size => Folders.Sum(f => f.Size);

    public DateTime LastUsedUtc => Folders.Max(f => f.LastUsedUtc);

    public bool HasSaves => Folders.Any(f => f.Files.Any(file => SaveFiles.IsSave(file.Path, file.Root)));

    /// <summary>Ekranda gösterilecek kategori; metinler çağrıldığı andaki dilde.</summary>
    public CleanupCategory ToCategory()
    {
        var happens = new List<string>
        {
            Lang.T(
                $"Bu klasörler kaldırılmış görünen {Name} programından kalmış. Silerseniz ayarları, önbellekleri ve günlükleri gider. Programı yeniden kurarsanız bunlar yeniden oluşur.",
                $"These folders appear to be left over from {Name}, which seems to have been uninstalled. Deleting them removes its settings, caches and logs. If you install the program again, they are created again."),
        };
        if (HasSaves)
        {
            happens.Add(Lang.T(
                "İçinde oyun kayıtları var, bu yüzden baştan işaretsiz. Kayıtları da silerseniz oyuna döndüğünüzde baştan başlarsınız. Oyun Steam Cloud, Epic, Ubisoft Connect ya da Xbox bulut kaydı kullanıyorsa kayıtlar bulutta da durur ve oyunu yeniden kurunca geri gelir. Emin değilseniz kayıtların tikini kaldırın.",
                "It contains game saves, so they start unticked. If you delete the saves too, you will start over when you return to the game. If the game uses Steam Cloud, Epic, Ubisoft Connect or Xbox cloud saves, the saves are also kept in the cloud and come back when you reinstall the game. If you are not sure, untick the saves."));
        }

        if (Folders.Any(f => f.HasExe))
        {
            happens.Add(Lang.T(
                "Bu klasörde program dosyaları var. Kurulum gerektirmeden çalışan bir program olabilir; hâlâ kullanıyorsanız silmeyin.",
                "This folder contains program files. It may be a program that runs without being installed; if you still use it, do not delete it."));
        }

        if (Folders.Any(f => f.Candidate.IsSteamCommon))
        {
            happens.Add(Lang.T(
                "Steam bu oyunu kurulu saymıyor ama oyunun dosyaları hâlâ duruyor.",
                "Steam does not count this game as installed, but its files are still here."));
        }

        // Kategorideki "kazanç" satırı burada son kullanım tarihidir; {0} içermez, Savings() metni olduğu gibi döner.
        string lastUsed = LastUsedUtc.ToLocalTime().ToString("d", CultureInfo.CurrentCulture);
        string savings = Lang.T($"Son kullanım: {lastUsed}", $"Last used: {lastUsed}").Replace("{", "{{").Replace("}", "}}");

        return new CleanupCategory(
            Id: "leftover:" + Key,
            Section: CleanupSection.Leftover,
            Kind: CategoryKind.Leftover,
            Name: Name,
            WhatItDeletes: string.Join("\n", Folders.Select(f => f.Candidate.Path)),
            WhatHappens: string.Join(" ", happens),
            SavingsTemplate: savings,
            Roots: Folders.Select(f => new CategoryRoot(f.Candidate.Path)).ToList(),
            IncludedByDefault: false,
            UncheckRecentFiles: false);
    }

    public CategoryScan ToScan() => new(ToCategory(), Folders.SelectMany(f => f.Files).ToList());
}

/// <summary>
/// Kaldırılmış programlardan kalan klasörleri bulur: bakılan yerlerin alt klasörlerinden kurulu bir programla
/// eşleşmeyenleri. Hiçbir şey silmez.
/// </summary>
public static class LeftoverFinder
{
    /// <summary>İçinde bundan yeni bir dosya olan klasör hâlâ kullanılıyor sayılır.</summary>
    public static readonly TimeSpan RecentWindow = TimeSpan.FromDays(30);

    /// <summary>Bundan küçük klasörler yer açmaz, listeyi kalabalıklaştırır.</summary>
    public const long MinimumSize = 1_048_576;

    private static readonly EnumerationOptions ChildOptions = new() { AttributesToSkip = 0, IgnoreInaccessible = true };

    public static IReadOnlyList<LeftoverGroup> Find(
        LeftoverPlaces places,
        InstalledSoftware installed,
        DateTime nowUtc,
        IProgress<(int Done, int Total)>? progress,
        CancellationToken ct)
    {
        var candidates = Candidates(places, installed);
        progress?.Report((0, candidates.Count));
        var folders = new List<LeftoverFolder>();
        for (int i = 0; i < candidates.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            if (Measure(candidates[i], nowUtc, ct) is { } folder)
            {
                folders.Add(folder);
            }

            progress?.Report((i + 1, candidates.Count));
        }

        return Group(folders);
    }

    /// <summary>Kurulu bir programa ait olmayan, dışlanmamış ve bağlantı olmayan alt klasörler. Klasörlerin içine girmez.</summary>
    public static IReadOnlyList<LeftoverCandidate> Candidates(LeftoverPlaces places, InstalledSoftware installed)
    {
        var bases = places.All.ToList();
        installed = installed.WithoutPathsAbove(bases);
        bool IsBase(string path) => bases.Any(b => PathGuard.IsInside(path, b) && PathGuard.IsInside(b, path));
        bool Skip(DirectoryInfo dir) =>
            IsBase(dir.FullName) || LeftoverRules.IsExcluded(dir.Name) || installed.MatchesName(dir.Name) || installed.MatchesPath(dir.FullName);

        var list = new List<LeftoverCandidate>();
        foreach (string place in places.Folders)
        {
            list.AddRange(Children(place).Where(d => !Skip(d)).Select(d => Candidate(d.FullName, d.Name, d.Name, isSteamCommon: false)));
        }

        foreach (string place in places.SteamCommonFolders)
        {
            list.AddRange(Children(place).Where(d => !Skip(d)).Select(d => Candidate(d.FullName, d.Name, d.Name, isSteamCommon: true)));
        }

        foreach (string place in places.PublisherFolders)
        {
            foreach (var company in Children(place).Where(d => !Skip(d)))
            {
                list.AddRange(Children(company.FullName)
                    .Where(d => !Skip(d))
                    .Select(game => Candidate(game.FullName, $"{game.Name} ({company.Name})", game.Name, isSteamCommon: false)));
            }
        }

        return list.DistinctBy(c => c.Path, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    /// Klasörün dosyalarını gezer ve ölçer. Son <see cref="RecentWindow"/> içinde değişmiş bir dosya varsa,
    /// toplamı <see cref="MinimumSize"/>'tan küçükse ya da klasör artık yoksa veya okunamıyorsa null.
    /// </summary>
    public static LeftoverFolder? Measure(LeftoverCandidate candidate, DateTime nowUtc, CancellationToken ct)
    {
        var files = new List<FoundFile>();
        try
        {
            if (!Directory.Exists(candidate.Path))
            {
                return null;
            }

            foreach (var file in FileWalker.Enumerate(candidate.Path, "*", recursive: true, ct))
            {
                files.Add(new FoundFile(file.FullName, file.Length, file.LastWriteTimeUtc, candidate.Path));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return null;
        }

        long size = files.Sum(f => f.Size);
        if (size < MinimumSize)
        {
            return null;
        }

        var lastUsed = files.Max(f => f.LastWriteTimeUtc);
        if (nowUtc - lastUsed < RecentWindow)
        {
            return null;
        }

        bool hasExe = files.Any(f => f.Path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));
        return new LeftoverFolder(candidate, files, size, lastUsed, hasExe);
    }

    /// <summary>
    /// Aynı anahtarlı klasörleri birleştirir. Listelenen başka bir klasörün içindeki klasör atılır, böylece
    /// dosyalar iki kez sayılmaz. Gruplar büyükten küçüğe sıralanır.
    /// </summary>
    public static IReadOnlyList<LeftoverGroup> Group(IEnumerable<LeftoverFolder> folders)
    {
        var all = folders.DistinctBy(f => f.Candidate.Path, StringComparer.OrdinalIgnoreCase).ToList();
        var outer = all.Where(f => !all.Any(o => o != f && PathGuard.IsInside(f.Candidate.Path, o.Candidate.Path))).ToList();

        return outer
            .GroupBy(f => f.Candidate.Key, StringComparer.Ordinal)
            .Select(g =>
            {
                var members = g.OrderByDescending(f => f.Size).ToList();
                return new LeftoverGroup(g.Key, members[0].Candidate.Name, members);
            })
            .OrderByDescending(g => g.Size)
            .ToList();
    }

    private static LeftoverCandidate Candidate(string path, string name, string keyName, bool isSteamCommon)
    {
        string key = InstalledSoftware.Normalize(keyName);
        return new LeftoverCandidate(path, name, key.Length > 0 ? key : keyName.ToLowerInvariant(), isSteamCommon);
    }

    /// <summary>Klasörün bağlantı olmayan alt klasörleri; klasör yoksa ya da okunamıyorsa boş.</summary>
    private static List<DirectoryInfo> Children(string folder)
    {
        try
        {
            return Directory.Exists(folder)
                ? new DirectoryInfo(folder).EnumerateDirectories("*", ChildOptions)
                    .Where(d => !d.Attributes.HasFlag(FileAttributes.ReparsePoint))
                    .ToList()
                : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return [];
        }
    }
}
