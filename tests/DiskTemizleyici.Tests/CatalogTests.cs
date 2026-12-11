using DiskTemizleyici.Core;

namespace DiskTemizleyici.Tests;

public class CatalogTests
{
    /// <summary>Gerçek bilgisayara dokunmamak için bütün Windows klasörleri geçici klasörün içinde taklit edilir.</summary>
    internal static KnownFolders FakeFolders(TempDir dir) => new(
        Temp: Path.Combine(dir.Path, "Temp"),
        LocalAppData: Path.Combine(dir.Path, "Local"),
        RoamingAppData: Path.Combine(dir.Path, "Roaming"),
        UserProfile: Path.Combine(dir.Path, "User"),
        Windows: Path.Combine(dir.Path, "Windows"),
        ProgramData: Path.Combine(dir.Path, "ProgramData"),
        SystemDrive: Path.Combine(dir.Path, "Drive"),
        FixedDrives: [Path.Combine(dir.Path, "Drive")]);

    private static CleanupCategory Find(IEnumerable<CleanupCategory> list, string id) => list.Single(c => c.Id == id);

    [Fact]
    public void Missing_suggestion_roots_are_hidden()
    {
        using var dir = new TempDir();
        dir.Dir(@"Local\npm-cache");

        var suggestions = CategoryCatalog.Build(FakeFolders(dir))
            .Where(c => c.Section == CleanupSection.Suggestion)
            .Select(c => c.Id)
            .ToList();

        Assert.Equal(["npm", "hibernation"], suggestions);
    }

    [Fact]
    public void Junk_defaults()
    {
        using var dir = new TempDir();
        dir.Dir("Temp");
        dir.Dir(@"Windows\Prefetch");

        var list = CategoryCatalog.Build(FakeFolders(dir));

        var userTemp = Find(list, "user-temp");
        Assert.Equal(CleanupSection.Junk, userTemp.Section);
        Assert.True(userTemp.IncludedByDefault);
        Assert.True(userTemp.UncheckRecentFiles);
        Assert.False(Find(list, "prefetch").IncludedByDefault);
        Assert.False(Find(list, "recycle-bin").IncludedByDefault);
        Assert.Equal(CategoryKind.RecycleBin, Find(list, "recycle-bin").Kind);
        Assert.DoesNotContain(list, c => c.Id == "windows-temp"); // klasörü yok
    }

    [Fact]
    public void Chrome_profiles_are_discovered()
    {
        using var dir = new TempDir();
        string userData = dir.Dir(@"Local\Google\Chrome\User Data");
        dir.Dir(@"Local\Google\Chrome\User Data\Default\Cache");
        dir.Dir(@"Local\Google\Chrome\User Data\Profile 2\Code Cache");
        dir.Dir(@"Local\Google\Chrome\User Data\Profile 2\Cookies");
        dir.Dir(@"Local\Google\Chrome\User Data\System Profile\Cache");

        var roots = Find(CategoryCatalog.Build(FakeFolders(dir)), "chrome").Roots.Select(r => r.Path).ToList();

        Assert.Equal(
            [Path.Combine(userData, @"Default\Cache"), Path.Combine(userData, @"Profile 2\Code Cache")],
            roots.Order(StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public void Hardlinked_caches_are_not_offered()
    {
        using var dir = new TempDir();
        string pnpm = dir.Dir(@"Local\pnpm\store");
        string conda = dir.Dir(@"User\anaconda3\pkgs");

        var allRoots = CategoryCatalog.Build(FakeFolders(dir)).SelectMany(c => c.Roots).Select(r => r.Path);

        Assert.DoesNotContain(allRoots, r => r.StartsWith(pnpm, StringComparison.OrdinalIgnoreCase)
            || r.StartsWith(conda, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void All_texts_present_in_both_languages()
    {
        using var dir = new TempDir();
        foreach (string folder in AllRootFolders)
        {
            dir.Dir(folder);
        }

        foreach (var language in new[] { AppLanguage.Turkish, AppLanguage.English })
        {
            using var _ = Lang.Use(language);
            var list = CategoryCatalog.Build(FakeFolders(dir));
            Assert.True(list.Count >= 20, $"{language}: {list.Count} kategori");
            foreach (var c in list)
            {
                Assert.False(string.IsNullOrWhiteSpace(c.Name), c.Id);
                Assert.False(string.IsNullOrWhiteSpace(c.WhatItDeletes), c.Id);
                Assert.False(string.IsNullOrWhiteSpace(c.WhatHappens), c.Id);
                Assert.Contains("{0}", c.SavingsTemplate);
                Assert.NotEmpty(c.Roots);
            }
        }

        using (Lang.Use(AppLanguage.English))
        {
            Assert.Equal("Prefetch", Find(CategoryCatalog.Build(FakeFolders(dir)), "prefetch").Name);
        }
    }

    /// <summary>Her kategorinin en az bir kökünü oluşturmak için.</summary>
    private static readonly string[] AllRootFolders =
    [
        "Temp", @"Windows\Temp", @"Local\CrashDumps", @"ProgramData\Microsoft\Windows\WER\ReportArchive",
        @"Local\Microsoft\Windows\Explorer", @"Windows\Prefetch", @"Local\pip\Cache", @"Local\npm-cache",
        @"Local\Yarn\Cache", @"User\.nuget\packages", @"User\.gradle\caches", @"User\.m2\repository",
        @"User\.cargo\registry\cache", @"User\go\pkg\mod", @"Local\Google\Chrome\User Data\Default\Cache",
        @"Local\Microsoft\Edge\User Data\Default\Cache", @"Local\BraveSoftware\Brave-Browser\User Data\Default\Cache",
        @"Local\Opera Software\Opera Stable\Cache", @"Local\Mozilla\Firefox\Profiles\abc.default\cache2",
        @"Windows\SoftwareDistribution\Download",
        @"Windows\ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache",
    ];
}
