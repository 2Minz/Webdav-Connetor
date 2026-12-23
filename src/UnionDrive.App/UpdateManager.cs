using System.Diagnostics;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace UnionDrive.App;

internal static class UpdateManager
{
    private const string ReleaseRoot = "https://github.com/2Minz/Webdav-Connetor/releases";
    private const long MaximumBytes = 256L * 1024 * 1024;
    private sealed record Manifest(string Version, string Sha256, long Size);
    private sealed record State(DateTimeOffset Boot, DateTimeOffset PostponeUntil);
    private static int checking;
    public static string CurrentVersion => (Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0)).ToString(3);

    public static async Task OnStartupAsync(Form owner, string root, int installerPid)
    {
        var updates = Path.Combine(root, "Updates");
        if (installerPid > 0)
        {
            try { using var process = Process.GetProcessById(installerPid); await process.WaitForExitAsync(); }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            Cleanup(updates);
            owner.Show(); owner.Activate();
            MessageBox.Show(owner, "업데이트가 완료되었습니다.", "UDrive 업데이트", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        Cleanup(updates);
        await CheckAsync(owner, root, manual: false);
    }

    public static Task CheckManuallyAsync(Form owner, string root) => CheckAsync(owner, root, manual: true);

    private static async Task CheckAsync(Form owner, string root, bool manual)
    {
        if (Interlocked.Exchange(ref checking, 1) != 0)
        {
            if (manual) MessageBox.Show(owner, "업데이트를 확인하고 있습니다. 잠시 후 다시 시도하세요.", "UDrive 업데이트", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var updates = Path.Combine(root, "Updates");
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            Directory.CreateDirectory(root);
            var statePath = Path.Combine(root, "update-state.json");
            State? state = null;
            try { if (File.Exists(statePath)) state = JsonSerializer.Deserialize<State>(await File.ReadAllTextAsync(statePath)); } catch (JsonException) { }
            var boot = DateTimeOffset.UtcNow - TimeSpan.FromMilliseconds(Environment.TickCount64);
            if (!manual && state is not null && (Math.Abs((state.Boot - boot).TotalMinutes) < 2 || state.PostponeUntil > DateTimeOffset.UtcNow)) return;
            if (!manual) await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(new State(boot, state?.PostponeUntil ?? DateTimeOffset.MinValue)));
            var manifest = await http.GetFromJsonAsync<Manifest>(ReleaseRoot + "/latest/download/latest.json");
            var current = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0);
            if (manifest is null || !Version.TryParse(manifest.Version, out var latest) ||
                manifest.Size <= 0 || manifest.Size > MaximumBytes || manifest.Sha256 is not { Length: 64 } || !manifest.Sha256.All(Uri.IsHexDigit))
                throw new InvalidDataException("업데이트 정보를 확인할 수 없습니다.");
            if (latest <= current)
            {
                if (manual) MessageBox.Show(owner, "현재 최신 버전입니다.", "UDrive 업데이트", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            owner.Show(); owner.Activate();
            using var prompt = new UpdatePrompt(latest.ToString());
            var choice = prompt.ShowDialog(owner);
            if (choice == DialogResult.Ignore)
            {
                await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(new State(boot, DateTimeOffset.UtcNow.AddDays(7))));
                return;
            }
            if (choice != DialogResult.Yes) return;
            Directory.CreateDirectory(updates);
            if ((File.GetAttributes(updates) & FileAttributes.ReparsePoint) != 0) throw new IOException("업데이트 폴더를 확인할 수 없습니다.");
            var path = Path.Combine(updates, $"UDrive-Setup-{latest}-win-x64.exe");
            using var progress = new UpdateDownloadForm();
            progress.Shown += async (_, _) =>
            {
                try
                {
                    var url = $"{ReleaseRoot}/download/v{latest}/UDrive-Setup-{latest}-win-x64.exe";
                    using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
                    response.EnsureSuccessStatusCode();
                    if (response.Content.Headers.ContentLength is long length && length != manifest.Size) throw new IOException("다운로드 크기가 일치하지 않습니다.");
                    await using (var input = await response.Content.ReadAsStreamAsync())
                    await using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
                    {
                        var buffer = new byte[81920]; long total = 0; int count;
                        while ((count = await input.ReadAsync(buffer)) > 0)
                        {
                            total += count;
                            if (total > manifest.Size) throw new IOException("다운로드 크기가 일치하지 않습니다.");
                            await output.WriteAsync(buffer.AsMemory(0, count));
                            progress.SetProgress((int)(total * 100 / manifest.Size));
                        }
                        if (total != manifest.Size) throw new IOException("다운로드가 완료되지 않았습니다.");
                    }
                    await using (var file = File.OpenRead(path))
                    {
                        var hash = Convert.ToHexString(await SHA256.HashDataAsync(file));
                        if (!hash.Equals(manifest.Sha256, StringComparison.OrdinalIgnoreCase)) throw new IOException("다운로드 파일의 무결성 확인에 실패했습니다.");
                    }
                    progress.SetInstalling();
                    Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, Arguments = "/SILENT /NORESTART /UPDATE=1" });
                    progress.Close();
                }
                catch (Exception)
                {
                    try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                    progress.Close();
                    MessageBox.Show(owner, "업데이트를 다운로드하거나 시작하지 못했습니다. 다음 부팅 후 다시 시도해 주세요.", "UDrive 업데이트", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };
            progress.ShowDialog(owner);
        }
        catch (Exception)
        {
            if (manual && !owner.IsDisposed) MessageBox.Show(owner, "업데이트를 확인하지 못했습니다. 인터넷 연결을 확인한 후 다시 시도해 주세요.", "UDrive 업데이트", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { Interlocked.Exchange(ref checking, 0); }
    }

    private static void Cleanup(string updates)
    {
        try
        {
            if (!Directory.Exists(updates) || (File.GetAttributes(updates) & FileAttributes.ReparsePoint) != 0) return;
            foreach (var file in Directory.EnumerateFiles(updates, "UDrive-Setup-*-win-x64.exe"))
                try { if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) == 0) File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            if (!Directory.EnumerateFileSystemEntries(updates).Any()) Directory.Delete(updates);
        }
        catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}

internal sealed class UpdatePrompt : Form
{
    public UpdatePrompt(string version)
    {
        Text = "UDrive 업데이트"; ClientSize = new Size(480, 155); FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen; MaximizeBox = MinimizeBox = false;
        Controls.Add(new Label { Text = $"{version} 버전으로 업데이트가 있습니다.\n업데이트를 진행하시겠습니까?", AutoSize = true, Location = new Point(24, 22) });
        var buttons = new FlowLayoutPanel { Location = new Point(20, 90), Size = new Size(440, 48), FlowDirection = FlowDirection.RightToLeft };
        buttons.Controls.Add(new Button { Text = "일주일 동안 묻지 않기", AutoSize = true, DialogResult = DialogResult.Ignore });
        buttons.Controls.Add(new Button { Text = "아니오", AutoSize = true, DialogResult = DialogResult.No });
        var yes = new Button { Text = "네", AutoSize = true, DialogResult = DialogResult.Yes }; buttons.Controls.Add(yes);
        Controls.Add(buttons); AcceptButton = yes; UiTheme.Apply(this);
    }
}

internal sealed class UpdateDownloadForm : Form
{
    private readonly ProgressBar bar = new() { Location = new Point(24, 60), Size = new Size(410, 24) };
    private readonly Label label = new() { Text = "업데이트 다운로드 중...", Location = new Point(24, 24), AutoSize = true };
    public UpdateDownloadForm()
    {
        Text = "UDrive 업데이트"; ClientSize = new Size(460, 110); FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen; ControlBox = false; Controls.Add(label); Controls.Add(bar); UiTheme.Apply(this);
    }
    public void SetProgress(int value) => bar.Value = Math.Clamp(value, 0, 100);
    public void SetInstalling() { label.Text = "업데이트를 설치하고 있습니다..."; Refresh(); }
}
