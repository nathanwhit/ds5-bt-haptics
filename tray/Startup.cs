using Microsoft.Win32;

namespace DS5BtHaptics;

internal static class Startup
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Entry = "DualSenseLocalTray";
    static string Command => "\"" + (Environment.ProcessPath ?? throw new IOException("Cannot locate the tray executable.")) + "\"";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return string.Equals(key?.GetValue(Entry) as string, Command, StringComparison.OrdinalIgnoreCase);
    }

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) key.SetValue(Entry, Command, RegistryValueKind.String);
        else key.DeleteValue(Entry, throwOnMissingValue: false);
    }

    const string Settings = @"Software\DualSenseLocalTray";
    const string BridgeSetting = "EnableBridgeOnLaunch";

    public static bool BridgeOnLaunch
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(Settings);
            return key?.GetValue(BridgeSetting) is 1;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(Settings);
            key.SetValue(BridgeSetting, value ? 1 : 0, RegistryValueKind.DWord);
        }
    }
}
