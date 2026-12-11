using DiskTemizleyici.Core;

namespace DiskTemizleyici.Tests;

public class TextTests
{
    [Fact]
    public void SizeText_formats_tr_and_en()
    {
        using (Lang.Use(AppLanguage.Turkish))
        {
            Assert.Equal("1,5 KB", SizeText.Format(1536));
            Assert.Equal("512 B", SizeText.Format(512));
        }

        using (Lang.Use(AppLanguage.English))
        {
            Assert.Equal("1.5 KB", SizeText.Format(1536));
        }
    }

    [Fact]
    public void Settings_roundtrip_and_normalize()
    {
        using var dir = new TempDir();
        var store = new SettingsStore(Path.Combine(dir.Path, "settings.json"));
        Assert.Null(store.Load());

        store.Save(new AppSettings { Language = AppLanguage.English, BigFileCount = 500, BigFileRoot = @"D:\" });
        var loaded = store.Load()!;
        Assert.Equal(AppLanguage.English, loaded.Language);
        Assert.Equal(500, loaded.BigFileCount);
        Assert.Equal(@"D:\", loaded.BigFileRoot);

        var odd = new AppSettings { BigFileCount = 7 };
        odd.Normalize();
        Assert.Equal(100, odd.BigFileCount);

        File.WriteAllText(Path.Combine(dir.Path, "settings.json"), "{ bozuk");
        Assert.Null(store.Load());
    }
}
