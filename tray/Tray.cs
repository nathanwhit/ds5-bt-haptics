using System.Drawing;
using System.Windows.Forms;

namespace DS5BtHaptics;

internal static class Tray
{
    [STAThread]
    static void Main()
    {
        using var instance = new Mutex(true, @"Local\DualSenseLocalTray", out bool first);
        if (!first) { MessageBox.Show("DualSense is already in the notification area."); return; }
        using var updateExit = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\DualSenseLocalTray.Update");
        Application.EnableVisualStyles();
        using var menu = new ContextMenuStrip();
        var status = menu.Items.Add("Off");
        status.Enabled = false;
        var toggle = menu.Items.Add("Enable native haptics");
        menu.Items.Add(new ToolStripSeparator());
        var launch = menu.Items.Add("Switch to DS4Windows");
        var setup = menu.Items.Add("Set up HidHide...");
        var repair = menu.Items.Add("Repair HidHide paths...");
        var undo = menu.Items.Add("Undo HidHide setup...");
        menu.Items.Add(new ToolStripSeparator());
        var startup = new ToolStripMenuItem("Start on startup");
        menu.Items.Add(startup);
        menu.Opening += (_, _) =>
        {
            try
            {
                startup.Checked = Startup.IsEnabled();
                startup.Enabled = true;
                startup.ToolTipText = "Open the tray at Windows sign-in.";
            }
            catch (Exception e)
            {
                startup.Enabled = false;
                startup.ToolTipText = e.Message;
            }
        };
        startup.Click += (_, _) =>
        {
            try
            {
                Startup.SetEnabled(!startup.Checked);
                startup.Checked = Startup.IsEnabled();
            }
            catch (Exception e) { MessageBox.Show(e.Message, "DualSense startup"); }
        };
        var autoEnable = new ToolStripMenuItem("Enable bridge on launch")
        {
            ToolTipText = "Request DS4Windows Stop and enable native haptics when the tray opens."
        };
        menu.Items.Add(autoEnable);
        bool pendingStart = false;
        try { pendingStart = autoEnable.Checked = Startup.BridgeOnLaunch; }
        catch (Exception e) { MessageBox.Show(e.Message, "DualSense startup"); }
        autoEnable.Click += (_, _) =>
        {
            try
            {
                Startup.BridgeOnLaunch = !autoEnable.Checked;
                autoEnable.Checked = Startup.BridgeOnLaunch;
                pendingStart = false;
            }
            catch (Exception e) { MessageBox.Show(e.Message, "DualSense startup"); }
        };
        var quit = menu.Items.Add("Exit");
        var size = SystemInformation.SmallIconSize;
        using var off = new Icon(typeof(Tray).Assembly.GetManifestResourceStream("Icons.off.ico")!, size);
        using var waiting = new Icon(typeof(Tray).Assembly.GetManifestResourceStream("Icons.waiting.ico")!, size);
        using var connected = new Icon(typeof(Tray).Assembly.GetManifestResourceStream("Icons.ready.ico")!, size);
        using var icon = new NotifyIcon { ContextMenuStrip = menu, Icon = off,
            Text = "DualSense • Off", Visible = true };
        using var timer = new System.Windows.Forms.Timer { Interval = 1000 };
        BridgeService? service = null;

        bool busy = false;
        string? ds4Path = null;
        void Reload()
        {
            try
            {
                var saved = Hide.Load();
                ds4Path = saved?.Ds4;
                setup.Enabled = saved == null;
                repair.Enabled = undo.Enabled = saved != null;
            }
            catch (Exception e) { MessageBox.Show(e.Message, "DualSense settings"); }
        }
        Reload();

        void Stop()
        {
            service?.Dispose();
            service = null;
        }

        void Refresh()
        {
            if (busy) return;
            var pads = service?.Bridges ?? Array.Empty<Bridge>();
            var ready = pads.Where(b => b.Connected && b.HostAttached).ToArray();
            string state = service == null ? "Off" :
                ready.Any(b => b.HapticsActive) ? "Native haptics active" :
                ready.Length > 0 ? "Virtual USB connected" :
                pads.Any(b => b.AttachError != null) ? "USB attach failed" :
                service.LastError != null ? "Bridge error" :
                pads.Any(b => b.Connected) ? "Connecting USB" : "Waiting for Bluetooth controller";
            status.Text = state;
            status.ToolTipText = pads.Select(b => b.AttachError).FirstOrDefault(e => e != null) ?? service?.LastError ?? state;
            icon.Text = "DualSense • " + state;
            icon.Icon = service == null ? off : ready.Length > 0 ? connected : waiting;
            launch.Enabled = ds4Path != null;
            toggle.Text = service == null ? "Enable native haptics" : "Disable bridge";
        }

        async Task SwitchMode(bool useDs4, bool automatic = false)
        {
            pendingStart = false;
            if (busy) return;
            busy = true;
            toggle.Enabled = launch.Enabled = setup.Enabled = repair.Enabled = undo.Enabled = quit.Enabled = false;
            status.Text = icon.Text = "DualSense • Switching...";
            try
            {
                if (service != null)
                {
                    Stop();
                    if (!useDs4) return;
                }
                if (!useDs4 && !File.Exists(Bridge.UsbIpExe))
                    throw new IOException("USBip is missing at " + Bridge.UsbIpExe);
                if (useDs4 || Ds4.Open(ds4Path))
                {
                    bool verified = false;
                    string reason = ds4Path == null ? "No DS4Windows executable selected in HidHide setup.\n" : "";
                    if (ds4Path != null)
                    {
                        try { verified = await Ds4.Switch(ds4Path, useDs4); }
                        catch (Exception e) { reason = e.Message + "\n"; }
                    }
                    if (!verified)
                    {
                        if (automatic)
                        {
                            icon.ShowBalloonTip(5000, "Bridge remains off", "Could not verify DS4Windows. Enable the bridge manually from the tray.", ToolTipIcon.Warning);
                            return;
                        }
                        if (useDs4)
                        {
                            MessageBox.Show(reason + "Bridge off. Check DS4Windows and press Start if needed.", "DualSense");
                            return;
                        }
                        if (MessageBox.Show(reason + "Could not verify DS4Windows status. Check that mapping is stopped (the button should say Start). Continue with native haptics?",
                            "DualSense", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                            MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                    }
                }
                if (!useDs4)
                {
                    service = new BridgeService(new Options { Command = "bridge" });
                    service.Start();
                }
            }
            catch (Exception e)
            {
                if (automatic) icon.ShowBalloonTip(5000, "Bridge startup failed", e.Message, ToolTipIcon.Warning);
                else MessageBox.Show(e.Message, "DualSense");
            }
            finally
            {
                busy = false;
                toggle.Enabled = quit.Enabled = true;
                Reload();
                Refresh();
            }
        }

        void Configure(bool remove)
        {
            pendingStart = false;
            Stop();
            try { Hide.Configure(remove); }
            catch (Exception e) { MessageBox.Show(e.Message, "HidHide"); }
            Reload();
            Refresh();
        }
        void CheckPaths(bool automatic)
        {
            try { Hide.RepairPaths(automatic); }
            catch (Exception e)
            {
                if (automatic) icon.ShowBalloonTip(5000, "Could not check HidHide paths", e.Message, ToolTipIcon.Warning);
                else MessageBox.Show(e.Message, "HidHide");
            }
        }
        repair.Click += (_, _) => CheckPaths(false);
        setup.Click += (_, _) => Configure(false);
        undo.Click += (_, _) => Configure(true);
        launch.Click += async (_, _) => await SwitchMode(true);
        toggle.Click += async (_, _) => await SwitchMode(false);
        icon.MouseDoubleClick += async (_, e) => { if (e.Button == MouseButtons.Left) await SwitchMode(false); };
        quit.Click += (_, _) => Application.ExitThread();
        timer.Tick += async (_, _) =>
        {
            // Wait for the WinForms message loop before starting the async handoff.
            if (!busy && updateExit.WaitOne(0))
            {
                Application.ExitThread();
                return;
            }
            if (pendingStart) await SwitchMode(false, automatic: true);
            else Refresh();
        };
        Refresh();
        CheckPaths(true);
        timer.Start();
        try { Application.Run(); }
        finally { timer.Stop(); Stop(); icon.Visible = false; }
    }
}
