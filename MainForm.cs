using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace CicadaVpnSwitcher;

internal sealed class MainForm : Form
{
    private readonly TextBox _hotkeyBox = new();
    private readonly TextBox _pathBox = new();
    private readonly NumericUpDown _connectionIndex = new();
    private readonly CheckBox _autostart = new();
    private readonly CheckBox _notifications = new();
    private readonly Label _hint = new();
    private Keys _capturedKey;
    private HotkeyModifiers _capturedModifiers;
    private readonly AppSettings _settings;

    public event EventHandler<AppSettings>? SettingsSaved;

    public MainForm(AppSettings settings, bool firstRun)
    {
        _settings = settings;
        _capturedKey = (Keys)settings.KeyCode;
        _capturedModifiers = settings.Modifiers;

        Text = firstRun ? "Первичная настройка — CICADA VPN Switcher" : "CICADA VPN Switcher";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(600, 525);
        BackColor = Color.FromArgb(15, 23, 34);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10F);
        KeyPreview = true;

        BuildUi(firstRun);
        LoadValues();
    }

    private void BuildUi(bool firstRun)
    {
        var title = new Label
        {
            Text = "CICADA VPN Switcher",
            Font = new Font("Segoe UI Semibold", 22F, FontStyle.Bold),
            ForeColor = Color.FromArgb(25, 220, 230),
            AutoSize = true,
            Location = new Point(28, 20)
        };
        Controls.Add(title);

        var subtitle = new Label
        {
            Text = firstRun
                ? "Выберите горячую клавишу — после сохранения программа останется в трее."
                : "Настройка переключателя AmneziaVPN",
            ForeColor = Color.FromArgb(178, 193, 210),
            AutoSize = true,
            Location = new Point(31, 67)
        };
        Controls.Add(subtitle);

        AddLabel("Горячая клавиша", 31, 108);
        _hotkeyBox.SetBounds(31, 133, 365, 38);
        _hotkeyBox.ReadOnly = true;
        _hotkeyBox.BackColor = Color.FromArgb(26, 39, 55);
        _hotkeyBox.ForeColor = Color.White;
        _hotkeyBox.BorderStyle = BorderStyle.FixedSingle;
        _hotkeyBox.Font = new Font("Segoe UI Semibold", 13F);
        _hotkeyBox.TextAlign = HorizontalAlignment.Center;
        _hotkeyBox.TabStop = false;
        _hotkeyBox.MouseDown += (_, _) => BeginCapture();
        Controls.Add(_hotkeyBox);

        var captureButton = MakeButton("Изменить", 410, 132, 155, 40, true);
        captureButton.Click += (_, _) => BeginCapture();
        Controls.Add(captureButton);

        _hint.SetBounds(31, 177, 535, 36);
        _hint.ForeColor = Color.FromArgb(136, 153, 174);
        _hint.Text = "Можно назначить F1–F24 либо сочетание с Ctrl, Alt или Shift.";
        Controls.Add(_hint);

        AddLabel("Путь к AmneziaVPN.exe", 31, 222);
        _pathBox.SetBounds(31, 247, 446, 34);
        _pathBox.BackColor = Color.FromArgb(26, 39, 55);
        _pathBox.ForeColor = Color.White;
        _pathBox.BorderStyle = BorderStyle.FixedSingle;
        Controls.Add(_pathBox);

        var browse = MakeButton("Обзор…", 488, 246, 77, 36, false);
        browse.Click += BrowseClicked;
        Controls.Add(browse);

        AddLabel("Номер подключения AmneziaVPN (обычно 0)", 31, 302);
        _connectionIndex.SetBounds(31, 327, 100, 32);
        _connectionIndex.Minimum = 0;
        _connectionIndex.Maximum = 99;
        _connectionIndex.BackColor = Color.FromArgb(26, 39, 55);
        _connectionIndex.ForeColor = Color.White;
        Controls.Add(_connectionIndex);

        _autostart.Text = "Запускать вместе с Windows";
        _autostart.AutoSize = true;
        _autostart.Location = new Point(31, 382);
        Controls.Add(_autostart);

        _notifications.Text = "Показывать уведомления о состоянии VPN";
        _notifications.AutoSize = true;
        _notifications.Location = new Point(31, 414);
        Controls.Add(_notifications);

        var save = MakeButton("Сохранить", 322, 466, 116, 42, true);
        save.Click += SaveClicked;
        Controls.Add(save);

        var cancel = MakeButton("Отмена", 449, 466, 116, 42, false);
        cancel.Click += (_, _) => Close();
        Controls.Add(cancel);
    }

    private void LoadValues()
    {
        _hotkeyBox.Text = HotkeyFormatter.Format(_capturedKey, _capturedModifiers);
        _pathBox.Text = string.IsNullOrWhiteSpace(_settings.AmneziaPath)
            ? AmneziaController.FindExecutable() ?? ""
            : _settings.AmneziaPath;
        _connectionIndex.Value = Math.Clamp(_settings.ConnectionIndex, 0, 99);
        _autostart.Checked = _settings.StartWithWindows;
        _notifications.Checked = _settings.ShowNotifications;
    }

    private void BeginCapture()
    {
        _hotkeyBox.Text = "Нажмите клавишу или сочетание…";
        _hotkeyBox.BackColor = Color.FromArgb(18, 91, 105);
        _hint.Text = "Ожидаю нажатие. Esc — отменить.";
        ActiveControl = null;
        KeyDown -= CaptureKeyDown;
        KeyDown += CaptureKeyDown;
    }

    private void CaptureKeyDown(object? sender, KeyEventArgs e)
    {
        e.SuppressKeyPress = true;
        e.Handled = true;

        if (e.KeyCode == Keys.Escape)
        {
            EndCapture();
            return;
        }

        if (e.KeyCode is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin)
        {
            return;
        }

        HotkeyModifiers modifiers = HotkeyFormatter.FromKeyData(e.KeyData);
        if (modifiers == HotkeyModifiers.None && !HotkeyFormatter.IsAllowedBareKey(e.KeyCode))
        {
            _hint.Text = "Для обычной клавиши добавьте Ctrl, Alt или Shift.";
            return;
        }

        _capturedKey = e.KeyCode;
        _capturedModifiers = modifiers;
        EndCapture();
    }

    private void EndCapture()
    {
        KeyDown -= CaptureKeyDown;
        _hotkeyBox.Text = HotkeyFormatter.Format(_capturedKey, _capturedModifiers);
        _hotkeyBox.BackColor = Color.FromArgb(26, 39, 55);
        _hint.Text = "Можно назначить F1–F24 либо сочетание с Ctrl, Alt или Shift.";
    }

    private void SaveClicked(object? sender, EventArgs e)
    {
        try
        {
            AmneziaController.ValidateExecutable(_pathBox.Text.Trim());

            _settings.KeyCode = (int)_capturedKey;
            _settings.Modifiers = _capturedModifiers;
            _settings.AmneziaPath = Path.GetFullPath(_pathBox.Text.Trim());
            _settings.ConnectionIndex = (int)_connectionIndex.Value;
            _settings.StartWithWindows = _autostart.Checked;
            _settings.ShowNotifications = _notifications.Checked;
            _settings.SetupCompleted = true;

            SettingsSaved?.Invoke(this, _settings);
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void BrowseClicked(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Выберите AmneziaVPN.exe",
            Filter = "AmneziaVPN.exe|AmneziaVPN.exe|Программы (*.exe)|*.exe",
            CheckFileExists = true,
            InitialDirectory = File.Exists(_pathBox.Text) ? Path.GetDirectoryName(_pathBox.Text) : null
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _pathBox.Text = dialog.FileName;
        }
    }

    private void AddLabel(string text, int x, int y)
    {
        Controls.Add(new Label
        {
            Text = text,
            AutoSize = true,
            ForeColor = Color.FromArgb(205, 216, 228),
            Location = new Point(x, y)
        });
    }

    private static Button MakeButton(string text, int x, int y, int width, int height, bool primary)
    {
        var button = new Button
        {
            Text = text,
            Bounds = new Rectangle(x, y, width, height),
            FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Color.FromArgb(0, 166, 181) : Color.FromArgb(39, 53, 70),
            ForeColor = Color.White,
            Cursor = Cursors.Hand
        };
        button.FlatAppearance.BorderSize = 0;
        return button;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        KeyDown -= CaptureKeyDown;
        base.OnFormClosing(e);
    }
}
