namespace Foldex.Shell;

/// <summary>
/// The git index of the working copies the windows show folders of, watched (docs/plans/executed/58-PLAN-source-control-after-git.md
/// 3.2): a commit, stage, checkout or reset rewrites it without changing the folders shown, and their Source control
/// letters are then asked again (AppHost). One watcher per git folder, while a window shows a folder for it. Local
/// drives only. On the UI thread, but for finding the git folders, which looks at the disk.
/// </summary>
sealed class ScmWatch(Action<IReadOnlyList<(string Folder, List<object> Windows)>> changed) : IDisposable
{
    // Per window: the folders it shows, each with the git folders its letters depend on (null: still being found).
    readonly Dictionary<object, Dictionary<string, string[]?>> windows = [];
    readonly Dictionary<string, FileSystemWatcher> watchers = new(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> pending = new(StringComparer.OrdinalIgnoreCase);
    readonly SynchronizationContext ui = SynchronizationContext.Current ?? new SynchronizationContext();
    System.Windows.Forms.Timer? quiet;

    /// <summary>The folders a window shows now (replacing what it showed before).</summary>
    public void Set(object window, IEnumerable<string> shown)
    {
        var wanted = shown.Where(IsLocalFolder).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!windows.TryGetValue(window, out var folders)) windows[window] = folders = new(StringComparer.OrdinalIgnoreCase);
        foreach (var folder in folders.Keys.Where(f => !wanted.Contains(f)).ToList()) folders.Remove(folder);
        var added = wanted.Where(f => !folders.ContainsKey(f)).ToList();
        foreach (var folder in added) folders[folder] = null;
        if (wanted.Count == 0) windows.Remove(window);
        Update();
        if (added.Count == 0) return;
        Task.Run(() =>
        {
            var found = added.Select(f => (f, SourceControl.GitFoldersFor(f).ToArray())).ToList();
            ui.Post(_ =>
            {
                if (!windows.TryGetValue(window, out var now)) return;
                foreach (var (folder, gits) in found)
                    if (now.TryGetValue(folder, out var had) && had is null) now[folder] = gits;
                Update();
            }, null);
        });
    }

    /// <summary>A window gone: its folders no longer watched for it.</summary>
    public void Forget(object window) => Set(window, []);

    static bool IsLocalFolder(string path) => path.Length >= 3 && path[1] == ':' && path[2] == '\\' && !NetworkGuard.IsNetwork(path);

    // A watcher for every git folder some window's folder depends on; the others dropped.
    void Update()
    {
        var needed = windows.Values.SelectMany(f => f.Values).OfType<string[]>().SelectMany(g => g).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var git in watchers.Keys.Where(g => !needed.Contains(g)).ToList())
        {
            watchers[git].Dispose();
            watchers.Remove(git);
        }
        foreach (var git in needed.Where(g => !watchers.ContainsKey(g)))
            if (Start(git) is { } watcher) watchers[git] = watcher;
    }

    FileSystemWatcher? Start(string git)
    {
        try
        {
            // Git writes the index as index.lock renamed to index; a change of the file itself counts as well.
            var watcher = new FileSystemWatcher(git) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite };
            FileSystemEventHandler on = (_, e) => { if (IsIndex(e.Name)) Changed(git); };
            watcher.Changed += on;
            watcher.Created += on;
            watcher.Renamed += (_, e) => { if (IsIndex(e.Name)) Changed(git); };
            watcher.Error += (_, _) => Changed(git);   // its buffer ran over: ask again to be sure
            watcher.EnableRaisingEvents = true;
            return watcher;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            return null;   // a git folder that cannot be watched: its letters stay as they are asked (plan 50)
        }
    }

    static bool IsIndex(string? name) => string.Equals(name, "index", StringComparison.OrdinalIgnoreCase);

    // From the watcher's thread: noted, and told once the index has been quiet for 300 ms (a commit writes it more than once).
    void Changed(string git) => ui.Post(_ =>
    {
        pending.Add(git);
        quiet ??= MakeTimer();
        quiet.Stop();
        quiet.Start();
    }, null);

    System.Windows.Forms.Timer MakeTimer()
    {
        var timer = new System.Windows.Forms.Timer { Interval = 300 };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            var told = new Dictionary<string, List<object>>(StringComparer.OrdinalIgnoreCase);
            foreach (var (window, folders) in windows)
                foreach (var (folder, gits) in folders)
                    if (gits?.Any(pending.Contains) == true)
                    {
                        if (!told.TryGetValue(folder, out var list)) told[folder] = list = [];
                        list.Add(window);
                    }
            pending.Clear();
            if (told.Count > 0) changed([.. told.Select(t => (t.Key, t.Value))]);
        };
        return timer;
    }

    public void Dispose()
    {
        foreach (var w in watchers.Values) w.Dispose();
        watchers.Clear();
        quiet?.Dispose();
    }
}
