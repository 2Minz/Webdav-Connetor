using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Net.NetworkInformation;
using Microsoft.Win32;

namespace UnionDrive.App;

internal sealed class MainForm : Form
{
    private readonly ConfigurationManager configuration;
    private readonly Logger logger;
    private readonly List<DriveSession> sessions = [];
    private readonly ListView drives = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false };
    private readonly Label details = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 4, 0) };
    private readonly Button add = new() { Text = "드라이브 추가", Size = new Size(140, 40) };
    private readonly Button company = new() { Text = "회사서버 연결", Size = new Size(140, 40) };
    private readonly Button edit = new() { Text = "설정", Size = new Size(140, 40) };
    private readonly Button remove = new() { Text = "삭제", Size = new Size(140, 40) };
    private readonly Button connect = new() { Text = "연결", Size = new Size(140, 40) };
    private readonly Button disconnect = new() { Text = "연결 해제", Size = new Size(140, 40) };
    private readonly ToggleCheckBox startup = new() { Text = "자동 시작", AccessibleName = "Windows 로그인 시 자동 시작", Anchor = AnchorStyles.Left, Margin = new Padding(1, 0, 0, 0) };
    private readonly NotifyIcon tray;
    private readonly ContextMenuStrip menu;
    private readonly bool startupMode;
    private readonly int updatePid;
    private bool allowClose, exiting, configurationLoaded, restoringStartup;
    private const int AutoColumnWidth = 115, LetterColumnWidth = 145, StatusColumnWidth = 135;
    private readonly Font headingFont = new("Segoe UI", 20, FontStyle.Bold);
    private readonly Font cardFont = new("맑은 고딕", 11, FontStyle.Bold);
    private readonly Font driveFont = new("Segoe UI", 12, FontStyle.Bold);
    private readonly Font versionFont = new("Segoe UI", 8.5f);
    private readonly ToolTip updateToolTip = new();
    private readonly ImageList cardSpacing = new() { ImageSize = new Size(1, 78), ColorDepth = ColorDepth.Depth32Bit };

    public MainForm(bool startupMode = false, ConfigurationManager? configuration = null, int updatePid = 0)
    {
        this.startupMode = startupMode; this.updatePid = updatePid; this.configuration = configuration ?? new(); logger = new(this.configuration.DataRoot);
        Text = "UDrive"; ClientSize = new Size(980, 600); FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; Icon = AppIcon.Load();
        StartPosition = FormStartPosition.CenterScreen; Font = SystemFonts.MessageBoxFont;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24), ColumnCount = 1, RowCount = 6 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        foreach (var height in new[] { 54, 64, 54 }) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        var titleRow = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 0, 0, 10), Padding = new Padding(0, 0, SystemInformation.VerticalScrollBarWidth + 4, 0) };
        titleRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); titleRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        titleRow.Controls.Add(new Label { Text = "MOUNTED DRIVE LIST", Font = headingFont, AutoSize = true, Anchor = AnchorStyles.Left, Margin = Padding.Empty, ForeColor = UiTheme.Ink }, 0, 0);
        var versionRow = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Right, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Margin = Padding.Empty };
        var checkUpdate = new UpdateCheckButton { Margin = new Padding(2, 0, 0, 0) };
        updateToolTip.SetToolTip(checkUpdate, "새 업데이트 확인");
        checkUpdate.Click += async (_, _) => { ClearDetails(); await UpdateManager.CheckManuallyAsync(this, this.configuration.DataRoot); };
        versionRow.Controls.Add(checkUpdate);
        versionRow.Controls.Add(new Label { Text = $"ver. {UpdateManager.CurrentVersion}", Font = versionFont, AutoSize = true, Margin = new Padding(0, 4, 0, 0), ForeColor = Color.FromArgb(116, 128, 151) });
        titleRow.Controls.Add(versionRow, 1, 0); layout.Controls.Add(titleRow, 0, 0);
        var listHeader = new Panel { Dock = DockStyle.Fill };
        listHeader.Paint += (_, e) => DrawListHeader(e.Graphics, Math.Max(0, drives.Columns.Count > 0 ? drives.Columns[0].Width : listHeader.ClientSize.Width), listHeader.ClientSize.Height);
        layout.Controls.Add(listHeader, 0, 1);
        drives.HeaderStyle = ColumnHeaderStyle.None;
        drives.OwnerDraw = true;
        drives.AccessibleName = "드라이브 목록";
        drives.AccessibleDescription = "드라이브를 선택한 다음 스페이스바를 눌러 자동 연결을 켜거나 끌 수 있습니다.";
        drives.ShowItemToolTips = true;
        drives.Columns.Add("드라이브", 850);
        drives.SmallImageList = cardSpacing;
        drives.DrawColumnHeader += (_, e) => e.DrawDefault = false;
        drives.DrawItem += (_, _) => { };
        drives.DrawSubItem += DrawDriveCard;
        drives.MouseDown += (_, _) => ClearDetails();
        drives.MouseClick += async (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            var item = drives.GetItemAt(e.X, e.Y);
            if (item?.Tag is DriveSession session && ToggleBounds(item.Bounds).Contains(e.Location))
                await ToggleAutoConnectAsync(session);
        };
        drives.KeyDown += async (_, e) =>
        {
            ClearDetails();
            if (e.KeyCode != Keys.Space || Selected is not { } session) return;
            e.Handled = true; e.SuppressKeyPress = true;
            await ToggleAutoConnectAsync(session);
        };
        drives.Resize += (_, _) => { if (drives.Columns.Count > 0) drives.Columns[0].Width = Math.Max(1, drives.ClientSize.Width - SystemInformation.VerticalScrollBarWidth); listHeader.Invalidate(); };
        layout.Controls.Add(drives, 0, 2);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill };
        company.Tag = "primary";
        buttons.Controls.AddRange([company, add, edit, remove, connect, disconnect]); layout.Controls.Add(buttons, 0, 3);
        foreach (var button in new[] { company, add, edit, remove, connect, disconnect })
            button.Click += (_, _) => ClearDetails();
        layout.Controls.Add(details, 0, 4);
        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(3, 0, 3, 0), Padding = new Padding(0, 0, SystemInformation.VerticalScrollBarWidth + 4, 0) };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        footer.Controls.Add(startup, 0, 0);
        footer.Controls.Add(new Label { Text = "Developer - D.M.Kang", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, ForeColor = Color.FromArgb(116, 128, 151) }, 1, 0);
        layout.Controls.Add(footer, 0, 5); Controls.Add(layout);
        menu = new ContextMenuStrip(); menu.Items.Add("열기", null, (_, _) => Restore());
        menu.Items.Add("선택 드라이브 연결", null, async (_, _) => await ConnectSelectedAsync());
        menu.Items.Add("선택 드라이브 연결 해제", null, async (_, _) => await DisconnectSelectedAsync());
        menu.Items.Add("오픈소스 라이선스", null, (_, _) => ShowLicenses());
        menu.Items.Add("종료", null, async (_, _) => await RequestExitAsync());
        tray = new NotifyIcon { Text = "UDrive", Icon = Icon, ContextMenuStrip = menu, Visible = true };
        menu.Opening += (_, _) => ClearDetails();
        tray.DoubleClick += (_, _) => { ClearDetails(); Restore(); };
        drives.SelectedIndexChanged += (_, _) => { ClearDetails(); UpdateControls(); };
        add.Click += (_, _) => EditProfile(null); edit.Click += (_, _) => { if (Selected is { } session) EditProfile(session); };
        company.Click += async (_, _) => await ConnectCompanyAsync();
        remove.Click += (_, _) => DeleteSelected();
        connect.Click += async (_, _) => await ConnectSelectedAsync(); disconnect.Click += async (_, _) => await DisconnectSelectedAsync();
        try { StartupManager.Migrate(); startup.Checked = StartupManager.Enabled; }
        catch { details.Text = "자동 시작 설정을 확인하지 못했습니다."; }
        startup.CheckedChanged += (_, _) =>
        {
            if (restoringStartup) return;
            ClearDetails();
            try { StartupManager.Set(startup.Checked); }
            catch (Exception ex)
            {
                restoringStartup = true;
                try { startup.Checked = !startup.Checked; }
                finally { restoringStartup = false; }
                details.Text = ex is InvalidOperationException ? ex.Message : "자동 시작 설정을 저장하지 못했습니다.";
            }
        };
        Shown += OnShown; FormClosing += OnClosing;
        NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailability; SystemEvents.PowerModeChanged += OnPowerMode;
        UiTheme.Apply(this);
        drives.BackColor = UiTheme.Background; drives.BorderStyle = BorderStyle.None;
        UpdateControls();
    }

    private void DrawListHeader(Graphics g, int width, int height)
    {
        if (width <= AutoColumnWidth + LetterColumnWidth + StatusColumnWidth || height <= 0) return;
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
        var color = Color.FromArgb(116, 128, 151);
        TextRenderer.DrawText(g, "자동 연결", Font, new Rectangle(0, 0, AutoColumnWidth, height), color, flags | TextFormatFlags.HorizontalCenter);
        TextRenderer.DrawText(g, "드라이브 문자", Font, new Rectangle(AutoColumnWidth, 0, LetterColumnWidth, height), color, flags | TextFormatFlags.HorizontalCenter);
        TextRenderer.DrawText(g, "드라이브 이름", Font, new Rectangle(AutoColumnWidth + LetterColumnWidth + 15, 0, width - AutoColumnWidth - LetterColumnWidth - StatusColumnWidth - 15, height), color, flags | TextFormatFlags.Left);
        TextRenderer.DrawText(g, "연결 상태", Font, new Rectangle(width - StatusColumnWidth - 15, 0, StatusColumnWidth, height), color, flags | TextFormatFlags.Right);
    }

    private void DrawDriveCard(object? sender, DrawListViewSubItemEventArgs e)
    {
        if (e.ColumnIndex != 0 || e.Item is not { } item || item.Tag is not DriveSession session || e.Bounds.Width < 50 || e.Bounds.Height < 20) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var background = new SolidBrush(UiTheme.Background);
        g.FillRectangle(background, e.Bounds);
        var card = new Rectangle(e.Bounds.X + 2, e.Bounds.Y + 4, e.Bounds.Width - 6, e.Bounds.Height - 9);
        using var shape = UiTheme.Rounded(card, 10);
        using var fill = new SolidBrush(item.Selected ? Color.FromArgb(235, 240, 255) : Color.White);
        using var outline = new Pen(item.Selected ? UiTheme.Accent : Color.FromArgb(227, 232, 242), item.Selected ? 2 : 1);
        g.FillPath(fill, shape); g.DrawPath(outline, shape);
        var toggle = ToggleBounds(e.Bounds);
        var enabled = configurationLoaded && !exiting && !session.Busy;
        UiTheme.DrawToggle(g, toggle, session.Profile.AutoConnect, enabled);
        var icon = new Rectangle(e.Bounds.X + AutoColumnWidth + (LetterColumnWidth - 46) / 2, card.Y + (card.Height - 46) / 2, 46, 46);
        using var iconShape = UiTheme.Rounded(icon, 9);
        using var iconBrush = new SolidBrush(Color.FromArgb(228, 235, 255));
        g.FillPath(iconBrush, iconShape);
        TextRenderer.DrawText(g, session.Profile.DriveLetter.TrimEnd(':'), driveFont, icon, UiTheme.Accent,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        var textX = e.Bounds.X + AutoColumnWidth + LetterColumnWidth + 15;
        var statusWidth = Math.Min(StatusColumnWidth, card.Width / 4);
        var title = new Rectangle(textX, card.Y, Math.Max(1, card.Right - textX - statusWidth - 12), card.Height);
        TextRenderer.DrawText(g, DisplayName(session.Profile), cardFont, title, UiTheme.Ink,
            TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        var status = new Rectangle(card.Right - statusWidth - 15, card.Y, statusWidth, card.Height);
        var stateColor = session.Mount.State == MountState.Connected && !session.Failed ? Color.FromArgb(25, 142, 107) : Color.FromArgb(112, 124, 148);
        TextRenderer.DrawText(g, item.SubItems[2].Text, Font, status, stateColor,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
    }
    private static Rectangle ToggleBounds(Rectangle row) => new(row.X + (AutoColumnWidth - 58) / 2, row.Y + (row.Height - 30) / 2, 58, 30);
    private static string DisplayName(ConnectionProfile profile) =>
        profile.Name == "회사서버" && Uri.TryCreate(profile.ServerUrl, UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps && uri.Host.Equals("uniontech.synology.me", StringComparison.OrdinalIgnoreCase) && uri.Port == 5006
            ? "유니온테크" : profile.Name;
    private DriveSession? Selected => drives.SelectedItems.Count == 0 ? null : drives.SelectedItems[0].Tag as DriveSession;

    private async void OnShown(object? sender, EventArgs e)
    {
        try
        {
            if (EnvironmentDetector.FindRclone() is { } executable) await MountLease.RecoverAsync(configuration.DataRoot, executable);
            ExplorerDriveAppearance.Restore();
            foreach (var profile in configuration.Load()) AddSession(profile);
            configurationLoaded = true;
            details.Text = sessions.Count == 0 ? "드라이브 추가에서 NAS 주소와 계정을 입력하세요." : "드라이브를 선택해 개별 연결·연결 해제·설정을 관리하세요.";
            logger.Write("ApplicationStarted"); UpdateControls(); if (startupMode) Hide();
            await Task.WhenAll(sessions.Where(s => s.Profile.AutoConnect).Select(s => s.ConnectAsync()));
            await UpdateManager.OnStartupAsync(this, configuration.DataRoot, updatePid);
        }
        catch (Exception ex) { details.Text = "시작 준비 실패: " + MountManager.SafeMessage(ex) + " 설정 파일과 캐시는 보존되었습니다."; }
    }
    private void AddSession(ConnectionProfile profile)
    {
        var session = new DriveSession(profile, configuration.DataRoot, logger); session.Changed += UpdateControls; session.MessageChanged += OnSessionMessage; sessions.Add(session);
        var item = new ListViewItem(profile.DriveLetter) { Tag = session };
        item.SubItems.Add(profile.Name); item.SubItems.Add("연결 끊김"); drives.Items.Add(item); item.Selected = true;
    }
    private void UpdateControls()
    {
        if (IsDisposed) return;
        foreach (ListViewItem item in drives.Items)
        {
            var session = (DriveSession)item.Tag!;
            item.SubItems[2].Text = session.Busy ? "작업 중" : session.Failed ? "오류" : session.Mount.State switch
            { MountState.Connected => "연결됨", MountState.Error => "오류", MountState.Connecting => "연결 중", _ => "연결 끊김" };
            item.Text = $"{session.Profile.DriveLetter} {DisplayName(session.Profile)} 자동 연결 {(session.Profile.AutoConnect ? "켜짐" : "꺼짐")}";
            item.ToolTipText = $"자동 연결 {(session.Profile.AutoConnect ? "켜짐" : "꺼짐")} · 스위치 클릭 또는 스페이스바로 변경";
        }
        drives.Invalidate();
        var selected = Selected; var idle = selected is { Busy: false } && !exiting;
        add.Enabled = company.Enabled = configurationLoaded && !exiting;
        edit.Enabled = remove.Enabled = idle && !selected!.Mount.HasProcess && configurationLoaded;
        connect.Enabled = idle && !selected!.Mount.HasProcess; disconnect.Enabled = idle && selected!.Mount.HasProcess;
        tray.Text = $"UDrive · {sessions.Count(s => s.Mount.State == MountState.Connected)}개 연결";
    }
    private void ClearDetails() => details.Text = "";
    private void OnSessionMessage(DriveSession session, string message)
    {
        if (!IsDisposed && ReferenceEquals(Selected, session)) details.Text = message;
    }
    private async Task ToggleAutoConnectAsync(DriveSession session)
    {
        if (!configurationLoaded || session.Busy || exiting || !sessions.Contains(session)) return;
        try
        {
            var enabled = !session.Profile.AutoConnect;
            await session.SetAutoConnectAsync(enabled, changed =>
                configuration.Save(sessions.Select(s => s == session ? changed : s.Profile).ToList()));
        }
        catch (Exception ex) { UpdateControls(); ShowError(ex); }
    }
    private string? FindFreeDrive() => Enumerable.Range('D', 23).Reverse().Select(letter => $"{(char)letter}:")
        .FirstOrDefault(letter => sessions.All(s => !string.Equals(s.Profile.DriveLetter, letter, StringComparison.OrdinalIgnoreCase)) && !EnvironmentDetector.DriveExists(letter));

    private async Task ConnectCompanyAsync()
    {
        if (!configurationLoaded || exiting) return;
        try
        {
            var free = FindFreeDrive() ?? throw new InvalidOperationException("사용 가능한 드라이브 문자가 없습니다.");
            using var dialog = new CompanyLoginForm();
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            // Another application may have claimed the suggested letter while the dialog was open.
            free = FindFreeDrive() ?? throw new InvalidOperationException("사용 가능한 드라이브 문자가 없습니다.");
            var profile = new ConnectionProfile { Name = "유니온테크", ServerUrl = "https://uniontech.synology.me:5006/", Username = dialog.UserName, DriveLetter = free, VolumeName = "UNION", IsCompanyServer = true };
            var profiles = sessions.Select(s => s.Profile).Append(profile).ToList();
            ConfigurationManager.Validate(profiles);
            CredentialManager.Save(profile.Id, profile.Username, dialog.Password);
            try { configuration.Save(profiles); }
            catch { CredentialManager.Delete(profile.Id); throw; }
            AddSession(profile); UpdateControls(); logger.Write("ProfileSaved", profile.Id);
            var session = sessions[^1];
            await session.ConnectAsync();
            if (session.Failed || session.Mount.State != MountState.Connected)
            {
                var failure = session.Message;
                if (session.Mount.HasProcess) await session.DisconnectAsync();
                CacheGuard.AssertClean(Path.Combine(configuration.DataRoot, "Cache", profile.Id.ToString("N")));
                configuration.Save(sessions.Where(s => s != session).Select(s => s.Profile).ToList());
                RemoveSession(session);
                try { CredentialManager.Delete(profile.Id); }
                catch { details.Text = "연결 실패 후 저장된 인증정보를 정리하지 못했습니다."; return; }
                UpdateControls();
                details.Text = "회사서버 연결 실패: " + failure;
            }
        }
        catch (Exception ex) { ShowError(ex); }
    }
    private void EditProfile(DriveSession? existing)
    {
        if (!configurationLoaded || exiting || existing is { Busy: true } || existing?.Mount.HasProcess == true) return;
        if (existing?.Profile.IsCompanyConnection == true)
        {
            MessageBox.Show(this, "회사 서버 연결은 보안상의 이유로 사용자의 설정을 허용하지 않습니다", "설정 안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        try
        {
            var free = FindFreeDrive();
            if (existing is null && free is null) throw new InvalidOperationException("사용 가능한 드라이브 문자가 없습니다.");
            var profile = existing?.Profile ?? new ConnectionProfile { Name = "", VolumeName = "", DriveLetter = free!, IsCompanyServer = false };
            CacheGuard.AssertClean(Path.Combine(configuration.DataRoot, "Cache", profile.Id.ToString("N")));
            var previousPassword = CredentialManager.Read(profile.Id);
            bool DriveInUse(string letter) =>
                sessions.Any(s => s != existing && string.Equals(s.Profile.DriveLetter, letter, StringComparison.OrdinalIgnoreCase)) ||
                EnvironmentDetector.DriveExists(letter);
            using var dialog = new ProfileForm(profile, previousPassword is not null, DriveInUse);
            if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Profile is not { } changed) return;
            if (DriveInUse(changed.DriveLetter)) throw new InvalidOperationException($"{changed.DriveLetter} 드라이브 문자는 이미 사용 중입니다. 다른 문자를 입력하세요.");
            var profiles = sessions.Where(s => s != existing).Select(s => s.Profile).Append(changed).ToList(); ConfigurationManager.Validate(profiles);
            if (existing is not null && (profile.ServerUrl != changed.ServerUrl || profile.Username != changed.Username))
            {
                // Clean read-cache from an old account/server must never be reused for a new endpoint.
                foreach (var _ in CacheGuard.Files(configuration.DataRoot)) { }
                var cachePath = Path.Combine(configuration.DataRoot, "Cache", profile.Id.ToString("N"));
                if (Directory.Exists(cachePath)) Directory.Delete(cachePath, true);
            }
            var changedPassword = dialog.NewPassword.Length > 0;
            if (changedPassword) CredentialManager.Save(changed.Id, changed.Username, dialog.NewPassword);
            try { configuration.Save(profiles); }
            catch
            {
                if (changedPassword)
                {
                    if (previousPassword is null) CredentialManager.Delete(changed.Id);
                    else CredentialManager.Save(profile.Id, profile.Username, previousPassword);
                }
                throw;
            }
            if (existing is not null) RemoveSession(existing);
            AddSession(changed); UpdateControls(); logger.Write("ProfileSaved", changed.Id);
        }
        catch (Exception ex) { ShowError(ex); }
    }
    private void DeleteSelected()
    {
        if (Selected is not { } session || session.Busy || session.Mount.HasProcess) return;
        if (MessageBox.Show(this, "이 드라이브 설정과 저장된 비밀번호를 삭제할까요?", "드라이브 삭제", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        try
        {
            CacheGuard.AssertClean(Path.Combine(configuration.DataRoot, "Cache", session.Profile.Id.ToString("N")));
            configuration.Save(sessions.Where(s => s != session).Select(s => s.Profile).ToList()); CredentialManager.Delete(session.Profile.Id);
            RemoveSession(session); UpdateControls();
        }
        catch (Exception ex) { ShowError(ex); }
    }
    private void RemoveSession(DriveSession session)
    {
        foreach (var item in drives.Items.Cast<ListViewItem>().Where(item => item.Tag == session).ToArray()) drives.Items.Remove(item);
        sessions.Remove(session); session.Changed -= UpdateControls; session.MessageChanged -= OnSessionMessage; session.Dispose();
    }
    private async Task ConnectSelectedAsync() { if (!exiting && Selected is { } session) await session.ConnectAsync(); }
    private async Task DisconnectSelectedAsync()
    {
        if (Selected is not { } session || session.Busy || !session.Mount.HasProcess) return;
        if (MessageBox.Show(this,
            "선택한 드라이브의 연결과 진행 중인 전송을 즉시 중단할까요?\n\nNAS에 아직 저장되지 않은 변경 사항이 있을 수 있습니다. 미전송 캐시는 이 PC에 보존되며 다시 연결하면 전송될 수 있습니다.",
            "연결 강제 해제", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        try { await session.DisconnectAsync(force: true); } catch (Exception ex) { ShowError(ex); }
    }
    private void Restore() { Show(); WindowState = FormWindowState.Normal; Activate(); }
    private void ShowError(Exception ex) => details.Text = MountManager.SafeMessage(ex);
    private void ShowLicenses() => MessageBox.Show(this,
        "UDrive: MIT License\n\nrclone: MIT License · https://rclone.org\n\nWinFsp - Windows File System Proxy, Copyright (C) Bill Zissimopoulos\nhttps://github.com/winfsp/winfsp\nGPLv3 with FLOSS exception\n\n라이선스 전문은 설치 폴더의 licenses 디렉터리에 있습니다.", "오픈소스 라이선스");
    private void OnNetworkAvailability(object? sender, NetworkAvailabilityEventArgs e) { if (e.IsAvailable) NotifyNetworkRestored(); }
    private void OnPowerMode(object sender, PowerModeChangedEventArgs e) { if (e.Mode == PowerModes.Resume) NotifyNetworkRestored(); }
    private void NotifyNetworkRestored()
    {
        if (!IsHandleCreated || IsDisposed) return;
        try { BeginInvoke(() => { foreach (var session in sessions) session.NetworkRestored(); }); } catch (InvalidOperationException) { }
    }
    public async Task RequestExitAsync()
    {
        if (exiting) return; foreach (var session in sessions) session.StopRetrying();
        if (sessions.Any(s => s.Busy)) { Restore(); details.Text = "드라이브 작업이 끝난 후 종료를 다시 선택하세요."; return; }
        exiting = true; UpdateControls();
        try
        {
            await Task.WhenAll(sessions.Select(s => s.DisconnectAsync()));
            if (sessions.Any(s => s.Mount.HasProcess)) throw new InvalidOperationException("전송 중인 파일이 있어 종료를 보류했습니다.");
            allowClose = true; logger.Write("ApplicationStopped"); Close();
        }
        catch (Exception ex) { exiting = false; Restore(); ShowError(ex); UpdateControls(); }
    }
    private void OnClosing(object? sender, FormClosingEventArgs e)
    {
        if (allowClose) return;
        if (e.CloseReason is CloseReason.WindowsShutDown or CloseReason.TaskManagerClosing)
        {
            var shutdown = Stopwatch.StartNew();
            foreach (var session in sessions)
            {
                var remaining = TimeSpan.FromSeconds(3) - shutdown.Elapsed;
                if (remaining <= TimeSpan.Zero) break;
                session.Mount.RequestSystemShutdown(remaining);
            }
            return;
        }
        e.Cancel = true; Hide();
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            NetworkChange.NetworkAvailabilityChanged -= OnNetworkAvailability; SystemEvents.PowerModeChanged -= OnPowerMode;
            foreach (var session in sessions) session.Dispose(); sessions.Clear(); tray.Visible = false; tray.Dispose(); menu.Dispose(); updateToolTip.Dispose();
        }
        var appIcon = Icon;
        base.Dispose(disposing);
        if (disposing) appIcon?.Dispose();
        if (disposing) headingFont.Dispose();
        if (disposing) { cardFont.Dispose(); driveFont.Dispose(); versionFont.Dispose(); cardSpacing.Dispose(); }
    }
}
