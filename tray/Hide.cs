using System.Diagnostics;
using System.Text.Json;
using System.Windows.Forms;

namespace DS5BtHaptics;

internal static class Hide
{
    static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DualSenseLocalTray");
    static readonly string Record = Path.Combine(Folder, "changes.json");
    internal sealed record Changes(string[] Apps, string[] Devices, bool Enabled, string? Ds4, string[] OriginalDevices);
    internal static Changes? Load() => File.Exists(Record) ? JsonSerializer.Deserialize<Changes>(File.ReadAllText(Record)) : null;

    static string Run(params string[] args)
    {
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Nefarius Software Solutions\HidHide");
        string cli = Path.Combine(root, "HidHideCLI.exe");
        if (!File.Exists(cli)) cli = Path.Combine(root, "x64", "HidHideCLI.exe");
        if (!File.Exists(cli)) throw new IOException("Install HidHide first. HidHideCLI.exe was not found.");
        var info = new ProcessStartInfo(cli) { UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in args) info.ArgumentList.Add(arg);
        using var p = Process.Start(info)!;
        var output = p.StandardOutput.ReadToEndAsync();
        var error = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(8000)) { p.Kill(); throw new IOException("HidHide timed out. Check its settings."); }
        if (p.ExitCode != 0) throw new IOException("HidHide failed. " + error.Result + output.Result);
        return output.Result;
    }

    internal sealed record State(HashSet<string> Apps, HashSet<string> Devices, bool Enabled);
    internal static State Parse(string text)
    {
        var lines = text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        HashSet<string> Values(string flag) => lines.Where(l => l.StartsWith(flag + " "))
            .Select(l => l[flag.Length..].Trim().Trim('"')).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!lines.Contains("--inv-off") || !(lines.Contains("--cloak-on") ^ lines.Contains("--cloak-off")))
            throw new IOException("Check HidHide. Normal (non-inverted) application mode and readable cloak state are required.");
        return new(Values("--app-reg"), Values("--dev-hide"), lines.Contains("--cloak-on"));
    }
    static State Read() => Parse(Run("--inv-state", "--cloak-state", "--app-list", "--dev-list"));

    static string[] LocalApps() =>
        [Environment.ProcessPath!, Path.Combine(AppContext.BaseDirectory, "ds5-bt-haptics.exe")];

    static void Save(Changes changes)
    {
        Directory.CreateDirectory(Folder);
        string temp = Record + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(changes));
        File.Move(temp, Record, overwrite: true);
    }

    internal static void RepairPaths(bool automatic)
    {
        var saved = Load();
        if (saved == null) return;
        var state = Read();
        if (automatic && !state.Enabled) return;
        var missing = LocalApps().Where(File.Exists).Where(path => !state.Apps.Contains(path)).ToArray();
        if (missing.Length == 0)
        {
            if (!automatic) MessageBox.Show("HidHide already allows the installed bridge apps.", "DualSense");
            return;
        }

        string message = "HidHide is missing these application paths. This can happen after moving the folder.\n\n" +
            string.Join("\n", missing) + "\n\nAllow these apps to see hidden devices? Existing entries will stay in place.";
        if (MessageBox.Show(message, "Repair HidHide paths", MessageBoxButtons.YesNo,
            MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;

        // Recheck after the prompt so Undo never claims a path registered while it was open.
        var current = Read();
        var additions = missing.Where(path => File.Exists(path) && !current.Apps.Contains(path)).ToArray();
        if (additions.Length == 0) return;
        Save(saved with { Apps = saved.Apps.Union(additions, StringComparer.OrdinalIgnoreCase).ToArray() });
        Run(additions.SelectMany(path => new[] { "--app-reg", path }).ToArray());
        var after = Read();
        if (!missing.All(after.Apps.Contains))
            throw new IOException("Could not verify the new paths. Check Applications in HidHide Configuration Client.");
        MessageBox.Show("HidHide paths verified. If the controller is still missing, reconnect it over Bluetooth.", "DualSense");
    }

    internal static void Configure(bool undo)
    {
        var before = Read();
        var saved = Load();
        Changes delta;
        if (undo)
        {
            delta = saved ?? throw new IOException("No saved changes to undo.");
        }
        else
        {
            if (saved != null) throw new IOException("Undo the previous setup before reconfiguring.");
            using var dialog = new OpenFileDialog { Title = "Select DS4Windows.exe or Cancel to skip DS4Windows", Filter = "Applications|*.exe" };
            string? ds4 = dialog.ShowDialog() == DialogResult.OK ? dialog.FileName : null;
            var apps = LocalApps().ToList();
            if (ds4 != null) apps.Add(ds4);
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var device in DualSenseDevice.Enumerate())
            {
                using (device)
                {
                    var path = device.Path;
                    int end = path.LastIndexOf("#{", StringComparison.Ordinal);
                    if (device.IsBluetooth && end > 4 && path.StartsWith(@"\\?\hid#", StringComparison.OrdinalIgnoreCase))
                        ids.Add(path[4..end].Replace('#', '\\').ToUpperInvariant());
                }
            }
            if (ids.Count == 0 && !before.Devices.Any(id => id.Contains("{00001124-", StringComparison.OrdinalIgnoreCase)
                && (id.Contains("_VID&0002054C_PID&0CE6", StringComparison.OrdinalIgnoreCase) ||
                    id.Contains("_VID&0002054C_PID&0DF2", StringComparison.OrdinalIgnoreCase))))
                throw new IOException("Connect your Bluetooth DualSense first, then retry.");
            delta = new(apps.Where(File.Exists).Except(before.Apps, StringComparer.OrdinalIgnoreCase).ToArray(),
                ids.Where(id => !before.Devices.Contains(id)).ToArray(), !before.Enabled, ds4, before.Devices.ToArray());
        }
        bool changeCloak = delta.Enabled && (!undo || before.Devices.All(id => delta.OriginalDevices.Concat(delta.Devices).Contains(id, StringComparer.OrdinalIgnoreCase)));
        var args = new List<string>();
        foreach (var app in delta.Apps) args.AddRange(new[] { undo ? "--app-unreg" : "--app-reg", app });
        foreach (var id in delta.Devices) args.AddRange(new[] { undo ? "--dev-unhide" : "--dev-hide", id });
        if (changeCloak) args.Add(undo ? "--cloak-off" : "--cloak-on");
        string note = undo ? "Remove only the entries added during setup." :
            "Allow listed apps to see hidden devices. Hide listed Bluetooth controllers from other apps.";
        if (changeCloak) note += undo ? "\nDisable device hiding." : $"\nEnable hiding globally, including {before.Devices.Count} existing device entries.";
        if (MessageBox.Show(note + "\n\n" + string.Join("\n", delta.Apps.Concat(delta.Devices)) +
            "\n\nDS4Windows selection: " + (delta.Ds4 ?? "none") + "\n\nContinue?", "DualSense • HidHide",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        if (!undo) Save(delta);
        if (args.Count > 0) Run(args.ToArray());
        var after = Read();
        if (delta.Apps.Any(a => after.Apps.Contains(a) == undo) || delta.Devices.Any(d => after.Devices.Contains(d) == undo)
            || (changeCloak && after.Enabled == undo))
            throw new IOException("Could not verify all changes. Check HidHide Configuration Client. Undo data retained.");
        if (undo) File.Delete(Record);
        MessageBox.Show("Settings verified. Reconnect the controller before playing.", "DualSense");

    }
}
