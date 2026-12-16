using System.Security.Principal;

namespace Foldex;

/// <summary>
/// Profiles (docs/plans/executed/41-PLAN-profiles.md 3.4, 3.6): their password asked, their folder copied or removed. Every
/// profile opens in the one Foldex process (docs/plans/executed/57-PLAN-one-process-for-all-profiles.md); a profile still
/// open in a process of the Foldex from before it (one process per profile, 3.6) is known by that process's mutex.
/// </summary>
static class ProfileProcesses
{
    static string Exe => Environment.ProcessPath ?? Application.ExecutablePath;
    static readonly string? User = WindowsIdentity.GetCurrent().User?.Value;

    /// <summary>The name of the one process's mutex and pipe.</summary>
    public static string Name => Program.PipeName(Exe, User);

    /// <summary>The name of a profile's own process of a Foldex from before plan 57 (Default's is the one name now).</summary>
    public static string OldName(int profile) => Program.PipeName(Exe, User, profile);

    /// <summary>Whether a process of a Foldex from before plan 57 has the profile open (not Default: its name is this
    /// process's own).</summary>
    public static bool OldRunning(int profile)
    {
        if (profile == ProfileStore.Default || !Mutex.TryOpenExisting(@"Local\" + OldName(profile), out var m)) return false;
        m.Dispose();
        return true;
    }

    // ---------- The password (3.4) ----------

    /// <summary>At start, before any window: the password of the profile, asked until it is right; false for Cancel.</summary>
    public static bool AskToOpen(ProfileStore.Profile p) =>
        Ask(null, null, p, $"Open profile {p.Name}", "This profile has a password.", "Open");

    /// <summary>The profile's password, asked over `owner` until it is right; false for Cancel.</summary>
    public static bool Unlock(AppHost app, IWin32Window? owner, ProfileStore.Profile p, string why) =>
        !p.Locked || Ask(app, owner, p, $"Profile {p.Name}", why, "OK");

    static bool Ask(AppHost? app, IWin32Window? owner, ProfileStore.Profile p, string heading, string text, string ok)
    {
        while (true)
        {
            var (answer, typed) = AskForm.AskSecret(app, owner, new AskForm.Question
            {
                Heading = heading, Text = text + " Password:", Secret = true,
                Buttons = [("ok", ok, null), (null, "Cancel", null)],
            });
            if (answer is null) return false;
            if (ProfileStore.Check(p, typed)) return true;
            AskForm.Tell(app, owner, AskForm.Sign.Error, "That is not the password.");
        }
    }

    /// <summary>A new password, typed twice; null for Cancel.</summary>
    public static string? AskNew(AppHost app, IWin32Window? owner, ProfileStore.Profile p)
    {
        while (true)
        {
            var (answer, first) = AskForm.AskSecret(app, owner, new AskForm.Question
            {
                Heading = $"Profile {p.Name}", Text = "The new password:", Secret = true,
                Buttons = [("ok", "OK", null), (null, "Cancel", null)],
            });
            if (answer is null) return null;
            if (first.Length == 0)
            {
                AskForm.Tell(app, owner, AskForm.Sign.Error, "A password cannot be empty. Remove password takes it away.");
                continue;
            }
            var (again, second) = AskForm.AskSecret(app, owner, new AskForm.Question
            {
                Heading = $"Profile {p.Name}", Text = "The new password again:", Secret = true,
                Buttons = [("ok", "OK", null), (null, "Cancel", null)],
            });
            if (again is null) return null;
            if (first == second) return first;
            AskForm.Tell(app, owner, AskForm.Sign.Error, "The two passwords are not the same.");
        }
    }

    // ---------- The folder (3.6) ----------

    /// <summary>A copy of a profile's folder for a new one: everything but its State\ (projects, caches, WebView2 data)
    /// and, for Default, the other profiles' folders.</summary>
    public static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var dir in Directory.GetDirectories(from))
        {
            var name = Path.GetFileName(dir);
            if (name.Equals(DataFolder.StateName, StringComparison.OrdinalIgnoreCase) || name.Equals(DataFolder.ProfilesName, StringComparison.OrdinalIgnoreCase)) continue;
            CopyAll(dir, Path.Combine(to, name));
        }
        foreach (var file in Directory.GetFiles(from)) File.Copy(file, Path.Combine(to, Path.GetFileName(file)), overwrite: true);
    }

    static void CopyAll(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var dir in Directory.GetDirectories(from)) CopyAll(dir, Path.Combine(to, Path.GetFileName(dir)));
        foreach (var file in Directory.GetFiles(from)) File.Copy(file, Path.Combine(to, Path.GetFileName(file)), overwrite: true);
    }

    /// <summary>The profiles marked deleted (3.6): once a profile is not open (`isOpen`, waited for at most a minute),
    /// its folder is removed for good (tried again a while: the browser's own processes can hold files a bit longer) and
    /// it leaves the list. One still open or a folder that cannot go yet stays marked, for the next time.</summary>
    public static async Task RemoveDeleted(string top, Func<int, bool> isOpen)
    {
        var path = DataFolder.ProfilesPath(top);
        foreach (var p in ProfileStore.Load(path).Profiles.Where(p => p.Deleted && p.Number != ProfileStore.Default).ToList())
        {
            var waited = 0;
            while ((isOpen(p.Number) || OldRunning(p.Number)) && waited++ < 240) await Task.Delay(250);
            if (isOpen(p.Number) || OldRunning(p.Number)) continue;
            var dir = DataFolder.ProfileDir(top, p.Number);
            var gone = false;
            for (var i = 0; i < 40 && !gone; i++)
            {
                try
                {
                    if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
                    gone = true;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { await Task.Delay(500); }
            }
            if (gone) ProfileStore.Change(path, s => s.Remove(p.Number));
        }
    }
}
