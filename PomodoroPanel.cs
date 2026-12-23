using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class PomodoroPanel : Form
{
    private const int ActionRow = 184;
    private const int DurationRow = 229;
    private const int PresetRow = 268;
    private readonly StudioTheme theme = new StudioTheme();
    private readonly Color background;
    private readonly Color surface;
    private readonly Color foreground;
    private readonly Color muted;
    private readonly Font regular = new Font("Segoe UI", 10);
    private readonly Font small = new Font("Segoe UI", 9);
    private readonly Font strong = new Font("Segoe UI Semibold", 10);
    private readonly Font display = new Font("Consolas", 35, FontStyle.Bold);
    private readonly Label time;
    private readonly Label status;
    private readonly Label feedback;
    private readonly TomatoSprite tomato;
    private readonly Button toggle;
    private readonly GoalTimeInput duration;
    private readonly Action startOrPause;
    private readonly Action<int> startBreak;
    private readonly Control[] focusControls;
    private readonly Control[] interruptionControls;
    private readonly Control[] chooseControls;
    private readonly Control[] restControls;
    private readonly Control[] nextControls;
    private readonly Button defaultBreak;
    private readonly Button skipBreak;
    private readonly Button restToggle;
    private readonly Button takeBreak, returnToFocus, startInterruption;
    private readonly GoalTimeInput interruptionMinutes;
    private readonly Button nextFocus;
    private readonly NumericUpDown customBreak;
    private readonly Label breakError;
    private readonly Button customStart;
    private readonly Func<int, bool> saveMinutes;
    private int savedMinutes;
    private bool updatingDuration;
    private readonly Timer durationDelay = new Timer { Interval = 300 };
    private TomatoMood mood;
    private bool choosingInterruption, hasInterruptedFocus;

    internal PomodoroPanel(Action toggleClock, Action resetClock, Func<int, bool> saveMinutes,
        Action<int> startBreak, Action endBreak, Action startFocus)
    {
        startOrPause = toggleClock;
        this.saveMinutes = saveMinutes;
        this.startBreak = startBreak;
        background = theme.Background;
        surface = theme.Surface;
        foreground = theme.Ink;
        muted = theme.Muted;

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = regular;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        Text = Program.AppName;
        BackColor = background;
        ForeColor = foreground;
        ClientSize = new Size(280, 326);
        Padding = new Padding(1);
        Deactivate += delegate { Hide(); };

        AddLabel(Program.AppName, 15, 8, 212, 24, strong, foreground, false);
        var close = AddButton("×", 235, 7, 30, 26, surface, foreground, delegate { Hide(); });
        close.AccessibleName = Locale.T("Đóng bảng điều khiển");
        close.TabStop = false;

        tomato = new TomatoSprite { Bounds = new Rectangle(100, 34, 80, 64) };
        Controls.Add(tomato);
        time = AddLabel("25:00", 22, 92, 236, 57, display, foreground, true);
        time.AccessibleName = Locale.T("Thời gian còn lại");
        status = AddLabel(Locale.T("Sẵn sàng"), 22, 146, 236, 22, small, muted, true);

        int groupStart = Controls.Count;
        toggle = AddButton(Locale.T("Bắt đầu"), 14, ActionRow, 152, 34, StudioTheme.Primary,
            StudioTheme.PrimaryText, delegate { startOrPause(); });
        AddButton(Locale.T("Đặt lại"), 174, ActionRow, 92, 34, surface, foreground, resetClock);

        AddLabel(Locale.T("Thời lượng (phút)"), 14, DurationRow, 101, 30, small, muted, false);
        duration = new GoalTimeInput(1, 99, 1, 25, minutesOnly: true)
        {
            Bounds = new Rectangle(120, DurationRow, 146, 31),
            AccessibleName = Locale.T("Thời lượng tính bằng phút")
        };
        Controls.Add(duration);
        int[] presets = { 25, 30, 45, 60, 90 };
        for (int i = 0; i < presets.Length; i++)
            AddPreset(presets[i], 14 + 51 * i);
        takeBreak = AddButton(Locale.T("Nghỉ giữa phiên"), 14, 298, 105, 26,
            StudioTheme.Mint, StudioTheme.MintText, delegate
            {
                if (mood != TomatoMood.Focus && mood != TomatoMood.Paused)
                    return;
                choosingInterruption = true;
                interruptionMinutes.SetMinutes(5);
                UpdateLayout();
                interruptionMinutes.SelectEntry();
            });
        feedback = AddLabel("", 128, 299, 138, 22, small, muted, false);

        durationDelay.Tick += delegate { CommitDuration(); };
        duration.Edited += delegate
        {
            if (updatingDuration)
                return;

            feedback.Text = "";
            durationDelay.Stop();
            durationDelay.Start();
        };
        focusControls = FinishGroup(ref groupStart);

        var mint = StudioTheme.Mint;
        var mintText = StudioTheme.MintText;
        AddLabel(Locale.T("Giờ nghỉ (phút)"), 14, ActionRow, 110, 34, small, muted, false);
        interruptionMinutes = new GoalTimeInput(1, 99, 1, 5, minutesOnly: true)
        {
            Bounds = new Rectangle(130, ActionRow, 136, 34),
            AccessibleName = Locale.T("Số phút nghỉ tùy chỉnh")
        };
        Controls.Add(interruptionMinutes);
        startInterruption = AddButton(Locale.T("Bắt đầu nghỉ"), 122, 228, 144, 34, mint, mintText,
            delegate
            {
                int minutes;
                if (!interruptionMinutes.TryGetMinutes(out minutes))
                {
                    interruptionMinutes.SelectEntry();
                    return;
                }
                choosingInterruption = false;
                startBreak(minutes);
                UpdateLayout();
            });
        AddButton(Locale.T("Hủy"), 14, 228, 100, 34, surface, foreground, delegate
        {
            choosingInterruption = false;
            UpdateLayout();
        });
        interruptionMinutes.Confirmed += delegate { startInterruption.PerformClick(); };
        AddLabel(Locale.T("Phiên tập trung sẽ được giữ lại."), 14, 268, 252, 28, small, muted, true);
        interruptionControls = FinishGroup(ref groupStart);

        defaultBreak = AddButton(Locale.T("Nghỉ 5 phút"), 14, ActionRow, 122, 34, mint, mintText, delegate { startBreak(5); });
        skipBreak = AddButton(Locale.T("Bỏ qua nghỉ"), 144, ActionRow, 122, 34,
            StudioTheme.Primary, StudioTheme.PrimaryText, startFocus);
        AddButton(Locale.T("10 phút"), 14, 228, 78, 26, surface, foreground, delegate { startBreak(10); });
        AddButton(Locale.T("15 phút"), 100, 228, 78, 26, surface, foreground, delegate { startBreak(15); });
        AddButton(Locale.T("Tùy chỉnh"), 186, 228, 80, 26, surface, foreground, delegate
        {
            customStart.Visible = true;
            customBreak.Visible = true;
            breakError.Visible = true;
            customBreak.Select(0, customBreak.Text.Length);
            customBreak.Focus();
        });
        customBreak = new NumericUpDown
        {
            Minimum = 1, Maximum = 99, Value = 5,
            Bounds = new Rectangle(14, 264, 66, 25),
            BackColor = surface, ForeColor = foreground, AccessibleName = Locale.T("Số phút nghỉ tùy chỉnh")
        };
        Controls.Add(customBreak);
        customStart = AddButton(Locale.T("Bắt đầu nghỉ"), 87, 262, 179, 28, surface, foreground, CommitBreak);
        breakError = AddLabel("", 14, 293, 252, 19, small, muted, false);
        chooseControls = FinishGroup(ref groupStart);

        restToggle = AddButton(Locale.T("Tạm dừng"), 14, ActionRow, 118, 34, mint, mintText, toggleClock);
        AddButton(Locale.T("Kết thúc nghỉ"), 140, ActionRow, 126, 34, surface, foreground, endBreak);
        returnToFocus = AddButton(Locale.T("Bắt đầu tập trung"), 14, 229, 252, 34,
            StudioTheme.Primary, StudioTheme.PrimaryText, startFocus);
        AddLabel(Locale.T("Có thể đóng bảng. Giờ nghỉ vẫn chạy."), 14, 269, 252, 28, small, muted, true);
        restControls = FinishGroup(ref groupStart);

        nextFocus = AddButton(Locale.T("Bắt đầu tập trung"), 14, ActionRow, 252, 34,
            StudioTheme.Primary, StudioTheme.PrimaryText, startFocus);
        nextControls = FinishGroup(ref groupStart);
        UpdateLayout();
        PaintPhase();
        ResumeLayout(false);
    }

    internal void BeginOpen(Point anchor)
    {
        ApplyPendingDuration();
        SetDuration(savedMinutes == 0 ? 25 : savedMinutes);
        feedback.Text = "";
        var area = Screen.FromPoint(anchor).WorkingArea;
        Location = new Point(area.Right - Width - 12, Math.Max(area.Top, area.Bottom - Height - 12));
        Show();
        Location = new Point(Math.Max(area.Left, area.Right - Width - 12), Math.Max(area.Top, area.Bottom - Height - 12));
        Activate();
        PrimaryButton().Focus();
    }

    internal void UpdateClock(string text, TomatoMood nextMood, int minutes, bool warning = false,
        bool interruptedFocus = false)
    {
        bool dark = background.GetBrightness() < 0.5f;
        bool paused = nextMood == TomatoMood.Paused || nextMood == TomatoMood.RestPaused;
        Color clockColor = foreground;
        if (paused)
            clockColor = dark ? Color.FromArgb(255, 208, 109) : Color.FromArgb(143, 91, 0);
        else if (warning)
            clockColor = dark ? Color.FromArgb(255, 115, 129) : Color.FromArgb(188, 31, 59);
        else if (nextMood == TomatoMood.Rest)
            clockColor = dark ? StudioTheme.Mint : StudioTheme.MintText;
        if (time.ForeColor != clockColor)
            time.ForeColor = clockColor;
        if (time.Text != text)
            time.Text = text;
        if (savedMinutes != minutes)
        {
            savedMinutes = minutes;
            SetDuration(minutes);
        }
        if (mood == nextMood && hasInterruptedFocus == interruptedFocus)
            return;

        mood = nextMood;
        hasInterruptedFocus = interruptedFocus;
        tomato.Mood = mood;
        PaintPhase();
        UpdateLayout();
        switch (mood)
        {
            case TomatoMood.Focus: status.Text = Locale.T("Đang tập trung"); toggle.Text = Locale.T("Tạm dừng"); break;
            case TomatoMood.Paused: status.Text = Locale.T("Đang tạm dừng"); toggle.Text = Locale.T("Tiếp tục"); break;
            case TomatoMood.Done: status.Text = Locale.T("Hết giờ tập trung · Chọn thời gian nghỉ"); break;
            case TomatoMood.Rest: status.Text = Locale.T("Đang nghỉ"); restToggle.Text = Locale.T("Tạm dừng"); break;
            case TomatoMood.RestPaused: status.Text = Locale.T("Đã tạm dừng nghỉ"); restToggle.Text = Locale.T("Tiếp tục"); break;
            case TomatoMood.RestDone: status.Text = Locale.T("Hết giờ nghỉ"); break;
            default: status.Text = Locale.T("Sẵn sàng"); toggle.Text = Locale.T("Bắt đầu"); break;
        }
    }

    private Control[] FinishGroup(ref int start)
    {
        var group = new Control[Controls.Count - start];
        for (int i = 0; i < group.Length; i++)
            group[i] = Controls[start + i];
        start = Controls.Count;
        return group;
    }

    private void UpdateLayout()
    {
        bool rest = mood == TomatoMood.Rest || mood == TomatoMood.RestPaused;
        bool canInterrupt = mood == TomatoMood.Focus || mood == TomatoMood.Paused;
        if (!canInterrupt)
            choosingInterruption = false;
        SetGroupVisible(focusControls, !choosingInterruption && (canInterrupt || mood == TomatoMood.Ready));
        takeBreak.Visible = canInterrupt && !choosingInterruption;
        SetGroupVisible(interruptionControls, choosingInterruption);
        SetGroupVisible(chooseControls, mood == TomatoMood.Done);
        SetGroupVisible(restControls, rest);
        returnToFocus.Text = Locale.T(hasInterruptedFocus ? "Tiếp tục tập trung" : "Bắt đầu tập trung");
        SetGroupVisible(nextControls, mood == TomatoMood.RestDone);
        AcceptButton = choosingInterruption || mood == TomatoMood.Done || mood == TomatoMood.RestDone ? PrimaryButton() : null;
        breakError.Text = "";
        if (mood == TomatoMood.Done)
        {
            customBreak.Value = 5;
            customBreak.Visible = false;
            customStart.Visible = false;
            breakError.Visible = false;
        }
        if (Visible)
            PrimaryButton().Focus();
    }

    private Button PrimaryButton()
    {
        if (choosingInterruption)
            return startInterruption;
        if (mood == TomatoMood.Done)
            return defaultBreak;
        if (mood == TomatoMood.RestDone)
            return nextFocus;
        if (mood == TomatoMood.Rest || mood == TomatoMood.RestPaused)
            return restToggle;
        return toggle;
    }

    private static void SetGroupVisible(Control[] group, bool visible)
    {
        foreach (var control in group)
            control.Visible = visible;
    }

    private void CommitBreak()
    {
        int minutes;
        if (!int.TryParse(customBreak.Text, out minutes) || minutes < 1 || minutes > 99)
        {
            breakError.Text = Locale.T("Nhập từ 1 đến 99 phút.");
            customBreak.Focus();
            return;
        }

        startBreak(minutes);
    }


    private void SetDuration(int minutes)
    {
        updatingDuration = true;
        duration.SetMinutes(minutes);
        updatingDuration = false;
    }

    internal void ApplyPendingDuration()
    {
        if (durationDelay.Enabled)
            CommitDuration();
    }

    private void CommitDuration()
    {
        durationDelay.Stop();
        int minutes;
        if (!duration.TryGetMinutes(out minutes))
        {
            feedback.Text = Locale.T("Nhập từ 1 đến 99 phút.");
            return;
        }

        if (minutes == savedMinutes)
            return;

        if (!saveMinutes(minutes))
        {
            feedback.Text = Locale.T("Không lưu được. Thử lại.");
            return;
        }

        savedMinutes = minutes;
        SetDuration(minutes);
        feedback.Text = mood == TomatoMood.Ready ? Locale.T("Đã cập nhật thời lượng.") : Locale.T("Đã lưu cho phiên sau.");
    }


    private void AddPreset(int minutes, int x)
    {
        var button = AddButton(minutes.ToString(), x, PresetRow, 48, 26, surface, foreground,
            delegate { SetDuration(minutes); CommitDuration(); });
        button.AccessibleName = Locale.T("Đặt ") + minutes + Locale.T(" phút");
    }

    private Label AddLabel(string text, int x, int y, int width, int height, Font font, Color color, bool center)
    {
        var label = new Label
        {
            Text = text, Font = font, ForeColor = color,
            TextAlign = center ? ContentAlignment.MiddleCenter : ContentAlignment.MiddleLeft,
            AutoEllipsis = true, UseMnemonic = false
        };
        label.SetBounds(x, y, width, height);
        Controls.Add(label);
        return label;
    }

    private Button AddButton(string text, int x, int y, int width, int height, Color fill, Color color, Action click)
    {
        var button = new StudioButton
        {
            Text = text, Font = strong, BackColor = fill, ForeColor = color,
            FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, UseVisualStyleBackColor = false
        };
        button.FlatAppearance.BorderSize = 0;
        button.SetBounds(x, y, width, height);
        button.Click += delegate { click(); };
        Controls.Add(button);
        return button;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            Hide();
            return true;
        }
        if (keyData == Keys.Enter && customBreak.ContainsFocus)
        {
            CommitBreak();
            return true;
        }
        if (keyData == Keys.Enter && duration.ContainsFocus)
        {
            CommitDuration();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private bool RestPhase
    {
        get { return mood == TomatoMood.Rest || mood == TomatoMood.RestPaused || mood == TomatoMood.RestDone; }
    }

    private Color TimerCard
    {
        get
        {
            if (mood == TomatoMood.Paused || mood == TomatoMood.RestPaused)
                return theme.Dark ? Color.FromArgb(60, 45, 34) : Color.FromArgb(255, 242, 207);
            return RestPhase ? theme.RestWash : theme.FocusWash;
        }
    }

    private void PaintPhase()
    {
        time.BackColor = status.BackColor = TimerCard;
        tomato.BackColor = TimerCard;
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        if (time == null || status == null || tomato == null)
            return;
        int inset = 12 * ClientSize.Width / 280;
        int y = tomato.Top + 1;
        var card = Rectangle.FromLTRB(inset, y, ClientSize.Width - inset, status.Bottom + 3);
        StudioTheme.CardShape(e.Graphics, card, Math.Max(9, inset), TimerCard, TimerCard);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using (var edge = new Pen(theme.Edge))
            e.Graphics.DrawRectangle(edge, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
    }


    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            durationDelay.Dispose();
            display.Dispose();
            strong.Dispose();
            small.Dispose();
            regular.Dispose();
        }
    }

    internal static void Verify()
    {
        TomatoSprite.VerifyFrames();
        int saved = 0;
        int breakMinutes = 0;
        using (var view = new PomodoroPanel(delegate { }, delegate { }, delegate(int minutes)
        {
            saved = minutes;
            return true;
        }, delegate(int minutes) { breakMinutes = minutes; }, delegate { }, delegate { }))
        {
            if (view.toggle.Top - view.status.Bottom < 14 ||
                view.duration.Top - view.toggle.Bottom < 9)
                Environment.Exit(78);
            view.UpdateClock("89:59", TomatoMood.Focus, 90);
            if (view.time.Text != "89:59" || view.toggle.Text != Locale.T("Tạm dừng") || view.tomato.Mood != TomatoMood.Focus)
                Environment.Exit(10);
            view.SetDuration(50);
            view.UpdateClock("89:58", TomatoMood.Focus, 90);
            view.CommitDuration();
            if (saved != 50 || view.feedback.Text != Locale.T("Đã lưu cho phiên sau."))
                Environment.Exit(11);

            view.UpdateClock("25:00", TomatoMood.Ready, 25);
            int[] expectedPresets = { 25, 30, 45, 60, 90 };
            int found = 0;
            int lastRight = 0;
            foreach (Control control in view.focusControls)
            {
                if (!(control is Button) || control.AccessibleName == null || !control.AccessibleName.StartsWith(Locale.T("Đặt ")))
                    continue;
                if (found == expectedPresets.Length || control.Text != expectedPresets[found].ToString() ||
                    control.Top != PresetRow || control.Left < lastRight || control.Right > view.ClientSize.Width)
                    Environment.Exit(20);
                found++;
                lastRight = control.Right;
            }
            if (found != expectedPresets.Length)
                Environment.Exit(21);

            view.duration.SetMinutes(37);
            var wait = System.Diagnostics.Stopwatch.StartNew();
            while (saved != 37 && wait.ElapsedMilliseconds < 1500)
            {
                Application.DoEvents();
                System.Threading.Thread.Sleep(10);
            }
            if (saved != 37 || view.feedback.Text != Locale.T("Đã cập nhật thời lượng."))
                Environment.Exit(22);

            view.duration.Nudge(1);
            view.ApplyPendingDuration();
            if (saved != 38)
                Environment.Exit(23);

            view.UpdateClock("00:00", TomatoMood.Done, 25);
            if (view.AcceptButton != view.defaultBreak ||
                Array.IndexOf(view.chooseControls, view.skipBreak) < 0 ||
                view.skipBreak.Top != view.defaultBreak.Top ||
                view.skipBreak.Left <= view.defaultBreak.Right ||
                view.skipBreak.Right > view.ClientSize.Width)
                Environment.Exit(15);
            view.customBreak.Value = 17;
            view.CommitBreak();
            if (breakMinutes != 17)
                Environment.Exit(16);

            foreach (TomatoMood state in Enum.GetValues(typeof(TomatoMood)))
            {
                view.UpdateClock("25:00", state, 25);
                using (var bitmap = new Bitmap(view.Width, view.Height))
                    view.DrawToBitmap(bitmap, view.ClientRectangle);
                if (view.tomato.Mood != state)
                    Environment.Exit(12);
            }

            view.UpdateClock("05:00", TomatoMood.Rest, 25);
            Color restDigits = view.theme.Dark ? StudioTheme.Mint : StudioTheme.MintText;
            if (view.time.ForeColor != restDigits || view.time.BackColor != view.theme.RestWash)
                Environment.Exit(89);
            view.UpdateClock("00:02", TomatoMood.Rest, 25, true);
            if (view.time.ForeColor == restDigits)
                Environment.Exit(89);
        }
    }
}

