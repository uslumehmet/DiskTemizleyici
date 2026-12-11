using static DiskTemizleyici.Core.Lang;

namespace DiskTemizleyici.Core;

/// <summary>
/// Uygulamanın tanıdığı bütün temizlik kategorileri ve açıklamaları.
/// Metinler o anki dile göre üretilir; dil değişince <see cref="Build"/> yeniden çağrılır.
/// </summary>
/// <remarks>
/// pnpm deposu ve conda paket klasörü bilerek yok: bu klasörlerdeki dosyalar projelere sabit bağlantıyla
/// (hard link) bağlıdır. Silinseler bile diskte yer açılmaz, gösterilen boyut yanıltıcı olurdu.
/// </remarks>
public static class CategoryCatalog
{
    public static IReadOnlyList<CleanupCategory> Build(KnownFolders f)
    {
        var list = new List<CleanupCategory>();

        // ------------------------------------------------------------ Gereksiz Dosyalar

        AddIfExists(list, Junk("user-temp",
            T("Kullanıcı geçici dosyaları", "User temporary files"),
            T("Programların ve kurulumların %TEMP% klasöründe bıraktığı geçici dosyalar.",
              "Temporary files that programs and installers leave in the %TEMP% folder."),
            TempHappens(),
            T("Geçici dosyaları silerseniz {0} yer açılır.", "Deleting temporary files frees {0}."),
            [Dir(f.Temp)], included: true, recent: true));

        AddIfExists(list, Junk("windows-temp",
            T("Windows geçici dosyaları", "Windows temporary files"),
            T("Windows'un ve sistem servislerinin Windows\\Temp klasöründe bıraktığı geçici dosyalar.",
              "Temporary files that Windows and system services leave in the Windows\\Temp folder."),
            TempHappens(),
            T("Windows geçici dosyalarını silerseniz {0} yer açılır.", "Deleting Windows temporary files frees {0}."),
            [Dir(Path.Combine(f.Windows, "Temp"))], included: true, recent: true));

        AddIfExists(list, Junk("crash-dumps",
            T("Çökme dökümleri", "Crash dumps"),
            T("Bir program ya da Windows çöktüğünde, hatanın incelenebilmesi için kaydedilen bellek dökümleri (.dmp).",
              "Memory dumps (.dmp) saved when a program or Windows crashes, so the error can be investigated."),
            T("Hiçbir program etkilenmez. Yalnızca geçmiş bir çökmenin nedenini incelemek artık mümkün olmaz.",
              "No program is affected. Only investigating the cause of a past crash is no longer possible."),
            T("Çökme dökümlerini silerseniz {0} yer açılır.", "Deleting crash dumps frees {0}."),
            [
                Dir(Path.Combine(f.LocalAppData, "CrashDumps")),
                Dir(Path.Combine(f.Windows, "Minidump")),
                new CategoryRoot(Path.Combine(f.Windows, "MEMORY.DMP"), IsFile: true),
            ],
            included: true, recent: false));

        string wer = Path.Combine(f.ProgramData, "Microsoft", "Windows", "WER");
        AddIfExists(list, Junk("error-reports",
            T("Windows hata raporları", "Windows error reports"),
            T("Windows Hata Bildirimi'nin oluşturduğu, gönderilmiş ya da gönderilmeyi bekleyen hata raporları.",
              "Error reports created by Windows Error Reporting, already sent or waiting to be sent."),
            T("Hiçbir program etkilenmez. Güvenilirlik İzleyicisi'nde geçmiş hataların ayrıntıları artık görünmez.",
              "No program is affected. Details of past errors no longer appear in Reliability Monitor."),
            T("Hata raporlarını silerseniz {0} yer açılır.", "Deleting error reports frees {0}."),
            [Dir(Path.Combine(wer, "ReportArchive")), Dir(Path.Combine(wer, "ReportQueue"))],
            included: true, recent: false));

        AddIfExists(list, Junk("thumbnails",
            T("Küçük resim önbelleği", "Thumbnail cache"),
            T("Dosya Gezgini'nin resim ve videolar için sakladığı küçük önizlemeler (thumbcache_*.db).",
              "Small previews of pictures and videos kept by File Explorer (thumbcache_*.db)."),
            T("Klasörler ilk açılışta önizlemeleri birkaç saniye geç gösterir, Windows önbelleği yeniden oluşturur. Dosya Gezgini'nin o an kullandığı dosyalar atlanır.",
              "Folders show previews a few seconds later the first time; Windows rebuilds the cache. Files File Explorer is using are skipped."),
            T("Küçük resim önbelleğini silerseniz {0} yer açılır.", "Deleting the thumbnail cache frees {0}."),
            [new CategoryRoot(Path.Combine(f.LocalAppData, "Microsoft", "Windows", "Explorer"), Pattern: "thumbcache_*.db", Recursive: false)],
            included: true, recent: false));

        AddIfExists(list, Junk("prefetch",
            "Prefetch",
            T("Windows'un programları daha hızlı açmak için tuttuğu .pf dosyaları (Windows\\Prefetch).",
              "The .pf files Windows keeps to start programs faster (Windows\\Prefetch)."),
            T("Pek yer açmaz. Programlar ilk birkaç açılışta biraz daha yavaş başlar, Windows bu dosyaları kendiliğinden yeniden oluşturur.",
              "Frees little space. Programs start a bit slower the first few times, and Windows recreates these files on its own."),
            T("Prefetch dosyalarını silerseniz {0} yer açılır.", "Deleting Prefetch files frees {0}."),
            [new CategoryRoot(Path.Combine(f.Windows, "Prefetch"), Pattern: "*.pf")],
            included: false, recent: false));

        list.Add(new CleanupCategory("recycle-bin", CleanupSection.Junk, CategoryKind.RecycleBin,
            T("Geri Dönüşüm Kutusu", "Recycle Bin"),
            T("Daha önce sildiğiniz ve Geri Dönüşüm Kutusu'nda bekleyen dosyalar (bütün sürücülerde).",
              "Files you deleted earlier that are waiting in the Recycle Bin (on all drives)."),
            T("Bu dosyalar kalıcı olarak silinir ve artık geri alınamaz. Önce listede geri isteyebileceğiniz bir şey olmadığından emin olun.",
              "These files are deleted permanently and can no longer be restored. First make sure the list has nothing you may want back."),
            T("Geri Dönüşüm Kutusu'nu boşaltırsanız {0} yer açılır.", "Emptying the Recycle Bin frees {0}."),
            // Yalnızca bu kullanıcının kutusu; uygulama yönetici olarak çalıştığı için diğer kullanıcılarınkini de görebilirdi.
            f.FixedDrives.Select(d => Dir(Path.Combine(d, "$Recycle.Bin", f.UserSid ?? "_"))).ToList(),
            IncludedByDefault: false, UncheckRecentFiles: false));

        // ------------------------------------------------------------ Öneriler: geliştirici önbellekleri

        AddIfExists(list, Package("pip", "pip",
            T("pip önbelleği", "pip cache"), T("pip önbelleğini", "the pip cache"),
            T("Python paketlerinin (pip install) indirilmiş kopyaları.", "Downloaded copies of Python packages (pip install)."),
            [Dir(Path.Combine(f.LocalAppData, "pip", "Cache"))]));

        AddIfExists(list, Package("npm", "npm",
            T("npm önbelleği", "npm cache"), T("npm önbelleğini", "the npm cache"),
            T("Node.js paketlerinin (npm install) indirilmiş kopyaları.", "Downloaded copies of Node.js packages (npm install)."),
            [Dir(Path.Combine(f.LocalAppData, "npm-cache"))]));

        AddIfExists(list, Package("yarn", "Yarn",
            T("Yarn önbelleği", "Yarn cache"), T("Yarn önbelleğini", "the Yarn cache"),
            T("Yarn ile kurulan Node.js paketlerinin indirilmiş kopyaları.", "Downloaded copies of Node.js packages installed with Yarn."),
            [Dir(Path.Combine(f.LocalAppData, "Yarn", "Cache"))]));

        AddIfExists(list, Package("nuget", "NuGet",
            T("NuGet paket önbelleği", "NuGet package cache"), T("NuGet paket önbelleğini", "the NuGet package cache"),
            T(".NET projelerinin kullandığı NuGet paketleri ve indirme önbelleği.", "NuGet packages used by .NET projects, and their download cache."),
            [Dir(Path.Combine(f.UserProfile, ".nuget", "packages")), Dir(Path.Combine(f.LocalAppData, "NuGet", "v3-cache"))]));

        AddIfExists(list, Package("gradle", "Gradle",
            T("Gradle önbelleği", "Gradle cache"), T("Gradle önbelleğini", "the Gradle cache"),
            T("Android ve Java projelerinin Gradle ile indirdiği kütüphaneler ve derleme önbelleği.",
              "Libraries and build cache downloaded by Gradle for Android and Java projects."),
            [Dir(Path.Combine(f.UserProfile, ".gradle", "caches"))]));

        AddIfExists(list, Package("maven", "Maven",
            T("Maven deposu", "Maven repository"), T("Maven deposunu", "the Maven repository"),
            T("Java projelerinin Maven ile indirdiği kütüphaneler (.m2\\repository).", "Libraries downloaded by Maven for Java projects (.m2\\repository)."),
            [Dir(Path.Combine(f.UserProfile, ".m2", "repository"))]));

        AddIfExists(list, Package("cargo", "Cargo",
            T("Cargo önbelleği", "Cargo cache"), T("Cargo önbelleğini", "the Cargo cache"),
            T("Rust projelerinin indirdiği paket arşivleri.", "Package archives downloaded for Rust projects."),
            [Dir(Path.Combine(f.UserProfile, ".cargo", "registry", "cache"))]));

        AddIfExists(list, Package("go", "Go",
            T("Go modül önbelleği", "Go module cache"), T("Go modül önbelleğini", "the Go module cache"),
            T("Go projelerinin indirdiği modüller (go\\pkg\\mod).", "Modules downloaded for Go projects (go\\pkg\\mod)."),
            [Dir(Path.Combine(f.UserProfile, "go", "pkg", "mod"))]));

        // ------------------------------------------------------------ Öneriler: tarayıcılar

        AddIfExists(list, Browser("chrome", "Chrome", ChromiumRoots(Path.Combine(f.LocalAppData, "Google", "Chrome", "User Data"))));
        AddIfExists(list, Browser("edge", "Edge", ChromiumRoots(Path.Combine(f.LocalAppData, "Microsoft", "Edge", "User Data"))));
        AddIfExists(list, Browser("brave", "Brave", ChromiumRoots(Path.Combine(f.LocalAppData, "BraveSoftware", "Brave-Browser", "User Data"))));
        AddIfExists(list, Browser("opera", "Opera", [Dir(Path.Combine(f.LocalAppData, "Opera Software", "Opera Stable", "Cache"))]));
        AddIfExists(list, Browser("firefox", "Firefox", SubfolderRoots(Path.Combine(f.LocalAppData, "Mozilla", "Firefox", "Profiles"), _ => true, ["cache2"])));

        // ------------------------------------------------------------ Öneriler: Windows

        AddIfExists(list, Suggestion("windows-update",
            T("Windows Update indirme önbelleği", "Windows Update download cache"),
            T("Windows Update'in indirdiği güncelleme dosyaları (SoftwareDistribution\\Download).",
              "Update files downloaded by Windows Update (SoftwareDistribution\\Download)."),
            T("Kurulmuş güncellemeler etkilenmez. Yarım kalmış bir güncelleme varsa dosyaları yeniden indirilir. Güncelleme o sırada çalışıyorsa kullanılan dosyalar atlanır.",
              "Installed updates are not affected. If an update is unfinished, its files are downloaded again. Files in use by a running update are skipped."),
            T("Windows Update önbelleğini silerseniz {0} yer açılır.", "Deleting the Windows Update cache frees {0}."),
            [Dir(Path.Combine(f.Windows, "SoftwareDistribution", "Download"))]));

        AddIfExists(list, Suggestion("delivery-optimization",
            T("Teslim İyileştirme önbelleği", "Delivery Optimization cache"),
            T("Windows'un güncellemeleri ağdaki diğer bilgisayarlarla paylaşmak için sakladığı dosyalar.",
              "Files Windows keeps to share updates with other PCs on the network."),
            T("Bilgisayarınız etkilenmez. Güncellemeler yerel ağdaki diğer bilgisayarlarla paylaşılamaz, gerekirse yeniden indirilir.",
              "Your PC is not affected. Updates can no longer be shared with other PCs on your network and are downloaded again if needed."),
            T("Teslim İyileştirme önbelleğini silerseniz {0} yer açılır.", "Deleting the Delivery Optimization cache frees {0}."),
            [Dir(Path.Combine(f.Windows, "ServiceProfiles", "NetworkService", "AppData", "Local", "Microsoft", "Windows", "DeliveryOptimization", "Cache"))]));

        list.Add(new CleanupCategory("hibernation", CleanupSection.Suggestion, CategoryKind.Hibernation,
            T("Hazırda bekletme", "Hibernation"),
            T("Hazırda bekletme dosyası (hiberfil.sys). Bilgisayar hazırda beklerken belleğin içeriği bu dosyaya yazılır.",
              "The hibernation file (hiberfil.sys). While the PC hibernates, the contents of memory are written to this file."),
            T("Hazırda bekletme ve Hızlı Başlatma kapanır, açılış birkaç saniye uzayabilir. İstediğiniz zaman buradan yeniden açabilirsiniz.",
              "Hibernation and Fast Startup are turned off, so startup may take a few seconds longer. You can turn it back on here at any time."),
            T("Hazırda bekletmeyi kapatırsanız {0} yer açılır.", "Turning off hibernation frees {0}."),
            [new CategoryRoot(Path.Combine(f.SystemDrive, "hiberfil.sys"), IsFile: true)],
            IncludedByDefault: false, UncheckRecentFiles: false));

        return list;
    }

