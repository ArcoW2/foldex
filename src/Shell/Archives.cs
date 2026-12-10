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

    static readonly ConcurrentDictionary<string, bool> shellTypes = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether Windows' shell opens files of this extension as a folder: the type's ProgID has a CLSID that is
    /// registered as a shell folder (CompressedFolder for zip, CABFolder, ArchiveFolder on Windows 11). Read once per
    /// extension a session.</summary>
    public static bool ShellOpens(string extension) => shellTypes.GetOrAdd(extension, ext =>
    {
        try
        {
            using var type = Registry.ClassesRoot.OpenSubKey(ext);
            if (type?.GetValue(null) is not string progId || progId.Length == 0) return false;
            using var clsid = Registry.ClassesRoot.OpenSubKey(progId + @"\CLSID");
            if (clsid?.GetValue(null) is not string id || id.Length == 0) return false;
            using var folder = Registry.ClassesRoot.OpenSubKey($@"CLSID\{id}\ShellFolder");
            return folder is not null;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException) { return false; }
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