internal sealed class TomatoSprite : Control
{
    private static readonly string[] Body = {
        "........gg.....", ".....g.ggg.....", "......ggg......",
        "...rrrgggrrr...", "..rrrrrrrrrrr..", ".rrprrrrrrrrrr.",
        ".rprrrrrrrrrdr.", "rrrrrrrrrrrrddr", "rrrrrrrrrrrrddr",
        "rrrrrrrrrrrrddr", ".rrrrrrrrrrddr.", ".rrrrrrrrrddrr.",
        "..rrrrrrdddrr..", "....rrrrrrr...."
    };

    private static readonly Color Red = Color.FromArgb(235, 108, 125);
    private static readonly Color Shade = Color.FromArgb(190, 69, 96);
    private static readonly Color Leaf = Color.FromArgb(71, 153, 116);
    private static readonly Color Shine = Color.FromArgb(255, 185, 174);
    private static readonly Color Face = Color.FromArgb(68, 31, 54);
    private static readonly Color BookCover = Color.FromArgb(65, 86, 145);
    private static readonly Color Paper = Color.FromArgb(255, 237, 194);
    private const int FrameCount = 6;
    private const int SpriteWidth = 20;
    private const int SpriteHeight = 16;
    private readonly Timer animation = new Timer { Interval = 420 };
    private readonly Bitmap[] frames = new Bitmap[FrameCount];
    private TomatoMood mood;
    private int frame;

