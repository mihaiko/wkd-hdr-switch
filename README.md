# WKD HDR Switch

A Windows 11 tray utility that toggles HDR per-monitor independently. Hotkeys, presets, autostart.

## Why?

Windows lumps HDR into Settings -> System -> Display: several clicks every time, layout shifts depending on which monitor is "Display 1", no way to scope a toggle to one specific monitor without going through the dialog. WKD HDR Switch fixes that with a tray menu (click a monitor to flip its HDR), configurable hotkeys (one shortcut per binding), and presets (a single hotkey that sets each monitor to a specific On or Off state in one shot).

## Screenshots

![Tray menu showing per-monitor HDR state and the Run-hotkey submenu](assets/tray.png)

The tray menu is the primary interface. Each monitor row shows its current HDR state and toggles independently.

![Hotkeys tab listing three example bindings](assets/hotkeys_tab.png)

Settings has a Hotkeys tab where you add / edit / remove bindings. Each binding has a name, shortcut, type (Action or Preset), and target monitors.

![Hotkey editor in Preset mode with mixed On/Off states](assets/new_hotkey.png)

A Preset binding sets each included monitor to a specific On or Off state. A `Gaming` preset can leave your main monitor on and your secondaries off in a single keypress.

## Features

- **Per-monitor toggle.** Click any monitor in the tray menu to flip its HDR state. The other monitors stay exactly as they were.
- **Aliases.** Rename monitors (`Dell U2723QE` -> `Main`). The app recognises a monitor by its model and serial number, so its name, order and hotkeys stay with it after you move it to another output, update the graphics driver or change the graphics card. The exception is two monitors of the same model that don't report a real serial number: after a change like that you may have to set them up again.
- **Reorderable monitor list.** Move-up / move-down in the Monitors tab; the order applies in the tray menu, the hotkey target picker, everywhere.
- **Configurable hotkeys, two kinds.**
  - **Action**: one of On / Off / Toggle, applied to one or more chosen monitors.
  - **Preset**: per-monitor target state (a "scene"), so one hotkey can set Main=On + Side=Off in a single press.
- **Modern + legacy display API.** Uses the Win11 24H2 `DISPLAYCONFIG_DEVICE_INFO_SET_HDR_STATE` (type 16) when available, falls back to the legacy `SET_ADVANCED_COLOR_STATE` (type 10) on older Win11 builds.
- **No admin required.** Standard user privileges only. No services, no UAC.
- **Single-instance** (no duplicate trays if you launch it twice) and **autostart** (registers itself in `HKCU\...\Run` on first launch; toggle from the tray menu).

## Download

Grab a build from [Releases](https://github.com/mihaiko/wkd-hdr-switch/releases) and extract anywhere. Two flavours:

- **`WKD-HDR-Switch-fdd.zip`** (~160 KB compressed). Needs the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64) from Microsoft. Windows 11 doesn't come with it. The installer is ~60 MB and you only need it once per PC.
- **`WKD-HDR-Switch-portable.zip`** (~50 MB compressed). Bundles its own .NET 10 runtime. Runs on a bare Windows 11 install with nothing pre-installed.

Extract the zip and run `WkdHdrSwitch.exe`. The app immediately appears in the system tray (the small blue `HDR` icon).

## "Windows protected your PC" / antivirus warnings

The EXE is unsigned (a code-signing certificate is roughly $300/year and isn't justified for a hobby utility). Three things are likely on first run:

1. **Windows SmartScreen** shows "Windows protected your PC". Click *More info* -> *Run anyway*.
2. **Your antivirus** may flag the EXE as suspicious or move it to quarantine. This is a heuristic false positive: a small unsigned tray app that writes one autostart entry and calls Win32 display APIs is a pattern some AV vendors flag generically. Multi-file deployment (which is what these zips ship) makes it less likely than single-file builds, but doesn't eliminate it. Restore from quarantine and/or add an exclusion. Submitting the EXE as a false positive to your AV vendor's web form is the permanent fix.
3. **You can verify the binary is benign** by reading the source in this repo. The app calls `DisplayConfigSetDeviceInfo` to flip HDR, writes to `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\WkdHdrSwitch` for autostart, saves settings to `%LOCALAPPDATA%\WkdHdrSwitch`. No network calls, no shell execution other than the About panel's "open URL in browser" links.

## Settings

Right-click the tray icon -> *Settings...* opens a tabbed dialog:

- **Monitors**: edit aliases, reorder.
- **Hotkeys**: add / edit / remove keyboard shortcuts.
- **About**: version, author, links.

Changes apply on *Apply*; *Cancel* discards. Settings persist to `%LOCALAPPDATA%\WkdHdrSwitch\settings.json`.

## Build from source

Requires the .NET 10 SDK or newer. Clone the repo and from the repo root:

### Debug build (development)

```powershell
dotnet build src\WkdHdrSwitch.csproj
```

Output at `src\bin\Debug\net10.0-windows\WkdHdrSwitch.exe`. The `.dll` and runtime config files need to stay alongside the EXE.

### Release, framework-dependent (~320 KB unpacked)

```powershell
dotnet publish src\WkdHdrSwitch.csproj -c Release -r win-x64 `
  -p:PublishSingleFile=false -p:SelfContained=false -o publish\fdd
```

Zip the `publish\fdd` folder for distribution. Targets need the .NET 10 Desktop Runtime.

### Release, self-contained (~123 MB unpacked)

```powershell
dotnet publish src\WkdHdrSwitch.csproj -c Release -r win-x64 `
  -p:PublishSingleFile=false -p:SelfContained=true -p:PublishReadyToRun=true -o publish\sc
```

Zip the `publish\sc` folder. Runs on a bare Win11 install.

Single-file publishing (`-p:PublishSingleFile=true`) works but trips heuristic AV detection on more machines than multi-file does.

## Files and folders the app writes

- `%LOCALAPPDATA%\WkdHdrSwitch\settings.json` - aliases, monitor order, hotkey bindings, and the serial numbers of the monitors it has seen (to recognise them again).
- `%LOCALAPPDATA%\WkdHdrSwitch\wkdhdrswitch.log` - diagnostic log of every API call, rotated at 1 MB.
- `%LOCALAPPDATA%\WkdHdrSwitch\.first-run-done` - marker so first-run autostart logic doesn't re-fire on every launch.
- `%LOCALAPPDATA%\WkdHdrSwitch\fatal.log` - written only if the app hits an unhandled exception.
- `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\WkdHdrSwitch` - autostart entry, managed by the tray's *Start with Windows* toggle.

## Uninstall / reset

Run [`cleanup.bat`](cleanup.bat) (double-click) or `.\cleanup.ps1` from PowerShell. It stops the running app, removes the autostart registry value, and deletes `%LOCALAPPDATA%\WkdHdrSwitch`. The EXE itself is left in place; delete it manually.

`-Force` skips the confirmation prompt: `.\cleanup.ps1 -Force`.

## Support

If this is useful to you, you can support development via [Ko-fi](https://ko-fi.com/V7V4Q4TFW) or [Patreon](https://patreon.com/wkdgg). Optional, never required.

## Acknowledgments

- [`Codectory/AutoActions`](https://github.com/Codectory/AutoActions) and [`res2k/HDRTray`](https://github.com/res2k/HDRTray) for prior art that proved the DisplayConfig HDR API works on real hardware.
- Microsoft's `wingdi.h` (Windows SDK 10.0.26100.0) for the canonical `DISPLAYCONFIG_*` struct layouts and bitfield offsets.

## License

[GPL-3.0-or-later](LICENSE).
