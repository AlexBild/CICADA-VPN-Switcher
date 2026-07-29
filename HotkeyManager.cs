using System.Runtime.InteropServices;

namespace CicadaVpnSwitcher;

[Flags]
internal enum HotkeyModifiers : uint
{
    None = 0,
    Alt = 0x0001,
    Control = 0x0002,
    Shift = 0x0004,
    Win = 0x0008,
    NoRepeat = 0x4000
}

internal sealed class HotkeyManager : NativeWindow, IDisposable
{
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;
    private const int WmSignalToggle = 0x8001;
    private const int WmShowSettings = 0x8002;
    private const int WhKeyboardLl = 13;
    private const string WindowCaption = "CICADA VPN Switcher Hotkey Window";
    private IntPtr _hookHandle;
    private HookProc? _hookProc;
    private Keys _registeredKey;
    private HotkeyModifiers _registeredModifiers;
    private bool _keyHeld;
    private bool _suppressKeyUp;

    public event EventHandler? Pressed;
    public event EventHandler? SettingsRequested;

    public HotkeyManager()
    {
        CreateHandle(new CreateParams
        {
            Caption = WindowCaption
        });
    }

    public static bool SignalRunningInstance()
    {
        IntPtr window = FindWindow(null, WindowCaption);
        return window != IntPtr.Zero && PostMessage(window, WmSignalToggle, IntPtr.Zero, IntPtr.Zero);
    }

    public static bool SignalShowSettings()
    {
        IntPtr window = FindWindow(null, WindowCaption);
        return window != IntPtr.Zero && PostMessage(window, WmShowSettings, IntPtr.Zero, IntPtr.Zero);
    }

    public void Register(Keys key, HotkeyModifiers modifiers)
    {
        Unregister();

        _registeredKey = key;
        _registeredModifiers = modifiers & ~HotkeyModifiers.NoRepeat;
        _hookProc = KeyboardHookCallback;
        _hookHandle = SetWindowsHookEx(
            WhKeyboardLl,
            _hookProc,
            GetModuleHandle(null),
            0);

        if (_hookHandle == IntPtr.Zero)
        {
            throw new System.ComponentModel.Win32Exception(
                Marshal.GetLastWin32Error(),
                "Не удалось включить глобальный перехват клавиатуры.");
        }
    }

    public void Unregister()
    {
        if (_hookHandle != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }

        _hookProc = null;
        _keyHeld = false;
        _suppressKeyUp = false;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmSignalToggle)
        {
            Pressed?.Invoke(this, EventArgs.Empty);
        }
        else if (m.Msg == WmShowSettings)
        {
            SettingsRequested?.Invoke(this, EventArgs.Empty);
        }

        base.WndProc(ref m);
    }

    private IntPtr KeyboardHookCallback(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            int message = wParam.ToInt32();
            bool isKeyDown = message is WmKeyDown or WmSysKeyDown;
            bool isKeyUp = message is WmKeyUp or WmSysKeyUp;
            Keys key = (Keys)Marshal.ReadInt32(lParam);

            if (key == _registeredKey)
            {
                if (isKeyDown && ModifiersMatch())
                {
                    if (!_keyHeld)
                    {
                        _keyHeld = true;
                        _suppressKeyUp = true;
                        PostMessage(Handle, WmSignalToggle, IntPtr.Zero, IntPtr.Zero);
                    }

                    // Returning a non-zero value prevents Windows and other
                    // applications from receiving the assigned keystroke.
                    return (IntPtr)1;
                }

                if (isKeyUp)
                {
                    _keyHeld = false;
                    if (_suppressKeyUp)
                    {
                        _suppressKeyUp = false;
                        return (IntPtr)1;
                    }
                }
            }
        }

        return CallNextHookEx(_hookHandle, code, wParam, lParam);
    }

    private bool ModifiersMatch()
    {
        HotkeyModifiers current = HotkeyModifiers.None;
        if (IsPressed(0x11)) current |= HotkeyModifiers.Control;
        if (IsPressed(0x12)) current |= HotkeyModifiers.Alt;
        if (IsPressed(0x10)) current |= HotkeyModifiers.Shift;
        if (IsPressed(0x5B) || IsPressed(0x5C)) current |= HotkeyModifiers.Win;
        return current == _registeredModifiers;
    }

    private static bool IsPressed(int virtualKey) => (GetAsyncKeyState(virtualKey) & 0x8000) != 0;

    public void Dispose()
    {
        Unregister();
        DestroyHandle();
    }

    private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, HookProc callback, IntPtr module, uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? moduleName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string? className, string windowName);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostMessage(IntPtr hWnd, int message, IntPtr wParam, IntPtr lParam);
}

internal static class HotkeyFormatter
{
    public static string Format(Keys key, HotkeyModifiers modifiers)
    {
        var parts = new List<string>();
        if (modifiers.HasFlag(HotkeyModifiers.Control)) parts.Add("Ctrl");
        if (modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
        if (modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
        if (modifiers.HasFlag(HotkeyModifiers.Win)) parts.Add("Win");
        parts.Add(key.ToString());
        return string.Join(" + ", parts);
    }

    public static HotkeyModifiers FromKeyData(Keys keyData)
    {
        HotkeyModifiers result = HotkeyModifiers.None;
        if (keyData.HasFlag(Keys.Control)) result |= HotkeyModifiers.Control;
        if (keyData.HasFlag(Keys.Alt)) result |= HotkeyModifiers.Alt;
        if (keyData.HasFlag(Keys.Shift)) result |= HotkeyModifiers.Shift;
        return result;
    }

    public static bool IsAllowedBareKey(Keys key)
    {
        return key is >= Keys.F1 and <= Keys.F24
               or Keys.Pause
               or Keys.Scroll
               or Keys.PrintScreen;
    }
}
