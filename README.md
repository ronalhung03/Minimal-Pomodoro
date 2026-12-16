# Minimal Pomodoro

**Ever wish your focus timer lived right on your Windows taskbar?**

Switching windows just to check your study or work timer breaks your flow. Minimal Pomodoro keeps the countdown in the notification area: always a glance away, never another productivity system to manage.

<p align="center">
  <a href="https://github.com/ronalhung03/Minimal-Pomodoro/releases/latest"><strong>Download for Windows</strong></a>
  &nbsp; · &nbsp;
  <a href="https://ronalhung03.github.io/Minimal-Pomodoro/">Explore the app</a>
</p>

![Minimal Pomodoro timer](docs/assets/timer.png)

## Start in three steps

1. Download the Windows x64 ZIP from [Releases](https://github.com/ronalhung03/Minimal-Pomodoro/releases/latest) and extract it.
2. Open `Minimal-Pomodoro.exe` — no administrator access needed.
3. Choose **25, 30, 45, 60, or 90 minutes**, then start focusing.

The app runs in the Windows notification area. If you do not see the timer, open the `^` overflow beside the clock.

## Focus, rest, review

- **Focus:** choose a preset or enter a duration. The tray clock updates as time passes.
- **Break:** when focus ends, choose 5, 10, 15 minutes, or enter your own duration. The tray turns green while you rest.
- **Pause:** the timer turns yellow. Resume when you are ready.
- **Journal:** review focus and break time by day, week, month, and year. See sessions, a monthly heatmap, the five days with the most focus time each week, and a yearly comparison.

## Add or edit sessions in Day

Open **Journal** from the tray menu, select **Day**, and choose the date. These controls are available in [v2.0.27](https://github.com/ronalhung03/Minimal-Pomodoro/releases/tag/v2.0.27).

1. **Add a session.** Select **Add session**, choose **Focus** or **Break**, enter the start time and duration, and select **Save**.
2. **Edit a session.** Select a recorded row, choose **Edit**, correct the start time or duration, and select **Save**.

Enter the start time as `HH:mm` and the duration as minutes and seconds, such as `45:30`. Saved changes update your journal totals.

![Day journal in v2.0.27 with Add session and Edit controls](docs/assets/day-v2.0.27.png)

## Designed to stay out of your way

No account, ads, subscription, or cloud sync. Your settings and journal stay on your computer in `%LOCALAPPDATA%\PixelPomodoro`. The app is free and open source under the [MIT License](LICENSE). The app interface supports **English and Vietnamese**.

**Windows note:** this release is not code-signed, so SmartScreen may show an unknown-publisher warning. The release ZIP includes the source code and a SHA-256 checksum for review.

## Build from source

Windows 10/11 x64 with .NET Framework 4.x:

```powershell
.\build.ps1 -OutputName Minimal-Pomodoro.exe
```

---

Made to make starting feel easy.
