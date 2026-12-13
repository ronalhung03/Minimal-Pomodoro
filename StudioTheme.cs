using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

internal sealed class StudioTheme
{
    internal readonly bool Dark;
    internal readonly Color Background, Card, Surface, Ink, Muted, Edge, FocusWash, RestWash;
    internal static readonly Color Focus = Color.FromArgb(218, 105, 145);
    internal static readonly Color Rest = Color.FromArgb(91, 174, 137);
    internal static readonly Color Primary = Color.FromArgb(91, 48, 81);
    internal static readonly Color PrimaryText = Color.FromArgb(255, 245, 248);
    internal static readonly Color Mint = Color.FromArgb(166, 224, 194);
    internal static readonly Color MintText = Color.FromArgb(21, 61, 48);

    internal StudioTheme()
    {
        using (var key = Registry.CurrentUser.OpenSubKey(
            @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
            Dark = key != null && Equals(key.GetValue("AppsUseLightTheme", 1), 0);
        Background = Dark ? Color.FromArgb(29, 23, 34) : Color.FromArgb(248, 242, 247);
        Card = Dark ? Color.FromArgb(41, 32, 47) : Color.FromArgb(255, 251, 253);
        Surface = Dark ? Color.FromArgb(57, 45, 64) : Color.FromArgb(236, 224, 235);
        Ink = Dark ? Color.FromArgb(252, 239, 247) : Color.FromArgb(48, 30, 48);
        Muted = Dark ? Color.FromArgb(211, 186, 210) : Color.FromArgb(108, 79, 106);
        Edge = Dark ? Color.FromArgb(76, 56, 79) : Color.FromArgb(224, 207, 222);
        FocusWash = Dark ? Color.FromArgb(59, 35, 55) : Color.FromArgb(252, 231, 240);
        RestWash = Dark ? Color.FromArgb(31, 56, 48) : Color.FromArgb(225, 246, 235);
    }

    internal static GraphicsPath Round(Rectangle area, int radius)
    {
        var path = new GraphicsPath();
        if (area.Width <= 1 || area.Height <= 1)
            return path;
        int d = Math.Max(2, Math.Min(radius * 2, Math.Min(area.Width, area.Height)));
        path.AddArc(area.Left, area.Top, d, d, 180, 90);
        path.AddArc(area.Right - d, area.Top, d, d, 270, 90);
        path.AddArc(area.Right - d, area.Bottom - d, d, d, 0, 90);
        path.AddArc(area.Left, area.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    internal static void CardShape(Graphics graphics, Rectangle area, int radius, Color fill, Color edge)
    {
        using (var path = Round(area, radius))
        using (var brush = new SolidBrush(fill))
        using (var pen = new Pen(edge))
        {
            var before = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.FillPath(brush, path);
            graphics.DrawPath(pen, path);
            graphics.SmoothingMode = before;
        }
    }
}

internal sealed class StudioButton : Button
{
    private bool hovered, pressed;
    internal Color? CanvasColor { get; set; }

    internal StudioButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.AllPaintingInWmPaint, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Parent != null)
            e.Graphics.Clear(CanvasColor ?? Parent.BackColor);
        Color tint = BackColor;
        if (!Enabled && Parent != null)
        {
            Color parent = Parent.BackColor;
            tint = Color.FromArgb((parent.R + tint.R) / 2, (parent.G + tint.G) / 2, (parent.B + tint.B) / 2);
        }
        if (hovered && Enabled)
            tint = Color.FromArgb(tint.R + (255 - tint.R) / 10, tint.G + (255 - tint.G) / 10, tint.B + (255 - tint.B) / 10);
        if (pressed && Enabled)
            tint = Color.FromArgb(tint.R * 9 / 10, tint.G * 9 / 10, tint.B * 9 / 10);
        var body = new Rectangle(1, 1, Width - 3, Height - 3);
        int radius = Math.Max(4, Height / 4);
        StudioTheme.CardShape(e.Graphics, body, radius, tint, tint);
        if (Focused && ShowFocusCues)
        {
            int inset = Math.Max(2, Height / 12);
            var ring = Rectangle.Inflate(body, -inset, -inset);
            var before = e.Graphics.SmoothingMode;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = StudioTheme.Round(ring, Math.Max(2, radius - inset)))
            using (var outline = new Pen(ForeColor, Math.Max(1.5f, Height / 22f)))
                e.Graphics.DrawPath(outline, path);
            e.Graphics.SmoothingMode = before;
        }
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        hovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hovered = false;
        pressed = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
        {
            pressed = true;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        pressed = false;
        Invalidate();
    }
}


