namespace DiskTemizleyici.Core;

/// <summary>Hazırda bekletmeyi açıp kapatan Windows komutu (powercfg.exe).</summary>
public static class PowerCfg
{
    /// <summary>"/h off" hiberfil.sys dosyasını siler ve Hızlı Başlatma'yı da kapatır; "/h on" geri açar.</summary>
    public static string Arguments(bool enableHibernation) => enableHibernation ? "/h on" : "/h off";

    /// <summary>
    /// Hazırda bekletme açık mı. Bazı bilgisayarlarda kayıt defterinde <c>HibernateEnabled</c> değeri hiç bulunmaz,
    /// yalnızca <c>HibernateEnabledDefault</c> olur. hiberfil.sys duruyorsa her durumda açık sayılır: yer kaplıyordur.
    /// </summary>
    /// <returns>Bilinemiyorsa null.</returns>
    public static bool? IsHibernationOn(int? hibernateEnabled, int? hibernateEnabledDefault, bool hiberfilExists)
    {
        if (hiberfilExists)
        {
            return true;
        }

        if ((hibernateEnabled ?? hibernateEnabledDefault) is { } value)
        {
            return value != 0;
        }

        return null;
    }
}
