using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;

namespace Foldex.Shell;

/// <summary>
/// The Git status column (docs/plans/executed/11-PLAN-columns.md 3.1), from LexPen's git status code: per item of a folder its
/// status in the working tree it is in. A file: M (modified), A (added), D (deleted), R (renamed), U (untracked),
/// I (ignored) or ! (a conflict); a folder: from what is under it, a conflict; else a change, A when every change is an
/// added file and M otherwise; else untracked; or U or I when git names the folder itself as untracked or ignored as a
/// whole; ignored items under a folder that is not do not make it ignored, as its other files are tracked. Null outside a working tree or without git.
/// </summary>
static class GitStatus
{
    /// <summary>{ name: status } for the items of `folder` that have one.</summary>
    public static JsonObject? Of(string folder)
    {
        var top = Git(folder, "rev-parse", "--show-toplevel")?.Trim();
        if (top is null) return null;
        var output = Git(folder, "status", "--porcelain=v1", "-z", "--untracked-files=normal", "--ignored", "--", ".");
        if (output is null) return null;
        var here = Path.GetFullPath(folder).TrimEnd('\\') + "\\";
        var own = new Dictionary<string, char>(StringComparer.OrdinalIgnoreCase);
        var under = new Dictionary<string, HashSet<char>>(StringComparer.OrdinalIgnoreCase);
        var entries = output.Split('\0');
        for (var i = 0; i < entries.Length; i++)
        {
            var entry = entries[i];   // "XY path": X = staged, Y = working tree
            if (entry.Length < 4) continue;
            var (x, y) = (entry[0], entry[1]);
            if (x is 'R' or 'C') i++;   // followed by the original path
            var status = Code(x, y);
            var path = Path.GetFullPath(Path.Combine(top, entry[3..].TrimEnd('/')));
            if (!path.StartsWith(here, StringComparison.OrdinalIgnoreCase)) continue;
            // The item of this folder the path is in: the path itself, or the folder it lies under.
            var rest = path[here.Length..];
            var cut = rest.IndexOf('\\');
            var name = cut < 0 ? rest : rest[..cut];
            if (cut < 0)
            {
                // The item itself (a file, or a folder git names as a whole: untracked or ignored).
                if (!own.TryGetValue(name, out var was) || Rank(status) > Rank(was)) own[name] = status;
            }
            // Something ignored deeper in a folder of this one: the folder holds tracked files too (else git names the
            // folder itself as ignored), so no status from it.
            else if (status != 'I')
            {
                if (!under.TryGetValue(name, out var set)) under[name] = set = [];
                set.Add(status);
            }
        }
        var result = new JsonObject();
        foreach (var (name, status) in own) result[name] = status.ToString();
        foreach (var (name, set) in under)
        {
            var shown = FolderStatus(set);
            if (own.TryGetValue(name, out var was) && Rank(was) >= Rank(shown)) continue;
            result[name] = shown.ToString();
        }
        return result;
    }

    // A folder's status from what is under it: a conflict; else a change: Added when every change is an added file,
    // else Modified; else untracked.
    static char FolderStatus(HashSet<char> under) =>
        under.Contains('!') ? '!'
        : under.Any(s => s is not 'U') ? (under.All(s => s is 'A' or 'U') ? 'A' : 'M')
        : 'U';

    static char Code(char x, char y) =>
        x == '?' ? 'U'
        : x == '!' ? 'I'
        : x == 'U' || y == 'U' || (x == y && x is 'A' or 'D') ? '!'
        : x == 'D' || y == 'D' ? 'D'
        : x == 'A' ? 'A'
        : x is 'R' or 'C' ? 'R'
        : 'M';

    // Which status a folder shows when several are under it.
    static int Rank(char status) => status switch { '!' => 4, 'I' => 1, 'U' => 2, _ => 3 };

    static string? Git(string folder, params string[] args)
    {
        var start = new ProcessStartInfo("git")
        {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            CreateNoWindow = true,
            UseShellExecute = false,
        };
        // Otherwise status rewrites the index, which the folder watcher reports, which asks for the status again.
        start.Environment["GIT_OPTIONAL_LOCKS"] = "0";
        foreach (var arg in args) start.ArgumentList.Add(arg);
        try
        {
            using var git = Process.Start(start)!;
            _ = git.StandardError.ReadToEndAsync();
            var output = git.StandardOutput.ReadToEnd();
            git.WaitForExit();
            return git.ExitCode == 0 ? output : null;
        }
        catch (Win32Exception) { return null; }   // git not installed
    }
}
