using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace CicadaVpnSwitcher;

internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly NotifyIcon _trayIcon;
    private readonly ToolStripMenuItem _statusItem;
    private readonly ToolStripMenuItem _toggleItem;
    private readonly ToolStripMenuItem _autostartItem;
    private readonly System.Windows.Forms.Timer _statusTimer;
    private readonly HotkeyManager _hotkey = new();
    private readonly AmneziaController _controller = new();
    private readonly SemaphoreSlim _toggleLock = new(1, 1);
    private AppSettings _settings;
    private MainForm? _settingsForm;
    private VpnState _state = VpnState.Unknown;
    private readonly Icon _baseIcon;
    private Icon? _statusIcon;

    public TrayApplicationContext(bool firstRun)
    {
        _settings = AppSettings.Load();
        try
        {
            _settings.ApplyAutostart();
        }
        catch
        {
            // Keep the tray utility usable; the user can retry from Settings.
        }
        _baseIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Shield;

        _statusItem = new ToolStripMenuItem("Состояние: проверка…") { Enabled = false };
        _toggleItem = new ToolStripMenuItem("Переключить VPN");
        _toggleItem.Click += async (_, _) => await ToggleAsync();

        var settingsItem = new ToolStripMenuItem("Настройки…");
        settingsItem.Click += (_, _) => ShowSettings(false);

        _autostartItem = new ToolStripMenuItem("Запускать с Windows")
        {
            CheckOnClick = true,
            Checked = _settings.StartWithWindows
        };
        _autostartItem.CheckedChanged += (_, _) =>
        {
            _settings.StartWithWindows = _autostartItem.Checked;
            _settings.Save();
        };

        var exitItem = new ToolStripMenuItem("Закрыть программу");
        exitItem.Click += (_, _) => ExitApplication();

        var menu = new ContextMenuStrip();
        menu.Items.AddRange(
        [
            _statusItem,
            _toggleItem,
            new ToolStripSeparator(),
            settingsItem,
            _autostartItem,
            new ToolStripSeparator(),
            exitItem
        ]);

        _trayIcon = new NotifyIcon
        {
            Icon = _baseIcon,
            Text = AppInfo.Name,
            ContextMenuStrip = menu,
            Visible = true
        };
        _trayIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) ShowSettings(false);
        };

        _hotkey.Pressed += async (_, _) => await ToggleAsync();
        _hotkey.SettingsRequested += (_, _) => ShowSettings(false);

        _statusTimer = new System.Windows.Forms.Timer { Interval = 10_000 };
        _statusTimer.Tick += async (_, _) => await RefreshStatusAsync();
        _statusTimer.Start();

        if (firstRun || !_settings.SetupCompleted)
        {
            ShowSettings(true);
        }
        else
        {
            TryRegisterHotkey(showError: true);
            _ = RefreshStatusAsync();
        }
    }

    private void ShowSettings(bool firstRun)
    {
        if (_settingsForm is { IsDisposed: false })
        {
            if (_settingsForm.WindowState == FormWindowState.Minimized)
                _settingsForm.WindowState = FormWindowState.Normal;
            _settingsForm.Show();
            _settingsForm.Activate();
            _settingsForm.BringToFront();
            return;
        }

        // Release the current global shortcut while recording a replacement.
        // Otherwise pressing the old key (for example F1) would toggle the VPN
        // instead of reaching the settings window.
        _hotkey.Unregister();

        _settingsForm = new MainForm(_settings, firstRun);
        _settingsForm.SettingsSaved += (_, updated) =>
        {
            _settings = updated;
            _settings.Save();
            _autostartItem.Checked = _settings.StartWithWindows;
            TryRegisterHotkey(showError: true);
            ShowBalloon(
                "Настройки сохранены",
                $"Переключение VPN: {HotkeyFormatter.Format((Keys)_settings.KeyCode, _settings.Modifiers)}",
                ToolTipIcon.Info);
        };
        _settingsForm.FormClosed += (_, _) =>
        {
            if (!_settings.SetupCompleted)
            {
                ExitApplication();
            }
            else
            {
                TryRegisterHotkey(showError: false);
            }
            _settingsForm = null;
        };
        _settingsForm.Show();
        _settingsForm.WindowState = FormWindowState.Normal;
        _settingsForm.Activate();
        _settingsForm.BringToFront();
        _settingsForm.TopMost = true;
        _settingsForm.TopMost = false;
    }

    private void TryRegisterHotkey(bool showError)
    {
        try
        {
            _hotkey.Register((Keys)_settings.KeyCode, _settings.Modifiers);
        }
        catch (Exception ex)
        {
            if (showError)
            {
                MessageBox.Show(
                    ex.Message + "\n\nВыберите другую комбинацию в настройках.",
                    AppInfo.Name,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                ShowSettings(false);
            }
        }
    }

    private async Task ToggleAsync()
    {
        if (!await _toggleLock.WaitAsync(0))
        {
            ShowBalloon("Подождите", "Предыдущее переключение VPN ещё выполняется.", ToolTipIcon.Info);
            return;
        }

        try
        {
            bool? connected = await _controller.IsConnectedAsync();
            if (connected == true)
            {
                SetState(VpnState.Disconnecting);
                ShowBalloon("AmneziaVPN", "Отключаю VPN…", ToolTipIcon.Info);
                await _controller.DisconnectAsync();
                bool disconnected = await WaitForStateAsync(false, TimeSpan.FromSeconds(12));
                SetState(disconnected ? VpnState.Disconnected : VpnState.Unknown);
                ShowBalloon(
                    "AmneziaVPN",
                    disconnected ? "VPN отключён." : "Команда отключения отправлена. Проверьте состояние AmneziaVPN.",
                    disconnected ? ToolTipIcon.Info : ToolTipIcon.Warning);
            }
            else
            {
                SetState(VpnState.Connecting);
                ShowBalloon("AmneziaVPN", "Подключаю VPN…", ToolTipIcon.Info);
                await _controller.ConnectAsync(_settings.AmneziaPath, _settings.ConnectionIndex);
                bool connectedNow = await WaitForStateAsync(true, TimeSpan.FromSeconds(35));
                bool windowHidden = !connectedNow ||
                    await _controller.HideMainWindowAsync(_settings.AmneziaPath);
                SetState(connectedNow ? VpnState.Connected : VpnState.Unknown);
                ShowBalloon(
                    "AmneziaVPN",
                    connectedNow
                        ? windowHidden
                            ? "VPN подключён. Окно AmneziaVPN закрыто."
                            : "VPN подключён, но окно AmneziaVPN не удалось закрыть."
                        : "AmneziaVPN запущена, но подключение ещё не подтверждено.",
                    connectedNow && windowHidden ? ToolTipIcon.Info : ToolTipIcon.Warning);
            }
        }
        catch (Exception ex)
        {
            SetState(VpnState.Unknown);
            ShowBalloon("Ошибка переключения VPN", ex.Message, ToolTipIcon.Error);
        }
        finally
        {
            _toggleLock.Release();
        }
    }

    private async Task<bool> WaitForStateAsync(bool expectedConnected, TimeSpan timeout)
    {
        DateTime deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            await Task.Delay(750);
            bool? current = await _controller.IsConnectedAsync();
            if (current == expectedConnected) return true;
        }

        return false;
    }

    private async Task RefreshStatusAsync()
    {
        if (_toggleLock.CurrentCount == 0) return;
        bool? connected = await _controller.IsConnectedAsync();
        SetState(connected switch
        {
            true => VpnState.Connected,
            false => VpnState.Disconnected,
            null => VpnState.Unknown
        });
    }

    private void SetState(VpnState state)
    {
        _state = state;
        (_statusItem.Text, _toggleItem.Text) = state switch
        {
            VpnState.Connected => ("Состояние: VPN подключён", "Отключить VPN"),
            VpnState.Disconnected => ("Состояние: VPN отключён", "Подключить VPN"),
            VpnState.Connecting => ("Состояние: подключение…", "Подключение…"),
            VpnState.Disconnecting => ("Состояние: отключение…", "Отключение…"),
            _ => ("Состояние: не определено", "Переключить VPN")
        };

        _toggleItem.Enabled = state is not (VpnState.Connecting or VpnState.Disconnecting);
        _trayIcon.Text = state switch
        {
            VpnState.Connected => $"{AppInfo.Name} — VPN подключён",
            VpnState.Disconnected => $"{AppInfo.Name} — VPN отключён",
            _ => AppInfo.Name
        };

        _statusIcon?.Dispose();
        _statusIcon = CreateStatusIcon(
            _baseIcon,
            state == VpnState.Connected ? Color.LimeGreen :
            state == VpnState.Disconnected ? Color.OrangeRed :
            Color.Goldenrod);
        _trayIcon.Icon = _statusIcon;
    }

    private static Icon CreateStatusIcon(Icon source, Color statusColor)
    {
        using var bitmap = source.ToBitmap();
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        int diameter = Math.Max(5, bitmap.Width / 3);
        var rect = new Rectangle(bitmap.Width - diameter - 1, bitmap.Height - diameter - 1, diameter, diameter);
        using var dark = new SolidBrush(Color.FromArgb(20, 25, 32));
        graphics.FillEllipse(dark, Rectangle.Inflate(rect, 1, 1));
        using var brush = new SolidBrush(statusColor);
        graphics.FillEllipse(brush, rect);
        IntPtr handle = bitmap.GetHicon();
        try
        {
            return (Icon)Icon.FromHandle(handle).Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);

    private void ShowBalloon(string title, string message, ToolTipIcon icon)
    {
        if (!_settings.ShowNotifications) return;
        _trayIcon.BalloonTipTitle = title;
        _trayIcon.BalloonTipText = message;
        _trayIcon.BalloonTipIcon = icon;
        _trayIcon.ShowBalloonTip(3500);
    }

    private void ExitApplication()
    {
        _statusTimer.Stop();
        _hotkey.Dispose();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _statusIcon?.Dispose();
        _baseIcon.Dispose();
        _toggleLock.Dispose();
        ExitThread();
    }
}
