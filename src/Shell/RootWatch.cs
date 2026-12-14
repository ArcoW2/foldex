namespace Foldex.Shell;

/// <summary>
/// One watch with its subfolders per drive or share root, shared by everything that watches folders (the folder cache,
/// folder sizes). A watch holds its folder open, and Windows will not move a folder (nor delete it to the Recycle Bin,
/// which is a move) while it or any folder under it is held open; a root cannot be moved anyway, so watching from the
/// root holds nothing the user may want to move. A watcher asks for one folder (`subtree` false: changes to its items)
/// or a folder and everything under it (`subtree` true) and is told each change; `lost` when its changes may have gone
/// missing: true when the root's buffer ran over (the watch goes on), false when its folder went (deleted, renamed or
/// moved away) or the root's watch broke (it ended). The watcher's own Dispose stops it.
/// </summary>
static class RootWatch
{
    public sealed class Sub : IDisposable
    {
        internal required Root Root;
        internal required string Folder;   // its key (Key)
        internal required bool Subtree;
        internal required Action<WatcherChangeTypes, string, string?> On;
        internal required Action<bool> Lost;
        /// <summary>For the tests: its changes not told, as a watch that missed them.</summary>
        public bool Deaf;
        public void Dispose() => Root.Remove(this);
    }

    internal sealed class Root(string path, FileSystemWatcher watcher)
    {
        public readonly string Path = path;
        public readonly FileSystemWatcher Watcher = watcher;
        // A drive's own handle registered for its removal (Ejecting): Windows asks before a drive is ejected, and the watch
        // lets go then, so it does not keep the drive from being ejected.
        public Microsoft.Win32.SafeHandles.SafeFileHandle? Device;
        public IntPtr Notify;
        public readonly Dictionary<string, List<Sub>> Exact = new(StringComparer.OrdinalIgnoreCase);
        public readonly SortedSet<string> Keys = new(StringComparer.OrdinalIgnoreCase);
        public readonly List<Sub> Subtrees = [];

        public void Remove(Sub s)
        {
            bool empty;
            lock (gate)
            {
                if (s.Subtree) Subtrees.Remove(s);
                else if (Exact.TryGetValue(s.Folder, out var list) && list.Remove(s) && list.Count == 0)
                {
                    Exact.Remove(s.Folder);
                    Keys.Remove(s.Folder);
                }
                empty = Exact.Count == 0 && Subtrees.Count == 0 && roots.GetValueOrDefault(Path) == this;
                if (empty) roots.Remove(Path);
            }
            if (empty) ThreadPool.QueueUserWorkItem(_ => End(this));   // not from its own event
        }
    }

    // A root's watch ended: the watcher, and its drive's handle and removal registration.
    static void End(Root root)
    {
        root.Watcher.Dispose();
        if (root.Notify != IntPtr.Zero) UnregisterDeviceNotification(root.Notify);
        root.Notify = IntPtr.Zero;
        root.Device?.Dispose();
        root.Device = null;
    }

    // ---------- Ejecting: a drive's removal asked ----------

    const int WM_DEVICECHANGE = 0x0219, DBT_DEVICEQUERYREMOVE = 0x8001, DBT_DEVICEREMOVECOMPLETE = 0x8004, DBT_DEVTYP_HANDLE = 6;

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct DevBroadcastHandle
    {
        public int Size, DeviceType, Reserved;
        public IntPtr Handle, DevNotify;
        public Guid EventGuid;
        public int NameOffset;
        public byte Data;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    static extern IntPtr RegisterDeviceNotification(IntPtr recipient, ref DevBroadcastHandle filter, int flags);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool UnregisterDeviceNotification(IntPtr handle);

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string name, uint access, FileShare share, IntPtr security,
        FileMode mode, uint flags, IntPtr template);

