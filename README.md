# DualSense local tray for Windows

This fork builds a console bridge and a lightweight Windows tray app from the same controller code. The [upstream app and installer](UPSTREAM.md) are separate. Use the scripts below for this version.

## First run

Install Git for Windows and the .NET 8 SDK for Windows x64. Clone this fork to a permanent location and double-click **Start DualSense.cmd** to build and launch. Run as your regular Windows user.

    git clone https://github.com/nathanwhit/ds5-bt-haptics.git local-bridge

Double-click **Add to Start Menu.cmd** once to create a **DualSense Tray** shortcut for your Windows account. Search for it in Start to launch without a console window or right-click it and select **Pin to Start**. This leaves the sign-in setting unchanged. Updates keep the shortcut working. Run the script again if you move the checkout.

### Moving from the ZIP

To preserve HidHide and Windows startup paths, exit the tray and console, rename the old folder to local-bridge-backup, then clone into the original location. For example, from PowerShell in Downloads:

    Rename-Item local-bridge local-bridge-backup
    git clone https://github.com/nathanwhit/ds5-bt-haptics.git local-bridge
    cd local-bridge
    if (Test-Path ../local-bridge-backup/src/packages.lock.json) { Copy-Item ../local-bridge-backup/src/packages.lock.json DS5BtHaptics/ }
    if (Test-Path ../local-bridge-backup/tray/packages.lock.json) { Copy-Item ../local-bridge-backup/tray/packages.lock.json tray/ }
    & '.\Start DualSense.cmd'

Keep the backup until both modes work. The executable paths stay under out and the per-user settings remain outside the checkout.

## Updating

Double-click **Update.cmd** between games. It pulls origin/main with fast-forward only, builds in a temporary folder and runs the protocol tests before asking this checkout's tray to exit. It replaces the published files and starts the new tray using your existing launch preference. Close any console bridge first. A pull or build failure leaves the running tray alone. If the build fails after a pull, fix the reported problem and rerun Update.cmd. The script refuses local file changes. Review remote changes before updating if you want to inspect new code before it runs.

For manual updates exit the tray, run `git pull --ff-only`, then `.\Build.ps1`, and launch **Start DualSense.cmd**.

## Tray controls

Check **Start on startup** to open the tray at sign-in. **Enable bridge on launch** requests native haptics on every launch. It stays off if DS4Windows mapping cannot be verified. If both programs start at sign-in, configure DS4Windows to start with mapping stopped.

1. Install the two drivers manually as described below. If already installed, leave them in place. Connect the physical controller over Bluetooth.
2. Right-click the icon and choose **Set up HidHide**. Select your actual DS4Windows executable, or cancel the picker to skip it. Review the proposed changes before confirming. Setup allows the tray, console and selected app to see hidden devices. It hides connected Bluetooth DualSense controllers only. If hiding is currently off, enabling it also activates all existing hidden-device entries. The tool refuses inverted mode. Reconnect the controller.
3. **Enable native haptics** starts the virtual USB bridge. Hover for status. Double-click toggles it. Run the devtest command below in PowerShell with the tray enabled. Never start a second console bridge.
4. **Switch to DS4Windows** stops the bridge and requests Start in DS4Windows. **Enable native haptics** requests Stop if DS4Windows is open. You can leave DS4Windows open. These commands affect all DS4Windows controllers. The tray reads the Query.1.AppRunning response directly from DS4Windows shared memory during switching only. This avoids the blank command-line response in v3.9.9. If your version does not report status, verify manually when prompted. Use the tray to switch before opening games. Starting mapping directly in DS4Windows while the bridge is active could cause double inputs. Run both apps at the same privilege level.
5. **Disable bridge** or **Exit** releases the virtual controller. The physical controller stays hidden. To restore direct Bluetooth access choose **Undo HidHide setup**. It removes entries added during setup, leaving earlier rules alone. If previously hidden, uncheck the controller manually for direct access. If new devices were added since setup, hiding stays enabled. Back up any custom settings before setup.

