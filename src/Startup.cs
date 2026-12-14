using Microsoft.Win32;

namespace Foldex;

/// <summary>
/// Start with Windows (docs/plans/executed/49-PLAN-background-and-tray.md 3.2): the user's Run entry `Foldex`, "&lt;Foldex.exe&gt;"
/// --background, written while the setting startWithWindows is on (and again when the exe moved), removed when it is off.
/// </summary>
static class Startup
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = "Foldex";
    public const string Switch = "--background";

    static string Exe => Environment.ProcessPath ?? Application.ExecutablePath;

    /// <summary>The command line the entry holds.</summary>
    public static string Command(string exe) => $"\"{exe}\" {Switch}";

    const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    /// <summary>Whether Windows' Startup apps (Settings, Apps, Startup; Task Manager) has the entry switched off (plan 49
    /// 3.2): its value there starts with an odd byte (2 or 6 on, 3 or 7 off). Then Foldex does not start with Windows
    /// although the setting is on.</summary>
    public static bool SwitchedOffByWindows()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(ApprovedKey);
            return key?.GetValue(ValueName) is byte[] { Length: > 0 } state && (state[0] & 1) == 1;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException) { return false; }
    }

    public static void Sync(bool on)
    {
#if DEBUG
        // A debug build shares the data folder: it would put itself in the published Foldex's place at every start.
        return;
#endif
#pragma warning disable CS0162   // not reached in a debug build
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
            var now = key.GetValue(ValueName) as string;
            if (on && now != Command(Exe)) key.SetValue(ValueName, Command(Exe));
            // Only an entry of this exe is removed: a debug build does not take away the published one's.
            else if (!on && now is not null && now.StartsWith($"\"{Exe}\"", StringComparison.OrdinalIgnoreCase)) key.DeleteValue(ValueName, false);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException) { }
#pragma warning restore CS0162
    }
}
