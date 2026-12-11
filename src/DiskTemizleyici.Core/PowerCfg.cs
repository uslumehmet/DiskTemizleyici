namespace DiskTemizleyici.Core;

/// <summary>Hazırda bekletmeyi açıp kapatan Windows komutu (powercfg.exe).</summary>
public static class PowerCfg
{
    /// <summary>"/h off" hiberfil.sys dosyasını siler ve Hızlı Başlatma'yı da kapatır; "/h on" geri açar.</summary>
    public static string Arguments(bool enableHibernation) => enableHibernation ? "/h on" : "/h off";
}
