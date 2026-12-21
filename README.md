# Simple Display Switcher

A lightweight, single-file Windows utility (GUI + silent CLI) for saving and switching multi-monitor layouts—including disconnecting your primary display—using Windows' native `DisplayConfig` API.

Built in pure C# 5 with zero external dependencies or third-party packages. It compiles directly with the `csc.exe` compiler already included in Windows 10 and 11.

## Features

- **Exact layout snapshots:** Saves and restores active monitors, screen coordinates, resolutions, orientation, refresh rates, and which display is set as **Main display**.
- **Survives reboots:** Remaps Windows' temporary GPU adapter (`LUID`) and target IDs using each monitor's `monitorDevicePath`.
- **Disconnects your primary screen cleanly:** Moving **Main display** to a screen that stays active before saving lets you toggle your usual primary monitor off and back on with one switch.
- **Minimal GUI + system tray:** Lists active displays and saved `.cfg` profiles, double-click to switch, and minimizes to the system tray for two-click switching.
- **Silent CLI mode:** Supports `load` and `save` arguments with no console window flash, so profiles work directly from desktop shortcuts or scripts.
- **Tiny footprint:** Compiles to a single standalone `.exe` (~56 KB with the embedded icon) with no background service required when closed.

## Requirements

- Windows 10 or Windows 11 (uses built-in .NET Framework 4.x)

## Getting Started

Download `SimpleDisplaySwitcher.exe` from the **Releases** page, or compile `SimpleDisplaySwitcher.cs` yourself using `build.bat` or the command below.

> **Note:** Prebuilt unsigned executables may trigger a Windows SmartScreen warning. If you prefer, inspect `SimpleDisplaySwitcher.cs` and compile it locally.

## Usage

### 1. Important: Use the right Windows setting

If you are on Windows 11 Enterprise or Pro for Workstations, leave **Remove display from desktop** (under **Settings → System → Display → Advanced display**) set to **Off** permanently. That toggle enables Windows' Specialized Display mode, which locks a monitor away from `SetDisplayConfig`.

Instead, always disconnect monitors using **Disconnect this display** on the main **Settings → System → Display** page.

### 2. Save your profiles (GUI)

1. Run `SimpleDisplaySwitcher.exe`.
2. **Save your full layout (e.g., `home`):** With all monitors active at your preferred positions, refresh rates, and **Main display**, enter `home` and click **Save Current**.
3. **Set up your alternate layout (e.g., `work`):**
   - Open **Settings → System → Display**.
   - If you want to turn off your regular primary monitor, select a monitor that is **staying on**, expand **Multiple displays**, and check **Make this my main display** first.
   - Select each monitor you want turned off, open the dropdown next to **Identify**, and choose **Disconnect this display**.
4. Return to `SimpleDisplaySwitcher.exe`, click **Refresh**, enter `work`, and click **Save Current**.

Profiles are saved as `.cfg` files in the same folder as `SimpleDisplaySwitcher.exe`.

### 3. Switch profiles

- **Window:** Double-click a profile name (or select it and click **Apply Selected**).
- **System tray:** With **Minimize to system tray** checked, minimize the app and right-click the tray icon to switch directly.
- **Desktop shortcuts / CLI:** Pass `load` or `save` with a path to the `.cfg` file (no terminal window opens):

```cmd
"C:\path\to\SimpleDisplaySwitcher.exe" load "C:\path\to\work.cfg"
"C:\path\to\SimpleDisplaySwitcher.exe" load "C:\path\to\home.cfg"
"C:\path\to\SimpleDisplaySwitcher.exe" save "C:\path\to\custom.cfg"
```

Relative profile paths automatically resolve against `SimpleDisplaySwitcher.exe`'s folder if not found in the current working directory, so desktop shortcuts don't need a "Start in" folder set.

*(Windows tip: Turn on **Remember window locations based on monitor connection** under **Settings → System → Display → Multiple displays** so open apps return to their usual screens when you switch back.)*

## Building from Source

Double-click `build.bat`, or run this manually from Command Prompt or PowerShell in this folder:

```cmd
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /target:winexe /win32icon:monitor.ico /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:SimpleDisplaySwitcher.exe SimpleDisplaySwitcher.cs
```

- Remove `/win32icon:monitor.ico` if you want to compile without the custom icon.
- `/target:winexe` prevents a terminal window from opening alongside the GUI.

## Limitations

- **Does not manage HDR or color profiles:** Focuses on topology, coordinates, resolution, refresh rate, and primary display assignment.
- **Not for Specialized Displays:** Cannot toggle **Remove display from desktop** on/off.
- **Dual-GPU / hybrid laptops:** On laptops with hybrid display routing where a monitor's source and target span different GPUs, adapter remapping may not restore the layout cleanly.
- **Port/cable changes:** If you move a monitor to a different GPU port or replace a cable, re-save the affected `.cfg` files so the updated `monitorDevicePath` is recorded.
- **Connected monitors only:** Every monitor saved inside a `.cfg` file must be connected and detected when loading that profile.

## License

MIT
