# DingDetective: find which USB device keeps making the disconnect sound on Windows

**Your PC keeps playing the USB connect/disconnect sound and you can't tell which device it is? DingDetective finds it.**
It is a small, free tool that names the device behind every random "ding-dong", shows which one keeps
connecting and disconnecting (flapping), and even reads the history Windows already logged, so you can
find the device that keeps disconnecting on Windows 11 or 10 even if the sound played before you opened the app.

![DingDetective ranking the devices that disconnected most in the last 30 days](docs/main.png)

## What it does

| | |
|---|---|
| **Names the culprit** | Every connect / disconnect with a real name ("Xbox Wireless Controller", "AULA F75Max"), not "USB Input Device" |
| **Reads the past** | Pulls device disconnects from the Windows event logs, no need to wait for the next ding |
| **Spots flapping** | A device that keeps coming and going is highlighted in red with a count (e.g. ×3 in 10 min) |
| **Suspects ranking** | All devices ranked by disconnects over 7/30/90 days, with a per-day chart |
| **Live alerts** | Optional pop-up and your own .wav sound the moment something connects or disconnects |
| **Share it** | Export to CSV, or "Copy for forum" (serial numbers and Bluetooth addresses removed) |

## Download

Get **DingDetective.exe** from the latest release:
https://github.com/PriyanshuGeTRekT/find-usb-device-disconnect-sound-windows/releases/latest

One portable .exe (about 250 KB). No installer, no admin rights. It needs the .NET Framework 4.8, which Windows 10 and 11 already include.

> DingDetective is not code-signed, so Windows SmartScreen may show "Windows protected your PC".
> Click **More info** and then **Run anyway**. The full source is here, and you can build it yourself (see below).

## Quick start

1. Download `DingDetective.exe` and run it.
2. Look at the banner: the **prime suspect** is the device that disconnected most often in the last 30 days.
3. Open the **Suspects** tab for the full ranking. Red rows are flapping (connecting and disconnecting again and again).
4. Leave it running in the tray. The next time the sound plays, the **Live** tab (and an optional pop-up) tells you exactly which device it was.
5. Fix it: unplug that device, try another port or cable, or follow the tips in the right-hand panel.

## Screenshots

| History from the Windows event logs | Live log (a virtual DVD drive mounted and ejected) |
|---|---|
| ![History](docs/history.png) | ![Live](docs/live.png) |

| Pop-up when it happens | Tray menu | Settings |
|---|---|---|
| ![Flapping pop-up](docs/toast.png) ![Disconnect pop-up](docs/toast-disconnect.png) | ![Tray menu](docs/tray-menu.png) | ![Settings](docs/settings.png) |

## Features

**Live detection.** DingDetective listens three ways at once: `WM_DEVICECHANGE` with `RegisterDeviceNotification`
for *all* device interface classes, the WMI `Win32_DeviceChangeEvent`, and a slow safety check. Each signal triggers a
diff of the present Plug and Play devices (the same list `Win32_PnPEntity` shows), so it catches USB, Bluetooth, HID,
audio, cameras, drives and monitors. A device that drops out and comes back faster than that diff is still caught through the interface notifications.

**Friendly names.** A USB keyboard shows up in Windows as several device nodes ("USB Composite Device",
"USB Input Device", "HID Keyboard Device"...). DingDetective merges them into one event and uses the best name it can find:
the name the device reports itself, the Bluetooth name you see in Settings, and the vendor from its VID (built-in table of common vendors).

**History from the event log.** It reads these logs (no admin needed):
- `Microsoft-Windows-Kernel-PnP/Device Management`, event 1010 ("surprise removed, missing on the bus") and 1011 (device failing). These are the disconnects.
- `Microsoft-Windows-Kernel-PnP/Configuration`, events 410/411/420 (driver started, problem starting, device removed).
- `System`, Kernel-PnP events 219 (driver failed to load) and 225 (an app blocked safe removal).
- `Microsoft-Windows-Partition/Diagnostic`, event 1006 for USB disks being attached.

**Flapping detection.** By default 3 or more events within 10 minutes counts as flapping (configurable: 3/4/5/8 events, 2/10/30/60 minutes).

**Alerts.** Pop-up for every device, only flapping devices, or only devices you marked with "Alert me about this device".
Optionally plays a sound: any .wav file you pick, or the Windows chime. "Pause alerts" is one click in the tray menu.

