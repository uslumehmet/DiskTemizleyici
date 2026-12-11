using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DiskTemizleyici.Core;

/// <summary>Uygulama kapanıp açıldığında hatırlanan seçimler.</summary>
public sealed class AppSettings
{
    /// <summary>Büyük Dosyalar sekmesinde seçilebilen adetler.</summary>
    public static readonly IReadOnlyList<int> BigFileCounts = [100, 500, 1000];

    /// <summary>Arayüz dili; boşsa Windows'un diline göre seçilir.</summary>
    public AppLanguage? Language { get; set; }

    /// <summary>Büyük Dosyalar sekmesinde listelenecek dosya sayısı.</summary>
    public int BigFileCount { get; set; } = 100;

    /// <summary>Büyük Dosyalar sekmesinde en son taranan klasör; boşsa sistem sürücüsü.</summary>
    public string BigFileRoot { get; set; } = "";

    public void Normalize()
    {
        if (!BigFileCounts.Contains(BigFileCount))
        {
            BigFileCount = 100;
        }

        BigFileRoot = BigFileRoot?.Trim() ?? "";
        if (Language is { } language && !Enum.IsDefined(language))
        {
            Language = null;
        }
    }
}

/// <summary>Ayarları %APPDATA%\DiskTemizleyici\settings.json dosyasında saklar.</summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _path;

    public SettingsStore()
        : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DiskTemizleyici", "settings.json"))
    {
    }

    public SettingsStore(string path) => _path = path;

    /// <summary>Kayıtlı ayarları okur; dosya yoksa ya da bozuksa null döner.</summary>
    public AppSettings? Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return null;
            }

            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path), JsonOptions);
            settings?.Normalize();
            return settings;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>Önce geçici dosyaya yazıp sonra taşır; yarım kalmış dosya oluşmaz.</summary>
    public void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            string tempPath = _path + ".tmp";
            File.WriteAllText(tempPath, JsonSerializer.Serialize(settings, JsonOptions));
            File.Move(tempPath, _path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Kaydedilemezse yalnızca seçimler bir sonraki açılışa taşınmaz.
        }
    }
}
