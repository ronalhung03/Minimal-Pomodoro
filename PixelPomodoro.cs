using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Media;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Minimal Pomodoro")]
[assembly: AssemblyProduct("Minimal Pomodoro")]
[assembly: AssemblyDescription("A small Pomodoro timer for the Windows notification area")]
[assembly: AssemblyVersion("2.0.28.0")]
[assembly: AssemblyFileVersion("2.0.28.0")]

internal static class Program
{
    internal const string AppName = "Minimal Pomodoro";

    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--self-test")
        {
            Countdown.Verify();
            SessionJournal.Verify();
            ActivityJournal.Verify();
            GoalTimeInput.Verify();
            Locale.Verify();
            TrayTimer.VerifyIcon();
            TrayTimer.VerifyAlert();
            PomodoroPanel.Verify();
            return;
        }

        bool first;
        using (var instance = new Mutex(true, @"Local\PixelPomodoro", out first))
        {
            if (!first)
                return;

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var tray = new TrayTimer())
                Application.Run(tray);
        }
    }
}

internal enum TomatoMood { Ready, Focus, Paused, Done, Rest, RestPaused, RestDone }

internal sealed class Countdown
{
    private TimeSpan remaining;
    private TimeSpan deadline;
    internal int Minutes { get; private set; }
    internal TomatoMood Mood { get; private set; }
    internal TimeSpan InterruptedFocus { get; private set; }
    internal bool Running { get { return Mood == TomatoMood.Focus || Mood == TomatoMood.Rest; } }
    internal bool IsRest { get { return Mood == TomatoMood.Rest || Mood == TomatoMood.RestPaused; } }
    internal bool Waiting { get { return Mood == TomatoMood.Done || Mood == TomatoMood.RestDone; } }

    internal Countdown(int minutes) { ChangeDuration(minutes); }

    internal void ChangeDuration(int minutes)
    {
        Minutes = minutes;
        if (Mood == TomatoMood.Ready)
            Reset();
    }

    internal void Reset()
    {
        Mood = TomatoMood.Ready;
        remaining = TimeSpan.FromMinutes(Minutes);
        InterruptedFocus = TimeSpan.Zero;
    }

    internal TimeSpan RemainingAt(TimeSpan now)
    {
        TimeSpan time = Running ? deadline - now : remaining;
        return time > TimeSpan.Zero ? time : TimeSpan.Zero;
    }

    internal int Seconds(TimeSpan now)
    {
        return (int)Math.Ceiling(RemainingAt(now).TotalSeconds);
    }

    internal void Restore(TomatoMood mood, TimeSpan time, TimeSpan now, TimeSpan interruptedFocus = default(TimeSpan))
    {
        Mood = mood;
        remaining = time;
        deadline = now + time;
        InterruptedFocus = interruptedFocus;
    }


    internal bool WarningFlash(TimeSpan now)
    {
        if (!Running)
            return false;

        double milliseconds = (deadline - now).TotalMilliseconds;
        return milliseconds > 0 && milliseconds <= 3000 &&
            (int)((3000 - milliseconds) / 375) % 2 == 0;
    }

    internal void Toggle(TimeSpan now)
    {
        if (Waiting)
            return;

        if (Running)
        {
            remaining = deadline - now;
            Mood = IsRest ? TomatoMood.RestPaused : TomatoMood.Paused;
            return;
        }

        deadline = now + remaining;
        Mood = IsRest ? TomatoMood.Rest : TomatoMood.Focus;
    }

    internal bool StartBreak(int minutes, TimeSpan now)
    {
        if (minutes < 1 || minutes > 99)
            return false;

        if (Mood == TomatoMood.Focus || Mood == TomatoMood.Paused)
        {
            TimeSpan left = RemainingAt(now);
            if (left <= TimeSpan.Zero)
                return false;
            InterruptedFocus = left;
        }
        else if (Mood != TomatoMood.Done)
            return false;

        deadline = now + TimeSpan.FromMinutes(minutes);
        Mood = TomatoMood.Rest;
        return true;
    }

    internal bool Advance(TimeSpan now)
    {
        if (!Running || now < deadline)
            return false;

        if (IsRest)
            EndBreak();
        else
            Finish(TomatoMood.Done);
        return true;
    }

    internal void EndBreak()
    {
        if (!IsRest)
            return;
        if (InterruptedFocus > TimeSpan.Zero)
        {
            Mood = TomatoMood.Paused;
            remaining = InterruptedFocus;
            InterruptedFocus = TimeSpan.Zero;
        }
        else
            Finish(TomatoMood.RestDone);
    }

    private void Finish(TomatoMood next)
    {
        remaining = TimeSpan.Zero;
        Mood = next;
    }

