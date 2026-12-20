using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Text;

namespace DS5BtHaptics;

// DS4Windows 3.9.9 App.xaml.cs WaitAndReadIPCResultDataMMF reads ipcClassNameMMF
// by mistake. Use the same query protocol but read the actual 256-byte reply.
internal static class Ds4Status
{
    [StructLayout(LayoutKind.Sequential)]
    struct CopyData { public nint Tag; public int Count; public nint Data; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern nint FindWindowEx(nint parent, nint after, string? cls, string title);
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(nint window, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern nint SendMessageTimeout(nint window, uint message, nint sender,
        ref CopyData data, uint flags, uint timeoutMs, out nuint result);

    static nint FindWindow(string path)
    {
        nint window = 0;
        while ((window = FindWindowEx(0, window, null, "DS4Windows")) != 0)
        {
            GetWindowThreadProcessId(window, out uint pid);
            try
            {
                using var process = Process.GetProcessById((int)pid);
                if (string.Equals(process.MainModule?.FileName, path, StringComparison.OrdinalIgnoreCase))
                    return window;
            }
            catch (ArgumentException) { } // Window closed during lookup.
        }
        return 0;
    }

    internal static bool? Decode(byte[] bytes)
    {
        int count = Array.IndexOf(bytes, (byte)0);
        if (count < 0) return null;
        return bool.TryParse(Encoding.ASCII.GetString(bytes, 0, count), out bool value) ? value : null;
    }

    // Run synchronously on one worker thread for the entire mutex lifetime.
    internal static bool? Read(string path)
    {
        var window = FindWindow(path);
        if (window == 0) return null;
        const string prefix = "DS4Windows_IPCResultData";
        using var gate = new Mutex(false, prefix + "_SingleTaskMtx");
        try { if (!gate.WaitOne(1200)) return null; }
        catch (AbandonedMutexException) { /* This thread now owns it. */ }
        try
        {
            using var map = MemoryMappedFile.CreateNew(prefix + ".dat", 256);
            using var ready = new EventWaitHandle(false, EventResetMode.AutoReset, prefix + "_ReadyEvent");
            ready.Reset();
            const string query = "Query.1.AppRunning";
            var packet = new CopyData { Count = query.Length, Data = Marshal.StringToHGlobalAnsi(query) };
            try
            {
                // WM_COPYDATA, SMTO_ABORTIFHUNG. No controller settings are written.
                if (SendMessageTimeout(window, 0x004A, 0, ref packet, 2, 1500, out _) == 0)
                    return null;
            }
            finally { Marshal.FreeHGlobal(packet.Data); }
            if (!ready.WaitOne(500)) return null;
            using var view = map.CreateViewAccessor(0, 256, MemoryMappedFileAccess.Read);
            var bytes = new byte[256];
            view.ReadArray(0, bytes, 0, bytes.Length);
            return Decode(bytes);
        }
        finally { gate.ReleaseMutex(); }
    }
}
