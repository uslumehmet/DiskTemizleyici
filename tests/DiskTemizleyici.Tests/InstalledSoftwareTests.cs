using DiskTemizleyici.Core;

namespace DiskTemizleyici.Tests;

public class InstalledSoftwareTests
{
    [Fact]
    public void Normalize_keeps_letters_and_digits() =>
        Assert.Equal("hogwartslegacy", InstalledSoftware.Normalize("Hogwarts Legacy™"));

    [Theory]
    [InlineData("Google", true)]          // kurulu "Google Chrome" içinde geçiyor
    [InlineData("Gameforge4d", true)]     // kurulu yayıncı "Gameforge"u içeriyor
    [InlineData("Hogwarts Legacy", false)]
    [InlineData("Go", false)]             // 3 karakterden kısa ad eşleşmeye katılmaz
    public void Name_matching(string folder, bool expected)
    {
        var installed = new InstalledSoftware(["Google Chrome", "Gameforge", "Go"], []);
        Assert.Equal(expected, installed.MatchesName(folder));
    }

    [Theory]
    [InlineData("Arduino15", true)]       // kurulu "Arduino IDE 2.3.8"in kart paketleri klasörü
    [InlineData("arduino-cli", true)]
    [InlineData("TheGame", false)]        // "The Document Foundation"ın ilk kelimesi 4 harften kısa
    [InlineData("Hogwarts Legacy", false)]
    public void First_word_matching(string folder, bool expected)
    {
        var installed = new InstalledSoftware(["Arduino IDE 2.3.8", "The Document Foundation"], []);
        Assert.Equal(expected, installed.MatchesName(folder));
    }

    [Fact]
    public void Short_installed_names_are_dropped()
    {
        var installed = new InstalledSoftware(["Go", "7z"], []);
        Assert.Empty(installed.Names);
        Assert.False(installed.MatchesName("GoodGame"));
    }

    [Fact]
    public void Path_matching_works_both_ways()
    {
        var installed = new InstalledSoftware([], [@"C:\Users\u\AppData\Local\Tool\bin", @"D:\Games\Big"]);
        Assert.True(installed.MatchesPath(@"C:\Users\u\AppData\Local\Tool"));
        Assert.True(installed.MatchesPath(@"D:\Games\Big\Sub"));
        Assert.False(installed.MatchesPath(@"C:\Users\u\AppData\Local\Other"));
    }

    [Fact]
    public void Paths_above_places_are_dropped()
    {
        var installed = new InstalledSoftware(["X App"], [@"C:\Program Files", @"C:\", @"C:\Program Files\Real"])
            .WithoutPathsAbove([@"C:\Program Files", @"C:\ProgramData"]);
        Assert.Equal([@"C:\Program Files\Real"], installed.Paths);
        Assert.Contains("xapp", installed.Names);
    }

    [Theory]
    [InlineData("\"C:\\Games\\X\\unins000.exe\" /SILENT", @"C:\Games\X")]
    [InlineData(@"C:\Program Files\Y\y.exe,0", @"C:\Program Files\Y")]
    [InlineData("\"C:\\A\\b.exe\"", @"C:\A")]
    [InlineData("MsiExec.exe /X{12345678-1234-1234-1234-123456789012}", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Exe_folder_from_command_line(string? command, string? expected) =>
        Assert.Equal(expected, InstalledSoftware.ExeFolder(command));
}