**Details panel.** Vendor, VID:PID, USB port and hub, what it is plugged into, when Windows last saw it arrive/leave,
"Connected now" status, a button that opens the device in Device Manager, and fix-it tips.

**Export.** CSV of the live log or the history (time, event, device, type, vendor, VID:PID, location, burst count, flapping, source, device ID).
"Copy for forum" puts a short summary on the clipboard with serial numbers and MAC addresses removed, ready for a help thread.

**Small things.** Tray icon, Start with Windows (optional), single instance, dark UI, per-monitor DPI aware.
The live log survives restarts (`%APPDATA%\DingDetective\live-log.tsv`).

## FAQ

**Why does Windows play the sound with nothing plugged in or out?**
Usually a device briefly loses power or connection: a USB port or hub going to sleep (selective suspend), a worn cable,
a wireless receiver or Bluetooth controller dropping out, a phone that keeps reconnecting while charging, or a monitor going to sleep.
DingDetective tells you which one it is.

**Is this a USBLogView alternative?**
It covers the same need: a log of USB device connects and disconnects. It adds friendly names, flapping detection, alerts and the
event-log history. It is not a copy of NirSoft's tool, and it doesn't use any of its code.

**Does it need admin rights?** No. Everything it reads is readable by a normal user.

**Does it change anything on my PC?** No. It only reads. "Start with Windows" adds one value under
`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, which it removes again when you switch it off.

**Why is a monitor in my list?** Monitors disconnect when they sleep or switch inputs, and Windows can play the sound for that too.
That's real data, so it stays in the list.

**What are "software devices"?** Audio endpoints, volume snapshots and virtual adapters. They are hidden by default because they don't
cause the hardware sound. Use the toggle to see them.

## Troubleshooting

- **History is empty**: your event logs may have been cleared, or the device events are older than the selected range. Pick 90 days in Settings, or leave DingDetective running and wait for the next ding.
- **The device only shows as "USB Composite Device" or a VID:PID**: the device doesn't report a name. Use the VID:PID and the port shown in the details panel, or unplug suspects one by one.
- **No pop-up appears**: check Settings → *Alert for* (maybe "Only watched" is selected) and that alerts aren't paused in the tray menu.
- **SmartScreen blocks it**: More info → Run anyway (the exe is not code-signed).
- **Something looks wrong**: run `DingDetective.exe --selftest report.txt` and attach the report to an issue (it contains no serial numbers).

## Build from source

Requirements: Windows and the .NET SDK (tested with SDK 8). It builds a .NET Framework 4.8 exe through the reference assemblies NuGet package, so no Visual Studio is needed.

```bat
build.bat
```

That builds the Release configuration and copies the exe to `dist\DingDetective.exe`. Other command-line options:

```bat
DingDetective.exe --background         start in the tray (used by "Start with Windows")
DingDetective.exe --quit               close the running instance
DingDetective.exe --selftest out.txt   run the built-in tests (event pipeline, flapping, CSV, masking, real logs, read-only)
DingDetective.exe --screenshot docs    render the screenshots in docs\ from this PC's real data, IDs masked
```

The self-test includes `WM_DEVICECHANGE` messages that were recorded on a real PC. To record your own, set the environment variable
`DINGDETECTIVE_RECORD=C:\path\record.txt` before starting the app. The icon is generated by `tools\make_icon.py` (needs Pillow).

## Privacy

DingDetective works entirely offline. It has no network code, no telemetry and no update check.
- **Reads:** the Plug and Play device list and device properties (names, IDs, ports) through SetupAPI, the Windows event logs listed above, and WMI device-change notifications.
- **Writes:** only `%APPDATA%\DingDetective\settings.ini` and `live-log.tsv`, CSV files you export, and the optional Run key for "Start with Windows".
- **Never:** changes drivers or power settings, disables devices, or sends anything anywhere.
- "Copy for forum" and the screenshots remove serial numbers and Bluetooth MAC addresses. Your own CSV exports keep full device IDs so you can look them up.

Tested on Windows 11 (64-bit). It should also run on Windows 10, since it only uses APIs that Windows 10 has, but I haven't tested it there.

## License

MIT, see [LICENSE](LICENSE). Copyright (c) 2026 PriyanshuGeTRekT.
