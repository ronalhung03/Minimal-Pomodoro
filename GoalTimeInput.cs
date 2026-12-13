using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

internal sealed class GoalTimeInput : UserControl
{
    internal const int DefaultMinutes = 390;
    internal const int MaxMinutes = 1080;
    private const int DefaultStepMinutes = 30;
    private readonly int minValue, maxValue, stepMinutes, fallbackMinutes;
    private readonly bool minutesOnly;
    private readonly StudioTheme skin = new StudioTheme();
    private readonly Font digits = new Font("Segoe UI Semibold", 14);
    private readonly TextBox hours = Field(Locale.T("Giờ"));
    private readonly TextBox minutes = Field(Locale.T("Phút"));
    internal event EventHandler Edited;
    internal event EventHandler Confirmed;

    internal GoalTimeInput() : this(0, MaxMinutes, DefaultStepMinutes, DefaultMinutes) { }

    internal GoalTimeInput(int minValue, int maxValue, int stepMinutes, int fallbackMinutes, bool minutesOnly = false)
    {
        this.minValue = minValue;
        this.maxValue = maxValue;
        this.stepMinutes = stepMinutes;
        this.fallbackMinutes = fallbackMinutes;
        this.minutesOnly = minutesOnly;
        var separator = new Label
        {
            TabStop = false, AccessibleName = ":",
            BackColor = skin.Card, ForeColor = skin.Ink, Font = digits
        };
        BackColor = skin.Background;
        hours.BackColor = minutes.BackColor = skin.Card;
        hours.Font = minutes.Font = digits;
        hours.ForeColor = minutes.ForeColor = skin.Ink;
        var down = StepButton("−", Locale.T("Giảm ") + stepMinutes + Locale.T(" phút"), -1);
        var up = StepButton("+", Locale.T("Tăng ") + stepMinutes + Locale.T(" phút"), 1);
        Controls.AddRange(new Control[] { down, hours, separator, minutes, up });
        hours.Visible = separator.Visible = !minutesOnly;
        Action arrange = delegate
        {
            int height = ClientSize.Height;
            int padding = Math.Max(3, height / 9);
            int button = Math.Max(19, height - 2 * padding);
            int colon = Math.Max(8, height / 3);
            int available = ClientSize.Width - (padding + button) * 2;
            int field = Math.Max(1, Math.Min(height, (available - colon) / 2));
            int left = (ClientSize.Width - 2 * field - colon) / 2;
            int textHeight = hours.PreferredHeight;
            int y = (height - textHeight) / 2;
            down.SetBounds(padding, padding, button, button);
            hours.SetBounds(left, y, field, textHeight);
            separator.SetBounds(left + field, y, colon, textHeight);
            if (minutesOnly)
            {
                int centerWidth = Math.Max(1, available - padding * 2);
                minutes.SetBounds((ClientSize.Width - centerWidth) / 2, y, centerWidth, textHeight);
            }
            else
                minutes.SetBounds(left + field + colon, y, field, textHeight);
            up.SetBounds(ClientSize.Width - padding - button, padding, button, button);
        };
        Resize += delegate { arrange(); };
        arrange();
        hours.TabIndex = 0;
        minutes.TabIndex = 1;
        WireField(hours);
        WireField(minutes);
        MouseWheel += OnWheel;
        separator.MouseWheel += OnWheel;
        separator.Paint += delegate(object sender, PaintEventArgs e)
        {
            // Draw the separator independently of font metrics so it stays centered at every DPI.
            int dot = Math.Max(3, separator.Height / 7);
            int x = (separator.Width - dot) / 2;
            int middle = separator.Height / 2;
            using (var paint = new SolidBrush(skin.Ink))
            {
                e.Graphics.FillRectangle(paint, x, middle - dot - 2, dot, dot);
                e.Graphics.FillRectangle(paint, x, middle + 2, dot, dot);
            }
        };
        SetMinutes(fallbackMinutes);
    }

    // Child bounds are computed from the already scaled client size.
    protected override bool ScaleChildren { get { return false; } }

    private static TextBox Field(string label)
    {
        return new TextBox { TextAlign = HorizontalAlignment.Center, MaxLength = 2, AccessibleName = label, BorderStyle = BorderStyle.None };
    }