    // The window Windows tells of drives being removed: a message-only window on the thread that made it (Start, the
    // window's thread).
    sealed class DeviceWindow : System.Windows.Forms.NativeWindow
    {
        public DeviceWindow() => CreateHandle(new System.Windows.Forms.CreateParams { Parent = new IntPtr(-3) });   // HWND_MESSAGE

        protected override void WndProc(ref System.Windows.Forms.Message m)
        {
            if (m.Msg == WM_DEVICECHANGE && (m.WParam == DBT_DEVICEQUERYREMOVE || m.WParam == DBT_DEVICEREMOVECOMPLETE) && m.LParam != IntPtr.Zero)
            {
                var b = System.Runtime.InteropServices.Marshal.PtrToStructure<DevBroadcastHandle>(m.LParam);
                if (b.DeviceType == DBT_DEVTYP_HANDLE)
                {
                    Root? root;
                    lock (gate) root = roots.Values.FirstOrDefault(r => r.Notify == b.DevNotify);
                    if (root is not null)
                    {
                        // Not watched again for a while: the panes showing it read it again when told, which would watch it again.
                        lock (gate) ejecting[root.Path] = DateTime.UtcNow.AddSeconds(10);
                        Broke(root, false, now: true);   // let go before answering, so the drive can go
                    }
                }
                m.Result = new IntPtr(1);
                return;
            }
            base.WndProc(ref m);
        }
    }

    static DeviceWindow? deviceWindow;
    static readonly Dictionary<string, DateTime> ejecting = new(StringComparer.OrdinalIgnoreCase);   // root -> not watched until

    /// <summary>Made on the windows' thread at the start: drives being ejected are told there.</summary>
    public static void Start() => deviceWindow ??= new DeviceWindow();

    // A local drive's root opened (not to read: only to be told of its removal) and registered with the device window.
    static void Register(Root root)
    {
        if (deviceWindow is not { } window || root.Path.StartsWith(@"\\")) return;
        const uint FILE_FLAG_BACKUP_SEMANTICS = 0x02000000;
        var handle = CreateFile(root.Path.Length == 2 ? root.Path + "\\" : root.Path, 0, FileShare.ReadWrite | FileShare.Delete,
            IntPtr.Zero, FileMode.Open, FILE_FLAG_BACKUP_SEMANTICS, IntPtr.Zero);
        if (handle.IsInvalid) { handle.Dispose(); return; }
        var filter = new DevBroadcastHandle
        {
            Size = System.Runtime.InteropServices.Marshal.SizeOf<DevBroadcastHandle>(), DeviceType = DBT_DEVTYP_HANDLE,
            Handle = handle.DangerousGetHandle(),
        };
        var notify = RegisterDeviceNotification(window.Handle, ref filter, 0);
        if (notify == IntPtr.Zero) { handle.Dispose(); return; }
        root.Device = handle;
        root.Notify = notify;
    }

    static readonly object gate = new();
    static readonly Dictionary<string, Root> roots = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>A folder's key: its path without a trailing backslash, a drive's root with it.</summary>
    public static string Key(string path) => path.Length > 3 ? path.TrimEnd('\\') : path;

    static bool Under(string path, string top) => path.Equals(top, StringComparison.OrdinalIgnoreCase)
        || path.StartsWith(top.EndsWith('\\') ? top : top + "\\", StringComparison.OrdinalIgnoreCase);

