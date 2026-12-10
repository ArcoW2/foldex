using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Microsoft.Win32;

namespace Foldex.Shell;

/// <summary>Archives as folders (docs/plans/45-PLAN-archives-as-folders.md): with the setting archivesAsFolders on, an
/// archive is a virtual folder in every pane and tree. An archive is a file of an archive type (Types); Windows' shell
/// reads the types it has a folder handler for (3.2), the second reader the others (3.9). A path at or under an archive
/// is listed past the folder cache (3.4).</summary>
static class Archives
{
    /// <summary>The setting archivesAsFolders (AppHost.ConfigureCache).</summary>
    public static volatile bool On;

    /// <summary>The extensions taken as archives. Other files the shell opens as folders (a library, a saved search) are
    /// no archives; and a document that is a zip inside (docx, jar) stays a file.</summary>
    static readonly HashSet<string> Types = new(StringComparer.OrdinalIgnoreCase)
    {
        ".zip", ".cab", ".rar", ".7z", ".tar", ".gz", ".tgz", ".bz2", ".tbz2", ".xz", ".txz", ".zst", ".lzma", ".z",
        ".lzh", ".lha", ".arj", ".iso", ".wim", ".cpio", ".rpm", ".deb",
    };

    static readonly ConcurrentDictionary<string, string?> shellTypes = new(StringComparer.OrdinalIgnoreCase);

    // Windows' own zip folder: the one archive folder of the shell that takes changes (3.6; looked at: items in a zip
    // can be deleted and dropped into, items in a 7z or tar through ArchiveFolder only copied).
    const string CompressedFolder = "{E88DCCE0-B7B3-11D1-A9F0-00AA0060FA31}";

    /// <summary>Whether Windows' shell opens files of this extension as a folder: the type's ProgID has a CLSID that is
    /// registered as a shell folder (CompressedFolder for zip, CABFolder, ArchiveFolder on Windows 11). Read once per
    /// extension a session.</summary>
    public static bool ShellOpens(string extension) => ShellFolderOf(extension) is not null;

    /// <summary>Whether an archive at or above a location takes changes (copy in, delete) through the shell: only a zip
    /// opened by Windows' own zip folder; any other is read-only (3.6).</summary>
    public static bool Writable(string location) => ArchiveOf(location) is { } archive
        && string.Equals(ShellFolderOf(Path.GetExtension(archive)), CompressedFolder, StringComparison.OrdinalIgnoreCase);

    // The CLSID of the shell folder that opens files of this extension, or null.
    static string? ShellFolderOf(string extension) => shellTypes.GetOrAdd(extension, ext =>
    {
        try
        {
            using var type = Registry.ClassesRoot.OpenSubKey(ext);
            if (type?.GetValue(null) is not string progId || progId.Length == 0) return null;
            using var clsid = Registry.ClassesRoot.OpenSubKey(progId + @"\CLSID");
            if (clsid?.GetValue(null) is not string id || id.Length == 0) return null;
            using var folder = Registry.ClassesRoot.OpenSubKey($@"CLSID\{id}\ShellFolder");
            return folder is null ? null : id;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException) { return null; }
    });

    /// <summary>Whether a file of this extension can be shown as a folder: a reader opens it (3.2).</summary>
    public static bool Opens(string extension) => Types.Contains(extension) && ShellOpens(extension);

    /// <summary>Whether this file is shown as a folder now (the setting on, an archive type that a reader opens).</summary>
    public static bool Is(FileSystemInfo info) => On && info is FileInfo && Opens(info.Extension);