    // ------------------------------------------------------------------ yardımcılar

    private static CategoryRoot Dir(string path) => new(path);

    private static string TempHappens() =>
        T("Genellikle hiçbir şey olmaz, bu dosyalar zaten geçicidir. Açık bir programın kullandığı dosyalar atlanır; son 24 saatte değişenler baştan işaretsizdir.",
          "Usually nothing; these files are temporary. Files in use by an open program are skipped, and files changed in the last 24 hours start unticked.");

    private static CleanupCategory Junk(string id, string name, string deletes, string happens, string savings,
        IReadOnlyList<CategoryRoot> roots, bool included, bool recent) =>
        new(id, CleanupSection.Junk, CategoryKind.Files, name, deletes, happens, savings, roots, included, recent);

    private static CleanupCategory Suggestion(string id, string name, string deletes, string happens, string savings,
        IReadOnlyList<CategoryRoot> roots) =>
        new(id, CleanupSection.Suggestion, CategoryKind.Files, name, deletes, happens, savings, roots,
            IncludedByDefault: false, UncheckRecentFiles: false);

    /// <param name="accusative">Cümle içindeki hâli: "npm önbelleğini" / "the npm cache".</param>
    private static CleanupCategory Package(string id, string tool, string name, string accusative, string deletes,
        IReadOnlyList<CategoryRoot> roots) =>
        Suggestion(id, name, deletes,
            T($"Kurulu programlarınız ve projeleriniz çalışmaya devam eder. {tool} bir paketi yeniden gerektiğinde internetten tekrar indirir, bu yüzden ilk kurulum ya da derleme biraz uzun sürer.",
              $"Your installed programs and projects keep working. {tool} downloads a package again from the internet when it is needed, so the first install or build takes longer."),
            IsEnglish ? $"Deleting {accusative} frees {{0}}." : $"{accusative[0..1].ToUpperInvariant()}{accusative[1..]} silerseniz {{0}} yer açılır.",
            roots);

