using System.Text.Json;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace CicadaVpnSwitcher;

internal sealed class AppSettings
{
    public int KeyCode { get; set; } = (int)Keys.F1;
    public HotkeyModifiers Modifiers { get; set; } = HotkeyModifiers.None;
    public string AmneziaPath { get; set; } = AmneziaController.FindExecutable() ?? "";
    public int ConnectionIndex { get; set; }
    public bool StartWithWindows { get; set; } = true;
    public bool ShowNotifications { get; set; } = true;
    public bool SetupCompleted { get; set; }

    public static string SettingsDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppInfo.Name);

    public static string SettingsPath => Path.Combine(SettingsDirectory, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsPath), JsonOptions())
                       ?? new AppSettings();
            }
        }
        catch
        {
            // A damaged settings file must not prevent the tray utility from starting.
        }

        return new AppSettings();
    }

    public void Save()
    {
        Directory.CreateDirectory(SettingsDirectory);
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(this, JsonOptions()));
        ApplyAutostart();
    }

    public void ApplyAutostart()
    {
        Exception? registryError = null;
        try
        {
            using RegistryKey currentUser = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);
            using RegistryKey key = currentUser.CreateSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Run");

            if (StartWithWindows)
            {
                key.SetValue(AppInfo.Name, $"\"{Application.ExecutablePath}\" --background");
            }
            else
            {
                key.DeleteValue(AppInfo.Name, false);
            }
        }
        catch (Exception ex)
        {
            registryError = ex;
        }

        try
        {
            StartupShortcut.SetEnabled(StartWithWindows, Application.ExecutablePath);
        }
        catch when (registryError is null)
        {
            // The registry Run value succeeded, so autostart is still configured.
        }
        catch (Exception shortcutError)
        {
            throw new AggregateException(
                "Не удалось настроить автозапуск ни через реестр, ни через папку Startup.",
                registryError!,
                shortcutError);
        }
    }

    private static JsonSerializerOptions JsonOptions() => new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };
}

internal static class StartupShortcut
{
    private static string ShortcutPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Startup),
        $"{AppInfo.Name}.lnk");

    public static void SetEnabled(bool enabled, string executablePath)
    {
        if (!enabled)
        {
            if (File.Exists(ShortcutPath)) File.Delete(ShortcutPath);
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(ShortcutPath)!);
        Type shellType = Type.GetTypeFromProgID("WScript.Shell")
                         ?? throw new InvalidOperationException("WScript.Shell недоступен.");
        object shell = Activator.CreateInstance(shellType)
                       ?? throw new InvalidOperationException("Не удалось создать WScript.Shell.");
        object? shortcut = null;

        try
        {
            shortcut = shellType.InvokeMember(
                "CreateShortcut",
                System.Reflection.BindingFlags.InvokeMethod,
                null,
                shell,
                [ShortcutPath]);

            Type shortcutType = shortcut!.GetType();
            shortcutType.InvokeMember(
                "TargetPath",
                System.Reflection.BindingFlags.SetProperty,
                null,
                shortcut,
                [executablePath]);
            shortcutType.InvokeMember(
                "Arguments",
                System.Reflection.BindingFlags.SetProperty,
                null,
                shortcut,
                ["--background"]);
            shortcutType.InvokeMember(
                "WorkingDirectory",
                System.Reflection.BindingFlags.SetProperty,
                null,
                shortcut,
                [Path.GetDirectoryName(executablePath)!]);
            shortcutType.InvokeMember(
                "IconLocation",
                System.Reflection.BindingFlags.SetProperty,
                null,
                shortcut,
                [$"{executablePath},0"]);
            shortcutType.InvokeMember(
                "Save",
                System.Reflection.BindingFlags.InvokeMethod,
                null,
                shortcut,
                null);
        }
        finally
        {
            if (shortcut is not null && Marshal.IsComObject(shortcut))
                Marshal.FinalReleaseComObject(shortcut);
            if (Marshal.IsComObject(shell))
                Marshal.FinalReleaseComObject(shell);
        }
    }
}
