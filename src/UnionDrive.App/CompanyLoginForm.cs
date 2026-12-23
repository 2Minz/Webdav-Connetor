using System.Diagnostics;

namespace UnionDrive.App;

internal sealed class CompanyLoginForm : Form
{
    private readonly TextBox user = new();
    private readonly TextBox password = new() { UseSystemPasswordChar = true };
    public string UserName => user.Text.Trim();
    public string Password => password.Text;

    public CompanyLoginForm()
    {
        Text = "회사서버 연결"; ClientSize = new Size(580, 280);
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent; Icon = AppIcon.Load();
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24), ColumnCount = 2, RowCount = 4 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var title = new Label { Text = "아이디 : 본인 이름 / 비밀번호 : 서버 비밀번호", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 8, 3, 18) };
        layout.Controls.Add(title, 0, 0); layout.SetColumnSpan(title, 2);
        layout.Controls.Add(new Label { Text = "아이디", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        layout.Controls.Add(new Label { Text = "비밀번호", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
        layout.Controls.Add(UiTheme.Field(user), 1, 1); layout.Controls.Add(UiTheme.Field(password), 1, 2);
        var connect = new Button { Text = "연결", AutoSize = true };
        var cancel = new Button { Text = "취소", AutoSize = true, DialogResult = DialogResult.Cancel };
        var findPassword = new Button { Text = "비밀번호 찾기", AutoSize = true };
        var actions = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        var left = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        var right = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, Margin = Padding.Empty };
        left.Controls.Add(findPassword); right.Controls.AddRange([cancel, connect]);
        actions.Controls.Add(left, 0, 0); actions.Controls.Add(right, 1, 0);
        layout.Controls.Add(actions, 0, 3); layout.SetColumnSpan(actions, 2);
        findPassword.Click += (_, _) =>
        {
            try { using var browser = Process.Start(new ProcessStartInfo("https://uniontech.synology.me:8001") { UseShellExecute = true }); }
            catch { MessageBox.Show(this, "인터넷 브라우저를 열 수 없습니다.", "비밀번호 찾기", MessageBoxButtons.OK, MessageBoxIcon.Information); }
        };
        connect.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(UserName) || password.Text.Length == 0 || UserName.Contains('\r') || UserName.Contains('\n'))
            { MessageBox.Show(this, "아이디와 비밀번호를 입력하세요.", "입력 확인", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            DialogResult = DialogResult.OK;
        };
        Controls.Add(layout); AcceptButton = connect; CancelButton = cancel; UiTheme.Apply(this);
    }

    protected override void Dispose(bool disposing)
    {
        var icon = Icon;
        if (disposing) password.Clear();
        base.Dispose(disposing);
        if (disposing) icon?.Dispose();
    }
}
