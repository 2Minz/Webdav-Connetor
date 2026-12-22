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

    private static string Command => $"\"{Environment.ProcessPath}\" --startup";
    private static bool IsOurs(object? value) => value is string command &&
        string.Equals(command, Command, StringComparison.OrdinalIgnoreCase);
}
