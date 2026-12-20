using System.Diagnostics;

namespace DS5BtHaptics;

internal static class Ds4
{
    public static bool Open(string? path)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "DS4Windows" };
        if (!string.IsNullOrEmpty(path)) names.Add(Path.GetFileNameWithoutExtension(path));
        foreach (var name in names)
        {
            var processes = Process.GetProcessesByName(name);
            foreach (var p in processes) p.Dispose();
            if (processes.Length > 0) return true;
        }
        return false;
    }

    static Process Run(string? path, string? command)
    {
        if (path == null || !File.Exists(path) || !path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            throw new IOException("Select DS4Windows.exe during HidHide setup first.");
        var info = new ProcessStartInfo(path) {
            UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path)!,
            RedirectStandardOutput = command != null, CreateNoWindow = command != null
        };
        if (command != null)
        {
            info.ArgumentList.Add("-command");
            info.ArgumentList.Add(command);
        }
        return Process.Start(info) ?? throw new IOException("Could not launch DS4Windows.");
    }

    static async Task<string> Command(string path, string command)
    {
        using var process = Run(path, command);
        using var timeout = new CancellationTokenSource(4500);
        var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
        await process.WaitForExitAsync(timeout.Token);
        return (await output).Trim();
    }

    public static async Task<bool> Switch(string path, bool start)
    {
        if (!Open(path))
        {
            if (!start) return true;
            using var launched = Run(path, null);
            await Task.Delay(1800);
        }
        // Avoid sending a redundant Stop when mapping is already stopped.
        if (await Task.Run(() => Ds4Status.Read(path)) == start) return true;
        await Command(path, start ? "Start" : "Stop");
        for (int i = 0; i < 3; i++)
        {
            await Task.Delay(350);
            var running = await Task.Run(() => Ds4Status.Read(path));
            if (running == null) return false;
            if (running == start) return true;
        }
        return false;
    }
}
