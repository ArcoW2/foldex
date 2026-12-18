using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Web.WebView2.Core;

namespace Foldex;

/// <summary>
/// One open profile (docs/plans/executed/57-PLAN-one-process-for-all-profiles.md 3.1): its windows, the browser environment
/// they share (its own user data folder), the projects with every window's session (State\projects.json,
/// docs/plans/executed/15-PLAN-projects.md), its settings and other files, and what it remembers by itself besides
/// (State\state.json). What is the disk's is the process's (FoldexApp), shared by every profile.
/// </summary>
sealed class AppHost
{
    // FOLDEX_DATA points a test run somewhere else, away from the real state. The top folder holds Default's data and
    // the list of profiles (docs/plans/executed/41-PLAN-profiles.md 3.1).
    public static readonly string TopDir = DataFolder.Resolve(System.Environment.GetEnvironmentVariable("FOLDEX_DATA"),
        System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData));
    public static string ProfilesPath => DataFolder.ProfilesPath(TopDir);

    /// <summary>The process: what every profile shares.</summary>
    public FoldexApp Process { get; }
    /// <summary>This profile's number and data folder.</summary>
    public int Profile { get; }
    public string DataDir { get; }
    string StatePath => DataFolder.StatePath(DataDir, "state.json");

    public AppHost(FoldexApp process, int profile)
    {
        Process = process;
        Profile = profile;
        DataDir = DataFolder.ProfileDir(TopDir, profile);
        ProfileName = ProfileStore.Load(ProfilesPath).Get(profile)?.Name ?? ProfileStore.DefaultName;
        State = ReadState();
        Use = new(DataFolder.StatePath(DataDir, Shell.FolderUse.Name));
        bookmarks = Bookmarks.Load(DataDir) ?? StartBookmarks();
        projects = LoadProjects();
        Configure();
    }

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

    public AppState? State { get; private set; }

    AppState? ReadState()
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

    // What every profile shares (FoldexApp, plan 57 3.3).
    public Shell.StaWorker ShellWork => Process.ShellWork;
    public Shell.FolderCache Cache => Process.Cache;
    public Shell.FilterJobs Filters => Process.Filters;
    public Shell.PlaceCache Places => Process.Places;
    public Shell.FolderSizes Sizes => Process.Sizes;
    public Shell.FileOps FileOps => Process.FileOps;
    public ElevatedHelper.Session Elevated => Process.Elevated;
    public JsonObject CacheInfo() => Process.CacheInfo();
    public void StartReadAhead() => Process.StartReadAhead();
    public Shell.FolderWatch? Folders => Process.Folders;
    public Shell.ScmWatch? Scm => Process.Scm;
    public bool KeepRunning => Process.KeepRunning;
    public bool KeepWindowReady => Process.KeepWindowReady;

    /// <summary>The folders this profile opens (for read ahead, which reads what every open profile uses).</summary>
    public Shell.FolderUse Use { get; }

    /// <summary>This profile's setting archivesAsFolders: its windows' listings take archives as folders
    /// (docs/plans/executed/45-PLAN-archives-as-folders.md), whatever another profile's says (Shell.Archives.Mine).</summary>
    public bool ArchivesAsFolders { get; private set; }

    // This profile's own settings that the host follows (the shared ones: FoldexApp.Configure).
    void Configure() =>
        ArchivesAsFolders = SettingsFile.Load(DataDir)["values"]?["archivesAsFolders"]?.GetValue<bool>() == true;

    /// <summary>The window kept ready as the shared settings say now (plan 49 3.7): made with none of this profile's
    /// windows to wait for, or dropped.</summary>
    public void ConfigureReady()
    {
        if (KeepWindowReady) MakeReadySoon();
        else DropReady();
    }

    /// <summary>The lister plugins and their helper process, for every window (docs/plans/executed/33-PLAN-preview-plugins.md 3.2).</summary>
    public Shell.Listers Listers => listers ??= new Shell.Listers(DataDir);
    Shell.Listers? listers;

    /// <summary>The browser environment every window of this profile shares: its own data folder in State\ (so its
    /// processes are Foldex's own, not shared with other apps' WebView2 nor with another profile), no other process
    /// allowed in (docs/plans/02, 3.5).</summary>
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
    public JsonObject Look() => new() { ["settings"] = SettingsFile.Load(DataDir), ["themes"] = ThemeFile.Load(DataDir) };

    /// <summary>One setting into your settings.json; every window, the settings window too, gets the new settings.
    /// Throws (ArgumentException, IOException, ...) when it cannot be written.</summary>
    public void SetSetting(string name, JsonNode? value)
    {
        SettingsFile.Write(DataDir, name, value);
        // A setting of every profile (plan 49 3.2, plan 57 3.3): every open profile follows it.
        if (SettingsFile.Shared.Contains(name)) Process.BroadcastAll();
        else Broadcast();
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

    public JsonObject Colouring() => ColouringFile.Load(DataDir, Path.Combine(DefaultsDir, ColouringFile.Name));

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
    List<Bookmark> bookmarks;

    List<Bookmark> StartBookmarks()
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
    public JsonObject ColumnSets() => ColumnSetsFile.Load(DataDir, Path.Combine(DefaultsDir, ColumnSetsFile.SetsName));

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
        Configure();
        Process.Configure();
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
            // Default's settings.json holds the shared settings too: every profile follows a change of it.
            if (Profile == ProfileStore.Default) Process.BroadcastAll();
            else Broadcast();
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
        Process.EnsureWatches();
        var fromBackground = windows.Count == 0;
        var noneAnywhere = !Process.AllWindows.Any();
        windows.Add(w);
        recent.Add(w);
        if (noneAnywhere) Process.Configure();   // the normal budget again (plan 49 3.5)
        // Kept running, this profile is open again: it comes back at the next start as when it was started.
        if (fromBackground) ProfileStore.Change(ProfilesPath, s => { if (s.Get(Profile) is { } me) (me.WasOpen, me.Opened) = (true, DateTime.Now); });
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
        if (!KeepWindowReady || exiting || ended || ready is { IsDisposed: false }) return;
        var w = new MainForm(this, 0, []);
        ready = w;
        w.FormClosed += (_, _) => { if (ready == w) ready = null; };
        Diagnostics.Note("app.windowReady");
        w.Prepare();
    }

    public void DropReady()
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
        Process.Folders?.Forget(w);
        Process.Scm?.Forget(w);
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
        if (desktop is not null && !exiting && !Process.Exiting && reason is not (CloseReason.WindowsShutDown or CloseReason.TaskManagerClosing)
            && !windows.Any(o => o.IsHandleCreated && VirtualDesktop.DesktopOf(o.Handle) == desktop))
            ProfileStore.Change(ProfilesPath, s => { if (s.Get(Profile) is { } me) me.ClosedOn[desktop] = DateTime.Now; });
        if (windows.Count == 0)
        {
            // Closed while another profile still runs: it does not come back at the next start; the last one to end
            // (and every one Windows ends) keeps its mark (plan 41 3.3).
            // A profile counts when it has a window: kept running (plan 49 3.1) every profile runs. Not while exiting: Exit
            // ends them as Windows does (and the others, ending too, could not answer).
            if (reason is not (CloseReason.WindowsShutDown or CloseReason.TaskManagerClosing) && !exiting && !Process.Exiting
                && Process.Profiles.Any(p => p != this && p.Windows.Count > 0))
                ProfileStore.Change(ProfilesPath, s => { if (s.Get(Profile) is { } me) me.WasOpen = false; });
            listers?.Dispose();   // the plugin helper goes too
            listers = null;
            // Close profile ends it, kept running or not (plan 41 3.3): its windows come back when it opens.
            if (KeepRunning && !exiting && !closingProfile && !Process.Exiting) Process.LastWindowClosed();
            else End();
        }
    }

    bool ended;

    /// <summary>This profile ends (plan 57 3.4): its window kept ready, its plugin helper, its watchers and timers go, its
    /// projects and folder use are written, its browser environment dropped; the process lets go of it.</summary>
    void End()
    {
        if (ended) return;
        ended = true;
        DropReady();
        listers?.Dispose();
        listers = null;
        foreach (var w in watchers) w.Dispose();
        watchers.Clear();
        settle?.Dispose();
        readyTimer?.Dispose();
        desktopTimer.Stop();
        SaveProjects();
        Use.Save();
        environment = null;
        Process.Ended(this);
    }

    /// <summary>When this profile's window on the desktop shown now was last in front; null: it has none there (plan 49
    /// 3.1: where a plain start goes).</summary>
    public DateTime? UsedHere() =>
        used.Where(u => !u.Key.IsDisposed && u.Key.Visible && VirtualDesktop.OnCurrentDesktop(u.Key.Handle)).Select(u => (DateTime?)u.Value).Max()
        ?? (windows.Any(o => o.IsHandleCreated && o.Visible && VirtualDesktop.OnCurrentDesktop(o.Handle)) ? DateTime.MinValue : null);

    bool exiting;

    /// <summary>The work this profile's Exit stops (3.4): the macros running in its windows' pages (they end with their
    /// window). The file operations are the process's: they run on when a profile ends (plan 57 3.4).</summary>
    public List<string> RunningWork() => [.. windows.Where(w => !w.IsDisposed && w.RunningMacro is not null).Select(w => $"Macro {w.RunningMacro}")];

    /// <summary>Exit (plan 49 3.4): this profile ends, windows open or not: its windows closed as by hand (their projects
    /// closed). `ask`: the warning first when work runs (false: asked already).</summary>
    public void Exit(IWin32Window? owner = null, bool ask = true)
    {
        if (ask && !FoldexApp.ConfirmExit(this, owner, [(ProfileName, RunningWork())], () => [(ProfileName, RunningWork())])) return;
        exiting = true;
        DropReady();
        Diagnostics.Note("app.exitProfile", "profile", Profile, "windows", windows.Count);
        foreach (var w in windows.ToList()) w.Close();
        End();
    }

    /// <summary>The tray icon (Tray.cs), the process's.</summary>
    public Tray? Tray => Process.Tray;

    // ---------- Projects (ProjectStore; docs/plans/executed/15-PLAN-projects.md) ----------

    string ProjectsPath => DataFolder.StatePath(DataDir, ProjectStore.FileName);
    readonly ProjectStore projects;

    // The first start with projects: the layout state.json kept (the last closed window's) becomes project 1.
    ProjectStore LoadProjects()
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

    JsonObject? DefaultLayout() =>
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
                ["hidden"] = p.Hidden,   // not shown in the list: the menus leave it out (projectmenu.js), Manage dims it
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
            case "hidden":   // Shown in the list switched (Manage projects): the menus and the tray only
                if (projects.Get(Id()) is { } toggled) toggled.Hidden = !toggled.Hidden;
                break;
        }
        ProjectsChanged();
    }

    // ---------- Manage projects (a pane of a window, PaneHosts.Projects; plan 15 3.7, plan 14 3.7) ----------

    /// <summary>The window worked in last: where the Manage window's questions and Esc go.</summary>
    public MainForm? LastActive => recent.FirstOrDefault(w => !w.IsDisposed);

    /// <summary>The tray's projects of this profile (plan 49 3.3): the ones closed last, not open, newest first: { id,
    /// display }. Not one that is not shown in the list (Manage projects' Shown box).</summary>
    public JsonArray RecentProjects(int count = 5)
    {
        var open = windows.Select(w => w.Key).ToHashSet();
        return new JsonArray([.. projects.Projects.Where(p => !p.Hidden && p.Used != DateTime.MinValue && !p.Windows.Any(w => open.Contains(w.Key)))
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

    /// <summary>This profile's name, for the window titles (MainForm.ShowProject); read anew by ProfileInfo.</summary>
    public string ProfileName { get; private set; }

    /// <summary>This profile for the bottom bar: its number, name and whether it has a password.</summary>
    public JsonObject ProfileInfo()
    {
        var p = ProfileStore.Load(ProfilesPath).Get(Profile);
        ProfileName = p?.Name ?? ProfileName;
        return new JsonObject { ["number"] = Profile, ["name"] = p?.Name ?? ProfileStore.DefaultName, ["locked"] = p?.Locked == true };
    }

    /// <summary>The Profiles menu: every profile, Default first; nothing of what one holds (3.5).</summary>
    public JsonArray ProfileList() => new(ProfileStore.Load(ProfilesPath).Listed.Select(p => (JsonNode)new JsonObject
    {
        ["number"] = p.Number, ["name"] = p.Name, ["isDefault"] = p.Number == ProfileStore.Default, ["current"] = p.Number == Profile,
        ["open"] = Process.Get(p.Number) is not null || ProfileProcesses.OldRunning(p.Number), ["locked"] = p.Locked, ["neverOpen"] = p.NeverOpen,
        ["hidden"] = p.Hidden,   // not shown in the list: the menus leave it out (projectmenu.js), Manage dims it
        ["created"] = p.Created.ToString("o"), ["opened"] = p.Opened?.ToString("o"),
    }).ToArray());

    /// <summary>Before a change (3.4): a profile with a password asks it when it is closed; with `always` (Copy) also
    /// when it is open. True when it may go on.</summary>
    public bool ProfileUnlock(MainForm w, int number, bool always)
    {
        if (ProfileStore.Load(ProfilesPath).Get(number) is not { } p) return false;
        if (!p.Locked || !always && Process.Get(number) is not null) return true;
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
                else Process.Show(number, [], false);
                return;
            case "copy":
                var made = ProfileStore.Change(ProfilesPath, s => s.Add(name.Length > 0 ? name : p.Name));
                try { ProfileProcesses.CopyFolder(DataFolder.ProfileDir(TopDir, number), DataFolder.ProfileDir(TopDir, made.Number)); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    ProfileStore.Change(ProfilesPath, s => { if (s.Get(made.Number) is { } m) s.MarkDeleted(m); });
                    _ = ProfileProcesses.RemoveDeleted(TopDir, n => Process.Get(n) is not null);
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
            case "hidden":   // Shown in the list switched: the menus only; no password asked, nothing of the profile changes
                ProfileStore.Change(ProfilesPath, s => { if (s.Get(number) is { } r) r.Hidden = !r.Hidden; });
                break;
            case "close":
                Process.Get(number)?.CloseProfile();
                return;
            case "delete":
                await DeleteProfile(w, p);
                return;
        }
        foreach (var other in Process.Profiles) other.TellProfile();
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
        if (current) Process.Show(ProfileStore.Default, [], false);
        Process.Get(p.Number)?.CloseProfile();
        foreach (var other in Process.Profiles) other.TellProfile();
        await ProfileProcesses.RemoveDeleted(TopDir, n => Process.Get(n) is not null);
    }

    /// <summary>Close profile: every window of this profile closes, as Windows closes them (they come back when it opens
    /// again); the profile ends with its last window (plan 57 3.4), or at once without one.</summary>
    public void CloseProfile()
    {
        closingProfile = true;
        foreach (var w in windows.ToList()) w.Close();
        if (windows.Count == 0) End();
    }

    /// <summary>The profile's name or password changed: the bottom bar of every window.</summary>
    public void TellProfile()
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
    public void SetQuietly(string name, JsonNode? value) => SettingsFile.Write(DataDir, name, value);
}