    private static CleanupCategory Browser(string id, string browser, IReadOnlyList<CategoryRoot> roots) =>
        Suggestion(id,
            T($"{browser} önbelleği", $"{browser} cache"),
            T($"{browser} tarayıcısının ziyaret ettiğiniz sayfalardan sakladığı resim, betik ve dosyalar (bütün profiller).",
              $"Images, scripts and files {browser} keeps from the pages you visit (all profiles)."),
            T("Çerezler, geçmiş ve kayıtlı parolalar silinmez; sayfalar ilk açılışta biraz yavaş yüklenir. Tarayıcı açıksa kullandığı dosyalar atlanır, önce tarayıcıyı kapatmanız iyi olur.",
              "Cookies, history and saved passwords are not deleted; pages load a bit slower the first time. Files in use are skipped if the browser is open, so close it first."),
            T($"{browser} önbelleğini silerseniz {{0}} yer açılır.", $"Deleting the {browser} cache frees {{0}}."),
            roots);

    /// <summary>Chromium tabanlı tarayıcıların her profilindeki (Default, Profile 1…) önbellek klasörleri.</summary>
    private static IReadOnlyList<CategoryRoot> ChromiumRoots(string userData) =>
        SubfolderRoots(userData,
            name => name.Equals("Default", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Profile ", StringComparison.OrdinalIgnoreCase),
            ["Cache", "Code Cache", "GPUCache"]);

    private static IReadOnlyList<CategoryRoot> SubfolderRoots(string parent, Func<string, bool> profileFilter, string[] cacheFolders)
    {
        if (!Directory.Exists(parent))
        {
            return [];
        }

        try
        {
            return Directory.EnumerateDirectories(parent)
                .Where(p => profileFilter(Path.GetFileName(p)))
                .SelectMany(p => cacheFolders.Select(c => Path.Combine(p, c)))
                .Where(Directory.Exists)
                .Select(Dir)
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>Kategoriyi yalnızca var olan kökleriyle ekler; hiçbiri yoksa hiç eklemez.</summary>
    private static void AddIfExists(List<CleanupCategory> list, CleanupCategory category)
    {
        var existing = category.Roots.Where(r => r.IsFile ? File.Exists(r.Path) : Directory.Exists(r.Path)).ToList();
        if (existing.Count > 0)
        {
            list.Add(category with { Roots = existing });
        }
    }
}
