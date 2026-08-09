using Microsoft.Win32;

namespace PSVR2JailbreakCompanion;

/// <summary>
/// Registers/unregisters the app in the per-user "Run" registry key so it starts silently in the
/// tray with Windows, without needing the user to manually drop a shortcut in the Startup folder.
/// </summary>
internal static class StartupManager
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "PSVR2JailbreakCompanion";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
        return key?.GetValue(ValueName) is string existing &&
               existing.Equals(GetExecutablePath(), StringComparison.OrdinalIgnoreCase);
    }

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
                         ?? Registry.CurrentUser.CreateSubKey(RunKeyPath);
        if (enabled)
        {
            key.SetValue(ValueName, GetExecutablePath());
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }

    private static string GetExecutablePath()
    {
        // ProcessPath is the actual .exe on disk even when published as a single-file app;
        // Environment.ProcessPath is preferred over Application.ExecutablePath for that reason.
        return Environment.ProcessPath ?? Application.ExecutablePath;
    }
}
