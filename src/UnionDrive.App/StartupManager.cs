using Microsoft.Win32;

namespace UnionDrive.App;

internal static class StartupManager
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public static bool Enabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(Key);
            return IsOurs(key?.GetValue("UDrive")) || IsOurs(key?.GetValue("Webdav Connetor")) || IsOurs(key?.GetValue("UnionDrive"));
        }
    }
    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(Key);
        if (enabled)
        {
            var current = key.GetValue("UDrive");
            if (current is not null && !IsOurs(current)) throw new InvalidOperationException("UDrive라는 다른 자동 시작 항목이 있어 변경하지 않았습니다.");
            key.SetValue("UDrive", Command, RegistryValueKind.String);
        }
        else if (IsOurs(key.GetValue("UDrive"))) key.DeleteValue("UDrive", false);
        foreach (var name in new[] { "Webdav Connetor", "UnionDrive" })
            if (IsOurs(key.GetValue(name))) key.DeleteValue(name, false);
    }

    public static void Migrate()
    {
        using var key = Registry.CurrentUser.OpenSubKey(Key, true);
        if (key is null || key.GetValue("UDrive") is not null) return;
        if (!IsOurs(key.GetValue("Webdav Connetor")) && !IsOurs(key.GetValue("UnionDrive"))) return;
        key.SetValue("UDrive", Command, RegistryValueKind.String);
        foreach (var name in new[] { "Webdav Connetor", "UnionDrive" })
            if (IsOurs(key.GetValue(name))) key.DeleteValue(name, false);
    }

    private static string? InstalledExecutable
    {
        get
        {
            var expectedDirectory = Path.GetFullPath(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "UnionDrive"));
            using var installation = Registry.CurrentUser.OpenSubKey(@"Software\UnionDrive\Installation");
            if (installation?.GetValue("InstallDir") is not string registered) return null;
            string registeredDirectory;
            try { registeredDirectory = Path.GetFullPath(registered).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar); }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return null; }
            if (!string.Equals(registeredDirectory, expectedDirectory, StringComparison.OrdinalIgnoreCase)) return null;
            var executable = Path.Combine(expectedDirectory, "UnionDrive.exe");
            return File.Exists(executable) ? executable : null;
        }
    }

    private static string StartupCommand(string executable) => $"\"{executable}\" --startup";
    private static string Command => StartupCommand(InstalledExecutable ?? Environment.ProcessPath
        ?? throw new InvalidOperationException("UDrive 실행 경로를 확인할 수 없습니다."));
    private static bool IsOurs(object? value)
    {
        if (value is not string command) return false;
        var current = Environment.ProcessPath;
        var installed = InstalledExecutable;
        return (current is not null && string.Equals(command, StartupCommand(current), StringComparison.OrdinalIgnoreCase)) ||
            (installed is not null && string.Equals(command, StartupCommand(installed), StringComparison.OrdinalIgnoreCase));
    }
}
