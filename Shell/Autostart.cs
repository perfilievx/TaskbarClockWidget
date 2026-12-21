using Microsoft.Win32;

namespace TaskbarClockWidget.Shell;

public static class Autostart
{
    private const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "TaskbarClockWidget";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(KeyPath);
            return string.Equals(key?.GetValue(ValueName) as string, Command, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static string Command => $"\"{Environment.ProcessPath}\"";

    public static void Set(bool isEnabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(KeyPath);
        if (isEnabled)
        {
            key.SetValue(ValueName, Command);
        }
        else
        {
            key.DeleteValue(ValueName, false);
        }
    }
}
