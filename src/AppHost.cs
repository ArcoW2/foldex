using System.IO.Pipes;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Web.WebView2.Core;

namespace Foldex;

/// <summary>
/// The one Foldex process: its windows, the pipe later launches hand their arguments over, the browser environment all
/// windows share, the projects with every window's session (State\projects.json, docs/plans/executed/15-PLAN-projects.md) and
/// what Foldex remembers by itself besides (State\state.json).
/// </summary>
sealed class AppHost : ApplicationContext
{
    // FOLDEX_DATA points a test run somewhere else, away from the real state. The top folder holds Default's data and
    // the list of profiles (docs/plans/executed/41-PLAN-profiles.md 3.1).
    public static readonly string TopDir = DataFolder.Resolve(System.Environment.GetEnvironmentVariable("FOLDEX_DATA"),
        System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData));
    /// <summary>This process's profile: FOLDEX_PROFILE, which Program sets from --profile before anything reads it (and
    /// the helpers this process starts inherit); none: Default.</summary>
    public static readonly int Profile = int.TryParse(System.Environment.GetEnvironmentVariable(ProfileVariable), out var n) ? n : ProfileStore.Default;
    public const string ProfileVariable = "FOLDEX_PROFILE";
    public static readonly string DataDir = DataFolder.ProfileDir(TopDir, Profile);
    public static string ProfilesPath => DataFolder.ProfilesPath(TopDir);
    static string StatePath => DataFolder.StatePath(DataDir, "state.json");

    public const string DefaultsFolder = "defaults";

#if DEBUG
    static readonly string? ProjectDefaults = FindProjectFolder(AppContext.BaseDirectory, DefaultsFolder);
#else
    static readonly string? ProjectDefaults = null;   // readonly, not const: a const null makes every test of it a warning
