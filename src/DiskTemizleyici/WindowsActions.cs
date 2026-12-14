using System.Diagnostics;
using DiskTemizleyici.Core;
using Microsoft.VisualBasic.FileIO;
using Microsoft.Win32;

namespace DiskTemizleyici;

/// <summary>Windows'a özgü işlemler: Geri Dönüşüm Kutusu, Dosya Gezgini, hazırda bekletme.</summary>
internal static class WindowsActions
{
    /// <summary>
    /// Dosyayı Geri Dönüşüm Kutusu'na gönderir; başarılıysa null, değilse hatanın açıklamasını döner.
    /// Windows'un kendi pencereleri açık bırakılır: dosya Geri Dönüşüm Kutusu'na sığmıyorsa Windows
    /// "kalıcı olarak silinsin mi?" diye sorar. Sessiz modda soru sorulmadan kalıcı silinirdi.
    /// </summary>
    public static string? SendToRecycleBin(string path)
    {
        // USB bellek ve ağ sürücülerinde Geri Dönüşüm Kutusu yoktur; Windows dosyayı kalıcı siler.
        if (!HasRecycleBin(path))
        {
            return Lang.T(
                "Bu sürücüde Geri Dönüşüm Kutusu yok, kalıcı silinmemesi için dokunulmadı.",
                "This drive has no Recycle Bin, so the file was left alone instead of being deleted permanently.");
        }

        try
        {
            FileSystem.DeleteFile(path, UIOption.AllDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
            return File.Exists(path) ? Lang.T("Dosya silinemedi.", "The file could not be deleted.") : null;
        }
        catch (OperationCanceledException)
        {
            return Lang.T("Vazgeçildi.", "Cancelled.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return ex.Message;
        }
    }

    /// <summary>
    /// Klasörü içindekilerle birlikte Geri Dönüşüm Kutusu'na gönderir; <see cref="SendToRecycleBin"/> ile aynı sözleşme.
    /// Klasör bir bağlantıysa dokunulmaz: Windows bağlantının gösterdiği klasörün içindekileri de gönderebilirdi.
    /// </summary>
    public static string? SendFolderToRecycleBin(string path)
    {
        if (!HasRecycleBin(path))
        {
            return Lang.T(
                "Bu sürücüde Geri Dönüşüm Kutusu yok, kalıcı silinmemesi için dokunulmadı.",
                "This drive has no Recycle Bin, so the folder was left alone instead of being deleted permanently.");
        }

        try
        {
            if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
            {
                return Lang.T("Güvenlik: klasör bir bağlantı, dokunulmadı.", "Safety: the folder is a link, so it was left alone.");
            }

            FileSystem.DeleteDirectory(path, UIOption.AllDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
            return Directory.Exists(path) ? Lang.T("Klasör silinemedi.", "The folder could not be deleted.") : null;
        }
        catch (OperationCanceledException)
        {
            return Lang.T("Vazgeçildi.", "Cancelled.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return ex.Message;
        }
    }

    private static bool HasRecycleBin(string path)
    {
        try
        {
            string? root = Path.GetPathRoot(path);
            return root is { Length: > 0 } && !root.StartsWith(@"\\", StringComparison.Ordinal) && new DriveInfo(root).DriveType == DriveType.Fixed;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Dosya Gezgini'ni açar ve dosyayı seçili gösterir.</summary>
    public static void ShowInExplorer(string path)
    {
        try
        {
            string argument = File.Exists(path) || Directory.Exists(path) ? $"/select,\"{path}\"" : $"\"{Path.GetDirectoryName(path)}\"";
            Process.Start(new ProcessStartInfo("explorer.exe", argument) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
        }
    }

    /// <summary>Hazırda bekletme açıksa true, kapalıysa false; bilinemiyorsa null.</summary>
    public static bool? IsHibernationEnabled()
    {
        int? enabled = null;
        int? enabledDefault = null;
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Power");
            enabled = key?.GetValue("HibernateEnabled") as int?;
            enabledDefault = key?.GetValue("HibernateEnabledDefault") as int?;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
        }

        return PowerCfg.IsHibernationOn(enabled, enabledDefault, HiberfilExists());
    }

    /// <summary>hiberfil.sys Windows tarafından kilitli tutulur; varlığı sürücü kökünün listesinden anlaşılır.</summary>
    private static bool HiberfilExists()
    {
        try
        {
            string root = KnownFolders.FromEnvironment().SystemDrive;
            var options = new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = true };
            return new DirectoryInfo(root).EnumerateFiles("hiberfil.sys", options).Any();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Hazırda bekletmeyi açar ya da kapatır; başarılıysa null, değilse hata metni döner.</summary>
    public static string? SetHibernation(bool enable)
    {
        try
        {
            var info = new ProcessStartInfo("powercfg.exe", PowerCfg.Arguments(enable))
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using var process = Process.Start(info)!;
            string output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode == 0)
            {
                return null;
            }

            return string.IsNullOrWhiteSpace(output) ? $"powercfg: {process.ExitCode}" : output.Trim();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return ex.Message;
        }
    }
}
