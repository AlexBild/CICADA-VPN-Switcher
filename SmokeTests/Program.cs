using System.Diagnostics;
using CicadaVpnSwitcher;

if (args.Length == 1 && args[0] == "--hide-amnezia-window")
{
    string? executable = AmneziaController.FindExecutable();
    if (string.IsNullOrWhiteSpace(executable) || !File.Exists(executable))
    {
        throw new InvalidOperationException("AmneziaVPN is not installed.");
    }

    var liveController = new AmneziaController();
    bool? before = await liveController.IsConnectedAsync();
    if (before != true)
    {
        throw new InvalidOperationException(
            "Refusing live window test because the VPN is not confirmed connected.");
    }

    Process.Start(new ProcessStartInfo
    {
        FileName = executable,
        UseShellExecute = true
    });
    await Task.Delay(2_000);

    bool hidden = await liveController.HideMainWindowAsync(executable);
    bool? after = await liveController.IsConnectedAsync();
    if (!hidden || after != true)
    {
        throw new InvalidOperationException(
            $"Live window test failed: hidden={hidden}, connectedAfter={after}.");
    }

    Console.WriteLine("LIVE_HIDE_OK: AmneziaVPN window closed; VPN remains connected.");
    return;
}

if (args.Length == 2 && args[0] == "--hook-smoke")
{
    string markerPath = Path.GetFullPath(args[1]);
    Application.SetHighDpiMode(HighDpiMode.SystemAware);
    Application.EnableVisualStyles();
    Application.SetCompatibleTextRenderingDefault(false);
    using var hotkey = new HotkeyManager();
    hotkey.Pressed += (_, _) =>
    {
        File.WriteAllText(markerPath, "HOOK_OK");
        Application.ExitThread();
    };
    hotkey.Register(Keys.F1, HotkeyModifiers.None);

    using var timeout = new System.Windows.Forms.Timer { Interval = 60_000 };
    timeout.Tick += (_, _) => Application.ExitThread();
    timeout.Start();
    Application.Run();
    return;
}

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"FAILED: {name}");
    Console.WriteLine($"PASS: {name}");
}

Check(
    HotkeyFormatter.Format(Keys.F1, HotkeyModifiers.None) == "F1",
    "bare F1 formatting");
Check(
    HotkeyFormatter.Format(
        Keys.V,
        HotkeyModifiers.Control | HotkeyModifiers.Shift) == "Ctrl + Shift + V",
    "modifier formatting");
Check(HotkeyFormatter.IsAllowedBareKey(Keys.F24), "bare function key accepted");
Check(!HotkeyFormatter.IsAllowedBareKey(Keys.A), "bare letter rejected");

string? amnezia = AmneziaController.FindExecutable();
if (!string.IsNullOrWhiteSpace(amnezia) && File.Exists(amnezia))
{
    Check(true, "AmneziaVPN detected");
    AmneziaController.ValidateExecutable(amnezia);
    Check(true, "AmneziaVPN CLI version accepted");

    var controller = new AmneziaController();
    bool? state = await controller.IsConnectedAsync();
    if (state is not null)
    {
        Check(true, "AmneziaVPN status pipe responded");
        Console.WriteLine($"INFO: VPN connected={state}");
    }
    else
    {
        Console.WriteLine("SKIP: AmneziaVPN status pipe is not running");
    }
}
else
{
    Console.WriteLine("SKIP: AmneziaVPN is not installed (CI environment)");
}

Console.WriteLine("SMOKE_OK");