#endif

    /// <summary>The defaults: next to the exe; a debug build reads the project's own, so an edit needs no build.</summary>
    public static string DefaultsDir => ProjectDefaults ?? Path.Combine(AppContext.BaseDirectory, DefaultsFolder);

    /// <summary>A folder of the project the exe was built from (defaults, web): up from `from` to the folder with
    /// Foldex.csproj, or to the top folder with src\Foldex.csproj (from the tests, which are beside src).</summary>
    internal static string? FindProjectFolder(string from, string folder)
    {
        for (var dir = new DirectoryInfo(from); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Foldex.csproj"))) return Path.Combine(dir.FullName, folder);
            if (File.Exists(Path.Combine(dir.FullName, "src", "Foldex.csproj"))) return Path.Combine(dir.FullName, "src", folder);
        }
        return null;
    }

    /// <summary>The version (1.0.commits, Foldex.csproj) and the short commit hash, when built from git.</summary>
    public static (string Version, string? Commit) Version()
    {
        var asm = typeof(AppHost).Assembly;
        var version = asm.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "0.0.0";
        var commit = asm.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "Commit")?.Value;
        return (version, commit);
    }

    /// <summary>What Foldex remembers by itself: the place of the window closed last (for a window without one of its
    /// own). Layout: the last closed window's panes and docks from before projects
    /// (plan 12 3.4), read once to become project 1 (plan 15 3.8).</summary>
    public sealed class AppState
    {
        public JsonObject? Layout { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public bool Maximized { get; set; }
    }

    static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    public AppState? State { get; private set; } = ReadState();

    static AppState? ReadState()
    {
        try { return File.Exists(StatePath) ? JsonSerializer.Deserialize<AppState>(File.ReadAllText(StatePath)) : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    public void SaveState(AppState state)
    {
        State = state;
        try
        {
            Directory.CreateDirectory(DataFolder.StateDir(DataDir));
            File.WriteAllText(StatePath, JsonSerializer.Serialize(state, Indented));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    readonly List<MainForm> windows = [];   // opening order
    readonly List<MainForm> recent = [];    // most recently active first
    Task<CoreWebView2Environment>? environment;

    public IReadOnlyList<MainForm> Windows => windows;

    /// <summary>Shell work off the UI thread (listing, icons).</summary>
    public Shell.StaWorker ShellWork { get; } = new("shell");

    // One read per folder (docs/plans/executed/24-PLAN-folder-cache.md): the folder cache for every window, the folders you use
    // (for read-ahead), read-ahead itself; Windows' low-memory notice checked now and then.
    public Shell.FolderCache Cache { get; }
    /// <summary>The panes' filters worked out in the background, their results kept in the cache (plan 36).</summary>
    public Shell.FilterJobs Filters { get; }
    /// <summary>Network and its machines, known at once and listed again in the background (Shell/PlaceCache.cs).</summary>
    public Shell.PlaceCache Places { get; }
    /// <summary>Folder sizes worked out in the background, kept current while Foldex runs (plan 37).</summary>
    public Shell.FolderSizes Sizes { get; }
    public Shell.FolderUse Use { get; } = new(DataFolder.StatePath(DataDir, Shell.FolderUse.Name));
    Shell.ReadAhead? readAhead;
    readonly System.Windows.Forms.Timer cacheTimer = new() { Interval = 5000 };
    readonly IntPtr lowMemory = CreateMemoryResourceNotification(0);   // LowMemoryResourceNotification

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern IntPtr CreateMemoryResourceNotification(int type);

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern bool QueryMemoryResourceNotification(IntPtr handle, out bool state);

    /// <summary>The cache's budget and whether shares are cached, as the settings say now.</summary>
    void ConfigureCache()
    {
        var values = SettingsFile.Load(DataDir)["values"];
        var mb = Math.Clamp(values?["folderCacheMB"]?.GetValue<double>() ?? 256, 16, 4096);
        // In the background (docs/plans/executed/49-PLAN-background-and-tray.md 3.1, 3.2, 3.5): kept running, started with Windows,
        // and without a window a budget of its own, no larger than the normal one.
        StartWithWindows = values?["startWithWindows"]?.GetValue<bool>() == true;
        KeepRunning = StartWithWindows || values?["keepRunning"]?.GetValue<bool>() == true;
        var background = Math.Clamp(values?["backgroundCacheMB"]?.GetValue<double>() ?? 64, 16, mb);
        Cache.BudgetBytes = (long)((windows.Count == 0 && KeepRunning ? background : mb) * 1024 * 1024);
        // Read ahead goes on without a window too, within that budget: started with Windows it starts at once.
        if (windows.Count == 0 && KeepRunning) StartReadAhead();
        KeepWindowReady = KeepRunning && values?["keepWindowReady"]?.GetValue<bool>() == true;
        if (KeepWindowReady) MakeReadySoon();
        else DropReady();
        if (Profile == ProfileStore.Default) Startup.Sync(StartWithWindows);
        Cache.CacheNetwork = values?["cacheNetwork"]?.GetValue<bool>() != false;
        Shell.Archives.On = values?["archivesAsFolders"]?.GetValue<bool>() == true;
        Diagnostics.On = Diagnostics.Available && values?["investigateProblems"]?.GetValue<bool>() != false;   // plan 47 3.9
        Diagnostics.Configured();
        Cache.Trim(false);
        helperMinutes = (int)Math.Clamp(values?["helperMinutes"]?.GetValue<double>() ?? 5, 0, 120);
    }

    int helperMinutes = 5;

    /// <summary>The settings keepRunning and startWithWindows (which implies it): the last window closed, the process stays
    /// (plan 49 3.1, 3.2).</summary>
    public bool KeepRunning { get; private set; }
    public bool StartWithWindows { get; private set; }

    /// <summary>The elevated helper as every window uses it (docs/plans/executed/31-PLAN-elevated-helper-tasks.md 3.3): one UAC
    /// start, kept for the minutes of the setting helperMinutes after its last operation; every window is told whether
    /// it runs (`helper`: the shield on the ribbon).</summary>
    public ElevatedHelper.Session Elevated => elevated ??= new ElevatedHelper.Session(() => helperMinutes, running =>
    {
        foreach (var w in windows.ToList())
            if (w.IsHandleCreated) w.BeginInvoke(() => w.Tell(new JsonObject { ["event"] = "helper", ["running"] = running }));
    });
    ElevatedHelper.Session? elevated;

    /// <summary>The lister plugins and their helper process, for every window (docs/plans/executed/33-PLAN-preview-plugins.md 3.2).</summary>
    public Shell.Listers Listers => listers ??= new Shell.Listers(DataDir);
    Shell.Listers? listers;

    /// <summary>What the cache holds now (the settings window shows it by its slider).</summary>
    public JsonObject CacheInfo()
    {
        var (bytes, count) = Cache.Info();
        return new JsonObject { ["event"] = "cacheInfo", ["bytes"] = bytes + Sizes.Bytes, ["folders"] = count, ["readAhead"] = readAhead?.Done ?? 0, ["reads"] = Cache.Reads };
    }

    /// <summary>The file operations of every window; each window is told of every change.</summary>
    public Shell.FileOps FileOps { get; }

    public AppHost()
    {
        Shell.RootWatch.Start();   // drives being ejected told on this thread, so the watches let go of them
        FileOps = new Shell.FileOps(op =>
        {
            foreach (var w in windows) w.Tell(new JsonObject { ["event"] = "fileOp", ["op"] = op.ToJson() });
        });
        FileOps.Helper = r => Elevated.Ask(r);
        // A self check of the host failed (plan 47 3.4): every window writes a snapshot (its page throttles them).
        // Told from the thread that found it: each window on its own thread.
        Diagnostics.CheckFailed = what =>
        {
            foreach (var w in windows.ToArray())
                if (w.IsHandleCreated) w.BeginInvoke(() => w.Tell(new JsonObject { ["event"] = "diagCheck", ["what"] = what }));
        };
        // A cached folder changed: every window showing it asks for the items that changed (names), or reads it again
        // whole (no names).
        // A cached folder or place changed: every window showing it asks for the items that changed (ids), or reads it
        // again whole (no ids).
        void Changed(string folder, IEnumerable<string>? ids)
        {
            var list = ids?.ToList();
            foreach (var w in windows.ToList())
                if (w.IsHandleCreated) w.BeginInvoke(() => w.Tell(new JsonObject
                {
                    ["event"] = "folderChanged", ["folder"] = folder, ["ids"] = list is null ? null : new JsonArray([.. list.Select(n => JsonValue.Create(n))]),
                }));
        }
        Cache = new Shell.FolderCache((folder, names) => Changed(folder, names?.Select(n => Path.Combine(folder, n))));
        Filters = new Shell.FilterJobs(Cache)
        {
            // Every window's trees ask again for the folders whose filter answers went (plan 36 3.7).
            Stale = chain =>
            {
                foreach (var w in windows.ToList())
                    if (w.IsHandleCreated) w.BeginInvoke(() => w.Tell(new JsonObject
                    {
                        ["event"] = "filterStale", ["folders"] = new JsonArray([.. chain.Select(n => JsonValue.Create(n))]),
                    }));
            },
        };
        Places = new Shell.PlaceCache((place, ids) => Changed(place, ids));
        // Sizes known or gone: every window (its panes' pages too) shows them where the folder is.
        Sizes = new Shell.FolderSizes(Cache, told =>
        {
            told["event"] = "folderSizes";
            foreach (var w in windows.ToList())
                if (w.IsHandleCreated) w.BeginInvoke(() => w.Tell((JsonObject)told.DeepClone()));
        });
        ConfigureCache();
        // Now and then: the folder use written, and Windows asked whether memory is short (then the cache lets go of
        // every folder no window shows).
        cacheTimer.Tick += (_, _) =>
        {
            Use.Save();
            if (lowMemory != IntPtr.Zero && QueryMemoryResourceNotification(lowMemory, out var low) && low)
            {
                Cache.Trim(true);
                DropReady();   // the window kept ready goes too; made again at the next start of a window (plan 49 3.5)
            }
            var cacheInfo = CacheInfo();   // for a Settings pane (its folder cache row)
            foreach (var w in windows) w.Tell((JsonObject)cacheInfo.DeepClone());
        };
        cacheTimer.Start();
        // The status line's disk icon: shown while the cache reads from disk or a share (a short read for one tick at
        // least); a window is told only when that changes.
        diskTimer.Tick += (_, _) =>
        {
            var on = Cache.TakeReading();
            if (on == diskReading) return;
            diskReading = on;
            foreach (var w in windows) w.Tell(new JsonObject { ["event"] = "diskReading", ["on"] = on });
        };
        diskTimer.Start();
    }

    readonly System.Windows.Forms.Timer diskTimer = new() { Interval = 150 };
    bool diskReading;

    /// <summary>Read-ahead starts once the first window has shown its folders.</summary>
    public void StartReadAhead()
    {
        if (readAhead is not null) return;
        readAhead = new Shell.ReadAhead(Cache, Use, Filters);
        readAhead.Start();
    }

    /// <summary>The browser environment every window shares: its own data folder in State\ (so its processes are
    /// Foldex's own, not shared with other apps' WebView2), no other process allowed in (docs/plans/02, 3.5).</summary>
    public Task<CoreWebView2Environment> WebEnvironment()
    {
        // The page is answered locally, but without this rule the browser first waits for a real DNS lookup of the
        // made-up name to fail, on every start (as LexPen).
        var options = new CoreWebView2EnvironmentOptions($"--host-resolver-rules=\"MAP {WebFiles.Host} 127.0.0.1, MAP {WebFiles.PaneHost} 127.0.0.1\"")
        {
            ExclusiveUserDataFolderAccess = true,
        };
        if (environment is null) Diagnostics.Startup("browser.environment");
        return environment ??= CoreWebView2Environment.CreateAsync(null, DataFolder.StateDir(DataDir), options);
    }

    /// <summary>The browser process of `failed` has gone: the next window or page starts a new environment.</summary>
    public async Task DropEnvironment(CoreWebView2Environment failed)
    {
        if (environment is { } current && await current == failed) environment = null;
    }

    // ---------- Launch (plan 15 3.4, 3.5) ----------

    bool restored;

    /// <summary>Paths from the command line or a later launch. The first launch opens the windows that were open first
    /// (Windows closing Foldex, a crash), each on its own virtual desktop; then Route.</summary>
    public void Launch(IReadOnlyList<string> paths, bool shift)
    {
        if (!restored)
        {
            restored = true;
            // Default removes the folders of the profiles deleted (plan 41 3.6), once their processes have ended.
            if (Profile == ProfileStore.Default) _ = ProfileProcesses.RemoveDeleted(TopDir);
            foreach (var (_, entry) in projects.StartWindows()) Open([], entry.Key, toDesktop: true);
            SaveProjects();
            // Only once they are on their own desktops does "a window on this desktop" mean anything.
            if (windows.Count > 0)
            {
                RouteWhenSettled(paths, shift);
                return;
            }
        }
        Route(paths, shift);
    }

    async void RouteWhenSettled(IReadOnlyList<string> paths, bool shift)
    {
        await Task.WhenAny(Task.WhenAll(windows.Select(w => w.Settled.Task)), Task.Delay(5000));
        Route(paths, shift);
    }

    // To the window used last on this desktop; with none here (or Shift) a new window, which on a desktop whose last
    // window was closed by hand becomes that project's (WindowShown).
    void Route(IReadOnlyList<string> paths, bool shift)
    {
        if (!shift && recent.FirstOrDefault(w => !w.IsDisposed && VirtualDesktop.OnCurrentDesktop(w.Handle)) is { } target)
        {
            target.Show(paths);
            BringToFront(target);
            return;
        }
        BringToFront(Open(paths, reopenHere: !shift));
    }

    public static void BringToFront(Form w)
    {
        if (w.WindowState == FormWindowState.Minimized) w.WindowState = FormWindowState.Normal;
        w.Activate();
        SetForegroundWindow(w.Handle);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr hwnd);

    /// <summary>What the pages need to look and behave as set: { settings, themes } (SettingsFile, ThemeFile).</summary>
    public static JsonObject Look() => new() { ["settings"] = SettingsFile.Load(DataDir), ["themes"] = ThemeFile.Load(DataDir) };

    /// <summary>One setting into your settings.json; every window, the settings window too, gets the new settings.
    /// Throws (ArgumentException, IOException, ...) when it cannot be written.</summary>
    public void SetSetting(string name, JsonNode? value)
    {
        SettingsFile.Write(DataDir, name, value);
        Broadcast();
        // A setting of every profile (plan 49 3.2): the other profiles running follow it.
        if (SettingsFile.Shared.Contains(name))
            foreach (var p in ProfileStore.Load(ProfilesPath).Listed.Where(p => p.Number != Profile && ProfileProcesses.Running(p.Number)))
                ProfileProcesses.Send(p.Number, new JsonObject { ["op"] = "settings" });
    }

    /// <summary>Your bars.json written from a window's bars (docs/plans/executed/10-PLAN-bars.md 3.3), or removed (null: the
    /// shipped bars again); every window draws them again.</summary>
    public void SaveBars(JsonNode? bars)
    {
        if (bars is null) File.Delete(Path.Combine(DataDir, BarsFile.Name));
        else BarsFile.Save(DataDir, bars);
        var message = new JsonObject { ["event"] = "bars", ["bars"] = BarsFile.Load(DataDir, Path.Combine(DefaultsDir, BarsFile.Name)) };
        foreach (var w in windows) w.Tell((JsonObject)message.DeepClone());
    }

    /// <summary>Your ribbon.json written from a window's ribbon (its change mode, Customize; plan 19 3.5), or removed
    /// (null: the shipped ribbon again); every window gets the ribbon again.</summary>
    public void SaveRibbon(JsonNode? ribbon)
    {
        if (ribbon is null) RibbonFile.Reset(DataDir);
        else RibbonFile.Save(DataDir, ribbon);
        var message = new JsonObject { ["event"] = "ribbon", ["ribbon"] = RibbonFile.Load(DataDir, Path.Combine(DefaultsDir, RibbonFile.Name)) };
        foreach (var w in windows) w.Tell((JsonObject)message.DeepClone());
    }

    /// <summary>The Find dialog's searches.json written (docs/plans/executed/06-PLAN-search-and-scrap.md 3.3); every window gets it
    /// again.</summary>
    public void SaveSearches(JsonNode searches)
    {
        var message = new JsonObject { ["event"] = "searches", ["searches"] = SearchesFile.Save(DataDir, searches) };
        foreach (var w in windows) w.Tell((JsonObject)message.DeepClone());
    }

    /// <summary>The kept filter sets' filters.json written (docs/plans/executed/32-PLAN-filter-sets.md 3.4); every window
    /// gets them again.</summary>
    public void SaveFilters(JsonNode filters)
    {
        var message = new JsonObject { ["event"] = "filters", ["filters"] = FiltersFile.Save(DataDir, filters) };
        foreach (var w in windows) w.Tell((JsonObject)message.DeepClone());
    }

    /// <summary>The colouring sets' colouring.json written (docs/plans/executed/46-PLAN-colouring-sets.md 3.1); every window gets
    /// them again.</summary>
    public void SaveColouring(JsonNode colouring)
    {
        var message = new JsonObject { ["event"] = "colouring", ["colouring"] = ColouringFile.Save(DataDir, colouring, Path.Combine(DefaultsDir, ColouringFile.Name)) };
        foreach (var w in windows) w.Tell((JsonObject)message.DeepClone());
    }

    public static JsonObject Colouring() => ColouringFile.Load(DataDir, Path.Combine(DefaultsDir, ColouringFile.Name));

    /// <summary>The macros' macros\macros.json written (docs/plans/executed/34-PLAN-macros.md 3.5); every window gets them again.</summary>
    public void SaveMacros(JsonNode? macros)
    {
        var message = new JsonObject { ["event"] = "macros", ["macros"] = MacrosFile.Save(DataDir, macros) };
        foreach (var w in windows) w.Tell((JsonObject)message.DeepClone());
    }

    /// <summary>The Rename dialog's renames.json written (docs/plans/executed/21-PLAN-multi-rename.md 3.3); every window gets it
    /// again.</summary>
    public void SaveRenames(JsonNode renames)
    {
        var message = new JsonObject { ["event"] = "renames", ["renames"] = RenamesFile.Save(DataDir, renames) };
        foreach (var w in windows) w.Tell((JsonObject)message.DeepClone());
    }

    // The bookmarks, quick access among them (docs/plans/executed/26-PLAN-bookmarks.md 3.1), kept here for every window. Without
    // bookmarks.json yet: plan 23's two lists taken over, or else Explorer's pinned folders (read once, on an STA thread).
    List<Bookmark> bookmarks = Bookmarks.Load(DataDir) ?? StartBookmarks();

    static List<Bookmark> StartBookmarks()
    {
        var list = Bookmarks.Start(DataDir, () => Shell.StaWorker.Once("quickAccess", Bookmarks.ExplorerPinned).GetAwaiter().GetResult());
        try { return Bookmarks.Save(DataDir, list); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return list; }
    }

    public IReadOnlyList<Bookmark> BookmarkList => bookmarks;

    /// <summary>The list, for the pages ("bookmarks" in hello and after every change), with the paths of the known
    /// folders in it (shell:Personal: where Documents is now), for their names.</summary>
    public JsonObject BookmarksJson()
    {
        var paths = new JsonObject();
        foreach (var f in Bookmarks.All(bookmarks).Where(b => !b.IsGroup).Select(b => b.Location).Where(f => f.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)).Distinct())
            paths[f] = Bookmarks.Resolve(f);
        return new()
        {
            ["bookmarks"] = new JsonArray(bookmarks.Select(b => (JsonNode)b.ToJson()).ToArray()),
            ["paths"] = paths,
        };
    }

    /// <summary>The list set (in your order), written, and every window told.</summary>
    public void SetBookmarks(IEnumerable<Bookmark> list)
    {
        bookmarks = Bookmarks.Save(DataDir, list);
        var message = BookmarksJson();
        message["event"] = "bookmarks";
        foreach (var w in windows) w.Tell((JsonObject)message.DeepClone());
    }

    public void AddBookmark(string location, bool item, bool quickAccess) => SetBookmarks(Bookmarks.Add(bookmarks, location, item, quickAccess));

    /// <summary>Put into the Quick access area at `at` (counted among its top-level entries, or in the quick access
    /// folder `group`).</summary>
    public void AddToQuickAccess(string location, bool item, int at, string? group = null) =>
        SetBookmarks(Bookmarks.ToQuickAccess(bookmarks, location, item, at, group));

    /// <summary>One entry taken off, by its id, at any depth.</summary>
    public void RemoveBookmark(string id) => SetBookmarks(Bookmarks.Without(bookmarks, id));

    /// <summary>Every entry of a location on one tab taken off (Windows' menu: Remove from quick access, or bookmarks).</summary>
    public void RemoveBookmarks(string location, bool quickAccess) => SetBookmarks(Bookmarks.RemoveFrom(bookmarks, location, quickAccess));

    /// <summary>This run of Foldex: a page that finds another run in its saved layout knows Foldex started again since,
    /// so its scraps go (docs/plans/executed/06-PLAN-search-and-scrap.md 3.2).</summary>
    public static readonly string RunId = Guid.NewGuid().ToString("N");

    /// <summary>The column sets and the folders' choices (docs/plans/executed/11-PLAN-columns.md 3.3), shipped and yours.</summary>
    public static JsonObject ColumnSets() => ColumnSetsFile.Load(DataDir, Path.Combine(DefaultsDir, ColumnSetsFile.SetsName));

    /// <summary>Your column sets, their order and/or the folders' choices written; every window gets them again.</summary>
    public void SaveColumns(JsonNode? mine, JsonNode? folders, JsonNode? order = null)
    {
        if (mine is not null || order is not null) ColumnSetsFile.SaveSets(DataDir, mine, order);
        if (folders is not null) ColumnSetsFile.SaveFolders(DataDir, folders);
        var message = new JsonObject { ["event"] = "columnSets", ["columnSets"] = ColumnSets() };
        foreach (var w in windows) w.Tell((JsonObject)message.DeepClone());
    }

    /// <summary>Tells every page the settings and themes as they are now.</summary>
    public void Broadcast()
    {
        ConfigureCache();
        var message = Look();
        message["event"] = "settings";
        foreach (var w in windows) w.Tell((JsonObject)message.DeepClone());   // and through each, its Settings and Projects panes
    }

    // Your settings.json or a theme of yours edited by hand (or copied in): every page follows, once the writing rests.
    readonly List<FileSystemWatcher> watchers = [];
    System.Windows.Forms.Timer? settle;

    void Watch()
    {
        if (settle is not null) return;
        settle = new System.Windows.Forms.Timer { Interval = 300 };
        settle.Tick += (_, _) =>
        {
            settle.Stop();
            Broadcast();
        };
        var ui = SynchronizationContext.Current!;
        var themes = Path.Combine(DataDir, ThemeFile.FolderName);
        try { Directory.CreateDirectory(themes); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; }
        foreach (var (folder, filter) in new[] { (DataDir, SettingsFile.Name), (themes, "*.json") })
        {
            var w = new FileSystemWatcher(folder, filter) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite };
            FileSystemEventHandler changed = (_, _) => ui.Post(_ => { settle.Stop(); settle.Start(); }, null);
            w.Changed += changed;
            w.Created += changed;
            w.Deleted += changed;
            w.Renamed += (s, e) => changed(s, e);
            w.EnableRaisingEvents = true;
            watchers.Add(w);
        }
    }

    /// <summary>The folders the windows show, watched (plan 03 3.8); made with the first window, on the UI thread.</summary>
    public Shell.FolderWatch? Folders { get; private set; }
    /// <summary>The git index of the working copies shown, watched (docs/plans/executed/58-PLAN-source-control-after-git.md).</summary>
    public Shell.ScmWatch? Scm { get; private set; }

    /// <summary>
    /// A window. <paramref name="key"/>: the window of a project to open again (its session, place and, with toDesktop,
    /// its desktop); 0: a new window, the one of <paramref name="project"/> or of a new project (plan 15 3.2).
    /// reopenHere: a new window that becomes the project closed last on its desktop, when there is one (WindowShown).
    /// </summary>
    MainForm Open(IReadOnlyList<string> paths, int key = 0, ProjectStore.Project? project = null, bool toDesktop = false, bool reopenHere = false)
    {
        var entry = key != 0 ? projects.WindowOf(key) : null;
        entry ??= projects.AddWindow(project ?? projects.NewProject(""));
        var w = TakeReady(entry.Key, paths) ?? new MainForm(this, entry.Key, paths);
        Diagnostics.Startup("window.made", "window", w.Key);
        (w.ToDesktop, w.ReopenHere) = (toDesktop, reopenHere);
        Place(w, entry);
        Watch();
        Folders ??= new Shell.FolderWatch((folder, shown) =>
        {
            foreach (var window in shown.OfType<MainForm>()) window.Tell(new JsonObject { ["event"] = "folderChanged", ["folder"] = folder });
        });
        Scm ??= new Shell.ScmWatch(ScmChanged);
        var fromBackground = windows.Count == 0;
        windows.Add(w);
        recent.Add(w);
        if (fromBackground)
        {
            ConfigureCache();   // the normal budget again (plan 49 3.5)
            // Kept running, this profile is open again: it comes back at the next start as when it was started.
            ProfileStore.Change(ProfilesPath, s => { if (s.Get(Profile) is { } me) (me.WasOpen, me.Opened) = (true, DateTime.Now); });
        }
        w.Activated += (_, _) =>
        {
            recent.Remove(w);
            recent.Insert(0, w);
            used[w] = DateTime.Now;
            projects.Touch(w.Key);
            WindowPlaceChanged(w);
        };
        w.Move += (_, _) => WindowPlaceChanged(w);
        w.Resize += (_, _) => WindowPlaceChanged(w);
        w.FormClosed += (_, e) => Closed(w, e.CloseReason);
        entry.Open = true;
        projects.Touch(entry.Key);
        w.Show();
        ProjectsChanged();
        if (KeepWindowReady) MakeReadyAfter(w);
        return w;
    }

    // ---------- A window kept ready (docs/plans/executed/49-PLAN-background-and-tray.md 3.7) ----------

    /// <summary>The setting keepWindowReady, only with keepRunning on.</summary>
    public bool KeepWindowReady { get; private set; }

    // Hidden, no project, its page loaded and waiting for its hello; not in windows (no window to the user).
    MainForm? ready;

    MainForm? TakeReady(int key, IReadOnlyList<string> paths)
    {
        if (ready is not { IsDisposed: false } w) return null;
        ready = null;
        w.Claim(key, paths);
        return w;
    }

    // The next one behind a window shown: once its page had its hello, and a moment later, so it does not slow that
    // window (the 2 seconds: a choice, not measured).
    async void MakeReadyAfter(MainForm shown)
    {
        await Task.WhenAny(shown.Greeted.Task, Task.Delay(30_000));
        await Task.Delay(2000);
        MakeReady();
    }

    // With no window open to wait for (started in the background, the setting just turned on): after the same moment.
    // A timer of the UI thread: this is called from the constructor too, before the message loop runs.
    void MakeReadySoon()
    {
        if (ready is not null) return;
        if (readyTimer is null)
        {
            readyTimer = new System.Windows.Forms.Timer { Interval = 2000 };
            readyTimer.Tick += (_, _) =>
            {
                readyTimer.Stop();
                if (windows.All(w => w.Greeted.Task.IsCompleted)) MakeReady();
            };
        }
        readyTimer.Stop();
        readyTimer.Start();
    }

    System.Windows.Forms.Timer? readyTimer;

    void MakeReady()
    {
        if (!KeepWindowReady || exiting || ready is { IsDisposed: false }) return;
        var w = new MainForm(this, 0, []);
        ready = w;
        w.FormClosed += (_, _) => { if (ready == w) ready = null; };
        Diagnostics.Note("app.windowReady");
        w.Prepare();
    }

    void DropReady()
    {
        if (ready is not { } w) return;
        ready = null;
        if (!w.IsDisposed) w.Close();
    }

    // Its own place when that is on a screen; the first window of a run: the place of the window closed last; else a
    // step down and right from the window used last.
    void Place(MainForm w, ProjectStore.Window entry)
    {
        Rectangle? saved = entry.Bounds is [var x, var y, var width, var height] ? new Rectangle(x, y, width, height)
            : windows.Count == 0 && State is { Width: > 0, Height: > 0 } s ? new Rectangle(s.X, s.Y, s.Width, s.Height) : null;
        var maximized = entry.Bounds is not null ? entry.Maximized : windows.Count == 0 && State?.Maximized == true;
        if (saved is { } b && Screen.AllScreens.Any(sc => sc.WorkingArea.IntersectsWith(b)))
            w.Bounds = b;
        else if (recent.FirstOrDefault() is { } from)
        {
            var r = from.WindowState == FormWindowState.Normal ? from.Bounds : from.RestoreBounds;
            r.Offset(32, 32);
            w.Bounds = r;
        }
        else w.Bounds = DefaultBounds();
        if (maximized) w.WindowState = FormWindowState.Maximized;
    }

    static Rectangle DefaultBounds()
    {
        var area = Screen.PrimaryScreen!.WorkingArea;
        return new Rectangle(area.X + area.Width / 8, area.Y + area.Height / 8, area.Width * 3 / 4, area.Height * 3 / 4);
    }

    /// <summary>
    /// A window is shown: now Windows knows it, so it can go to its own desktop (a window opened at start) and tell
    /// which desktop it is on; tried for up to about 3 seconds. A new window on a desktop whose last Foldex window was
    /// closed by hand becomes the window of that project, at its place (plan 15 3.5). The page loads after this.
    /// </summary>
    public async Task WindowShown(MainForm w)
    {
        WatchDesktops();
        string? desktop = null;
        var target = w.ToDesktop ? projects.WindowOf(w.Key)?.Desktop : null;
        if (VirtualDesktop.Available && (target is not null || w.ReopenHere))
            for (var i = 0; i < 30; i++)
            {
                var moved = target is null || VirtualDesktop.MoveTo(w.Handle, target);
                desktop = VirtualDesktop.DesktopOf(w.Handle);
                // Known to Windows and moved; or known but the desktop is gone (removed, another PC): it stays here.
                if (desktop is not null && (moved || i >= 3)) break;
                await Task.Delay(100);
            }
        if (w.ReopenHere && desktop is not null && projects.LastClosedOn(desktop) is { } closed
            && closed.Windows.Where(o => o.Desktop == desktop).MaxBy(o => o.Used) is { } reuse)
        {
            projects.Forget(w.Key);
            w.Rekey(reuse.Key);
            reuse.Open = true;
            if (reuse.Bounds is [var x, var y, var width, var height]
                && Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(new Rectangle(x, y, width, height))))
            {
                w.Bounds = new Rectangle(x, y, width, height);
                if (reuse.Maximized) w.WindowState = FormWindowState.Maximized;
            }
        }
        projects.Touch(w.Key);
        WindowPlaceChanged(w);
        ProjectsChanged();
        w.Settled.TrySetResult();
    }

    // When each window was last in front: which profile a start on a desktop goes to (Here; plan 49 3.1).
    readonly Dictionary<MainForm, DateTime> used = [];

    void Closed(MainForm w, CloseReason reason)
    {
        // Its desktop, while it is known: the last window of this profile closed by hand there is kept, so a start on
        // that desktop opens this profile again (plan 49 3.1).
        var desktop = projects.WindowOf(w.Key)?.Desktop ?? VirtualDesktop.DesktopOf(w.Handle);
        used.Remove(w);
        Folders?.Forget(w);
        Scm?.Forget(w);
        Cache.Forget(w);
        windows.Remove(w);
        recent.Remove(w);
        // Closed by hand, the last window too: its project closes (ProjectStore.CloseByHand) and comes back when Foldex
        // starts on that desktop (LastClosedOn). Windows closing it (log-off, shutdown, Task Manager): the windows stay
        // open in their projects and all come back at the next start, each on its desktop.
        // Close profile (docs/plans/executed/41-PLAN-profiles.md 3.3) closes them all as Windows does: they come back when it opens.
        if (reason is not (CloseReason.WindowsShutDown or CloseReason.TaskManagerClosing) && !closingProfile) projects.CloseByHand(w.Key);
        // The place for a window without one of its own (plan 15 3.8).
        var b = w.WindowState == FormWindowState.Normal ? w.Bounds : w.RestoreBounds;
        SaveState(new AppState
        {
            X = b.X, Y = b.Y, Width = b.Width, Height = b.Height, Maximized = w.WindowState == FormWindowState.Maximized,
        });
        SaveProjects();
        ProjectsChanged();
        if (desktop is not null && !exiting && reason is not (CloseReason.WindowsShutDown or CloseReason.TaskManagerClosing)
            && !windows.Any(o => o.IsHandleCreated && VirtualDesktop.DesktopOf(o.Handle) == desktop))
            ProfileStore.Change(ProfilesPath, s => { if (s.Get(Profile) is { } me) me.ClosedOn[desktop] = DateTime.Now; });
        if (windows.Count == 0)
        {
            // Closed while another profile still runs: it does not come back at the next start; the last one to end
            // (and every one Windows ends) keeps its mark (plan 41 3.3).
            // A profile counts when it has a window: kept running (plan 49 3.1) every profile runs. Not while exiting: Exit
            // ends them as Windows does (and the others, ending too, could not answer).
            if (reason is not (CloseReason.WindowsShutDown or CloseReason.TaskManagerClosing) && !exiting
                && ProfileStore.Load(ProfilesPath).Listed.Any(p => p.Number != Profile && ProfileProcesses.HasWindows(p.Number)))
                ProfileStore.Change(ProfilesPath, s => { if (s.Get(Profile) is { } me) me.WasOpen = false; });
            listers?.Dispose();   // the plugin helper goes too
            // Close profile ends the process, kept running or not (plan 41 3.3): its windows come back when it opens.
            if (KeepRunning && !exiting && !closingProfile) InBackground();
            else
            {
                DropReady();   // the window kept ready goes with the process
                ExitWhenOperationsDone();
            }
        }
    }

    // A working copy's git index rewritten (plan 58 3.3): each folder shown in it whose letters were asked before is asked
    // again, off this thread; the windows showing it are told the new letters when they differ (as MainForm's op scm).
    async void ScmChanged(IReadOnlyList<(string Folder, List<object> Windows)> folders)
    {
        foreach (var (folder, shown) in folders)
        {
            if (!Shell.SourceControl.Known(folder, out var before)) continue;
            var found = await Task.Run(() => Directory.Exists(folder) ? Shell.SourceControl.OfAndKeep(folder) : null);
            if (JsonNode.DeepEquals(before, found)) continue;
            foreach (var window in shown.OfType<MainForm>())
                if (!window.IsDisposed)
                    window.Tell(new JsonObject
                    {
                        ["event"] = "scmFresh", ["folder"] = folder, ["system"] = found?["system"]?.DeepClone(),
                        ["systems"] = found?["systems"]?.DeepClone(), ["status"] = found?["status"]?.DeepClone(),
                    });
        }
    }

    // ---------- In the background (docs/plans/executed/49-PLAN-background-and-tray.md) ----------

    // Without a window (3.5): the cache cut to its background budget, read ahead paused, what .NET keeps given back to
    // Windows. A window opening (Open) sets the normal budget again.
    void InBackground()
    {
        Diagnostics.Note("app.background", "cacheBytes", Cache.Info().Bytes);
        ConfigureCache();
        GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        SetProcessWorkingSetSize(System.Diagnostics.Process.GetCurrentProcess().Handle, -1, -1);
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern bool SetProcessWorkingSetSize(IntPtr process, nint min, nint max);

    bool exiting;

    /// <summary>The work that Exit stops (3.4): the file operations running, as a line each.</summary>
    public List<string> RunningWork() => [.. FileOps.All.Where(o => !o.Finished).Select(o =>
    {
        var what = o.Kind switch { "copy" => "Copying", "move" => "Moving", "delete" or "deletePermanent" => "Deleting", _ => o.Kind };
        var first = o.Ids.FirstOrDefault();
        var done = o.Total > 0 ? $", {100L * o.Done / o.Total}% done" : "";
        return $"{what} {o.Items} item{(o.Items == 1 ? "" : "s")}{(first is null ? "" : $" ({Path.GetFileName(first.TrimEnd('\\'))}{(o.Items > 1 ? ", ..." : "")})")}{done}";
    }),
    // The macros running in the windows' pages (they end with their window).
    .. windows.Where(w => !w.IsDisposed && w.RunningMacro is not null).Select(w => $"Macro {w.RunningMacro}")];

    /// <summary>Asks before Exit when work runs (3.4): the work listed, per profile; true for Stop and close. Don't close
    /// is the default: Enter, Escape and closing the question answer it.</summary>
    /// `again`: the work as it is now, asked while the question is open, so what ends meanwhile goes off the list; when
    /// nothing is left the question goes and Exit goes on.
    public bool ConfirmExit(IWin32Window? owner, IReadOnlyList<(string Profile, List<string> Work)> work,
        Func<IReadOnlyList<(string Profile, List<string> Work)>>? again = null)
    {
        static string? TextOf(IReadOnlyList<(string Profile, List<string> Work)> work)
        {
            var busy = work.Where(w => w.Work.Count > 0).ToList();
            if (busy.Count == 0) return null;
            var lines = busy.SelectMany(w => (busy.Count > 1 ? [$"{w.Profile}:"] : Array.Empty<string>()).Concat(w.Work.Select(l => (busy.Count > 1 ? "    " : "") + "- " + l)));
            return "These will be stopped when you go on:\n\n" + string.Join("\n", lines);
        }
        if (TextOf(work) is not { } text) return true;
        return AskForm.Answer(this, owner, new AskForm.Question
        {
            Sign = AskForm.Sign.Warning, Heading = "Work is running", Text = text,
            Buttons = [(null, "Don't close", null), ("stop", "Stop and close", null)],
            Live = () => TextOf(again?.Invoke() ?? work), LiveDone = "stop",
        }) == "stop";
    }

    /// <summary>Exit (3.4): this profile ends, windows open or not: its windows closed as by hand (their projects closed),
    /// its file operations stopped, then the process. `ask`: the warning first when work runs (false: asked already).</summary>
    public async void Exit(IWin32Window? owner = null, bool ask = true)
    {
        if (ask && !ConfirmExit(owner, [(ProfileName, RunningWork())], () => [(ProfileName, RunningWork())])) return;
        exiting = true;
        DropReady();
        Diagnostics.Note("app.exit", "windows", windows.Count, "running", FileOps.All.Count(o => !o.Finished));
        foreach (var w in windows.ToList()) w.Close();
        await FileOps.CancelAll(TimeSpan.FromSeconds(10));
        ExitThread();
    }

    /// <summary>The tray icon, when this process shows it (Tray.cs).</summary>
    public Tray? Tray { get; set; }

    // The process ends: its tray icon goes at once (else it stays in the tray until the mouse passes over it).
    protected override void ExitThreadCore()
    {
        Tray?.Dispose();
        Tray = null;
        base.ExitThreadCore();
    }

    // The last window closed (docs/plans/02-PLAN-ui-technology.md 3.9): the process ends, but not while file operations
    // run: it waits in the background, without a window, until they are done (Windows' progress dialogs stay), then
    // ends. Its projects are closed already (Closed), so a start of Foldex meanwhile opens a window as a fresh start
    // does (Route: none to go to, the project closed last).
    System.Windows.Forms.Timer? exitWait;
    void ExitWhenOperationsDone()
    {
        if (!FileOps.All.Any(o => !o.Finished)) { ExitThread(); return; }
        Diagnostics.Note("app.waitForOperations", "running", FileOps.All.Count(o => !o.Finished));
        if (exitWait is null)
        {
            exitWait = new System.Windows.Forms.Timer { Interval = 500 };
            exitWait.Tick += (_, _) =>
            {
                if (windows.Count > 0) { exitWait.Stop(); return; }   // a window opened meanwhile: running as ever
                if (FileOps.All.Any(o => !o.Finished)) return;
                exitWait.Stop();
                ExitThread();
            };
        }
        exitWait.Start();
    }

    // ---------- Projects (ProjectStore; docs/plans/executed/15-PLAN-projects.md) ----------

    static string ProjectsPath => DataFolder.StatePath(DataDir, ProjectStore.FileName);
    readonly ProjectStore projects = LoadProjects();

    // The first start with projects: the layout state.json kept (the last closed window's) becomes project 1.
    static ProjectStore LoadProjects()
    {
        if (File.Exists(ProjectsPath)) return ProjectStore.Load(ProjectsPath);
        var old = ReadState();
        return ProjectStore.Load(ProjectsPath, old?.Layout, old is { Width: > 0, Height: > 0 } ? [old.X, old.Y, old.Width, old.Height] : null,
            old?.Maximized == true);
    }

    // Saved shortly after a change: changes close together (a window moved, several sessions) are one write.
    readonly System.Windows.Forms.Timer projectsTimer = new() { Interval = 1000 };
    bool projectsTimerHooked;

    void SaveProjectsSoon()
    {
        if (!projectsTimerHooked)
        {
            projectsTimerHooked = true;
            projectsTimer.Tick += (_, _) => SaveProjects();
        }
        projectsTimer.Stop();
        projectsTimer.Start();
    }

    void SaveProjects()
    {
        projectsTimer.Stop();
        try { projects.Save(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }   // the next change tries again
    }

    /// <summary>A window's session from the page (its layout, 800 ms after a change): saved a second later.</summary>
    public void SaveSession(MainForm w, JsonNode layout)
    {
        if (projects.WindowOf(w.Key) is not { } entry) return;
        entry.Session = layout.DeepClone();
        SaveProjectsSoon();
    }

    /// <summary>What a window's page starts with (plan 15 3.2): its own layout, else that of its project's last used
    /// window, else the default layout of the settings (defaultLayout; {}: the page's own default).</summary>
    public JsonObject? LayoutFor(MainForm w) =>
        projects.LayoutOf(w.Key) as JsonObject ?? DefaultLayout();

    public JsonObject? DefaultLayoutOrNull() => DefaultLayout();

    static JsonObject? DefaultLayout() =>
        SettingsFile.Load(DataDir)["values"]?["defaultLayout"] is JsonObject { Count: > 0 } d ? (JsonObject)d.DeepClone() : null;

    /// <summary>The window moved, changed size or desktop: kept with its session.</summary>
    public void WindowPlaceChanged(MainForm w)
    {
        if (projects.WindowOf(w.Key) is not { } entry || w.WindowState == FormWindowState.Minimized || !w.IsHandleCreated) return;
        var b = w.WindowState == FormWindowState.Normal ? w.Bounds : w.RestoreBounds;
        int[] bounds = [b.X, b.Y, b.Width, b.Height];
        var maximized = w.WindowState == FormWindowState.Maximized;
        var desktop = VirtualDesktop.DesktopOf(w.Handle) ?? entry.Desktop;
        if (entry.Bounds is not null && entry.Bounds.SequenceEqual(bounds) && entry.Maximized == maximized && entry.Desktop == desktop) return;
        (entry.Bounds, entry.Maximized, entry.Desktop) = (bounds, maximized, desktop);
        SaveProjectsSoon();
    }

    // A window moved to another desktop by hand (Win+Tab) gives no event: looked at now and then.
    readonly System.Windows.Forms.Timer desktopTimer = new() { Interval = 5000 };
    bool desktopTimerOn;

    void WatchDesktops()
    {
        if (desktopTimerOn) return;
        desktopTimerOn = true;
        desktopTimer.Tick += (_, _) => { foreach (var w in windows) WindowPlaceChanged(w); };
        desktopTimer.Start();
    }

    /// <summary>The window's project as the page and the title show it.</summary>
    public JsonObject ProjectInfo(MainForm w)
    {
        var p = projects.ProjectOf(w.Key);
        return new JsonObject { ["id"] = p?.Id, ["name"] = p?.Name ?? "", ["display"] = p is null ? "" : ProjectStore.Display(p) };
    }

    // A project made, renamed or deleted, a window opened or closed: titles, bottom bars and the Manage list follow.
    void ProjectsChanged()
    {
        foreach (var w in windows)
        {
            var info = ProjectInfo(w);
            w.ShowProject(info["display"]!.GetValue<string>());
            w.Tell(new JsonObject { ["event"] = "project", ["project"] = info });
            w.Tell(new JsonObject { ["event"] = "projects" });   // for a Manage projects pane in it
        }
        SaveProjectsSoon();
    }

    // A shell place without a path (This PC, "::{...}") by its name.
    static string? Shown(string? folder) =>
        folder is not null && (folder.StartsWith("::") || folder.StartsWith("shell:")) ? Shell.ShellListing.NameOf(folder) : folder;

    /// <summary>The Projects menu and the Manage projects list: every project (this window's first, then the newest
    /// used), whether it is open, and its window's panes as a tree (ProjectStore.PaneTree: depth and name). With
    /// details (Manage): also the folders of those panes.</summary>
    public JsonArray ProjectList(MainForm? from, bool details = false)
    {
        var mine = from is null ? null : projects.ProjectOf(from.Key);
        var open = windows.Select(w => w.Key).ToHashSet();
        return new JsonArray(projects.Projects.OrderByDescending(p => p == mine).ThenByDescending(p => p.Used).Select(p =>
        {
            var panes = ProjectStore.PaneTree(p.Windows.FirstOrDefault()?.Session)
                .Select(t => (t.Depth, t.Id, Name: Shown(t.Name)!, Folder: Shown(t.Folder))).ToList();   // a name from a path: This PC
            var o = new JsonObject
            {
                ["id"] = p.Id, ["name"] = p.Name, ["display"] = ProjectStore.Display(p), ["mine"] = p == mine,
                ["open"] = p.Windows.Any(w => open.Contains(w.Key)),
                ["used"] = p.Used == DateTime.MinValue ? null : p.Used.ToString("o"),
                ["created"] = p.Created?.ToString("o"),
                ["panes"] = new JsonArray(panes.Select(t => (JsonNode?)new JsonObject
                {
                    ["depth"] = t.Depth, ["id"] = t.Id, ["name"] = t.Name,
                }).ToArray()),
            };
            if (details)
                o["folders"] = new JsonArray(panes.Select(t => t.Folder).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase)
                    .Select(f => (JsonNode?)f).ToArray());
            return (JsonNode?)o;
        }).ToArray());
    }

    /// <summary>The Projects menu's commands (from: its window; null: the Manage projects window). A window opened from
    /// it comes on the desktop you are on.</summary>
    public void ProjectCommand(MainForm? from, string kind, JsonNode? msg)
    {
        int Id() => msg!["project"]!.GetValue<int>();
        string Name() => msg?["name"]?.GetValue<string>() ?? "";
        switch (kind)
        {
            case "open":   // its window: opened when closed, else to the front; with a pane, the focus on it
                if (projects.Get(Id()) is not { } p) return;
                var shown = p.Windows.FirstOrDefault() is { } entry
                    ? windows.FirstOrDefault(w => w.Key == entry.Key) ?? Open([], entry.Key)
                    : Open([], project: p);   // a named project without a window
                BringToFront(shown);
                if (msg?["pane"]?.GetValue<string>() is { } pane) shown.Tell(new JsonObject { ["event"] = "focusPane", ["pane"] = pane });
                break;
            case "new":
                BringToFront(Open([], project: projects.NewProject(Name())));
                break;
            case "rename":
                if (msg?["project"] is not null) { if (projects.Get(Id()) is { } named) projects.Rename(named, Name()); }
                else if (from is not null && projects.ProjectOf(from.Key) is { } mine) projects.Rename(mine, Name());
                break;
            case "delete":
                if (projects.Get(Id()) is { } gone) projects.Delete(gone);
                break;
            case "clone":   // a copy of its windows, closed
                if (projects.Get(Id()) is { } source) projects.Clone(source, Name());
                break;
        }
        ProjectsChanged();
    }

    // ---------- Manage projects (a pane of a window, PaneHosts.Projects; plan 15 3.7, plan 14 3.7) ----------

    /// <summary>The window worked in last: where the Manage window's questions and Esc go.</summary>
    public MainForm? LastActive => recent.FirstOrDefault(w => !w.IsDisposed);

    /// <summary>The tray's projects of this profile (plan 49 3.3): the ones closed last, not open, newest first: { id,
    /// display }.</summary>
    public JsonArray RecentProjects(int count = 5)
    {
        var open = windows.Select(w => w.Key).ToHashSet();
        return new JsonArray([.. projects.Projects.Where(p => p.Used != DateTime.MinValue && !p.Windows.Any(w => open.Contains(w.Key)))
            .OrderByDescending(p => p.Used).Take(count)
            .Select(p => (JsonNode)new JsonObject { ["id"] = p.Id, ["display"] = ProjectStore.Display(p) })]);
    }

    /// <summary>The tray's Settings... (plan 49 3.3): the Settings pane in this profile's window used last, a new one
    /// when it has none.</summary>
    public void OpenSettings()
    {
        if (LastActive is null) Launch([], false);
        if (LastActive is not { } w) return;
        BringToFront(w);
        w.Tell(new JsonObject { ["event"] = "runAction", ["name"] = "settings.open" });
    }

    /// <summary>Closes the projects' windows, as closing them by hand does. Nothing is unsaved in Foldex.</summary>
    public void CloseProjects(List<int> ids)
    {
        foreach (var p in ids.Select(projects.Get).OfType<ProjectStore.Project>().ToList())
            foreach (var w in windows.Where(o => projects.ProjectOf(o.Key) == p).ToList())
                w.Close();
    }

    /// <summary>Deletes the projects (the page asked first); their open windows close first.</summary>
    public void DeleteProjects(List<int> ids)
    {
        var list = ids.Select(projects.Get).OfType<ProjectStore.Project>().ToList();
        if (list.Count == 0) return;
        CloseProjects(ids);
        foreach (var p in list)
            if (projects.Get(p.Id) is { } still) projects.Delete(still);
        ProjectsChanged();
    }

    // ---------- Profiles (docs/plans/executed/41-PLAN-profiles.md 3.3 - 3.6) ----------

    bool closingProfile;

    /// <summary>This process's profile's name, for the window titles (MainForm.ShowProject); read anew by ProfileInfo.</summary>
    public static string ProfileName { get; private set; } = ProfileStore.Load(ProfilesPath).Get(Profile)?.Name ?? ProfileStore.DefaultName;

    /// <summary>This process's profile for the bottom bar: its number, name and whether it has a password.</summary>
    public static JsonObject ProfileInfo()
    {
        var p = ProfileStore.Load(ProfilesPath).Get(Profile);
        ProfileName = p?.Name ?? ProfileName;
        return new JsonObject { ["number"] = Profile, ["name"] = p?.Name ?? ProfileStore.DefaultName, ["locked"] = p?.Locked == true };
    }

    /// <summary>The Profiles menu: every profile, Default first; nothing of what one holds (3.5).</summary>
    public static JsonArray ProfileList() => new(ProfileStore.Load(ProfilesPath).Listed.Select(p => (JsonNode)new JsonObject
    {
        ["number"] = p.Number, ["name"] = p.Name, ["isDefault"] = p.Number == ProfileStore.Default, ["current"] = p.Number == Profile,
        ["open"] = p.Number == Profile || ProfileProcesses.Running(p.Number), ["locked"] = p.Locked, ["neverOpen"] = p.NeverOpen,
        ["created"] = p.Created.ToString("o"), ["opened"] = p.Opened?.ToString("o"),
    }).ToArray());

    /// <summary>Before a change (3.4): a profile with a password asks it when it is closed; with `always` (Copy) also
    /// when it is open. True when it may go on.</summary>
    public bool ProfileUnlock(MainForm w, int number, bool always)
    {
        if (ProfileStore.Load(ProfilesPath).Get(number) is not { } p) return false;
        if (!p.Locked || !always && (number == Profile || ProfileProcesses.Running(number))) return true;
        return ProfileProcesses.Unlock(this, w, p, always ? "Its password is needed for this, also while it is open." : "It is closed: its password is needed to change it.");
    }

    /// <summary>The Profiles menu's commands; the page asked the password (ProfileUnlock) and a name before.</summary>
    public async void ProfileCommand(MainForm w, string kind, JsonNode msg)
    {
        var number = msg["profile"]!.GetValue<int>();
        var name = msg["name"]?.GetValue<string>() ?? "";
        if (ProfileStore.Load(ProfilesPath).Get(number) is not { } p) return;
        switch (kind)
        {
            case "open":
                if (number == Profile) BringToFront(LastActive ?? w);
                else ProfileProcesses.Show(number);
                return;
            case "copy":
                var made = ProfileStore.Change(ProfilesPath, s => s.Add(name.Length > 0 ? name : p.Name));
                try { ProfileProcesses.CopyFolder(DataFolder.ProfileDir(TopDir, number), DataFolder.ProfileDir(TopDir, made.Number)); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    ProfileStore.Change(ProfilesPath, s => { if (s.Get(made.Number) is { } m) s.MarkDeleted(m); });
                    _ = ProfileProcesses.RemoveDeleted(TopDir);
                    AskForm.Tell(this, w, AskForm.Sign.Error, $"The profile could not be copied: {ex.Message}");
                }
                break;
            case "rename":
                ProfileStore.Change(ProfilesPath, s => { if (s.Get(number) is { } r) s.Rename(r, name); });
                break;
            case "password":
                if (ProfileProcesses.AskNew(this, w, p) is not { } password) return;
                ProfileStore.Change(ProfilesPath, s => { if (s.Get(number) is { } r) s.SetPassword(r, password); });
                break;
            case "removePassword":
                ProfileStore.Change(ProfilesPath, s => { if (s.Get(number) is { } r) s.SetPassword(r, null); });
                break;
            case "neverOpen":
                ProfileStore.Change(ProfilesPath, s => { if (s.Get(number) is { } r) r.NeverOpen = !r.NeverOpen; });
                break;
            case "close":
                if (number == Profile) CloseProfile();
                else ProfileProcesses.Send(number, new JsonObject { ["op"] = "close" });
                return;
            case "delete":
                await DeleteProfile(w, p);
                return;
        }
        TellProfile();
        if (number != Profile && ProfileProcesses.Running(number)) ProfileProcesses.Send(number, new JsonObject { ["op"] = "profileChanged" });
    }

    // Delete (3.6): with a password, it or the warning that it has one; then the question. The current profile is
    // removed by Default: this window closes, Default opens.
    async Task DeleteProfile(MainForm w, ProfileStore.Profile p)
    {
        if (p.Number == ProfileStore.Default) return;
        while (p.Locked)
        {
            var (answer, typed) = AskForm.AskSecret(this, w, new AskForm.Question
            {
                Heading = $"Delete profile {p.Name}", Text = "This profile has a password. Password:", Secret = true,
                Buttons = [("delete", "Delete", null), (null, "Cancel", null)],
            });
            if (answer is null) return;
            if (typed.Length == 0)
            {
                if (AskForm.Answer(this, w, new AskForm.Question
                {
                    Sign = AskForm.Sign.Warning, Text = "This profile has a password. Are you sure you want to delete it?",
                    Buttons = [("yes", "Yes", null), (null, "No", null)],
                }) != "yes") return;
                break;
            }
            if (ProfileStore.Check(p, typed)) break;
            AskForm.Tell(this, w, AskForm.Sign.Error, "That is not the password.");
        }
        var current = p.Number == Profile;
        var text = $"Delete profile {p.Name}? This cannot be undone: its projects, layouts, ribbon, themes, bookmarks, quick access, settings and everything else in it are removed.";
        if (current) text += "\n\nThis window closes and Default opens.";
        if (AskForm.Answer(this, w, new AskForm.Question
        {
            Sign = AskForm.Sign.Warning, Text = text, Buttons = [("yes", "Yes", null), (null, "No", null)],
        }) != "yes") return;
        ProfileStore.Change(ProfilesPath, s => { if (s.Get(p.Number) is { } d) s.MarkDeleted(d); });
        if (current)
        {
            ProfileProcesses.Show(ProfileStore.Default);
            ProfileProcesses.Send(ProfileStore.Default, new JsonObject { ["op"] = "removeDeleted" });
            CloseProfile();
            return;
        }
        if (ProfileProcesses.Running(p.Number)) ProfileProcesses.Send(p.Number, new JsonObject { ["op"] = "close" });
        TellProfile();
        await ProfileProcesses.RemoveDeleted(TopDir);
    }

    /// <summary>Close profile: every window of this profile closes, as Windows closes them (they come back when it opens
    /// again); the process ends with its last window.</summary>
    void CloseProfile()
    {
        closingProfile = true;
        foreach (var w in windows.ToList()) w.Close();
    }

    /// <summary>The profile's name or password changed: the bottom bar of every window.</summary>
    void TellProfile()
    {
        var info = ProfileInfo();
        foreach (var w in windows)
        {
            w.Retitle();
            w.Tell(new JsonObject { ["event"] = "profile", ["profile"] = info.DeepClone() });
            w.Tell(new JsonObject { ["event"] = "profiles" });   // for a Manage profiles pane in it
        }
    }

    /// <summary>One setting for the Manage window (projectsSort), without telling every page.</summary>
    public static void SetQuietly(string name, JsonNode? value) => SettingsFile.Write(DataDir, name, value);

    // Later launches hand their arguments over this pipe (Program.Send).
    public async void Listen(string pipeName)
    {
        while (true)
        {
            try
            {
                await using var server = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await server.WaitForConnectionAsync();
                using var reader = new StreamReader(server, leaveOpen: true);
                var msg = JsonNode.Parse(await reader.ReadLineAsync() ?? "{}")!;
                await using var writer = new StreamWriter(server, leaveOpen: true) { AutoFlush = true };
                await writer.WriteLineAsync("ok");
                // Another profile's process asking (plan 41 3.5, 3.6), else a launch.
                switch (msg["op"]?.GetValue<string>())
                {
                    case "close": CloseProfile(); break;
                    // The tray of another profile's process (plan 49 3.3, 3.4).
                    case "exit": Exit(ask: msg["ask"]?.GetValue<bool>() != false); break;
                    case "newWindow": Launch([], shift: windows.Count > 0); break;
                    case "recent": await writer.WriteLineAsync(new JsonObject { ["projects"] = RecentProjects() }.ToJsonString()); break;
                    case "openProject": ProjectCommand(null, "open", msg); break;
                    case "openSettings": OpenSettings(); break;
                    case "work":
                        await writer.WriteLineAsync(new JsonObject { ["name"] = ProfileName,
                            ["work"] = new JsonArray([.. RunningWork().Select(l => (JsonNode?)l)]) }.ToJsonString());
                        break;
                    case "profileChanged": TellProfile(); break;
                    case "here":   // when its window on the desktop shown now was last in front; none there: null (plan 49 3.1)
                        var here = used.Where(u => !u.Key.IsDisposed && u.Key.Visible && VirtualDesktop.OnCurrentDesktop(u.Key.Handle)).Select(u => (DateTime?)u.Value).Max()
                            ?? (windows.Any(o => o.IsHandleCreated && o.Visible && VirtualDesktop.OnCurrentDesktop(o.Handle)) ? DateTime.MinValue : null);
                        await writer.WriteLineAsync(new JsonObject { ["used"] = here?.ToString("o") }.ToJsonString());
                        break;
                    case "windows":   // whether this profile has a window (plan 49 3.1)
                        await writer.WriteLineAsync(new JsonObject { ["windows"] = windows.Count }.ToJsonString());
                        break;
                    case "settings": Broadcast(); break;   // a setting of every profile changed in another (plan 49 3.2)
                    case "removeDeleted": _ = ProfileProcesses.RemoveDeleted(TopDir); break;
                    default:
                        var paths = msg["paths"]?.AsArray().Select(p => p!.GetValue<string>()).ToList() ?? [];
                        Launch(paths, msg["shift"]?.GetValue<bool>() == true);
                        break;
                }
            }
            catch (Exception ex) when (ex is IOException or JsonException) { }
        }
    }
}
