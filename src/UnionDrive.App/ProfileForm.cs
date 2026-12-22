namespace UnionDrive.App;

internal sealed class ProfileForm : Form
{
    private readonly ConnectionProfile original;
    private readonly TextBox name = new(), url = new(), folder = new(), user = new(), password = new(), volume = new();
    private readonly TextBox port = new() { MaxLength = 5 };
    private readonly TextBox drive = new() { MaxLength = 1, CharacterCasing = CharacterCasing.Upper };
    private readonly NumericUpDown cache = new() { Minimum = 1, Maximum = 1024 };
    private readonly NumericUpDown age = new() { Minimum = 1, Maximum = 720 };
    private readonly NumericUpDown directory = new() { Minimum = 5, Maximum = 3600 };
    private readonly bool hasCredential;
    public ConnectionProfile? Profile { get; private set; }
    public string NewPassword => password.Text;

    public ProfileForm(ConnectionProfile profile, bool hasCredential, Func<string, bool>? driveInUse = null)
    {
        original = profile; this.hasCredential = hasCredential;
        Text = "드라이브 설정"; ClientSize = new Size(700, 530);
        FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
        Icon = AppIcon.Load();
        StartPosition = FormStartPosition.CenterParent; Font = SystemFonts.MessageBoxFont;
        password.UseSystemPasswordChar = true;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24), ColumnCount = 2, RowCount = 9 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 185)); layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        void Row(string label, Control control, bool fill = true)
        {
            var row = layout.RowStyles.Count; layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
            if (fill) control.Dock = DockStyle.Fill;
            layout.Controls.Add(control, 1, row);
        }
        var address = new TableLayoutPanel { ColumnCount = 3, RowCount = 1, Margin = Padding.Empty };
        address.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        address.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        address.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 55));
        address.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        folder.PlaceholderText = "비우면 서버 루트에 연결";
        address.Controls.Add(UiTheme.Field(url), 0, 0);
        address.Controls.Add(new Label { Text = "포트", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Margin = Padding.Empty }, 1, 0);
        address.Controls.Add(UiTheme.Field(port), 2, 0);
        Row("이름", UiTheme.Field(name)); Row("서버 주소", address); Row("공유 폴더", UiTheme.Field(folder));
        Row("아이디", UiTheme.Field(user)); Row("비밀번호", UiTheme.Field(password));
        Row("드라이브 문자", UiTheme.Field(drive, 90), fill: false); Row("볼륨 이름", UiTheme.Field(volume, 240), fill: false);
        var advanced = new Button { Text = "세부 설정", AutoSize = true };
        advanced.Click += (_, _) =>
        {
            using var dialog = new AdvancedSettingsForm((int)cache.Value, (int)age.Value, (int)directory.Value);
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            cache.Value = dialog.CacheSize; age.Value = dialog.CacheAge; directory.Value = dialog.DirectoryTime;
        };
        Row("", advanced);
        var save = new Button { Text = "저장", AutoSize = true };
        var cancel = new Button { Text = "취소", AutoSize = true, DialogResult = DialogResult.Cancel };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        buttons.Controls.AddRange([cancel, save]); layout.Controls.Add(buttons, 0, 8); layout.SetColumnSpan(buttons, 2);
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52)); Controls.Add(layout);
        name.Text = profile.Name; user.Text = profile.Username; volume.Text = profile.VolumeName;
        if (Uri.TryCreate(profile.ServerUrl, UriKind.Absolute, out var endpoint))
        { url.Text = endpoint.Host; port.Text = endpoint.Port.ToString(); folder.Text = Uri.UnescapeDataString(endpoint.AbsolutePath).Trim('/'); }
        drive.Text = profile.DriveLetter.TrimEnd(':');
        cache.Value = profile.CacheSizeGiB; age.Value = profile.CacheAgeHours; directory.Value = profile.DirectoryCacheSeconds;
        AcceptButton = save; CancelButton = cancel;
        save.Click += (_, _) =>
        {
            try
            {
                var result = original with
                {
                    Name = name.Text.Trim(), ServerUrl = BuildServerUrl(), Username = user.Text.Trim(), DriveLetter = drive.Text.Trim().ToUpperInvariant() + ":",
                    VolumeName = volume.Text.Trim(), CacheSizeGiB = (int)cache.Value,
                    CacheAgeHours = (int)age.Value, DirectoryCacheSeconds = (int)directory.Value
                };
                result.Validate();
                if (!hasCredential && password.Text.Length == 0) throw new InvalidOperationException("비밀번호를 입력하세요.");
                if (driveInUse?.Invoke(result.DriveLetter) == true)
                    throw new InvalidOperationException($"{result.DriveLetter} 드라이브 문자는 이미 사용 중입니다. 다른 문자를 입력하세요.");
                Profile = result; DialogResult = DialogResult.OK;
            }
            catch (Exception ex) { MessageBox.Show(this, MountManager.SafeMessage(ex), "설정 확인", MessageBoxButtons.OK, MessageBoxIcon.Information); }
        };
        UiTheme.Apply(this);
    }
    private string BuildServerUrl()
    {
        var host = url.Text.Trim();
        if (Uri.CheckHostName(host) == UriHostNameType.Unknown)
            throw new InvalidOperationException("서버 주소에는 HTTPS 접두사·포트·폴더 없이 주소만 입력하세요.");
        var path = folder.Text.Trim().Trim('/').Replace('\\', '/');
        if (path.Split('/').Any(part => part is "." or ".."))
            throw new InvalidOperationException("공유 폴더에 상대 경로는 사용할 수 없습니다.");
        if (!int.TryParse(port.Text, out var portNumber) || portNumber is < 1 or > 65535)
            throw new InvalidOperationException("포트는 1~65535 사이의 숫자로 입력하세요.");
        var builder = new UriBuilder("https", host, portNumber)
        { Path = "/" + string.Join("/", path.Split('/').Select(Uri.EscapeDataString)) };
        return builder.Uri.AbsoluteUri;
    }
    protected override void Dispose(bool disposing)
    { var icon = Icon; if (disposing) { password.Clear(); cache.Dispose(); age.Dispose(); directory.Dispose(); } base.Dispose(disposing); if (disposing) icon?.Dispose(); }
}
