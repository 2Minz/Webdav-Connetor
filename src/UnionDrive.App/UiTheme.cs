using System.Drawing.Drawing2D;

namespace UnionDrive.App;

internal static class UiTheme
{
    public static readonly Color Background = Color.FromArgb(244, 246, 252);
    public static readonly Color Accent = Color.FromArgb(62, 98, 245);
    public static readonly Color Ink = Color.FromArgb(32, 42, 66);
    private static readonly Color Border = Color.FromArgb(222, 228, 239);

    public static void Apply(Form form)
    {
        form.BackColor = Background;
        form.ForeColor = Ink;
        form.Font = SystemFonts.MessageBoxFont;
        Style(form, form.AcceptButton as Button);
    }

    private static void Style(Control parent, Button? accept)
    {
        foreach (Control control in parent.Controls)
        {
            if (control is Button button)
            {
                button.FlatStyle = FlatStyle.Flat;
                var primary = button == accept || Equals(button.Tag, "primary");
                button.FlatAppearance.BorderSize = 0;
                button.FlatAppearance.BorderColor = Border;
                button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(48, 82, 220) : Color.FromArgb(235, 239, 250);
                button.BackColor = primary ? Accent : Color.White;
                button.ForeColor = primary ? Color.White : Ink;
                button.Padding = new Padding(12, 4, 12, 4);
                button.Margin = new Padding(3, 4, 5, 4);
                button.MinimumSize = new Size(0, 36);
                button.UseVisualStyleBackColor = false;
                var hovered = false;
                button.MouseEnter += (_, _) => { hovered = true; button.Invalidate(); };
                button.MouseLeave += (_, _) => { hovered = false; button.Invalidate(); };
                button.EnabledChanged += (_, _) => button.Invalidate();
                button.Paint += (_, e) => PaintButton(button, e.Graphics, primary, hovered);
            }
            else if (control is TextBox text)
            {
                text.BorderStyle = text.Parent is RoundedField or NumericUpDown ? BorderStyle.None : BorderStyle.FixedSingle;
                text.BackColor = Color.White;
            }
            else if (control is ListView list)
            {
                list.BorderStyle = BorderStyle.FixedSingle;
                list.BackColor = Color.White;
                list.ForeColor = Ink;
            }
            else if (control is CheckBox check && control is not ToggleCheckBox)
                check.Margin = new Padding(3, 8, 24, 3);
            Style(control, accept);
        }
    }

    private static void PaintButton(Button button, Graphics graphics, bool primary, bool hovered)
    {
        if (button.Width < 4 || button.Height < 4) return;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.Clear(button.Parent?.BackColor ?? Background);
        var bounds = new Rectangle(1, 1, button.Width - 3, button.Height - 3);
        using var path = Rounded(bounds, 9);
        var fillColor = !button.Enabled ? Color.FromArgb(238, 241, 247) :
            primary ? (hovered ? Color.FromArgb(48, 82, 220) : Accent) :
            hovered ? Color.FromArgb(235, 239, 250) : Color.White;
        using var fill = new SolidBrush(fillColor);
        using var border = new Pen(!button.Enabled ? Color.FromArgb(225, 229, 237) : primary ? fillColor : Border);
        graphics.FillPath(fill, path);
        graphics.DrawPath(border, path);
        var textColor = !button.Enabled ? Color.FromArgb(153, 161, 177) : primary ? Color.White : Ink;
        TextRenderer.DrawText(graphics, button.Text, button.Font, bounds, textColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        if (button.Focused && button.Enabled)
        {
            using var focus = new Pen(primary ? Color.White : Accent, 2);
            graphics.DrawPath(focus, path);
        }
    }

    public static Control Field(Control input, int width = 0)
    {
        var field = new RoundedField(input) { Margin = new Padding(3, 4, 3, 4) };
        if (width > 0) { field.Width = width; field.Dock = DockStyle.Left; }
        else field.Dock = DockStyle.Fill;
        return field;
    }

    public static void DrawToggle(Graphics graphics, Rectangle bounds, bool isOn, bool enabled)
    {
        if (bounds.Width < 4 || bounds.Height < 4) return;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Rounded(bounds, bounds.Height / 2);
        using var track = new SolidBrush(!enabled ? Color.FromArgb(198, 205, 218) : isOn ? Accent : Color.FromArgb(159, 171, 190));
        graphics.FillPath(track, path);
        var size = bounds.Height - 6;
        var x = isOn ? bounds.Right - size - 3 : bounds.X + 3;
        using var knob = new SolidBrush(Color.White);
        graphics.FillEllipse(knob, x, bounds.Y + 3, size, size);
    }

    public static GraphicsPath Rounded(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        var d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

internal sealed class ToggleCheckBox : CheckBox
{
    public ToggleCheckBox()
    {
        AutoSize = false;
        Size = new Size(170, 44);
        AccessibleRole = AccessibleRole.CheckButton;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        CheckedChanged += (_, _) => Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? UiTheme.Background);
        var track = new Rectangle(2, (ClientSize.Height - 30) / 2, 58, 30);
        UiTheme.DrawToggle(e.Graphics, track, Checked, Enabled);
        var text = new Rectangle(track.Right + 10, 0, Math.Max(1, ClientSize.Width - track.Right - 10), ClientSize.Height);
        TextRenderer.DrawText(e.Graphics, Text, Font, text, Enabled ? UiTheme.Ink : SystemColors.GrayText,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        if (Focused && ShowFocusCues)
        {
            using var path = UiTheme.Rounded(Rectangle.Inflate(track, 2, 2), 16);
            using var pen = new Pen(UiTheme.Accent, 2);
            e.Graphics.DrawPath(pen, path);
        }
    }
}

internal sealed class RoundedField : Panel
{
    private readonly Control input;
    public RoundedField(Control input)
    {
        this.input = input;
        DoubleBuffered = true;
        BackColor = UiTheme.Background;
        if (input is TextBox text) text.BorderStyle = BorderStyle.None;
        if (input is NumericUpDown number) number.BorderStyle = BorderStyle.None;
        input.BackColor = Color.White;
        input.ForeColor = UiTheme.Ink;
        input.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        Controls.Add(input);
        input.Enter += (_, _) => Invalidate();
        input.Leave += (_, _) => Invalidate();
        Resize += (_, _) => Arrange();
        Click += (_, _) => input.Focus();
    }
    private void Arrange()
    {
        input.SetBounds(10, Math.Max(3, (ClientSize.Height - input.PreferredSize.Height) / 2),
            Math.Max(1, ClientSize.Width - 20), input.PreferredSize.Height);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (ClientSize.Width < 4 || ClientSize.Height < 4) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = UiTheme.Rounded(new Rectangle(1, 1, ClientSize.Width - 3, ClientSize.Height - 3), 9);
        using var fill = new SolidBrush(Color.White);
        using var border = new Pen(input.ContainsFocus ? UiTheme.Accent : Color.FromArgb(207, 215, 229));
        e.Graphics.FillPath(fill, path);
        e.Graphics.DrawPath(border, path);
    }
}
