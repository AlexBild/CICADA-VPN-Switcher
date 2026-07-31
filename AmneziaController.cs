using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace CicadaVpnSwitcher;

internal enum VpnState
{
    Unknown,
    Disconnected,
    Connecting,
    Connected,
    Disconnecting
}

internal sealed class AmneziaController
{
    private const string PipeName = "amneziavpn";
    private const int SwHide = 0;
    private static readonly Version MinimumCliVersion = new(4, 8, 12, 9);

    public static string? FindExecutable()
    {
        string? programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string? programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        string? localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        string[] candidates =
        {
            Path.Combine(programFiles, "AmneziaVPN", "AmneziaVPN.exe"),
            Path.Combine(programFilesX86, "AmneziaVPN", "AmneziaVPN.exe"),
            Path.Combine(localAppData, "Programs", "AmneziaVPN", "AmneziaVPN.exe"),
            Path.Combine(localAppData, "AmneziaVPN", "AmneziaVPN.exe")
        };

        return candidates.FirstOrDefault(File.Exists);
    }

    public async Task<bool?> IsConnectedAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(
                ".",
                PipeName,
                PipeDirection.InOut,
                PipeOptions.Asynchronous);

            await pipe.ConnectAsync(900, cancellationToken);
            await WriteCommandAsync(pipe, """{"type":"status"}""", cancellationToken);

            using var reader = new StreamReader(pipe, new UTF8Encoding(false), false, leaveOpen: true);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(1800);

            while (!timeout.IsCancellationRequested)
            {
                string? line = await reader.ReadLineAsync(timeout.Token);
                if (line is null) break;

                using JsonDocument doc = JsonDocument.Parse(line);
                JsonElement root = doc.RootElement;
                if (root.TryGetProperty("type", out JsonElement type) &&
                    type.GetString() == "status" &&
                    root.TryGetProperty("connected", out JsonElement connected))
                {
                    return connected.GetBoolean();
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
        catch (JsonException)
        {
        }

        return null;
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        using var pipe = new NamedPipeClientStream(
            ".",
            PipeName,
            PipeDirection.InOut,
            PipeOptions.Asynchronous);

        await pipe.ConnectAsync(1500, cancellationToken);
        await WriteCommandAsync(pipe, """{"type":"deactivate"}""", cancellationToken);
    }

    public async Task ConnectAsync(
        string executablePath,
        int connectionIndex,
        CancellationToken cancellationToken = default)
    {
        ValidateExecutable(executablePath);

        bool? connected = await IsConnectedAsync(cancellationToken);
        if (connected == true) return;

        // Amnezia processes CLI arguments only on its first GUI instance. A disconnected
        // background instance is therefore closed before starting it with --connect.
        foreach (Process process in Process.GetProcessesByName("AmneziaVPN"))
        {
            try
            {
                string? path = process.MainModule?.FileName;
                if (path is not null &&
                    string.Equals(Path.GetFullPath(path), Path.GetFullPath(executablePath),
                        StringComparison.OrdinalIgnoreCase))
                {
                    process.Kill(false);
                    await process.WaitForExitAsync(cancellationToken);
                }
            }
            catch (InvalidOperationException)
            {
            }
            catch (System.ComponentModel.Win32Exception)
            {
            }
            finally
            {
                process.Dispose();
            }
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            Arguments = $"--autostart --connect {connectionIndex}",
            WorkingDirectory = Path.GetDirectoryName(executablePath) ?? "",
            UseShellExecute = true,
            WindowStyle = ProcessWindowStyle.Minimized
        };

        Process.Start(startInfo);
    }

    public async Task<bool> HideMainWindowAsync(
        string executablePath,
        CancellationToken cancellationToken = default)
    {
        ValidateExecutable(executablePath);

        string expectedPath = Path.GetFullPath(executablePath);
        bool foundExpectedProcess = false;

        // Qt can take a moment to publish its top-level window handle. Retry after
        // the VPN reports Connected, then request a normal close. AmneziaVPN handles
        // WM_CLOSE by hiding its window while keeping the process and tunnel alive.
        for (int attempt = 0; attempt < 16; attempt++)
        {
            foreach (Process process in Process.GetProcessesByName("AmneziaVPN"))
            {
                try
                {
                    string? processPath = process.MainModule?.FileName;
                    if (processPath is null ||
                        !string.Equals(
                            Path.GetFullPath(processPath),
                            expectedPath,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    foundExpectedProcess = true;
                    process.Refresh();
                    nint window = process.MainWindowHandle;
                    if (window == 0)
                    {
                        continue;
                    }

                    bool closeRequested = process.CloseMainWindow();
                    if (closeRequested)
                    {
                        await Task.Delay(350, cancellationToken);
                        process.Refresh();
                        window = process.MainWindowHandle;
                    }

                    // Fallback for a window that ignores WM_CLOSE. This does not
                    // terminate AmneziaVPN and therefore does not stop the VPN.
                    if (window != 0)
                    {
                        ShowWindowAsync(window, SwHide);
                    }

                    return true;
                }
                catch (InvalidOperationException)
                {
                }
                catch (System.ComponentModel.Win32Exception)
                {
                }
                finally
                {
                    process.Dispose();
                }
            }

            await Task.Delay(250, cancellationToken);
        }

        // A matching process with no visible main window is already in the desired
        // background state.
        return foundExpectedProcess;
    }

    public static void ValidateExecutable(string executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath) || !File.Exists(executablePath))
        {
            throw new FileNotFoundException(
                "AmneziaVPN.exe не найден. Укажите путь к нему в настройках.");
        }

        FileVersionInfo info = FileVersionInfo.GetVersionInfo(executablePath);
        Version version = new(
            Math.Max(info.FileMajorPart, 0),
            Math.Max(info.FileMinorPart, 0),
            Math.Max(info.FileBuildPart, 0),
            Math.Max(info.FilePrivatePart, 0));

        if (version < MinimumCliVersion)
        {
            throw new NotSupportedException(
                $"Установлена AmneziaVPN {version}. Для автоматического подключения нужна версия " +
                $"{MinimumCliVersion} или новее.");
        }
    }

    private static async Task WriteCommandAsync(
        Stream stream,
        string json,
        CancellationToken cancellationToken)
    {
        byte[] data = Encoding.UTF8.GetBytes(json + "\n");
        await stream.WriteAsync(data, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindowAsync(nint hWnd, int nCmdShow);
}
