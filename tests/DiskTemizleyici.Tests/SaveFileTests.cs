using DiskTemizleyici.Core;

namespace DiskTemizleyici.Tests;

public class SaveFileTests
{
    private const string Root = @"C:\Users\u\AppData\Local\HogwartsLegacy";

    [Theory]
    [InlineData(@"Saved\SaveGames\123\HL-00-00.sav", true)]
    [InlineData(@"Saved\SaveGames\123\settings.dat", true)]
    [InlineData(@"Saved\Crashes\c1\minidump.dmp", false)]
    [InlineData(@"Saved\Config\Engine.ini", false)]
    [InlineData(@"profile\slot1.sav", true)]
    [InlineData(@"SAVES\a.bin", true)]
    public void Save_rule(string relative, bool expected) =>
        Assert.Equal(expected, SaveFiles.IsSave(Path.Combine(Root, relative), Root));

    [Fact]
    public void Everything_under_my_games_is_a_save() =>
        Assert.True(SaveFiles.IsSave(@"C:\Users\u\Documents\My Games\Witcher\user.settings", @"C:\Users\u\Documents\My Games\Witcher"));

    [Fact]
    public void Everything_in_a_unity_game_folder_is_a_save() =>
        Assert.True(SaveFiles.IsSave(@"C:\Users\u\AppData\LocalLow\Team Cherry\Hollow Knight\user1.dat", @"C:\Users\u\AppData\LocalLow\Team Cherry\Hollow Knight"));

    [Fact]
    public void SavedGames_without_space_is_a_save_folder() =>
        Assert.True(SaveFiles.IsSave(Path.Combine(Root, @"SNAppData\SavedGames\slot0000\gameinfo.json"), Root));

    [Fact]
    public void Leftover_saves_start_unmarked_and_group_unticked()
    {
        using var dir = new TempDir();
        string root = dir.Dir("Game");
        string save = dir.File(@"Game\Saved\SaveGames\s.sav", 10);
        string crash = dir.File(@"Game\Saved\Crashes\c.dmp", 10);
        var category = ScannerTests.Category(CategoryKind.Leftover, false, new CategoryRoot(root)) with
        {
            Section = CleanupSection.Leftover,
            IncludedByDefault = false,
        };

        var state = new CategoryState(CategoryScanner.Scan(category), DateTime.UtcNow);

        Assert.False(state.Included);
        Assert.DoesNotContain(save, state.Marked);
        Assert.Contains(crash, state.Marked);
    }
}