    private void WireField(TextBox field)
    {
        field.TextChanged += delegate { if (Edited != null) Edited(this, EventArgs.Empty); };
        field.MouseWheel += OnWheel;
        field.KeyPress += delegate(object sender, KeyPressEventArgs e)
        {
            e.Handled = !char.IsControl(e.KeyChar) && (e.KeyChar < '0' || e.KeyChar > '9');
        };
        field.KeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
            {
                Nudge(e.KeyCode == Keys.Up ? 1 : -1);
                e.SuppressKeyPress = true;
            }
            if (e.KeyCode == Keys.Enter && Confirmed != null)
            {
                Confirmed(this, EventArgs.Empty);
                e.SuppressKeyPress = true;
            }
        };
    }


    private Button StepButton(string glyph, string description, int delta)
    {
        var arrow = new StudioButton
        {
            Text = glyph, AccessibleName = description,
            BackColor = skin.Surface, ForeColor = skin.Ink, CanvasColor = skin.Card, TabStop = false
        };
        arrow.FlatAppearance.BorderSize = 0;
        arrow.Click += delegate { Nudge(delta); };
        arrow.MouseWheel += OnWheel;
        return arrow;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        var bounds = new Rectangle(1, 1, Width - 3, Height - 3);
        StudioTheme.CardShape(e.Graphics, bounds, Math.Max(6, Height / 3), skin.Card, skin.Edge);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
            digits.Dispose();
    }

    private void OnWheel(object sender, MouseEventArgs e)
    {
        if (e.Delta == 0)
            return;
        var handled = e as HandledMouseEventArgs;
        if (handled != null)
            handled.Handled = true;
        Nudge(Math.Sign(e.Delta));
    }

    internal void Nudge(int direction)
    {
        int minutes;
        if (!TryGetMinutes(out minutes))
            minutes = fallbackMinutes;
        SetMinutes(Math.Max(minValue, Math.Min(maxValue, minutes + direction * stepMinutes)));
    }

    internal void SetMinutes(int value)
    {
        if (minutesOnly)
        {
            minutes.Text = value.ToString(CultureInfo.InvariantCulture);
            return;
        }
        hours.Text = (value / 60).ToString("00", CultureInfo.InvariantCulture);
        minutes.Text = (value % 60).ToString("00", CultureInfo.InvariantCulture);
    }

    internal void SelectEntry()
    {
        TextBox entry = minutesOnly ? minutes : hours;
        entry.Focus();
        entry.SelectAll();
    }

    internal bool TryGetMinutes(out int total)
    {
        bool valid = minutesOnly
            ? int.TryParse(minutes.Text, NumberStyles.None, CultureInfo.InvariantCulture, out total)
            : TryParse(hours.Text, minutes.Text, out total);
        return valid && total >= minValue && total <= maxValue;
    }

    private static bool TryParse(string hour, string minute, out int total)
    {
        total = 0;
        int h, m;
        if (!int.TryParse(hour, NumberStyles.None, CultureInfo.InvariantCulture, out h) ||
            !int.TryParse(minute, NumberStyles.None, CultureInfo.InvariantCulture, out m) ||
            h > 18 || m >= 60)
            return false;

        total = h * 60 + m;
        return total <= MaxMinutes;
    }

    private bool HasClearFieldSpacing()
    {
        return Controls[0].Right <= hours.Left && hours.Right <= Controls[2].Left &&
            Controls[2].Right <= minutes.Left && minutes.Right <= Controls[4].Left &&
            Controls[4].Right < ClientSize.Width;
    }

    internal static void Verify()
    {
        int value;
        if (!TryParse("06", "30", out value) || value != 390 ||
            !TryParse("7", "10", out value) || value != 430 ||
            !TryParse("18", "00", out value) || value != MaxMinutes ||
            TryParse("18", "01", out value) || TryParse("17", "60", out value) ||
            TryParse("-5", "00", out value))
            Environment.Exit(50);
        using (var picker = new GoalTimeInput())
        {
            picker.Size = new Size(146, 30);
            if (picker.hours.Font.Size < 14 || !picker.HasClearFieldSpacing())
                Environment.Exit(59);
            picker.Scale(new SizeF(1.25f, 1.25f));
            if (picker.hours.Font.Size < 14 || !picker.HasClearFieldSpacing())
                Environment.Exit(68);
            picker.SetMinutes(360);
            picker.Nudge(1);
            if (picker.hours.Text != "06" || picker.minutes.Text != "30" ||
                !picker.TryGetMinutes(out value) || value != 390)
                Environment.Exit(51);
            picker.SetMinutes(MaxMinutes);
            picker.Nudge(1);
            if (!picker.TryGetMinutes(out value) || value != MaxMinutes)
                Environment.Exit(52);
        }
    }
}


