using DiskTemizleyici.Core;

namespace DiskTemizleyici;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        var store = new SettingsStore();
        var settings = store.Load() ?? new AppSettings();
        Lang.Current = settings.Language ?? Lang.Detect();
        Application.Run(new MainForm(store, settings));
    }
}