    internal static void Verify()
    {
        var zero = TimeSpan.Zero;
        var clock = new Countdown(1);
        clock.Toggle(zero);
        if (clock.WarningFlash(TimeSpan.FromMilliseconds(56999)) ||
            !clock.WarningFlash(TimeSpan.FromMilliseconds(57000)) ||
            clock.WarningFlash(TimeSpan.FromMilliseconds(57400)) ||
            !clock.WarningFlash(TimeSpan.FromMilliseconds(57800)) ||
            clock.WarningFlash(TimeSpan.FromSeconds(60)))
            Environment.Exit(24);
        if (clock.Seconds(TimeSpan.FromMilliseconds(1450)) != 59)
            Environment.Exit(1);
        clock.Toggle(TimeSpan.FromSeconds(10));
        if (clock.Seconds(TimeSpan.FromHours(1)) != 50 || clock.Mood != TomatoMood.Paused)
            Environment.Exit(2);
        clock.Toggle(TimeSpan.FromHours(1));
        if (!clock.Advance(TimeSpan.FromHours(2)) || clock.Mood != TomatoMood.Done ||
            clock.Advance(TimeSpan.FromHours(3)) || clock.StartBreak(0, zero))
            Environment.Exit(3);
        clock.Toggle(zero);
        if (clock.Mood != TomatoMood.Done || !clock.StartBreak(5, zero) || clock.Seconds(zero) != 300)
            Environment.Exit(4);

        clock.Toggle(TimeSpan.FromSeconds(60));
        clock.ChangeDuration(25);
        if (clock.Mood != TomatoMood.RestPaused || clock.Seconds(TimeSpan.FromHours(1)) != 240)
            Environment.Exit(7);
        clock.Toggle(TimeSpan.FromHours(1));
        if (!clock.Advance(TimeSpan.FromHours(2)) || clock.Mood != TomatoMood.RestDone ||
            clock.Advance(TimeSpan.FromHours(2)))
            Environment.Exit(8);
        clock.Reset();
        clock.Toggle(zero);
        if (clock.Mood != TomatoMood.Focus || clock.Seconds(zero) != 1500)
            Environment.Exit(9);
        if (!clock.Advance(TimeSpan.FromMinutes(25)) || !clock.StartBreak(99, zero))
            Environment.Exit(13);
        foreach (int minutes in new[] { 5, 10, 15, 17 })
        {
            var session = new Countdown(1);
            session.Toggle(zero);
            var endOfFocus = TimeSpan.FromMinutes(1);
            if (!session.Advance(endOfFocus) || !session.StartBreak(minutes, endOfFocus) ||
                session.Seconds(endOfFocus) != minutes * 60)
                Environment.Exit(19);
        }

        clock.EndBreak();
        if (clock.Mood != TomatoMood.RestDone || clock.Running)
            Environment.Exit(14);
    }
}

internal enum ClockFace { Full, Split, Border, Fold }

