using DiskTemizleyici.Core;

namespace DiskTemizleyici.Tests;

public class LeftoverTests
{
    private static readonly DateTime Now = new(2026, 12, 14, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Old = Now.AddDays(-200);
    private const int MB = 1_048_576;
    private static readonly InstalledSoftware Nothing = new([], []);

    private static string In(TempDir dir, string relative) => Path.Combine(dir.Path, relative);

    private static LeftoverPlaces Places(TempDir dir) => new(
        [In(dir, "Local"), In(dir, "ProgramData"), In(dir, "PF")],
        [In(dir, "LocalLow")],
        [In(dir, @"PF\Steam\steamapps\common")]);

    private static IReadOnlyList<LeftoverGroup> Find(TempDir dir, InstalledSoftware installed) =>
        LeftoverFinder.Find(Places(dir), installed, Now, null, default);

    [Fact]
    public void Uninstalled_game_is_found_and_grouped_across_places()
    {
        using var dir = new TempDir();
        dir.File(@"Local\HogwartsLegacy\Saved\Crashes\c.dmp", 2 * MB, Old);
        dir.File(@"ProgramData\Hogwarts Legacy\cache.bin", 3 * MB, Old);

        var groups = Find(dir, new InstalledSoftware(["Google Chrome"], []));

        var group = Assert.Single(groups);
        Assert.Equal("Hogwarts Legacy", group.Name);
        Assert.Equal("hogwartslegacy", group.Key);
        Assert.Equal(2, group.Folders.Count);
        Assert.Equal(5 * MB, group.Size);
        Assert.Equal(Old, group.LastUsedUtc);
    }

    [Fact]
    public void Installed_programs_are_not_listed()
    {
        using var dir = new TempDir();
        dir.File(@"Local\Google\x", 2 * MB, Old);
        dir.File(@"PF\Gameforge4d\x", 2 * MB, Old);
        dir.File(@"Local\Tool\x", 2 * MB, Old);
        var installed = new InstalledSoftware(["Google Chrome", "Gameforge"], [In(dir, @"Local\Tool\bin")]);

        Assert.Empty(Find(dir, installed));
    }

    [Fact]
    public void Too_broad_installed_paths_are_ignored()
    {
        using var dir = new TempDir();
        dir.File(@"PF\OldGame\x", 2 * MB, Old);

        var groups = Find(dir, new InstalledSoftware([], [In(dir, "PF"), dir.Path]));

        Assert.Equal("OldGame", Assert.Single(groups).Name);
    }

    [Fact]
    public void Excluded_and_odd_names_are_skipped()
    {
        using var dir = new TempDir();
        foreach (string name in new[] { "Microsoft", "NVIDIA Corporation", "Packages", "{0D9E3B4F-0000-4000-8000-000000000001}", ".cache", "DiskTemizleyici", "pip", "Hyper-V", "npm", "ms-playwright", "ms-playwright-go" })
        {
            dir.File($@"Local\{name}\x", 2 * MB, Old);
        }

        Assert.Empty(Find(dir, Nothing));
    }

    [Fact]
    public void Recent_and_small_folders_are_hidden()
    {
        using var dir = new TempDir();
        dir.File(@"Local\Fresh\x", 2 * MB, Now.AddDays(-10));
        dir.File(@"Local\Tiny\x", MB / 2, Old);
        dir.File(@"Local\Stale\x", 2 * MB, Now.AddDays(-40));

        Assert.Equal(["Stale"], Find(dir, Nothing).Select(g => g.Name));
    }

    [Fact]
    public void Junction_candidates_are_skipped()
    {
        using var dir = new TempDir();
        dir.File(@"elsewhere\x", 2 * MB, Old);
        dir.Dir("Local");
        TempDir.Junction(In(dir, @"Local\Link"), In(dir, "elsewhere"));

        Assert.Empty(Find(dir, Nothing));
    }

    [Fact]
    public void LocalLow_uses_company_and_game()
    {
        using var dir = new TempDir();
        dir.File(@"LocalLow\Colossal Order\Cities Skylines\x", 2 * MB, Old);

        Assert.Equal("Cities Skylines (Colossal Order)", Assert.Single(Find(dir, Nothing)).Name);
        Assert.Empty(Find(dir, new InstalledSoftware(["Colossal Order"], [])));
    }

    [Fact]
    public void Nested_candidates_are_counted_once()
    {
        using var dir = new TempDir();
        dir.File(@"PF\Steam\steamapps\common\OldGame\x", 2 * MB, Old);
        dir.File(@"PF\Steam\steam.dll", 2 * MB, Old);

        var groups = Find(dir, Nothing);

        var group = Assert.Single(groups);
        Assert.Equal(4 * MB, group.Size);
        var paths = groups.SelectMany(g => g.Folders).Select(f => f.Candidate.Path).ToList();
        Assert.DoesNotContain(paths, p => paths.Any(other => other != p && PathGuard.IsInside(p, other)));
    }

    [Fact]
    public void Steam_common_leftover_gets_steam_note()
    {
        using var dir = new TempDir();
        dir.File(@"PF\Steam\steamapps\common\OldGame\x", 2 * MB, Old);

        var group = Assert.Single(Find(dir, new InstalledSoftware(["Steam"], [])));

        using (Lang.Use(AppLanguage.Turkish))
        {
            Assert.Contains("Steam bu oyunu kurulu saymıyor", group.ToCategory().WhatHappens);
        }
    }

    [Fact]
    public void Missing_places_return_nothing()
    {
        var places = new LeftoverPlaces([@"Z:\yok\Local"], [@"Z:\yok\LocalLow"], [@"Z:\yok\common"]);
        Assert.Empty(LeftoverFinder.Find(places, Nothing, Now, null, default));
    }

    [Fact]
    public void Measure_returns_null_for_vanished_folder()
    {
        using var dir = new TempDir();
        Assert.Null(LeftoverFinder.Measure(new LeftoverCandidate(In(dir, "yok"), "yok", "yok", false), Now, default));
    }

    [Fact]
    public void Group_texts()
    {
        using var dir = new TempDir();
        dir.File(@"Local\HogwartsLegacy\Saved\SaveGames\s.sav", 2 * MB, Old);
        dir.File(@"Local\HogwartsLegacy\Binaries\game.exe", 2 * MB, Old);
        var group = Assert.Single(Find(dir, Nothing));

        using (Lang.Use(AppLanguage.Turkish))
        {
            var category = group.ToCategory();
            Assert.Equal("leftover:hogwartslegacy", category.Id);
            Assert.Equal(CleanupSection.Leftover, category.Section);
            Assert.Equal(CategoryKind.Leftover, category.Kind);
            Assert.False(category.IncludedByDefault);
            Assert.Contains(In(dir, @"Local\HogwartsLegacy"), category.WhatItDeletes);
            Assert.Contains("İçinde oyun kayıtları var", category.WhatHappens);
            Assert.Contains("Bu klasörde program dosyaları var", category.WhatHappens);
            Assert.StartsWith("Son kullanım: ", category.Savings(0));
        }

        using (Lang.Use(AppLanguage.English))
        {
            Assert.StartsWith("These folders appear", group.ToCategory().WhatHappens);
        }

        Assert.Equal(2, group.ToScan().Files.Count);
    }
}
