# Minimal Pomodoro

A lightweight Windows tray Pomodoro timer with a pixel tomato, focus and break sessions, and a local activity journal.

## Download

Get the latest Windows x64 ZIP from the [Releases](../../releases) page. Extract it and run `Minimal-Pomodoro.exe`. It does not require administrator privileges.

Windows may show a SmartScreen warning because the executable is not code-signed. Review the source and verify the SHA-256 checksum included in the release ZIP before running it.

## Features

- Windows notification-area countdown, including focus, break, paused, and final-seconds states
- Configurable focus and break durations
- Day, week, month, and year journal views
- English and Vietnamese UI
- Local data storage under `%LOCALAPPDATA%\PixelPomodoro`
- No account, network connection, updater, subscription, or fee

## Compatibility

Windows 10/11 x64. Built with C# WinForms and the .NET Framework included with Windows.

## Build

Run in PowerShell on Windows with the .NET Framework 4.x compiler available:

```powershell
.\build.ps1 -OutputName Minimal-Pomodoro.exe
```

Run the executable with `--self-test` to run its built-in checks.

## License

MIT. See [LICENSE](LICENSE).