    /// <summary>The archive a location is at or under (`D:\x\a.zip` for `D:\x\a.zip\docs`), or null; null too while
    /// the setting is off. Only parts with an archive's extension are looked at on disk.</summary>
    public static string? ArchiveOf(string location)
    {
        if (!On || !Path.IsPathFullyQualified(location) || location.StartsWith(@"\\?\")) return null;
        var path = location.TrimEnd('\\');
        for (var end = path.Length; end > 0; end = path.LastIndexOf('\\', end - 1))
        {
            var part = path[..end];
            if (Opens(Path.GetExtension(part)) && File.Exists(part)) return part;
            if (end <= 3) break;
        }
        return null;
    }

    /// <summary>Whether a location is at or under an archive whose types the shell reads (or not: the second reader).</summary>
    public static bool ByShell(string archive) => ShellOpens(Path.GetExtension(archive));

    /// <summary>Whether a location is an item inside an archive (not the archive itself).</summary>
    public static bool Inside(string location) =>
        ArchiveOf(location) is { } archive && !archive.Equals(location.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

    // ---------- A file inside an archive previewed (3.7): extracted to a temp folder of this process ----------

    /// <summary>The temp folder of this process's extractions: Temp\foldex-archive\&lt;process id&gt;.</summary>
    static string TempRoot => Path.Combine(Path.GetTempPath(), "foldex-archive", Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));

    const uint FofSilent = 0x4;
    static readonly ConcurrentDictionary<string, string> extractedFor = new();   // a preview pane's extraction now
    static readonly ConcurrentQueue<string> toDelete = new();

    /// <summary>A file inside an archive copied out to a folder of its own under TempRoot, through Windows' own copy
    /// (IFileOperation, as FileOps), on the calling thread (STA); its path, or null when it could not be. Kept as
    /// the pane's extraction: the pane's earlier one is let go. Silent (`owner` zero): an item that wants a password
    /// fails, nothing asked. With `owner` (Extract with password..., 3.8): Windows' own dialogs, owned by that window,
    /// so the shell asks for the password itself.</summary>
    public static string? Extract(string item, string pane, IntPtr owner = default)
    {
        var dir = Path.Combine(TempRoot, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        Release(pane);
        extractedFor[pane] = dir;
        try
        {
            FileOps.Perform("copy", [item], dir, owner, owner == IntPtr.Zero
                ? FofSilent | Native.FofNoConfirmation | Native.FofNoConfirmMkDir | Native.FofNoErrorUi
                : Native.FofNoConfirmation | Native.FofNoConfirmMkDir, null, null);
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
        var file = Path.Combine(dir, Path.GetFileName(item.TrimEnd('\\')));
        return File.Exists(file) ? file : null;
    }

    /// <summary>A preview pane's extraction let go (it shows another file, or none): deleted, now or, while a viewer
    /// still holds it, at the next try.</summary>
    public static void Release(string pane)
    {
        if (extractedFor.TryRemove(pane, out var dir)) toDelete.Enqueue(dir);
        for (var n = toDelete.Count; n > 0 && toDelete.TryDequeue(out var d); n--)
        {
            try { if (Directory.Exists(d)) Directory.Delete(d, true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { toDelete.Enqueue(d); }
        }
    }

    /// <summary>The temp folders of extractions deleted: this process's at its end; at a start, those of processes
    /// that no longer run (one that ended without cleaning up).</summary>
    public static void CleanUp(bool atStart)
    {
        var all = Path.GetDirectoryName(TempRoot)!;
        if (!Directory.Exists(all)) return;
        foreach (var dir in Directory.EnumerateDirectories(all))
        {
            var mine = dir.Equals(TempRoot, StringComparison.OrdinalIgnoreCase);
            if (atStart ? mine || Running(Path.GetFileName(dir)) : !mine) continue;
            try { Directory.Delete(dir, true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        static bool Running(string id)
        {
            if (!int.TryParse(id, out var pid)) return false;
            try { using var p = System.Diagnostics.Process.GetProcessById(pid); return !p.HasExited; }
            catch (ArgumentException) { return false; }
        }
    }

    /// <summary>An archive's entry as a folder: `folder` and `archive` set (its size, date and icon stay the file's);
    /// in a tree an expander without looking inside (`subs`, and `files` when the tree shows files).</summary>
    public static void Mark(JsonObject entry, bool foldersOnly, bool tree)
    {
        entry["folder"] = true;
        entry["archive"] = true;
        if (foldersOnly || tree) entry["subs"] = true;
        if (tree && !foldersOnly) entry["files"] = true;
    }
}
