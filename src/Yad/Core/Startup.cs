using Microsoft.Win32;

namespace Yad.Core;

/// <summary>"Start with Windows": the HKCU Run entry, launching Yed hidden in the tray.</summary>
public static class Startup
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Yed";
    private const string OldValueName = "Yad";
    public const string TrayArg = "--tray";

    private static string Command => $"\"{Environment.ProcessPath}\" {TrayArg}";

    public static bool IsEnabled
    {
        get
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey);
                return key?.GetValue(ValueName) is string || key?.GetValue(OldValueName) is string;
            }
            catch { return false; }
        }
    }

    public static void SetEnabled(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            key.DeleteValue(OldValueName, throwOnMissingValue: false);
            if (enabled) key.SetValue(ValueName, Command);
            else key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
        catch { }
    }

    /// <summary>Moves an entry made under the old name "Yad" to "Yed".</summary>
    public static void MigrateOldName()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            if (key?.GetValue(OldValueName) is string) SetEnabled(true);
        }
        catch { }
    }
}
