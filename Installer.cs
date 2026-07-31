using System.Diagnostics;
using Microsoft.Win32;

namespace CicadaVpnSwitcher;

internal static class Installer
{
    private const string UninstallKey =
        @"Software\Microsoft\Windows\CurrentVersion\Uninstall\CICADA VPN Switcher";

    public static string InstallDirectory =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs",
            AppInfo.Name);

    public static string InstalledExecutable => Path.Combine(InstallDirectory, $"{AppInfo.Name}.exe");

    public static bool IsInstalledExecutable()
    {
        return string.Equals(
            Path.GetFullPath(Application.ExecutablePath),
            Path.GetFullPath(InstalledExecutable),
            StringComparison.OrdinalIgnoreCase);
    }

    public static void InstallInteractive()
    {
        bool isUpdate = File.Exists(InstalledExecutable);
        DialogResult answer = MessageBox.Show(
            isUpdate
                ? $"Обновить CICADA VPN Switcher до версии {AppInfo.Version}?\n\n" +
                  "Запущенная версия будет закрыта, настройки и выбранная горячая клавиша сохранятся."
                : "Установить CICADA VPN Switcher?\n\n" +
                  "Программа будет установлена только для текущего пользователя, добавлена в автозапуск Windows " +
                  "и откроет окно выбора горячей клавиши.",
            $"{(isUpdate ? "Обновление" : "Установка")} — {AppInfo.Name}",
            MessageBoxButtons.OKCancel,
            MessageBoxIcon.Question);

        if (answer != DialogResult.OK) return;

        try
        {
            Directory.CreateDirectory(InstallDirectory);
            StopInstalledInstance();
            File.Copy(Application.ExecutablePath, InstalledExecutable, true);

            EnsureRegistration();
            if (!isUpdate)
            {
                var initialSettings = AppSettings.Load();
                initialSettings.StartWithWindows = true;
                initialSettings.ApplyAutostart();
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = InstalledExecutable,
                Arguments = isUpdate ? "" : "--first-run",
                WorkingDirectory = InstallDirectory,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Не удалось установить программу:\n\n{ex.Message}",
                AppInfo.Name,
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private static void StopInstalledInstance()
    {
        string expectedPath = Path.GetFullPath(InstalledExecutable);
        string processName = Path.GetFileNameWithoutExtension(InstalledExecutable);

        foreach (Process process in Process.GetProcessesByName(processName))
        {
            try
            {
                if (process.Id == Environment.ProcessId)
                {
                    continue;
                }

                string? processPath = process.MainModule?.FileName;
                if (processPath is null ||
                    !string.Equals(
                        Path.GetFullPath(processPath),
                        expectedPath,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                process.Kill(false);
                if (!process.WaitForExit(5_000))
                {
                    throw new InvalidOperationException(
                        "Не удалось закрыть предыдущую версию CICADA VPN Switcher.");
                }
            }
            finally
            {
                process.Dispose();
            }
        }
    }

    public static void EnsureRegistration()
    {
        using RegistryKey currentUser = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);
        using RegistryKey uninstall = currentUser.CreateSubKey(UninstallKey);
        uninstall.SetValue("DisplayName", AppInfo.Name);
        uninstall.SetValue("DisplayVersion", AppInfo.Version);
        uninstall.SetValue("Publisher", "CICADA");
        uninstall.SetValue("DisplayIcon", InstalledExecutable);
        uninstall.SetValue("InstallLocation", InstallDirectory);
        uninstall.SetValue("UninstallString", $"\"{InstalledExecutable}\" --uninstall");
        uninstall.SetValue("NoModify", 1, RegistryValueKind.DWord);
        uninstall.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }

    public static void UninstallInteractive()
    {
        DialogResult answer = MessageBox.Show(
            "Удалить CICADA VPN Switcher и его настройки?",
            AppInfo.Name,
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);
        if (answer != DialogResult.Yes) return;

        try
        {
            using (RegistryKey run = Registry.CurrentUser.CreateSubKey(
                       @"Software\Microsoft\Windows\CurrentVersion\Run"))
            {
                run.DeleteValue(AppInfo.Name, false);
            }
            Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
            StartupShortcut.SetEnabled(false, Application.ExecutablePath);

            if (Directory.Exists(AppSettings.SettingsDirectory))
            {
                Directory.Delete(AppSettings.SettingsDirectory, true);
            }

            string expectedRoot = Path.GetFullPath(InstallDirectory)
                .TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string executable = Path.GetFullPath(Application.ExecutablePath);
            if (!executable.StartsWith(expectedRoot, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Отказано: программа запущена не из своей папки установки.");
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/d /c timeout /t 2 /nobreak >nul & del /f /q \"{executable}\" & rmdir \"{InstallDirectory}\"",
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Не удалось полностью удалить программу:\n\n{ex.Message}",
                AppInfo.Name,
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
}