    /// <summary>A folder watched from its root; null when its root cannot be watched (some shares, no access).</summary>
    public static Sub? Watch(string folder, bool subtree, Action<WatcherChangeTypes, string, string?> on, Action<bool> lost)
    {
        var top = System.IO.Path.GetPathRoot(folder);
        if (string.IsNullOrEmpty(top)) return null;
        top = Key(top.Length == 2 && top[1] == ':' ? top + "\\" : top);
        Root? root;
        lock (gate)
        {
            if (ejecting.TryGetValue(top, out var until))
            {
                if (DateTime.UtcNow < until) return null;
                ejecting.Remove(top);
            }
            roots.TryGetValue(top, out root);
        }
        if (root is null)
        {
            if (Start(top) is not { } made) return null;
            lock (gate)
            {
                if (roots.TryGetValue(top, out root)) ThreadPool.QueueUserWorkItem(_ => End(made));   // another made one meanwhile
                else roots[top] = root = made;
            }
        }
        var sub = new Sub { Root = root, Folder = Key(folder), Subtree = subtree, On = on, Lost = lost };
        lock (gate)
        {
            if (subtree) root.Subtrees.Add(sub);
            else
            {
                if (!root.Exact.TryGetValue(sub.Folder, out var list)) root.Exact[sub.Folder] = list = [];
                list.Add(sub);
                root.Keys.Add(sub.Folder);
            }
        }
        return sub;
    }

    static Root? Start(string top)
    {
        try
        {
            var w = new FileSystemWatcher(top.Length == 2 ? top + "\\" : top)
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size
                    | NotifyFilters.Attributes | NotifyFilters.CreationTime,
                InternalBufferSize = 64 * 1024,
            };
            var root = new Root(top, w);
            w.Created += (_, e) => Changed(root, WatcherChangeTypes.Created, e.FullPath, null);
            w.Changed += (_, e) => Changed(root, WatcherChangeTypes.Changed, e.FullPath, null);
            w.Deleted += (_, e) => Changed(root, WatcherChangeTypes.Deleted, e.FullPath, null);
            w.Renamed += (_, e) => Changed(root, WatcherChangeTypes.Renamed, e.FullPath, e.OldFullPath);
            w.Error += (_, e) => Broke(root, e.GetException() is InternalBufferOverflowException);
            w.EnableRaisingEvents = true;
            Register(root);
            return root;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            return null;
        }
    }

    // A change under the root: told to the watchers of the folder it is in and of the folders above it with their
    // subfolders; an item gone or renamed that was a watched folder (or above one): those watchers lost.
    static void Changed(Root root, WatcherChangeTypes kind, string path, string? old)
    {
        var dir = System.IO.Path.GetDirectoryName(path) is { } d ? Key(d) : null;
        List<Sub> told = [], gone = [];
        lock (gate)
        {
            if (dir is not null && root.Exact.TryGetValue(dir, out var exact)) told.AddRange(exact);
            told.AddRange(root.Subtrees.Where(s => Under(path, s.Folder) || old is not null && Under(old, s.Folder)));
            if (kind is WatcherChangeTypes.Deleted or WatcherChangeTypes.Renamed)
                foreach (var p in old is null ? [path] : new[] { path, old })
                {
                    var key = Key(p);
                    if (root.Exact.TryGetValue(key, out var here)) gone.AddRange(here);
                    foreach (var k in root.Keys.GetViewBetween(key + "\\", key + "\\￿"))
                        if (root.Exact.TryGetValue(k, out var below)) gone.AddRange(below);
                    gone.AddRange(root.Subtrees.Where(s => Under(s.Folder, key)));
                }
        }
        foreach (var s in told) if (!s.Deaf && !gone.Contains(s)) s.On(kind, path, old);
        foreach (var s in gone.Distinct()) s.Lost(false);
    }

    // The root's buffer ran over (every watcher may have missed changes; the watch goes on) or its watch broke or its
    // drive is being ejected (it ends, `now` at once for the eject: a watcher asks again when it reads the folder next).
    static void Broke(Root root, bool overflow, bool now = false)
    {
        List<Sub> all;
        lock (gate)
        {
            all = [.. root.Exact.Values.SelectMany(l => l), .. root.Subtrees];
            if (!overflow && roots.GetValueOrDefault(root.Path) == root) roots.Remove(root.Path);
        }
        if (!overflow && now) End(root);
        else if (!overflow) ThreadPool.QueueUserWorkItem(_ => End(root));   // not from its own event
        foreach (var s in all) s.Lost(overflow);
    }
}