internal sealed class TrayTimer : ApplicationContext
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PixelPomodoro", "minutes.txt");
    private static readonly Color Ink = Color.FromArgb(45, 32, 48);
    private static readonly Color Cream = Color.FromArgb(255, 236, 218);
    private static readonly Color Coral = Color.FromArgb(255, 144, 153);
    private static readonly Color PauseGold = Color.FromArgb(255, 208, 109);
    private static readonly Color Mint = Color.FromArgb(172, 231, 188);
    private static readonly string LanguagePath = Path.Combine(Path.GetDirectoryName(SettingsPath), "language.txt");
    private static readonly string FacePath = Path.Combine(Path.GetDirectoryName(SettingsPath), "clock-face.txt");
    private static readonly string[] Digits = {
        "011110" + "111111" + "110011" + "110011" + "110011" + "110011" + "110011" + "110011" + "110011" + "111111" + "011110",
        "001100" + "011100" + "111100" + "001100" + "001100" + "001100" + "001100" + "001100" + "001100" + "111111" + "111111",
        "011110" + "111111" + "110011" + "000011" + "000110" + "001100" + "011000" + "110000" + "110000" + "111111" + "111111",
        "111110" + "111111" + "000011" + "000011" + "001110" + "001110" + "000011" + "000011" + "000011" + "111111" + "111110",
        "000110" + "001110" + "011110" + "110110" + "110110" + "110110" + "111111" + "111111" + "000110" + "000110" + "000110",
        "111111" + "111111" + "110000" + "110000" + "111110" + "111111" + "000011" + "000011" + "110011" + "111111" + "011110",
        "011110" + "111110" + "110000" + "110000" + "111110" + "111111" + "110011" + "110011" + "110011" + "111111" + "011110",
        "111111" + "111111" + "000011" + "000110" + "000110" + "001100" + "001100" + "011000" + "011000" + "011000" + "011000",
        "011110" + "111111" + "110011" + "110011" + "111111" + "011110" + "111111" + "110011" + "110011" + "111111" + "011110",
        "011110" + "111111" + "110011" + "110011" + "111111" + "011111" + "000011" + "000011" + "000011" + "111111" + "011110"
    };


    private readonly Stopwatch uptime = Stopwatch.StartNew();
    private readonly Countdown clock = new Countdown(ReadMinutes());
    private readonly ActivityJournal journal = new ActivityJournal(
        Path.Combine(Path.GetDirectoryName(SettingsPath), "activity.bin"), TimeZoneInfo.Local);
    private readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer();
    private readonly System.Windows.Forms.Timer clickDelay = new System.Windows.Forms.Timer();
    private readonly System.Windows.Forms.Timer openDelay = new System.Windows.Forms.Timer();
    private readonly ContextMenuStrip menu = new ContextMenuStrip();
    private readonly ToolStripMenuItem status = new ToolStripMenuItem();
    private readonly ToolStripMenuItem today = new ToolStripMenuItem { Enabled = false };
    private readonly ToolStripMenuItem toggle = new ToolStripMenuItem();
    private readonly ToolStripMenuItem startWithWindows = new ToolStripMenuItem();
    private const string StartupKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupValue = "Minimal Pomodoro";
    private static readonly byte[] FocusAlert = CreateAlert(new[] { 880, 1047, 1319 }, 2100);
    private static readonly byte[] RestAlert = CreateAlert(new[] { 784 }, 3600);
    private static readonly object SoundLock = new object();
    private readonly NotifyIcon tray = new NotifyIcon();
    private Icon icon;
    private ClockFace face = ReadClockFace();
    private int lastNumber = -1;
    private int lastClockSeconds = -1;
    private int lastClockMinutes;
    private bool lastClockEnglish;
    private TomatoMood lastMood;
    private bool lastFinalMinute;
    private bool lastWarning;
    private PomodoroPanel panel;
    private JournalWindow journalWindow;
    private bool askingForGoal;
    private bool openingFromDoubleClick;
    private Point openAnchor;

    internal TrayTimer()
    {
        Locale.Load(LanguagePath);
        status.Enabled = false;
        menu.Opening += delegate
        {
            RefreshClock();
            DateTime now = DateTime.UtcNow;
            var summary = journal.GetDay(journal.Local(now).Date, uptime.Elapsed, false);
            startWithWindows.Checked = IsStartupRegistered();
            today.Text = Locale.T("Hôm nay · ") + Locale.Sessions(summary.FocusCount) + " · " + JournalWindow.Duration(summary.FocusTicks);
        };
        toggle.Click += delegate { Toggle(); };
        startWithWindows.Click += delegate { SetStartup(!IsStartupRegistered()); };
        ConfigureMenu();
        tray.ContextMenuStrip = menu;
        clickDelay.Interval = SystemInformation.DoubleClickTime;
        clickDelay.Tick += delegate
        {
            clickDelay.Stop();
            Toggle();
        };
        openDelay.Interval = 40;
        openDelay.Tick += delegate
        {
            openDelay.Stop();
            openingFromDoubleClick = false;
            OpenPanel(openAnchor);
        };
        tray.MouseClick += delegate(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && e.Clicks == 1 && !openingFromDoubleClick)
            {
                clickDelay.Stop();
                clickDelay.Start();
            }
        };
        tray.MouseDoubleClick += delegate(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
                return;

            clickDelay.Stop();
            openingFromDoubleClick = true;
            openAnchor = Cursor.Position;
        };
        tray.MouseUp += delegate(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && openingFromDoubleClick)
                openDelay.Start();
        };

        var utc = DateTime.UtcNow;
        journal.Restore(clock, uptime.Elapsed, utc);
        Application.Idle += OnFirstIdle;

        tick.Interval = 100;
        tick.Tick += delegate { RefreshClock(); };
        RefreshClock();
        tray.Visible = true;
    }

    private void ConfigureMenu()
    {
        var old = new ToolStripItem[menu.Items.Count];
        menu.Items.CopyTo(old, 0);
        menu.Items.Clear();
        foreach (var item in old)
            if (item != status && item != today && item != toggle && item != startWithWindows)
                item.Dispose();

        menu.Items.Add(status);
        menu.Items.Add(today);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(toggle);
        menu.Items.Add(Locale.T("Mở đồng hồ"), null, delegate { var anchor = Cursor.Position; menu.BeginInvoke(new Action(delegate { OpenPanel(anchor); })); });
        menu.Items.Add(Locale.T("Nhật ký"), null, delegate { menu.BeginInvoke(new Action(OpenJournal)); });
        menu.Items.Add(new ToolStripSeparator());
        var faces = new ToolStripMenuItem(Locale.T("Mặt đồng hồ"));
        AddClockFace(faces, Locale.T("01 · Toàn mặt"), ClockFace.Full);
        AddClockFace(faces, Locale.T("02 · Chia đôi"), ClockFace.Split);
        AddClockFace(faces, Locale.T("05 · Viền mảnh"), ClockFace.Border);
        AddClockFace(faces, Locale.T("06 · Nhãn gập góc"), ClockFace.Fold);
        faces.DropDownOpening += delegate
        {
            foreach (ToolStripMenuItem item in faces.DropDownItems)
                item.Checked = (ClockFace)item.Tag == face;
        };
        menu.Items.Add(faces);
        menu.Items.Add(Locale.T("Cách hiện đồng hồ trên thanh tác vụ…"), null,
            delegate { menu.BeginInvoke(new Action(ShowTrayVisibilityHelp)); });
        startWithWindows.Text = Locale.T("Khởi động cùng Windows");
        menu.Items.Add(startWithWindows);
        var soundMenu = new ToolStripMenuItem(Locale.T("Thử âm báo"));
        soundMenu.DropDownItems.Add(Locale.T("Hết giờ tập trung"), null, delegate { PlayAlert(FocusAlert); });
        soundMenu.DropDownItems.Add(Locale.T("Hết giờ nghỉ"), null, delegate { PlayAlert(RestAlert); });
        menu.Items.Add(soundMenu);
        menu.Items.Add(Locale.T("Thoát"), null, delegate { ExitThread(); });
        var language = new ToolStripMenuItem(Locale.English ? "Language" : "Ngôn ngữ");
        language.DropDownItems.Add(new ToolStripMenuItem("Tiếng Việt", null, delegate
        {
            menu.BeginInvoke(new Action(delegate { ChangeLanguage(false); }));
        }) { Checked = !Locale.English });
        language.DropDownItems.Add(new ToolStripMenuItem("English", null, delegate
        {
            menu.BeginInvoke(new Action(delegate { ChangeLanguage(true); }));
        }) { Checked = Locale.English });
        menu.Items.Insert(menu.Items.Count - 1, language);
    }

    private static string StartupCommand
    {
        get { return "\"" + Application.ExecutablePath + "\""; }
    }

    private static bool IsStartupRegistered()
    {
        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(StartupKey))
            {
                return key != null && String.Equals(key.GetValue(StartupValue) as string,
                    StartupCommand, StringComparison.OrdinalIgnoreCase);
            }
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        catch (System.Security.SecurityException) { return false; }
    }

    private void SetStartup(bool enabled)
    {
        try
        {
            if (enabled && StartupCommand.Length > 260)
                throw new IOException();

            using (var key = Registry.CurrentUser.CreateSubKey(StartupKey))
            {
                if (key == null)
                    throw new IOException();
                if (enabled)
                    key.SetValue(StartupValue, StartupCommand, RegistryValueKind.String);
                else
                    key.DeleteValue(StartupValue, false);
            }
            startWithWindows.Checked = enabled;
        }
        catch (IOException) { ShowStartupError(); }
        catch (UnauthorizedAccessException) { ShowStartupError(); }
        catch (System.Security.SecurityException) { ShowStartupError(); }
    }

    private static void ShowStartupError()
    {
        MessageBox.Show(Locale.T("Không lưu được cài đặt tự khởi động."), Program.AppName,
            MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private static void ShowTrayVisibilityHelp()
    {
        string help = Locale.T("Mở mũi tên ^ cạnh đồng hồ Windows rồi kéo icon số đếm của Minimal Pomodoro ra ngoài, cạnh Wi-Fi và pin.");
        string settings = Locale.T("Bạn muốn mở Cài đặt thanh tác vụ để bật biểu tượng trong phần khay hệ thống?");
        if (MessageBox.Show(help + Environment.NewLine + Environment.NewLine + settings,
            Program.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Information,
            MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;

        try
        {
            using (Process.Start(new ProcessStartInfo("ms-settings:taskbar") { UseShellExecute = true })) { }
        }
        catch (System.ComponentModel.Win32Exception)
        {
            MessageBox.Show(Locale.T("Bấm chuột phải vào thanh tác vụ, chọn Cài đặt thanh tác vụ rồi bật Minimal Pomodoro trong phần biểu tượng khay hệ thống."),
                Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void ChangeLanguage(bool english)
    {
        if (Locale.English == english)
            return;

        bool timerVisible = panel != null && panel.Visible;
        bool journalVisible = journalWindow != null && journalWindow.Visible;
        int journalView = journalVisible ? journalWindow.ViewIndex : 0;
        DateTime date = journalVisible ? journalWindow.SelectedPeriod : DateTime.Today;
        Locale.Save(LanguagePath, english);
        ConfigureMenu();
        if (panel != null)
        {
            panel.ApplyPendingDuration();
            panel.Dispose();
            panel = null;
        }
        if (journalWindow != null)
        {
            journalWindow.Dispose();
            journalWindow = null;
        }

        RefreshClock();
        if (timerVisible && (panel == null || !panel.Visible))
            OpenPanel(Cursor.Position, false);
        if (journalVisible)
        {
            journalWindow = new JournalWindow(journal, delegate { return uptime.Elapsed; });
            journalWindow.OpenAt(journalView, date);
        }
    }


    private void OnFirstIdle(object sender, EventArgs e)
    {
        Application.Idle -= OnFirstIdle;
        AskForGoalIfNeeded();
        if (clock.Waiting)
            OpenPanel(Cursor.Position, false);
    }

    private void AskForGoalIfNeeded()
    {
        DateTime date = journal.Local(DateTime.UtcNow).Date;
        if (askingForGoal || !journal.ShouldAskForGoal(date))
            return;

        askingForGoal = true;
        try
        {
            using (var prompt = new DailyGoalPrompt(delegate(int minutes) { return journal.SetGoal(date, minutes); }))
                if (prompt.ShowDialog() != DialogResult.OK)
                    journal.SkipGoal(date);
            if (journalWindow != null)
                journalWindow.UpdateIfOpen();
        }
        finally { askingForGoal = false; }
    }


    private void SaveSession(TimeSpan now)
    {
        journal.Checkpoint(clock, now, DateTime.UtcNow);
        if (journalWindow != null)
            journalWindow.UpdateIfOpen();
    }


    private void OpenJournal()
    {
        if (journalWindow == null)
            journalWindow = new JournalWindow(journal, delegate { return uptime.Elapsed; });
        journalWindow.Open();
    }

    private void AddClockFace(ToolStripMenuItem parent, string label, ClockFace choice)
    {
        var item = new ToolStripMenuItem(label) { Tag = choice };
        item.Click += delegate
        {
            if (face == choice)
                return;

            face = choice;
            lastNumber = -1;
            RefreshClock();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FacePath));
                File.WriteAllText(FacePath, face.ToString());
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        };
        parent.DropDownItems.Add(item);
    }

    private static ClockFace ReadClockFace()
    {
        try
        {
            ClockFace result;
            if (Enum.TryParse(File.ReadAllText(FacePath).Trim(), out result) &&
                Enum.IsDefined(typeof(ClockFace), result))
                return result;
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        return ClockFace.Full;
    }


    private void Toggle()
    {
        if (panel != null)
            panel.ApplyPendingDuration();
        TimeSpan now = uptime.Elapsed;
        RefreshClock(now);
        if (clock.Waiting)
        {
            OpenPanel(Cursor.Position);
            return;
        }

        clock.Toggle(now);
        SaveSession(now);
        RefreshClock();
    }

    private void RefreshClock(TimeSpan? timestamp = null)
    {
        var now = timestamp ?? uptime.Elapsed;
        bool expired = clock.Advance(now);
        if (expired)
            SaveSession(now);
        int seconds = clock.Seconds(now);
        bool warning = clock.WarningFlash(now);
        if (clock.Running)
        {
            if (!tick.Enabled)
                tick.Start();
        }
        else
            tick.Stop();

        if (seconds != lastClockSeconds || clock.Mood != lastMood || warning != lastWarning ||
            clock.Minutes != lastClockMinutes || Locale.English != lastClockEnglish)
        {
            string time = FormatTime(seconds);
            string phase = clock.IsRest ? Locale.T("Nghỉ") :
                clock.Mood == TomatoMood.Done ? Locale.T("Chọn giờ nghỉ") :
                clock.Mood == TomatoMood.RestDone ? Locale.T("Hết giờ nghỉ") : Locale.T("Tập trung");
            if (clock.Mood == TomatoMood.Paused || clock.Mood == TomatoMood.RestPaused)
                phase += Locale.T(" (tạm dừng)");
            string tooltip = Program.AppName + " · " + phase + " · " + time;
            if (tray.Text != tooltip)
            {
                tray.Text = tooltip;
                status.Text = phase + " · " + time;
            }
            toggle.Visible = !clock.Waiting;
            toggle.Text = clock.Running ? Locale.T("Tạm dừng") : Locale.T("Bắt đầu / Tiếp tục");
            if (panel != null && panel.Visible)
                panel.UpdateClock(time, clock.Mood, clock.Minutes, warning, clock.InterruptedFocus > TimeSpan.Zero);
            lastClockSeconds = seconds;
            lastClockMinutes = clock.Minutes;
            lastClockEnglish = Locale.English;
        }

        bool finalMinute = seconds < 60;
        int number = BadgeNumber(seconds);
        if (lastNumber != number || lastMood != clock.Mood || lastFinalMinute != finalMinute || lastWarning != warning)
        {
            var next = DrawIcon(number, clock.Mood, finalMinute, warning, face, TrayIconSize());
            tray.Icon = next;
            if (icon != null)
                icon.Dispose();
            icon = next;
            lastNumber = number;
            lastMood = clock.Mood;
            lastFinalMinute = finalMinute;
            lastWarning = warning;
        }

        if (expired)
        {
            PlayAlert(clock.Mood == TomatoMood.Done ? FocusAlert : RestAlert);
            if (!askingForGoal)
                OpenPanel(Cursor.Position, false);
        }
    }

    private const uint MemoryAudio = 0x0006; // SND_MEMORY | SND_NODEFAULT
    private const uint SystemAudio = MemoryAudio | 0x00200000; // SND_SYSTEM

    private static void PlayAlert(byte[] wave)
    {
        ThreadPool.QueueUserWorkItem(delegate
        {
            lock (SoundLock)
            {
                // Resolve the Windows notification output on every playback.
                if (PlaySound(wave, IntPtr.Zero, SystemAudio))
                    return;

                // The output can be in transition just after a USB or Bluetooth switch.
                Thread.Sleep(200);
                if (!PlaySound(wave, IntPtr.Zero, SystemAudio) &&
                    !PlaySound(wave, IntPtr.Zero, MemoryAudio))
                    MessageBeep(uint.MaxValue);
            }
        });
    }


    [DllImport("winmm.dll", EntryPoint = "PlaySoundW", ExactSpelling = true)]
    private static extern bool PlaySound(byte[] sound, IntPtr module, uint flags);

    [DllImport("user32.dll")]
    private static extern bool MessageBeep(uint type);

    private static byte[] CreateAlert(int[] notes, int pulse)
    {
        const int sampleRate = 16000;

        const int gap = 1920;
        int samples = pulse * notes.Length + gap * (notes.Length - 1);
        using (var wave = new MemoryStream(44 + samples * 2))
        using (var writer = new BinaryWriter(wave))
        {
            writer.Write(new byte[] { 82, 73, 70, 70 });
            writer.Write(36 + samples * 2);
            writer.Write(new byte[] { 87, 65, 86, 69, 102, 109, 116, 32 });
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(sampleRate);
            writer.Write(sampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(new byte[] { 100, 97, 116, 97 });
            writer.Write(samples * 2);
            for (int i = 0; i < samples; i++)
            {
                int position = i % (pulse + gap);
                int frequency = notes[i / (pulse + gap)];
                double envelope = Math.Max(0, Math.Min(position / 64.0, 1.0 - position / (double)pulse));
                double phase = 2 * Math.PI * frequency * position / sampleRate;
                double tone = Math.Sin(phase) + 0.14 * Math.Sin(2 * phase);
                writer.Write((short)(23500 * envelope * tone));
            }
            return wave.ToArray();
        }
    }

    internal static void VerifyAlert()
    {
        VerifyAlert(FocusAlert, 3);
        VerifyAlert(RestAlert, 1);
    }

    private static void VerifyAlert(byte[] wave, int expected)
    {
        using (var stream = new MemoryStream(wave))
        using (var reader = new BinaryReader(stream))
        {
            stream.Position = 44;
            int pulses = 0;
            int previousSignal = -1000;
            int count = (wave.Length - 44) / 2;
            for (int i = 0; i < count; i++)
            {
                if (Math.Abs((int)reader.ReadInt16()) > 20)
                {
                    if (i - previousSignal > 500)
                        pulses++;
                    previousSignal = i;
                }
            }

            if (pulses != expected)
                Environment.Exit(17);

            stream.Position = 0;
            using (var player = new SoundPlayer(stream))
                player.Load();
        }
    }


    private static string FormatTime(int seconds)
    {
        return String.Format("{0:00}:{1:00}", seconds / 60, seconds % 60);
    }

    private static int BadgeNumber(int seconds)
    {
        return seconds < 60 ? seconds : seconds / 60;
    }

    private static Icon DrawIcon(int number, TomatoMood mood, bool finalMinute, bool warning, ClockFace face, int size = 16)
    {
        using (var bitmap = new Bitmap(16, 16))
        {
            bool rest = mood == TomatoMood.Rest || mood == TomatoMood.RestPaused;
            bool paused = mood == TomatoMood.Paused || mood == TomatoMood.RestPaused;
            Color baseColor = Ink;
            Color accentColor = Coral;
            Color splitColor = Color.FromArgb(99, 55, 80);
            Color digitColor = Cream;

            if (paused)
            {
                baseColor = PauseGold;
                accentColor = Color.FromArgb(255, 225, 151);
                splitColor = Color.FromArgb(238, 181, 77);
                digitColor = Ink;
            }
            else if (warning)
            {
                baseColor = Color.FromArgb(166, 24, 49);
                accentColor = Color.FromArgb(255, 146, 154);
                splitColor = Color.FromArgb(126, 14, 41);
                digitColor = Color.White;
            }
            else if (rest)
            {
                baseColor = Mint;
                accentColor = Color.FromArgb(26, 100, 66);
                splitColor = Color.FromArgb(129, 208, 154);
                digitColor = StudioTheme.MintText;
            }

            using (var graphics = Graphics.FromImage(bitmap))
            using (var background = new SolidBrush(baseColor))
            using (var accent = new SolidBrush(accentColor))
            using (var split = new SolidBrush(splitColor))
            using (var foreground = new SolidBrush(digitColor))
            {
                graphics.FillRectangle(background, 0, 1, 16, 14);
                graphics.FillRectangle(background, 1, 0, 14, 16);

                switch (face)
                {
                    case ClockFace.Split:
                        graphics.FillRectangle(split, 8, 0, 7, 16);
                        graphics.FillRectangle(split, 15, 1, 1, 14);
                        break;
                    case ClockFace.Border:
                        graphics.FillRectangle(accent, 1, 0, 14, 1);
                        graphics.FillRectangle(accent, 0, 1, 1, 14);
                        graphics.FillRectangle(accent, 15, 1, 1, 14);
                        graphics.FillRectangle(accent, 1, 15, 14, 1);
                        break;
                    case ClockFace.Fold:
                        graphics.FillRectangle(accent, 12, 0, 3, 1);
                        graphics.FillRectangle(accent, 14, 1, 2, 1);
                        graphics.FillRectangle(accent, 15, 2, 1, 2);
                        break;
                }

                if (number < 10)
                    DrawDigit(graphics, foreground, number, 5);
                else
                {
                    DrawDigit(graphics, foreground, number / 10, 1);
                    DrawDigit(graphics, foreground, number % 10, 9);
                }

                if (finalMinute)
                    graphics.FillRectangle(face == ClockFace.Border || paused ? foreground : accent, 7, 15, 2, 1);
            }

            if (size == 16)
                return ToIcon(bitmap);

            using (var scaled = new Bitmap(size, size))
            {
                using (var graphics = Graphics.FromImage(scaled))
                {
                    graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                    graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                    graphics.DrawImage(bitmap, new Rectangle(0, 0, size, size), 0, 0, 16, 16, GraphicsUnit.Pixel);
                }
                return ToIcon(scaled);
            }
        }
    }

    private static Icon ToIcon(Bitmap bitmap)
    {
        IntPtr handle = bitmap.GetHicon();
        try
        {
            using (var borrowed = Icon.FromHandle(handle))
                return (Icon)borrowed.Clone();
        }
        finally { DestroyIcon(handle); }
    }

    private static void DrawDigit(Graphics graphics, Brush brush, int digit, int x)
    {
        string pixels = Digits[digit];
        for (int y = 0; y < 11; y++)
            for (int col = 0; col < 6; col++)
                if (pixels[y * 6 + col] == '1')
                    graphics.FillRectangle(brush, x + col, y + 2, 1, 1);
    }

    private static int TrayIconSize()
    {
        IntPtr taskbar = FindWindow("Shell_TrayWnd", null);
        uint dpi = taskbar != IntPtr.Zero ? GetDpiForWindow(taskbar) : 96;
        return dpi > 0 ? Math.Max(16, Math.Min(64, (int)((dpi + 3) / 6))) : 16;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string className, string title);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr window);


    internal static void VerifyIcon()
    {
        if (BadgeNumber(5940) != 99 || BadgeNumber(5400) != 90 ||
            BadgeNumber(5399) != 89 || BadgeNumber(5340) != 89 ||
            BadgeNumber(5339) != 88 || BadgeNumber(61) != 1 ||
            BadgeNumber(60) != 1 || BadgeNumber(59) != 59 || BadgeNumber(0) != 0)
            Environment.Exit(5);

        foreach (ClockFace style in Enum.GetValues(typeof(ClockFace)))
        {
            VerifyFacePixel(style, TomatoMood.Focus, false, 1, 14, Ink);
            VerifyFacePixel(style, TomatoMood.Rest, false, 1, 14, Mint);
            VerifyFacePixel(style, TomatoMood.Rest, false, 1, 5, StudioTheme.MintText);
            VerifyFacePixel(style, TomatoMood.Paused, false, 1, 14, PauseGold);
            VerifyFacePixel(style, TomatoMood.RestPaused, false, 1, 14, PauseGold);
            VerifyFacePixel(style, TomatoMood.Focus, true, 1, 14, Color.FromArgb(166, 24, 49));
            VerifyFacePixel(style, TomatoMood.Rest, true, 1, 14, Color.FromArgb(166, 24, 49));

            for (int value = 0; value <= 99; value++)
                using (var test = DrawIcon(value, TomatoMood.Focus, value < 60, false, style))
                    if (test.Width != 16 || test.Height != 16)
                        Environment.Exit(6);
        }

        using (var bold = DrawIcon(89, TomatoMood.Focus, false, false, ClockFace.Full))
        using (var bitmap = bold.ToBitmap())
        {
            if (bitmap.GetPixel(1, 5).ToArgb() != Cream.ToArgb() ||
                bitmap.GetPixel(2, 5).ToArgb() != Cream.ToArgb() ||
                bitmap.GetPixel(7, 5).ToArgb() != Ink.ToArgb() ||
                bitmap.GetPixel(8, 5).ToArgb() != Ink.ToArgb())
                Environment.Exit(46);
        }

        foreach (int size in new[] { 20, 24, 32 })
            using (var highDpi = DrawIcon(43, TomatoMood.Rest, false, false, ClockFace.Border, size))
                if (highDpi.Width != size || highDpi.Height != size)
                    Environment.Exit(47);

        VerifyFacePixel(ClockFace.Full, TomatoMood.Focus, false, 12, 0, Ink);
        VerifyFacePixel(ClockFace.Split, TomatoMood.Focus, false, 12, 0, Color.FromArgb(99, 55, 80));
        VerifyFacePixel(ClockFace.Border, TomatoMood.Focus, false, 0, 7, Coral);
        VerifyFacePixel(ClockFace.Fold, TomatoMood.Focus, false, 12, 0, Coral);
    }

    private static void VerifyFacePixel(ClockFace style, TomatoMood mood, bool warning, int x, int y, Color expected)
    {
        using (var rendered = DrawIcon(89, mood, warning, warning, style))
        using (var bitmap = rendered.ToBitmap())
            if (bitmap.GetPixel(x, y).ToArgb() != expected.ToArgb())
                Environment.Exit(30);
    }


    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);

    private void OpenPanel(Point anchor, bool askGoal = true)
    {
        if (askGoal)
            AskForGoalIfNeeded();
        // Open after the tray context menu relinquishes focus.
        if (panel == null)
            panel = new PomodoroPanel(Toggle, Reset, SaveMinutes, StartBreak, EndBreak, StartFocus);
        TimeSpan now = uptime.Elapsed;
        panel.UpdateClock(FormatTime(clock.Seconds(now)), clock.Mood, clock.Minutes,
            clock.WarningFlash(now), clock.InterruptedFocus > TimeSpan.Zero);
        panel.BeginOpen(anchor);
        RefreshClock();
    }

    private void Reset()
    {
        if (panel != null)
            panel.ApplyPendingDuration();
        TimeSpan now = uptime.Elapsed;
        if (clock.Advance(now))
            SaveSession(now);
        clock.Reset();
        SaveSession(now);
        RefreshClock();
    }

    private void StartBreak(int minutes)
    {
        TimeSpan now = uptime.Elapsed;
        if (clock.Advance(now))
            SaveSession(now);
        if (clock.StartBreak(minutes, now))
        {
            SaveSession(now);
            RefreshClock();
        }
    }

    private void EndBreak()
    {
        clock.EndBreak();
        SaveSession(uptime.Elapsed);
        RefreshClock();
    }

    private void StartFocus()
    {
        if (!clock.Waiting && !clock.IsRest)
            return;

        TimeSpan now = uptime.Elapsed;
        if (clock.InterruptedFocus > TimeSpan.Zero)
        {
            if (!clock.Advance(now))
                clock.EndBreak();
            clock.Toggle(now);
            SaveSession(now);
            RefreshClock();
            return;
        }
        // A break that already expired should be logged as complete.
        if (clock.Advance(now))
            SaveSession(now);
        clock.Reset();
        clock.Toggle(now);
        SaveSession(now);
        RefreshClock();
    }


    private bool SaveMinutes(int minutes)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
            File.WriteAllText(SettingsPath, minutes.ToString());
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }

        clock.ChangeDuration(minutes);
        RefreshClock();
        return true;
    }


    private static int ReadMinutes()
    {
        try
        {
            int minutes;
            if (int.TryParse(File.ReadAllText(SettingsPath), out minutes) && minutes >= 1 && minutes <= 99)
                return minutes;
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        return 25;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Application.Idle -= OnFirstIdle;
            TimeSpan now = uptime.Elapsed;
            clock.Advance(now);
            SaveSession(now);
            if (journalWindow != null)
                journalWindow.Dispose();
            tick.Dispose();
            clickDelay.Dispose();
            openDelay.Dispose();
            if (panel != null)
                panel.Dispose();
            tray.Dispose();
            if (icon != null)
                icon.Dispose();
            menu.Dispose();
        }
        base.Dispose(disposing);
    }
}
















































