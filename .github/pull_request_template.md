## What this changes

<!-- A sentence or two. Link an issue with "Fixes #123" if there is one. -->

## Why

<!-- What problem does it solve? If it works around a Windows quirk, please say so in a code comment too. -->

## How it was tested

Please tick what you actually ran.

- [ ] `build.bat` builds without errors
- [ ] `dist\DingDetective.exe --selftest report.txt` passes
- [ ] Plugged / unplugged a real device and it showed up in the Live tab
- [ ] History and Suspects tabs still load
- [ ] Screenshots re-rendered with `--screenshot docs` (only if the UI changed)

Windows version:

## Checklist

- [ ] No usernames, machine names, serial numbers or MAC addresses in code, docs, screenshots or logs
- [ ] DingDetective still only reads (no driver/power changes, no network code)
- [ ] CHANGELOG.md updated under "Unreleased"
