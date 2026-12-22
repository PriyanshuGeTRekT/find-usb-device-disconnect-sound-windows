<div align="center">

<img src="docs/icon.png" width="96" alt="DingDetective icon">

# DingDetective

**Find which USB device keeps making the disconnect sound on Windows.**

A small, free tool that names the device behind every random "ding-dong", even the ones that played before you opened it.

**[Download](https://github.com/PriyanshuGeTRekT/find-usb-device-disconnect-sound-windows/releases/latest/download/DingDetective.exe)** · [Video guide](https://youtu.be/-_-o8nRvWsc) · [FAQ](#faq) · [Report a bug](https://github.com/PriyanshuGeTRekT/find-usb-device-disconnect-sound-windows/issues/new?template=bug_report.yml)

[![Latest release](https://img.shields.io/github/v/release/PriyanshuGeTRekT/find-usb-device-disconnect-sound-windows?style=flat-square&color=FFB938)](https://github.com/PriyanshuGeTRekT/find-usb-device-disconnect-sound-windows/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/PriyanshuGeTRekT/find-usb-device-disconnect-sound-windows/total?style=flat-square&color=FFB938)](https://github.com/PriyanshuGeTRekT/find-usb-device-disconnect-sound-windows/releases)
[![Stars](https://img.shields.io/github/stars/PriyanshuGeTRekT/find-usb-device-disconnect-sound-windows?style=flat-square&color=FFB938)](https://github.com/PriyanshuGeTRekT/find-usb-device-disconnect-sound-windows/stargazers)
[![Build](https://img.shields.io/github/actions/workflow/status/PriyanshuGeTRekT/find-usb-device-disconnect-sound-windows/build.yml?branch=main&style=flat-square&label=build)](https://github.com/PriyanshuGeTRekT/find-usb-device-disconnect-sound-windows/actions/workflows/build.yml)
[![License: MIT](https://img.shields.io/github/license/PriyanshuGeTRekT/find-usb-device-disconnect-sound-windows?style=flat-square&color=FFB938)](LICENSE)
<br>
![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?style=flat-square&logo=windows)
![Size 251 KB](https://img.shields.io/badge/size-251%20KB-FFB938?style=flat-square)
![No install](https://img.shields.io/badge/no-install-FFB938?style=flat-square)
![No admin](https://img.shields.io/badge/no-admin-FFB938?style=flat-square)

<a href="https://github.com/PriyanshuGeTRekT/find-usb-device-disconnect-sound-windows/releases/latest"><img src="docs/banner.png" width="100%" alt="DingDetective: find the device behind the random USB disconnect sound"></a>

</div>

## Why

Your PC keeps playing the USB connect/disconnect sound, but nothing was plugged in or out, and Windows doesn't tell you
which device it was. DingDetective names the device behind every random sound, shows which one keeps connecting and
disconnecting (flapping), and reads the history Windows already logged. So you can find the device that keeps
disconnecting on Windows 11 or 10, even if the sound played before you opened the app.

## What you get

- **Names the culprit.** Every connect and disconnect with a real name ("Xbox Wireless Controller", "AULA F75Max"), not "USB Input Device".
- **Reads the past.** Pulls device disconnects from the Windows event logs, so you don't have to wait for the next ding.
- **Spots flapping.** A device that keeps coming and going is highlighted in red with a count (e.g. ×3 in 10 min).
- **Suspects ranking.** All devices ranked by disconnects over 7, 30 or 90 days, with a per-day chart.
- **Live alerts.** An optional pop-up and your own .wav sound the moment something connects or disconnects.
- **Share it.** Export to CSV, or "Copy for forum" with serial numbers and Bluetooth addresses removed.
- **Tiny and offline.** One portable ~250 KB exe, no installer, no admin rights, no network code.

## Install

| Platform | Get it |
|---|---|
| Windows 10 / 11 | [**DingDetective.exe**](https://github.com/PriyanshuGeTRekT/find-usb-device-disconnect-sound-windows/releases/latest/download/DingDetective.exe) (portable, about 250 KB) |
| Build from source | See [Build from source](#build-from-source) |

It needs the .NET Framework 4.8, which Windows 10 and 11 already include.

> **Windows SmartScreen:** DingDetective is not code-signed, so Windows may show "Windows protected your PC".
> Click **More info** and then **Run anyway**. The full source is here, and you can build it yourself.

## Watch the guide

<a href="https://youtu.be/-_-o8nRvWsc"><img src="https://img.youtube.com/vi/-_-o8nRvWsc/maxresdefault.jpg" width="560" alt="Watch the video guide"></a>

Shorts: [Random USB disconnect sound? Find which device it is](https://youtube.com/shorts/V8h_5XhP32M) · [Catch the device making the USB sound, live](https://youtube.com/shorts/YX1aF-4ybgk)

## Screenshots

| | |
|---|---|
| ![Suspects ranked by disconnects in the last 30 days](docs/main.png)<br>Suspects: devices ranked by disconnects | ![History read from the Windows event logs](docs/history.png)<br>History from the Windows event logs |
| ![Live log of a virtual DVD drive being mounted and ejected](docs/live.png)<br>Live log (a virtual DVD drive mounted and ejected) | ![Settings window](docs/settings.png)<br>Settings |
| ![Pop-up for a flapping device](docs/toast.png) ![Pop-up for a disconnect](docs/toast-disconnect.png)<br>Pop-ups when it happens | ![Tray menu](docs/tray-menu.png)<br>Tray menu |

## Quick start

1. Download `DingDetective.exe` and run it.
2. Look at the banner: the **prime suspect** is the device that disconnected most often in the last 30 days.
3. Open the **Suspects** tab for the full ranking. Red rows are flapping (connecting and disconnecting again and again).
4. Leave it running in the tray. The next time the sound plays, the **Live** tab (and an optional pop-up) tells you exactly which device it was.
5. Fix it: unplug that device, try another port or cable, or follow the tips in the right-hand panel.

## Features in detail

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

## Settings

| Setting | What it does |
|---|---|
| Pop-up when a device connects or disconnects | Small card in the corner with the device name and time (on by default) |
| Alert for | Every device, only flapping devices, or only devices you watch |
| Play my own sound | A .wav file of your choice, or the Windows chime (off by default) |
| Flapping = this many events / within | 3, 4, 5 or 8 events within 2, 10, 30 or 60 minutes (default 3 in 10 minutes) |
| History to read | 7, 30 or 90 days of event logs (default 30) |
| Show software and virtual devices | Audio endpoints, volume snapshots and virtual adapters (hidden by default) |
| Start with Windows | Starts quietly in the tray, so no ding goes unrecorded |
| Keep watching in the tray when closed | The × button hides the window instead of exiting (on by default) |

Settings are stored in `%APPDATA%\DingDetective\settings.ini`.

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

**Does it work on Windows 10?** It only uses APIs that Windows 10 has, so it should, but it has only been tested on Windows 11 (64-bit) so far.
If you try it on Windows 10, a quick note in [Discussions](https://github.com/PriyanshuGeTRekT/find-usb-device-disconnect-sound-windows/discussions) helps.

## Troubleshooting

- **History is empty**: your event logs may have been cleared, or the device events are older than the selected range. Pick 90 days in Settings, or leave DingDetective running and wait for the next ding.
- **The device only shows as "USB Composite Device" or a VID:PID**: the device doesn't report a name. Use the VID:PID and the port shown in the details panel, or unplug suspects one by one.
- **No pop-up appears**: check Settings → *Alert for* (maybe "Only watched" is selected) and that alerts aren't paused in the tray menu.
- **SmartScreen blocks it**: More info → Run anyway (the exe is not code-signed).
- **Something looks wrong**: run `DingDetective.exe --selftest report.txt` and attach the report to an [issue](https://github.com/PriyanshuGeTRekT/find-usb-device-disconnect-sound-windows/issues/new?template=bug_report.yml) (it contains no serial numbers).

## Privacy

DingDetective works entirely offline. It has no network code, no telemetry and no update check.
- **Reads:** the Plug and Play device list and device properties (names, IDs, ports) through SetupAPI, the Windows event logs listed above, and WMI device-change notifications.
- **Writes:** only `%APPDATA%\DingDetective\settings.ini` and `live-log.tsv`, CSV files you export, and the optional Run key for "Start with Windows".
- **Never:** changes drivers or power settings, disables devices, or sends anything anywhere.
- "Copy for forum" and the screenshots remove serial numbers and Bluetooth MAC addresses. Your own CSV exports keep full device IDs so you can look them up.

Tested on Windows 11 (64-bit). It should also run on Windows 10, since it only uses APIs that Windows 10 has, but it hasn't been tested there yet.

## Build from source

Requirements: Windows and the .NET SDK (tested with SDK 8). It builds a .NET Framework 4.8 exe through the reference assemblies NuGet package, so no Visual Studio is needed.

```bat
build.bat
```

That builds the Release configuration and copies the exe to `dist\DingDetective.exe`. Every push is also built by
[GitHub Actions](https://github.com/PriyanshuGeTRekT/find-usb-device-disconnect-sound-windows/actions/workflows/build.yml), which uploads the exe as an artifact.

Command-line options:

```bat
DingDetective.exe --background         start in the tray (used by "Start with Windows")
DingDetective.exe --quit               close the running instance
DingDetective.exe --selftest out.txt   run the built-in tests (event pipeline, flapping, CSV, masking, real logs, read-only)
DingDetective.exe --screenshot docs    render the screenshots in docs\ from this PC's real data, IDs masked
```

The self-test includes `WM_DEVICECHANGE` messages that were recorded on a real PC. To record your own, set the environment variable
`DINGDETECTIVE_RECORD=C:\path\record.txt` before starting the app. The icon is generated by `tools\make_icon.py` (needs Pillow).

## More free tools by PriyanshuGeTRekT

| Tool | What it does |
|---|---|
| [SoundFlip](https://github.com/PriyanshuGeTRekT/SoundFlip) | Switch audio output (headset ↔ speakers) with one hotkey |
| [PingPulse](https://github.com/PriyanshuGeTRekT/PingPulse) | Live ping, jitter & packet-loss monitor: is it your Wi-Fi or your ISP? |
| [ShortsCut](https://github.com/PriyanshuGeTRekT/ShortsCut) | Turn horizontal videos into 9:16 Shorts, TikToks & Reels |
| [MonitorPin](https://github.com/PriyanshuGeTRekT/open-app-on-specific-monitor-windows) | Make any app always open on the monitor you choose |
| [SleepWhenDone](https://github.com/PriyanshuGeTRekT/shutdown-pc-when-download-finishes) | Shut down or sleep when a download or program finishes |
| [MicLock](https://github.com/PriyanshuGeTRekT/lock-microphone-volume-windows) | Lock your microphone volume so apps can't change it |
| [EarGuard](https://github.com/PriyanshuGeTRekT/windows-max-volume-limiter-headphones) | Set a max volume limit per headphone or speaker |
| [CursorCage](https://github.com/PriyanshuGeTRekT/lock-mouse-to-monitor-while-gaming) | Lock your mouse to one monitor while gaming |
| [SleepSleuth](https://github.com/PriyanshuGeTRekT/why-wont-my-pc-sleep-windows) | Find out why your PC won't sleep and what woke it |
| [WinClicker](https://github.com/PriyanshuGeTRekT/WinClicker) | Auto clicker that clicks in the background |
| [Brightness Tray](https://github.com/PriyanshuGeTRekT/Universal-Monitor-Brightness-control) | Brightness slider for every monitor |
| [Solstice](https://github.com/PriyanshuGeTRekT/solstice-pc-game-streaming-sunshine-moonlight) | One-click PC game streaming to a ROG Ally / handheld |
| [Claude Profile Switcher](https://github.com/PriyanshuGeTRekT/Claude-Code-Desktop-Switcher) | Several Claude desktop accounts at once (unofficial; Win · Mac · Linux) |
| [AgentDeck](https://github.com/PriyanshuGeTRekT/AI-harness-Character-creator) | One GUI to configure your AI coding agents (Win · Mac · Linux) |
| [Clash Rekt Bot](https://github.com/PriyanshuGeTRekT/Clashofclans-REKTBOT) | Free Clash of Clans farming bot (Win · Mac · Linux) |
| [Warden](https://github.com/PriyanshuGeTRekT/warden-mac-safety-check-scam-shield) | Safety check + tech-support scam shield (macOS) |
| [Hearth](https://github.com/PriyanshuGeTRekT/hearth-simple-mac-for-seniors) | Simple big-button Mac for seniors (macOS) |
| [Mulligan](https://github.com/PriyanshuGeTRekT/mulligan-undo-deleted-files-mac) | Undo deleted files on Mac (macOS) |
| [MacMate](https://github.com/PriyanshuGeTRekT/macmate-macos-all-in-one-tool) | All-in-one menu bar app (macOS) |

More guides on the [GET REKT YouTube channel](https://www.youtube.com/channel/UCMAALSgiUMjkYTxhzrQhMsg).

## Contributing

Bug reports, ideas and pull requests are welcome. See [CONTRIBUTING.md](CONTRIBUTING.md) for how to build, the code style,
and how to report a bug. Security issues: see [SECURITY.md](SECURITY.md).

## License

MIT © 2026 PriyanshuGeTRekT. See [LICENSE](LICENSE).
