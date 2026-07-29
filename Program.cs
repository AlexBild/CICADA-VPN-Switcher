using System.Diagnostics;

namespace CicadaVpnSwitcher;

internal static class Program
{
    private const string MutexName = @"Local\CICADA_VPN_SWITCHER_4A71B2F4";

    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        if (args.Contains("--toggle", StringComparer.OrdinalIgnoreCase))
        {
            HotkeyManager.SignalRunningInstance();
            return;
        }

        if (args.Contains("--settings", StringComparer.OrdinalIgnoreCase))
        {
            HotkeyManager.SignalShowSettings();
            return;
        }

        if (args.Contains("--uninstall", StringComparer.OrdinalIgnoreCase))
        {
            Installer.UninstallInteractive();
            return;
        }

        if (!Installer.IsInstalledExecutable() &&
            !args.Contains("--portable", StringComparer.OrdinalIgnoreCase))
        {
            Installer.InstallInteractive();
            return;
        }

        try
        {
            Installer.EnsureRegistration();
        }
        catch
        {
            // The tray application can still run if Windows temporarily denies
            // maintenance of the Apps & Features registration.
        }

        using var mutex = new Mutex(true, MutexName, out bool isFirstInstance);
        if (!isFirstInstance)
        {
            HotkeyManager.SignalShowSettings();
            return;
        }

        bool firstRun = args.Contains("--first-run", StringComparer.OrdinalIgnoreCase);
        Application.Run(new TrayApplicationContext(firstRun));
    }
}

internal static class AppInfo
{
    public const string Name = "CICADA VPN Switcher";
    public const string Version = "1.0.0";
}
