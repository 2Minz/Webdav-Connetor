using System.Drawing.Drawing2D;

namespace UnionDrive.App;

internal sealed class UpdateCheckButton : Control
{
    public UpdateCheckButton()
    {
        Size = new Size(24, 24); Cursor = Cursors.Hand; TabStop = true;
        AccessibleName = "새 업데이트 확인"; AccessibleRole = AccessibleRole.PushButton;
        SetStyle(ControlStyles.Selectable | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(Enabled ? Color.FromArgb(116, 128, 151) : Color.LightGray, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        e.Graphics.DrawArc(pen, 5, 5, 14, 14, 200, 155);
        e.Graphics.DrawArc(pen, 5, 5, 14, 14, 20, 155);
        e.Graphics.DrawLines(pen, [new Point(16, 8), new Point(19, 11), new Point(21, 7)]);
        e.Graphics.DrawLines(pen, [new Point(8, 16), new Point(5, 13), new Point(3, 17)]);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, ClientRectangle);
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Space or Keys.Enter || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Space or Keys.Enter) { e.Handled = true; OnClick(EventArgs.Empty); }
    }
}
