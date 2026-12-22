# Changelog

All notable changes to DingDetective are documented here.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project uses [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added
- GitHub Actions build, issue and pull request templates, contributing and security guides.
- README banner, video guide and FAQ links.

## [1.0.0] - 2026-12-21

First release.

### Added
- Live detection of device connects and disconnects (`WM_DEVICECHANGE`, WMI `Win32_DeviceChangeEvent` and a safety check) with friendly device names.
- History of device disconnects read from the Windows event logs (Kernel-PnP, System, Partition/Diagnostic), no admin needed.
- Flapping detection (3/4/5/8 events within 2/10/30/60 minutes) and a suspects ranking over 7/30/90 days with a per-day chart.
- Optional pop-up and custom .wav sound alerts for every device, only flapping devices, or watched devices.
- Details panel with vendor, VID:PID, port, hub, "Connected now" status and fix-it tips.
- CSV export and "Copy for forum" with serial numbers and Bluetooth addresses removed.
- Tray icon, Start with Windows, single instance, dark UI, per-monitor DPI awareness.
- Command-line options `--background`, `--quit`, `--selftest` and `--screenshot`.

[Unreleased]: https://github.com/PriyanshuGeTRekT/find-usb-device-disconnect-sound-windows/compare/v1.0.0...HEAD
[1.0.0]: https://github.com/PriyanshuGeTRekT/find-usb-device-disconnect-sound-windows/releases/tag/v1.0.0
