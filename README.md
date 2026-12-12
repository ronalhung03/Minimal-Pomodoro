# Minimal Pomodoro

**A tiny pixel tomato. One clear timer. Less setup between you and starting.**

Pomodoro should help you begin, not give you another system to manage. Pick a focus length, start, and keep the countdown in the Windows tray. No account, task setup, subscription, or complicated workflow.

<p align="center">
  <a href="https://github.com/ronalhung03/Minimal-Pomodoro/releases/latest"><strong>Download for Windows</strong></a>
  &nbsp; · &nbsp;
  <a href="https://ronalhung03.github.io/Minimal-Pomodoro/">Open the quick guide</a>
</p>

![Minimal Pomodoro timer with pixel tomato and focus countdown](docs/assets/timer.png)

## Start in three steps

1. Download the Windows x64 ZIP from [Releases](https://github.com/ronalhung03/Minimal-Pomodoro/releases/latest) and extract it.
2. Open `Minimal-Pomodoro.exe`.
3. Choose **25, 30, 45, 60, or 90 minutes**, then start focusing.

The app stays in the Windows notification area. If you do not see the tomato timer, open the `^` tray overflow beside the clock.

## Keep the rhythm simple

- **Focus:** choose a preset or enter a duration. The tray clock shows the time left.
- **Break:** when focus ends, choose 5, 10, 15 minutes, or enter your own. The tray turns green while break time runs.
- **Pause:** the timer turns yellow so you can see it is paused. Resume when ready.
- **Journal:** review focus and break time by day, week, month, or year. The month view uses a compact activity heatmap; the year view compares focus and break time.

![Monthly journal heatmap](docs/assets/month.png)

![Yearly focus and break chart](docs/assets/year.png)

## Small by design

No account, ads, subscription, or network sync. Your settings and journal stay on your computer in `%LOCALAPPDATA%\PixelPomodoro`. The app is free under the [MIT License](LICENSE).

**Windows note:** this release is not code-signed. SmartScreen may show an unknown-publisher warning. The release ZIP includes a SHA-256 checksum and the source code; you can review them before running the app.

## Build from source

Windows 10/11 x64 with .NET Framework 4.x:

```powershell
.\build.ps1 -OutputName Minimal-Pomodoro.exe
```

## Language

The app supports Vietnamese and English. Open the tray context menu and choose your language.

---

Made to make starting feel easy.
