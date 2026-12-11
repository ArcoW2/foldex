using System.Runtime.InteropServices;

namespace Foldex.Shell;

/// <summary>
/// The kind of a reparse point (docs/plans/executed/46-PLAN-colouring-sets.md 3.13): Windows marks symbolic links, junctions and
/// the placeholders of cloud folders (OneDrive, Synology Drive: the cloud files API) alike with the reparse attribute;
/// the tag in the item's find data tells them apart. Read only for an item that has the attribute: one call per such
/// item, not per file. Each kind its own letter in the Attributes column: L symbolic link, J junction, W cloud file,
/// X another reparse point.
/// </summary>
public static class Reparse
{
    const uint TagSymlink = 0xA000000C, TagMountPoint = 0xA0000003, TagCloud = 0x9000001A;

    /// <summary>The letter of the item's kind, or "" when it is no reparse point.</summary>
    public static string Letter(FileSystemInfo info)
    {
        if ((info.Attributes & FileAttributes.ReparsePoint) == 0) return "";
        var tag = Tag(info.FullName);
        return tag == TagSymlink ? "L" : tag == TagMountPoint ? "J" : (tag & 0xFFFF0FFF) == TagCloud ? "W" : "X";
    }

    /// <summary>Whether the item is a link a user made (a symbolic link or a junction), not a cloud file.</summary>
    public static bool IsLink(FileSystemInfo info) => Letter(info) is "L" or "J";

    /// <summary>A file's number of names (1, or more for a hard-linked file); null for a folder or what cannot be
    /// opened. One open per file: only when asked (ShellProps.HardLinks).</summary>
    public static uint? Names(string path)
    {
        if (Directory.Exists(path)) return null;
        using var h = CreateFileW(path, 0, 7, 0, 3, 0x02000000, 0);   // no access, share all, open existing, backup semantics
        if (h.IsInvalid || !GetFileInformationByHandle(h, out var info)) return null;
        return info.nNumberOfLinks;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct FileInformation
    {
        public uint dwFileAttributes, ftCreationLow, ftCreationHigh, ftAccessLow, ftAccessHigh, ftWriteLow, ftWriteHigh;
        public uint dwVolumeSerialNumber, nFileSizeHigh, nFileSizeLow, nNumberOfLinks, nFileIndexHigh, nFileIndexLow;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetFileInformationByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle h, out FileInformation info);

    static uint Tag(string path)
    {
        var h = FindFirstFileW(path.Length >= 260 && !path.StartsWith(@"\\?\", StringComparison.Ordinal)
            ? (path.StartsWith(@"\\", StringComparison.Ordinal) ? @"\\?\UNC\" + path[2..] : @"\\?\" + path) : path, out var data);
        if (h == -1) return 0;
        FindClose(h);
        return data.dwReserved0;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct FindData
    {
        public uint dwFileAttributes;
        public uint ftCreationLow, ftCreationHigh, ftAccessLow, ftAccessHigh, ftWriteLow, ftWriteHigh;   // FILETIMEs, 4-byte aligned
        public uint nFileSizeHigh, nFileSizeLow, dwReserved0, dwReserved1;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string cFileName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string cAlternateFileName;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern nint FindFirstFileW(string name, out FindData data);

    [DllImport("kernel32.dll")]
    static extern bool FindClose(nint h);
}
