namespace UnionDrive.App;

internal sealed class AdvancedSettingsForm : Form
{
    private readonly TextBox cache = new() { MaxLength = 4 };
    private readonly TextBox age = new() { MaxLength = 3 };
    private readonly TextBox directory = new() { MaxLength = 4 };
    public int CacheSize { get; private set; }
    public int CacheAge { get; private set; }
    public int DirectoryTime { get; private set; }
    public AdvancedSettingsForm(int size, int hours, int seconds)
    {
        Text = "세부 설정"; ClientSize = new Size(420, 230);
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent; Font = SystemFonts.MessageBoxFont; Icon = AppIcon.Load();
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 2, RowCount = 4 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        var labels = new[] { "캐시 크기 (GB)", "캐시 보관 (시간)", "폴더 갱신 (초)" };
        var fields = new[] { cache, age, directory };
        for (var i = 0; i < fields.Length; i++)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            layout.Controls.Add(new Label { Text = labels[i], AutoSize = true, Anchor = AnchorStyles.Left }, 0, i);
            layout.Controls.Add(UiTheme.Field(fields[i]), 1, i);
        }
        cache.Text = size.ToString(); age.Text = hours.ToString(); directory.Text = seconds.ToString();
        var ok = new Button { Text = "확인", AutoSize = true };
        var cancel = new Button { Text = "취소", DialogResult = DialogResult.Cancel, AutoSize = true };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        buttons.Controls.AddRange([cancel, ok]); layout.Controls.Add(buttons, 0, 3); layout.SetColumnSpan(buttons, 2);
        ok.Click += (_, _) =>
        {
            if (!int.TryParse(cache.Text, out var sizeValue) || sizeValue is < 1 or > 1024 ||
                !int.TryParse(age.Text, out var ageValue) || ageValue is < 1 or > 720 ||
                !int.TryParse(directory.Text, out var directoryValue) || directoryValue is < 5 or > 3600)
            {
                MessageBox.Show(this, "캐시 크기는 1~1024 GB, 보관 시간은 1~720시간, 폴더 갱신은 5~3600초로 입력하세요.",
                    "설정 확인", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            CacheSize = sizeValue; CacheAge = ageValue; DirectoryTime = directoryValue;
            DialogResult = DialogResult.OK;
        };
        Controls.Add(layout); AcceptButton = ok; CancelButton = cancel;
        UiTheme.Apply(this);
    }
    protected override void Dispose(bool disposing)
    { var icon = Icon; base.Dispose(disposing); if (disposing) icon?.Dispose(); }
}
