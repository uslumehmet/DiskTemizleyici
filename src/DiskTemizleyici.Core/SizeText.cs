using System.Globalization;

namespace DiskTemizleyici.Core;

/// <summary>Bayt sayısını okunur hâle getirir: "512 B", "1,5 MB" (İngilizcede "1.5 MB").</summary>
public static class SizeText
{
    private static readonly string[] Units = ["B", "KB", "MB", "GB", "TB"];

    public static string Format(long bytes)
    {
        var culture = CultureInfo.GetCultureInfo(Lang.IsEnglish ? "en-US" : "tr-TR");
        if (bytes < 1024)
        {
            return bytes.ToString(culture) + " B";
        }

        double value = bytes;
        int unit = 0;
        while (value >= 1024 && unit < Units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        string format = value >= 100 ? "0" : "0.#";
        return value.ToString(format, culture) + " " + Units[unit];
    }

    /// <summary>Sayıyı binlik ayraçla yazar: "12.345" / "12,345".</summary>
    public static string Count(int value) =>
        value.ToString("N0", CultureInfo.GetCultureInfo(Lang.IsEnglish ? "en-US" : "tr-TR"));
}
