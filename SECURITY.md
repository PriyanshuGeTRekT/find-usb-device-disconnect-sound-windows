# Security policy

## Supported versions

| Version | Supported |
|---|---|
| 1.0.x (latest release) | Yes |
| Older builds | No, please update to the [latest release](https://github.com/PriyanshuGeTRekT/find-usb-device-disconnect-sound-windows/releases/latest) |

## Reporting a vulnerability

Please **don't** open a public issue for security problems.

Report it privately through GitHub Security Advisories:
[Report a vulnerability](https://github.com/PriyanshuGeTRekT/find-usb-device-disconnect-sound-windows/security/advisories/new)
(the **Security** tab → **Report a vulnerability**).

Include what you found, the steps to reproduce it, the DingDetective and Windows versions, and the impact you expect.
You should get a reply within a few days. Once a fix is released, the advisory will be published and you'll be credited if you like.

## Scope

DingDetective runs as a normal user, has no network code and only reads device information and event logs.
It writes only its own settings and log in `%APPDATA%\DingDetective`, CSV files you export, and an optional
"Start with Windows" value under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.

Note that the release exe is not code-signed. Only download it from this repository's
[Releases page](https://github.com/PriyanshuGeTRekT/find-usb-device-disconnect-sound-windows/releases).
