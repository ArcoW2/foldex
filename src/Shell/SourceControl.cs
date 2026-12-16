using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using System.Xml.Linq;

namespace Foldex.Shell;

/// <summary>
/// The Source control column (docs/plans/executed/50-PLAN-source-control-column.md 3.1 to 3.3), from LexPen's git status code: per
/// item of a folder its state in the working copy it is in, Git or SVN, as letters: M (modified), A (added), D
/// (deleted), R (renamed), C (conflict), U (untracked), I (ignored), X (an SVN external), then L when SVN has the file
/// locked in this working copy. A folder: from what is under it, a conflict; else a change, A when every change is an
/// added file and M otherwise; else untracked; or its own state when the system names the folder itself (untracked,
/// ignored or external as a whole); ignored items under a folder that is not do not make it ignored, as its other files
/// are tracked. The working copy is found by looking upward for `.git` or `.svn`, the nearest winning (3.2).
/// </summary>
static class SourceControl
{
    /// <summary>The system of the working copy `folder` is in, "git" or "svn", and its top; null outside one. Only looks
    /// for `.git` (a folder, or a file: a worktree or submodule) and `.svn` upward: no process started.</summary>
    public static (string System, string Top)? Find(string folder)
    {
        try
        {
            for (var dir = new DirectoryInfo(Path.GetFullPath(folder)); dir is not null; dir = dir.Parent)
            {
                var git = Path.Combine(dir.FullName, ".git");
                if (Directory.Exists(git) || File.Exists(git)) return ("git", dir.FullName);
                if (Directory.Exists(Path.Combine(dir.FullName, ".svn"))) return ("svn", dir.FullName);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { }
        return null;
    }

    /// <summary>The git folder of the working copy whose top is `top` (docs/plans/executed/58-PLAN-source-control-after-git.md 3.1):
    /// `.git` when that is a folder; when it is a file (a worktree, a submodule), the folder its line "gitdir: " names,
    /// relative to the top when not a full path. Null without one.</summary>
    public static string? GitFolder(string top)
    {
        var git = Path.Combine(top, ".git");
        try
        {
            if (Directory.Exists(git)) return git;
            if (!File.Exists(git)) return null;
            var line = File.ReadLines(git).FirstOrDefault(l => l.StartsWith("gitdir:", StringComparison.Ordinal));
            if (line is null) return null;
            var path = line["gitdir:".Length..].Trim();
            return path.Length == 0 ? null : Path.GetFullPath(Path.Combine(top, path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return null; }
    }

    /// <summary>The git folders a shown folder's letters depend on (plan 58 3.2): its working copy's, or, outside one,
    /// those of its subfolders that are the top of one. Looks at the disk: not on the UI thread.</summary>
    public static IEnumerable<string> GitFoldersFor(string folder)
    {
        if (Find(folder) is var (system, top)) return system == "git" && GitFolder(top) is { } own ? [own] : [];
        try
        {
            return Directory.EnumerateDirectories(folder).Select(GitFolder).OfType<string>().ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return []; }
    }

    /// <summary>{ system, status: { name: letters } } for the items of `folder` that have a state; null outside a
    /// working copy or without the system's command-line tool. Outside a working copy, the folders in it that are the
    /// top of one (a `.git` or `.svn` of their own) get the state of what is under them, as a folder in a working copy
    /// does, each with its own system: { system: null, systems: { name: system }, status }; null when there are none.</summary>
    public static JsonObject? Of(string folder)
    {
        if (Find(folder) is not var (system, _)) return TopsIn(folder);
        var status = system == "git" ? GitOf(folder) : SvnOf(folder);
        return status is null ? null : new JsonObject { ["system"] = system, ["status"] = status };
    }

    // The working copies whose top is a folder of `folder` (itself in none): each one's state from its own status.
    static JsonObject? TopsIn(string folder)
    {
        var systems = new JsonObject();
        var status = new JsonObject();
        IEnumerable<string> dirs;
        try { dirs = Directory.EnumerateDirectories(folder).ToList(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        foreach (var dir in dirs)
        {
            var git = Path.Combine(dir, ".git");
            var system = Directory.Exists(git) || File.Exists(git) ? "git" : Directory.Exists(Path.Combine(dir, ".svn")) ? "svn" : null;
            if (system is null) continue;
            var name = Path.GetFileName(dir);
            systems[name] = system;
            var under = (system == "git" ? GitOf(dir) : SvnOf(dir))?.Select(kv => kv.Value!.GetValue<string>()[0])
                .Where(c => c is not (' ' or 'I' or 'X' or 'L')).ToHashSet();
            if (under is { Count: > 0 }) status[name] = FolderStatus(under).ToString();
        }
        return systems.Count == 0 ? null : new JsonObject { ["system"] = null, ["systems"] = systems, ["status"] = status };
    }

    // The answers given, per folder (lower case): a folder shown again gets the one it had at once, then the new one
    // (MainForm's op scm).
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, JsonObject?> known = new();

    /// <summary>The answer `Of` gave `folder` last; false when it was never asked.</summary>
    public static bool Known(string folder, out JsonObject? found) => known.TryGetValue(folder.ToLowerInvariant(), out found);

    /// <summary>`Of`, kept for the next time the folder is asked.</summary>
    public static JsonObject? OfAndKeep(string folder)
    {
        var found = Of(folder);
        known[folder.ToLowerInvariant()] = found;
        return found;
    }

    // ---------- What a folder holds (3.6: the fields Folder holds, Parent holds, Above holds) ----------

    /// <summary>The facts of a folder its items share (3.2, 3.6): { scm: "git" | "svn" | null, holds: { key: bool } }
    /// for each key "folderHolds:&lt;patterns&gt;", "parentHolds:..." or "aboveHolds:..." asked.</summary>
    public static JsonObject Facts(string folder, IEnumerable<string> holds)
    {
        var holdsOf = new JsonObject();
        foreach (var key in holds.Distinct())
        {
            var cut = key.IndexOf(':');
            if (cut < 0) continue;
            var (field, patterns) = (key[..cut], key[(cut + 1)..]);
            var parent = Path.GetDirectoryName(folder.TrimEnd('\\'));
            bool? v = field switch
            {
                "folderHolds" => Holds(folder, patterns),
                "parentHolds" => parent is not null && Holds(parent, patterns),
                "aboveHolds" => AboveHolds(folder, patterns),
                _ => null,
            };
            if (v is not null) holdsOf[key] = v;
        }
        return new JsonObject { ["scm"] = Find(folder)?.System, ["holds"] = holdsOf };
    }

    static readonly EnumerationOptions Names = new()
    {
        IgnoreInaccessible = true, AttributesToSkip = 0, MatchCasing = MatchCasing.CaseInsensitive, MatchType = MatchType.Simple,
        RecurseSubdirectories = false,
    };

    /// <summary>Whether `folder` holds a file or folder whose name matches one of `patterns` (wildcards, `;` or `,`
    /// between them), hidden ones included.</summary>
    public static bool Holds(string folder, string patterns)
    {
        foreach (var p in patterns.Split([';', ','], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            try
            {
                if (Directory.EnumerateFileSystemEntries(folder, p, Names).Any()) return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
        return false;
    }

    /// <summary>Whether any folder above `folder`, up to the drive or share, holds such an item.</summary>
    public static bool AboveHolds(string folder, string patterns)
    {
        for (var dir = Path.GetDirectoryName(folder.TrimEnd('\\')); dir is not null; dir = Path.GetDirectoryName(dir))
            if (Holds(dir, patterns)) return true;
        return false;
    }

    // ---------- Git ----------

    static JsonObject? GitOf(string folder)
    {
        var top = Run("git", folder, "rev-parse", "--show-toplevel")?.Trim();
        if (top is null) return null;
        var output = Run("git", folder, "status", "--porcelain=v1", "-z", "--untracked-files=normal", "--ignored", "--", ".");
        if (output is null) return null;
        var found = new List<(string Path, char State, bool Locked)>();
        var entries = output.Split('\0');
        for (var i = 0; i < entries.Length; i++)
        {
            var entry = entries[i];   // "XY path": X = staged, Y = working tree
            if (entry.Length < 4) continue;
            var (x, y) = (entry[0], entry[1]);
            if (x is 'R' or 'C') i++;   // followed by the original path
            found.Add((Path.GetFullPath(Path.Combine(top, entry[3..].TrimEnd('/'))), GitCode(x, y), false));
        }
        return Items(folder, found);
    }

    static char GitCode(char x, char y) =>
        x == '?' ? 'U'
        : x == '!' ? 'I'
        : x == 'U' || y == 'U' || (x == y && x is 'A' or 'D') ? 'C'
        : x == 'D' || y == 'D' ? 'D'
        : x == 'A' ? 'A'
        : x is 'R' or 'C' ? 'R'
        : 'M';

    // ---------- SVN ----------

    static JsonObject? SvnOf(string folder)
    {
        var output = Run("svn", folder, "status", "--xml", "--no-ignore", "--depth", "infinity");
        if (output is null) return null;
        XDocument xml;
        try { xml = XDocument.Parse(output); }
        catch (System.Xml.XmlException) { return null; }
        var found = new List<(string Path, char State, bool Locked)>();
        foreach (var entry in xml.Descendants("entry"))
        {
            var wc = entry.Element("wc-status");
            var path = entry.Attribute("path")?.Value;
            if (wc is null || path is null) continue;
            var state = SvnCode(wc.Attribute("item")?.Value, wc.Attribute("props")?.Value, wc.Attribute("tree-conflicted")?.Value == "true");
            var locked = wc.Element("lock") is not null;
            if (state == ' ' && !locked) continue;
            found.Add((Path.GetFullPath(Path.Combine(folder, path)), state, locked));
        }
        return Items(folder, found);
    }

    // ' ': no state of its own.
    static char SvnCode(string? item, string? props, bool treeConflict) =>
        treeConflict || item is "conflicted" or "obstructed" || props == "conflicted" ? 'C'
        : item switch
        {
            "unversioned" => 'U',
            "ignored" => 'I',
            "external" => 'X',
            "added" => 'A',
            "deleted" or "missing" => 'D',
            "modified" or "replaced" => 'M',
            _ => props == "modified" ? 'M' : ' ',
        };

    // ---------- Both: the paths found, per item of the folder ----------

    static JsonObject Items(string folder, List<(string Path, char State, bool Locked)> found)
    {
        var here = Path.GetFullPath(folder).TrimEnd('\\') + "\\";
        var own = new Dictionary<string, char>(StringComparer.OrdinalIgnoreCase);
        var locked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var under = new Dictionary<string, HashSet<char>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (path, status, isLocked) in found)
        {
            if (!path.StartsWith(here, StringComparison.OrdinalIgnoreCase)) continue;
            // The item of this folder the path is in: the path itself, or the folder it lies under.
            var rest = path[here.Length..];
            var cut = rest.IndexOf('\\');
            var name = cut < 0 ? rest : rest[..cut];
            if (name.Length == 0) continue;
            if (cut < 0)
            {
                // The item itself (a file, or a folder named as a whole: untracked, ignored, external).
                if (isLocked) locked.Add(name);
                if (status != ' ' && (!own.TryGetValue(name, out var was) || Rank(status) > Rank(was))) own[name] = status;
            }
            // Something ignored deeper in a folder of this one: the folder holds tracked files too (else it is named
            // itself as ignored), so no state from it; nor from an external deeper (its own working copy, unchanged by
            // being there). A lock is a file's only.
            else if (status is not (' ' or 'I' or 'X'))
            {
                if (!under.TryGetValue(name, out var set)) under[name] = set = [];
                set.Add(status);
            }
        }
        var result = new JsonObject();
        foreach (var (name, set) in under)
        {
            var shown = FolderStatus(set);
            if (own.TryGetValue(name, out var was) && Rank(was) >= Rank(shown)) continue;
            own[name] = shown;
        }
        foreach (var (name, status) in own) result[name] = status + (locked.Contains(name) ? "L" : "");
        foreach (var name in locked) if (!own.ContainsKey(name)) result[name] = "L";
        return result;
    }

    // A folder's state from what is under it: a conflict; else a change: Added when every change is an added file,
    // else Modified; else untracked.
    static char FolderStatus(HashSet<char> under) =>
        under.Contains('C') ? 'C'
        : under.Any(s => s is not 'U') ? (under.All(s => s is 'A' or 'U') ? 'A' : 'M')
        : 'U';

    // Which state a folder shows when several are its: its own external state over all, then a conflict.
    static int Rank(char status) => status switch { 'X' => 5, 'C' => 4, 'I' => 1, 'U' => 2, _ => 3 };

    static string? Run(string tool, string folder, params string[] args)
    {
        var start = new ProcessStartInfo(tool)
        {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            CreateNoWindow = true,
            UseShellExecute = false,
        };
        // Otherwise git's status rewrites the index, which the folder watcher reports, which asks for the status again.
        start.Environment["GIT_OPTIONAL_LOCKS"] = "0";
        foreach (var arg in args) start.ArgumentList.Add(arg);
        try
        {
            using var process = Process.Start(start)!;
            _ = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return process.ExitCode == 0 ? output : null;
        }
        catch (Win32Exception) { return null; }   // the tool not installed
    }
}
