namespace DiskTemizleyici.Core;

/// <summary>
/// Temizlik kategorilerinin dayandığı Windows klasörleri. Testlerde bunların yerine geçici klasörler verilir,
/// böylece testler gerçek bilgisayardaki dosyalara hiç dokunmaz.
/// </summary>
public sealed record KnownFolders(
    string Temp,
    string LocalAppData,
    string RoamingAppData,
    string UserProfile,
    string Windows,
    string ProgramData,
    string SystemDrive,
    IReadOnlyList<string> FixedDrives,
    string? UserSid = null)
{
    /// <summary>Bu bilgisayarın gerçek klasörleri.</summary>
    public static KnownFolders FromEnvironment()
    {
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string systemDrive = Path.GetPathRoot(windows) ?? @"C:\";
        var fixedDrives = DriveInfo.GetDrives()
            .Where(d => d.DriveType == DriveType.Fixed && d.IsReady)
            .Select(d => d.RootDirectory.FullName)
            .ToList();

        return new KnownFolders(
            Temp: Path.GetTempPath().TrimEnd('\\'),
            LocalAppData: Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            RoamingAppData: Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            UserProfile: Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Windows: windows,
            ProgramData: Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            SystemDrive: systemDrive,
            FixedDrives: fixedDrives,
            UserSid: OperatingSystem.IsWindows() ? System.Security.Principal.WindowsIdentity.GetCurrent().User?.Value : null);
    }
}