    internal TomatoSprite()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.AllPaintingInWmPaint | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        TabStop = false;
        animation.Tick += delegate
        {
            frame = (frame + 1) % FrameCount;
            Invalidate();
        };
    }

    internal TomatoMood Mood
    {
        get { return mood; }
        set
        {
            if (mood == value)
                return;

            mood = value;
            ClearFrames();
            UpdateAnimation();
            Invalidate();
        }
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        UpdateAnimation();
    }

    private void UpdateAnimation()
    {
        if (Visible && (mood == TomatoMood.Focus || mood == TomatoMood.Rest) && AnimationsEnabled())
            animation.Start();
        else
        {
            animation.Stop();
            frame = 0;
        }
    }

    private static bool AnimationsEnabled()
    {
        int enabled;
        return !SystemParametersInfo(0x1042, 0, out enabled, 0) || enabled != 0;
    }

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    private static extern bool SystemParametersInfo(uint action, uint parameter, out int value, uint update);

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Bitmap sprite = frames[frame] ?? (frames[frame] = Render(mood, frame));
        int unit = Math.Max(1, Math.Min(Width / SpriteWidth, Height / SpriteHeight));
        int width = SpriteWidth * unit;
        int height = SpriteHeight * unit;
        e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
        e.Graphics.DrawImage(sprite, new Rectangle((Width - width) / 2, (Height - height) / 2, width, height),
            0, 0, SpriteWidth, SpriteHeight, GraphicsUnit.Pixel);
    }

    private static Bitmap Render(TomatoMood mood, int frame)
    {
        var bitmap = new Bitmap(SpriteWidth, SpriteHeight);
        using (var graphics = Graphics.FromImage(bitmap))
        using (var brush = new SolidBrush(Red))
        {
            bool sleeping = mood == TomatoMood.Rest || mood == TomatoMood.RestPaused;
            int bodyTop = sleeping && frame >= 2 && frame <= 4 ? 2 : 1;
            Action<int, int, int, int, Color> pixel = delegate(int x, int y, int w, int h, Color color)
            {
                brush.Color = color;
                graphics.FillRectangle(brush, x + 1, y + bodyTop, w, h);
            };

            for (int y = 0; y < Body.Length; y++)
            for (int x = 0; x < Body[y].Length; x++)
            {
                char tone = Body[y][x];
                if (tone != '.')
                    pixel(x, y, 1, 1, tone == 'g' ? Leaf : tone == 'p' ? Shine : tone == 'd' ? Shade : Red);
            }

            if (sleeping || mood == TomatoMood.Paused)
            {
                pixel(4, 8, 2, 1, Face);
                pixel(9, 8, 2, 1, Face);
                pixel(7, 10, 1, 1, Face);
                if (sleeping)
                {
                    DrawZ(pixel, 13, 4 - frame / 2);
                    DrawZ(pixel, 16, frame < 3 ? 1 : -1);
                }
                return bitmap;
            }

            if (mood == TomatoMood.Focus)
            {
                pixel(4, 7, 2, frame == 5 ? 1 : 2, Face);
                pixel(9, 7, 2, frame == 5 ? 1 : 2, Face);
                pixel(3, 10, 9, 5, BookCover);
                pixel(4, 10, 3, 3, Paper);
                pixel(8, 10, 3, 3, Paper);
                pixel(6, 13, 3, 1, Paper);
                if (frame == 3 || frame == 4)
                    pixel(frame == 3 ? 8 : 6, 9, 2, 3, Color.White);
                pixel(2, 12, 2, 1, Shine);
                pixel(11, 12, 2, 1, Shine);
                return bitmap;
            }

            pixel(4, 7, 1, 2, Face);
            pixel(10, 7, 1, 2, Face);
            pixel(6, 9, 1, 1, Face);
            pixel(8, 9, 1, 1, Face);
            pixel(7, 10, 1, 1, Face);
            if (mood == TomatoMood.Done)
            {
                pixel(15, 1, 1, 3, Leaf);
                pixel(14, 2, 3, 1, Leaf);
            }
            else
            {
                pixel(3, 9, 2, 1, Shine);
                pixel(10, 9, 2, 1, Shine);
            }
        }
        return bitmap;
    }

    private static void DrawZ(Action<int, int, int, int, Color> pixel, int x, int y)
    {
        pixel(x, y, 3, 1, Leaf);
        pixel(x + 1, y + 1, 1, 1, Leaf);
        pixel(x, y + 2, 3, 1, Leaf);
    }

    private void ClearFrames()
    {
        for (int i = 0; i < frames.Length; i++)
        {
            if (frames[i] != null)
                frames[i].Dispose();
            frames[i] = null;
        }
        frame = 0;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            animation.Dispose();
            ClearFrames();
        }
    }

    internal static void VerifyFrames()
    {
        using (var reading = Render(TomatoMood.Focus, 0))
        using (var turning = Render(TomatoMood.Focus, 3))
        using (var sleeping = Render(TomatoMood.Rest, 0))
        using (var breathing = Render(TomatoMood.Rest, 3))
        {
            if (reading.GetPixel(5, 11).ToArgb() != Paper.ToArgb() ||
                turning.GetPixel(9, 10).ToArgb() != Color.White.ToArgb() ||
                sleeping.GetPixel(14, 5).ToArgb() != Leaf.ToArgb() ||
                breathing.GetPixel(17, 1).ToArgb() != Leaf.ToArgb())
                Environment.Exit(26);
        }

        using (var sprite = new TomatoSprite())
        {
            sprite.Mood = TomatoMood.Focus;
            sprite.Visible = false;
            if (sprite.animation.Enabled || sprite.frame != 0)
                Environment.Exit(27);
            sprite.Visible = true;
            if (sprite.animation.Enabled != AnimationsEnabled())
                Environment.Exit(28);
            sprite.Mood = TomatoMood.RestPaused;
            if (sprite.animation.Enabled)
                Environment.Exit(29);
        }
    }
}