internal sealed class DailyGoalPrompt : Form
{
    private readonly StudioTheme theme = new StudioTheme();
    private readonly Font title = new Font("Segoe UI Semibold", 13);
    internal DailyGoalPrompt(Func<int, bool> save)
    {
        BackColor = theme.Background;
        ForeColor = theme.Ink;
        Font = SystemFonts.MessageBoxFont;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(326, 291);
        Text = Program.AppName;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = false;
        TopMost = true;

        var mascot = new TomatoSprite { Bounds = new Rectangle(123, 14, 80, 60), Mood = TomatoMood.Ready, BackColor = theme.FocusWash };
        Controls.Add(mascot);
        var heading = new Label { Text = Locale.T("Mục tiêu học hôm nay là gì?"),
            Font = title, TextAlign = ContentAlignment.MiddleCenter, Bounds = new Rectangle(23, 76, 280, 28), BackColor = theme.FocusWash };
        Controls.Add(heading);
        var picker = new GoalTimeInput { Bounds = new Rectangle(84, 118, 158, 29) };
        Controls.Add(picker);
        int[] presets = { 240, GoalTimeInput.DefaultMinutes, 480 };
        string[] labels = { "04:00", "06:30", "08:00" };
        for (int i = 0; i < presets.Length; i++)
        {
            int value = presets[i];
            MakeButton(labels[i], new Rectangle(43 + 82 * i, 155, 76, 29), theme.Surface,
                delegate { picker.SetMinutes(value); });
        }
        var hint = new Label { Text = Locale.T("Cuộn hoặc bấm −/+ để chỉnh 30 phút."), TextAlign = ContentAlignment.MiddleCenter,
            Bounds = new Rectangle(12, 188, 302, 23), ForeColor = theme.Muted };
        Controls.Add(hint);
        Action confirm = delegate
        {
            int minutes;
            if (!picker.TryGetMinutes(out minutes) || minutes == 0)
            {
                hint.Text = Locale.T("Nhập mục tiêu từ 00:01 đến 18:00.");
                picker.SelectEntry();
                return;
            }
            if (save(minutes))
                DialogResult = DialogResult.OK;
            else
                hint.Text = Locale.T("Chưa lưu được mục tiêu. Thử lại nhé.");
        };
        AcceptButton = MakeButton(Locale.T("Đặt mục tiêu"), new Rectangle(43, 220, 240, 36),
            StudioTheme.Primary, confirm);
        var later = MakeButton(Locale.T("Để sau"), new Rectangle(112, 262, 102, 25), BackColor,
            delegate { DialogResult = DialogResult.Cancel; });
        CancelButton = later;
        picker.Confirmed += delegate { confirm(); };
        Shown += delegate { picker.SelectEntry(); };
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        int inset = ClientSize.Width * 18 / 326;
        StudioTheme.CardShape(e.Graphics, new Rectangle(inset, 9, ClientSize.Width - inset * 2,
            ClientSize.Height * 100 / 291), 14, theme.FocusWash, theme.FocusWash);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
            title.Dispose();
    }

    private Button MakeButton(string text, Rectangle bounds, Color fill, Action click)
    {
        var button = new StudioButton { Text = text, Bounds = bounds, BackColor = fill, ForeColor = fill == StudioTheme.Primary ? StudioTheme.PrimaryText : theme.Ink };
        button.FlatAppearance.BorderSize = 0;
        button.Click += delegate { click(); };
        Controls.Add(button);
        return button;
    }
}









