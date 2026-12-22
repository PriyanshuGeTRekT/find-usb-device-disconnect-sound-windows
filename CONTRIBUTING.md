# Contributing to DingDetective

Thanks for helping out! Bug reports, ideas and pull requests are all welcome.

## Building

You need Windows and the .NET SDK (tested with SDK 8). No Visual Studio is needed: the project targets
.NET Framework 4.8 through the reference assemblies NuGet package.

```bat
build.bat
```

This builds the Release configuration and copies the exe to `dist\DingDetective.exe`.
You can also run `dotnet build DingDetective.csproj -c Release` directly; that is what the GitHub Actions build does.

Before opening a pull request, please run the built-in self-test and check that it passes:

```bat
dist\DingDetective.exe --selftest report.txt
```

If you change the UI, `DingDetective.exe --screenshot docs` re-renders the screenshots in `docs\` with device IDs masked.

## Code style

- C# with `LangVersion` latest, targeting .NET Framework 4.8. No extra NuGet runtime dependencies, so the app stays a single small exe.
- Match the style of the surrounding code: 4-space indentation, braces on their own line, short focused methods.
- DingDetective only **reads**. Please don't add anything that changes drivers, power settings or devices, and don't add network code or telemetry.
- If you work around a Windows quirk, leave a short comment explaining why, so it doesn't get "cleaned up" later.
- Keep the UI text plain and friendly.

## Reporting bugs

Use the [bug report form](https://github.com/PriyanshuGeTRekT/find-usb-device-disconnect-sound-windows/issues/new?template=bug_report.yml).
Please include your Windows version (run `winver`), the DingDetective version, the steps to reproduce, and what you expected vs. what happened.
A self-test report (`DingDetective.exe --selftest report.txt`) helps a lot.

Ideas and questions go to [Discussions](https://github.com/PriyanshuGeTRekT/find-usb-device-disconnect-sound-windows/discussions).

## Privacy reminder

Issues are public and permanent. Logs, file paths and reports can contain your Windows username
(for example `C:\Users\yourname\...`), your PC's name, or device serial numbers. Please replace your username with
`USERNAME` and remove serials before pasting anything. The self-test report and "Copy for forum" already remove
serial numbers and Bluetooth addresses.

## License

By contributing, you agree that your contributions are licensed under the [MIT License](LICENSE).