Settings and undo data live in %LOCALAPPDATA%\DualSenseLocalTray\changes.json. After moving the checkout, launch the tray from its new folder. If you previously used **Set up HidHide** and hiding is enabled, it checks the actual allowlist before starting the bridge. Approve the new paths or use **Repair HidHide paths** later. This only adds missing tray and console entries. Undo includes these additions. Remove obsolete paths manually in HidHide once you no longer use them. Recheck **Start on startup** at the new location if needed. To change the DS4Windows selection, undo setup first. If setup is interrupted or the file is lost, inspect HidHide Configuration Client and restore prior entries manually. Driver installation and other system settings are never changed by the launcher. No app updater or automatic driver downloads are included.

## Console reference and driver links

### Local DualSense bridge for Windows x64

This is the console project from [yyusvf/ds5-bt-haptics v0.3.0](https://github.com/yyusvf/ds5-bt-haptics/tree/3b07d4e0978dcf6924ea3d6c9b89f78dd03b3dac). The C# files are unchanged. A separate local Windows Forms tray uses the same bridge code. The local tray excludes the upstream auto-updater, driver downloads, installer and plugin. Console output is partly German. USB/IP listens on loopback. Other local processes can still reach that port.

## Build and test before installing drivers

Choose a permanent checkout folder. Install the [Microsoft .NET 8 SDK for Windows x64](https://dotnet.microsoft.com/download/dotnet/8.0). In a normal PowerShell window in this folder, run

    .\Build.ps1
    .\out\ds5-bt-haptics.exe list
    .\out\ds5-bt-haptics.exe test

The build restores from NuGet.org and runs the protocol and simulated USB/IP tests. Review any package warnings. Concentus and NAudio are pinned directly. Keep DS5BtHaptics/packages.lock.json and tray/packages.lock.json after the initial restore to enforce the resolved dependency versions and hashes on later builds. The first restore trusts NuGet. The displayed EXE hash is for tracking your own build.

For list and test, pair the controller over Bluetooth, unplug USB and exit Steam, DSX and DS4Windows. Hold the controller. Expect left, right, both, sweep and clicks over about seven seconds. If this fails, stop before installing drivers. This only tests Bluetooth output.

## Enable native game haptics

1. Obtain [usbip-win2](https://github.com/vadimgrn/usbip-win2/releases/tag/v.0.9.8.1) and [HidHide](https://github.com/nefarius/HidHide/releases/tag/v1.5.230.0) directly from their maintainers. These are the versions referenced by upstream. Check each installer's Digital Signatures tab for a valid signature and expected publisher before approving elevation. Stop if uncertain. Both install system drivers. Use the default USBip path C:\Program Files\USBip\usbip.exe. Restart if requested.
The following steps 2 and 3 are for console-only use. Skip them when using the tray.

2. In HidHide Configuration Client, add the full path of out\ds5-bt-haptics.exe under Applications. Under Devices select only the physical Bluetooth DualSense. Enable device hiding and reconnect the controller. Leave the virtual USB controller visible. Note any preexisting settings for rollback.
3. Run the following in a normal PowerShell window and keep it open.

       .\out\ds5-bt-haptics.exe bridge

4. In a second window in the same folder run the following to test the virtual USB audio path through channels 3 and 4.

       .\out\ds5-bt-haptics.exe devtest

5. Leave the virtual controller audio endpoint enabled. Start a game known to have wired DualSense haptics, with Steam Input disabled for that game. Compare the same scene with a wired connection.

## Stop or revert

Exit the game and press Ctrl+C in the bridge window. HidHide settings persist. Uncheck the Bluetooth controller and remove the bridge application entry to restore direct access. Restore the prior hiding setting, reconnect, and uninstall the drivers through Windows Installed Apps if no other tools use them. Uncheck Start on startup before deleting the checkout.
