using System.IO.Pipes;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Foldex;

/// <summary>
/// The one Foldex process (docs/plans/executed/57-PLAN-one-process-for-all-profiles.md): every open profile (AppHost, one
/// per profile) and what is the disk's, shared by them all: the folder cache, folder sizes, the watchers, read ahead, the
/// file operations, the elevated helper; the pipe later starts hand their arguments over, and the tray icon.
/// </summary>
sealed class FoldexApp : ApplicationContext
{
    readonly Dictionary<int, AppHost> open = [];

    /// <summary>The profiles open in this process.</summary>
    public IReadOnlyCollection<AppHost> Profiles => open.Values;

    /// <summary>An open profile, or null.</summary>
    public AppHost? Get(int number) => open.GetValueOrDefault(number);

    /// <summary>Every window of every open profile.</summary>
    public IEnumerable<MainForm> AllWindows => open.Values.SelectMany(p => p.Windows).ToList();

    /// <summary>Shell work off the UI thread (listing, icons).</summary>
    public Shell.StaWorker ShellWork { get; } = new("shell");

    // One read per folder (docs/plans/executed/24-PLAN-folder-cache.md), for every profile (plan 57 3.3): the folder cache,
    // read ahead from the folders every open profile uses; Windows' low-memory notice checked now and then.
    public Shell.FolderCache Cache { get; }
    /// <summary>The panes' filters worked out in the background, their results kept in the cache (plan 36).</summary>
    public Shell.FilterJobs Filters { get; }
    /// <summary>Network and its machines, known at once and listed again in the background (Shell/PlaceCache.cs).</summary>
    public Shell.PlaceCache Places { get; }
    /// <summary>Folder sizes worked out in the background, kept current while Foldex runs (plan 37).</summary>
    public Shell.FolderSizes Sizes { get; }
    /// <summary>The file operations of every window; each window is told of every change.</summary>
    public Shell.FileOps FileOps { get; }
    Shell.ReadAhead? readAhead;
    readonly System.Windows.Forms.Timer cacheTimer = new() { Interval = 5000 };
    readonly System.Windows.Forms.Timer diskTimer = new() { Interval = 150 };
    bool diskReading;
    readonly IntPtr lowMemory = CreateMemoryResourceNotification(0);   // LowMemoryResourceNotification

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern IntPtr CreateMemoryResourceNotification(int type);

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern bool QueryMemoryResourceNotification(IntPtr handle, out bool state);

    /// <summary>The folders the windows show, watched (plan 03 3.8); made with the first window, on the UI thread.</summary>
    public Shell.FolderWatch? Folders { get; private set; }
    /// <summary>The git index of the working copies shown, watched (docs/plans/executed/58-PLAN-source-control-after-git.md).</summary>
    public Shell.ScmWatch? Scm { get; private set; }

    public FoldexApp()
    {
        Shell.RootWatch.Start();   // drives being ejected told on this thread, so the watches let go of them
        FileOps = new Shell.FileOps(op =>
        {
            foreach (var w in AllWindows) w.Tell(new JsonObject { ["event"] = "fileOp", ["op"] = op.ToJson() });
        });
        FileOps.Helper = r => Elevated.Ask(r);
        // A self check of the host failed (plan 47 3.4): every window writes a snapshot (its page throttles them).
        // Told from the thread that found it: each window on its own thread.
        Diagnostics.CheckFailed = what => Post(w => w.Tell(new JsonObject { ["event"] = "diagCheck", ["what"] = what }));
        // A cached folder or place changed: every window showing it asks for the items that changed (ids), or reads it
        // again whole (no ids).
        void Changed(string folder, IEnumerable<string>? ids)
        {
            var list = ids?.ToList();
            Post(w => w.Tell(new JsonObject
            {
                ["event"] = "folderChanged", ["folder"] = folder, ["ids"] = list is null ? null : new JsonArray([.. list.Select(n => JsonValue.Create(n))]),
            }));
        }
        Cache = new Shell.FolderCache((folder, names) => Changed(folder, names?.Select(n => Path.Combine(folder, n))));
        Filters = new Shell.FilterJobs(Cache)
        {
            // Every window's trees ask again for the folders whose filter answers went (plan 36 3.7).
            Stale = chain => Post(w => w.Tell(new JsonObject
            {
                ["event"] = "filterStale", ["folders"] = new JsonArray([.. chain.Select(n => JsonValue.Create(n))]),
            })),
        };
        Places = new Shell.PlaceCache((place, ids) => Changed(place, ids));
        // Sizes known or gone: every window (its panes' pages too) shows them where the folder is.
        Sizes = new Shell.FolderSizes(Cache, told =>
        {
            told["event"] = "folderSizes";
            Post(w => w.Tell((JsonObject)told.DeepClone()));
        });
        Configure();
        // Now and then: the folder use written, and Windows asked whether memory is short (then the cache lets go of
        // every folder no window shows).
        cacheTimer.Tick += (_, _) =>
        {
            foreach (var p in open.Values) p.Use.Save();
            if (lowMemory != IntPtr.Zero && QueryMemoryResourceNotification(lowMemory, out var low) && low)
            {
                Cache.Trim(true);
                foreach (var p in open.Values) p.DropReady();   // the windows kept ready go too (plan 49 3.5)
            }
            var cacheInfo = CacheInfo();   // for a Settings pane (its folder cache row)
            foreach (var w in AllWindows) w.Tell((JsonObject)cacheInfo.DeepClone());
        };
        cacheTimer.Start();
        // The status line's disk icon: shown while the cache reads from disk or a share (a short read for one tick at
        // least); a window is told only when that changes.
        diskTimer.Tick += (_, _) =>
        {
            var on = Cache.TakeReading();
            if (on == diskReading) return;
            diskReading = on;
            foreach (var w in AllWindows) w.Tell(new JsonObject { ["event"] = "diskReading", ["on"] = on });
        };
        diskTimer.Start();
        // The profiles marked deleted, once they are not open (plan 41 3.6).
        _ = ProfileProcesses.RemoveDeleted(AppHost.TopDir, n => open.ContainsKey(n));
    }

    // Told to every window from any thread: each on its own thread.
    void Post(Action<MainForm> tell)
    {
        foreach (var w in AllWindows)
            if (w.IsHandleCreated) w.BeginInvoke(() => tell(w));
    }

    /// <summary>The watches of the folders shown, made with the first window (on the UI thread, once its loop runs).</summary>
    public void EnsureWatches()
    {
        Folders ??= new Shell.FolderWatch((folder, shown) =>
        {
            foreach (var window in shown.OfType<MainForm>()) window.Tell(new JsonObject { ["event"] = "folderChanged", ["folder"] = folder });
        });
        Scm ??= new Shell.ScmWatch(ScmChanged);
    }

    // ---------- The settings of every profile (plan 57 3.3; docs/plans/executed/49-PLAN-background-and-tray.md 3.2) ----------

    int helperMinutes = 5;

    /// <summary>The settings keepRunning and startWithWindows (which implies it): with no window the process stays.</summary>
    public bool KeepRunning { get; private set; }
    public bool StartWithWindows { get; private set; }
    /// <summary>The setting keepWindowReady, only with keepRunning on (each open profile keeps one).</summary>
    public bool KeepWindowReady { get; private set; }

    /// <summary>The shared settings as they are now: the cache's budget (in the background, with no window of any profile,
    /// its own), shares cached or not, keep running, the elevated helper's minutes, investigate problems; archives as
    /// folders in the cache when any open profile has it on (each profile's windows as its own setting says).</summary>
    public void Configure()
    {
        var values = SettingsFile.Load(AppHost.TopDir)["values"];
        var mb = Math.Clamp(values?["folderCacheMB"]?.GetValue<double>() ?? 256, 16, 4096);
        StartWithWindows = values?["startWithWindows"]?.GetValue<bool>() == true;
        KeepRunning = StartWithWindows || values?["keepRunning"]?.GetValue<bool>() == true;
        KeepWindowReady = KeepRunning && values?["keepWindowReady"]?.GetValue<bool>() == true;
        var none = !AllWindows.Any();
        var background = Math.Clamp(values?["backgroundCacheMB"]?.GetValue<double>() ?? 64, 16, mb);
        Cache.BudgetBytes = (long)((none && KeepRunning ? background : mb) * 1024 * 1024);
        // Read ahead goes on without a window too, within that budget: started with Windows it starts at once.
        if (none && KeepRunning) StartReadAhead();
        Startup.Sync(StartWithWindows);
        Cache.CacheNetwork = values?["cacheNetwork"]?.GetValue<bool>() != false;
        Shell.Archives.On = open.Values.Any(p => p.ArchivesAsFolders);
        Diagnostics.On = Diagnostics.Available && values?["investigateProblems"]?.GetValue<bool>() != false;   // plan 47 3.9
        Diagnostics.Configured();
        Cache.Trim(false);
        helperMinutes = (int)Math.Clamp(values?["helperMinutes"]?.GetValue<double>() ?? 5, 0, 120);
        foreach (var p in open.Values) p.ConfigureReady();
    }

    /// <summary>A setting of every profile changed: every profile's windows get the settings again.</summary>
    public void BroadcastAll()
    {
        foreach (var p in open.Values.ToList()) p.Broadcast();
    }

    /// <summary>The elevated helper as every window uses it (docs/plans/executed/31-PLAN-elevated-helper-tasks.md 3.3): one UAC
    /// start, kept for the minutes of the setting helperMinutes after its last operation; every window is told whether
    /// it runs (`helper`: the shield on the ribbon).</summary>
    public ElevatedHelper.Session Elevated => elevated ??= new ElevatedHelper.Session(() => helperMinutes,
        running => Post(w => w.Tell(new JsonObject { ["event"] = "helper", ["running"] = running })));
    ElevatedHelper.Session? elevated;

    /// <summary>What the cache holds now (the settings window shows it by its slider).</summary>
    public JsonObject CacheInfo()
    {
        var (bytes, count) = Cache.Info();
        return new JsonObject { ["event"] = "cacheInfo", ["bytes"] = bytes + Sizes.Bytes, ["folders"] = count, ["readAhead"] = readAhead?.Done ?? 0, ["reads"] = Cache.Reads };
    }

    /// <summary>Read ahead starts once the first window has shown its folders; it reads what every open profile uses.</summary>
    public void StartReadAhead()
    {
        if (readAhead is not null) return;
        readAhead = new Shell.ReadAhead(Cache, () => [.. open.Values.Select(p => p.Use)], Filters);
        readAhead.Start();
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

    // ---------- Profiles opening and ending (plan 57 3.2, 3.4) ----------

    /// <summary>The profile, opened when it is not: a profile with a password asks it first (Cancel, or `ask` false: null,
    /// nothing of it loaded). Null too for a profile that is not there.</summary>
    public AppHost? Open(int number, bool ask = true)
    {
        if (open.TryGetValue(number, out var had)) return had;
        if (ProfileStore.Load(AppHost.ProfilesPath).Get(number) is not { } p) return null;
        if (p.Locked && (!ask || !ProfileProcesses.AskToOpen(p))) return null;
        var host = new AppHost(this, number);
        open[number] = host;
        ProfileStore.Change(AppHost.ProfilesPath, s => { if (s.Get(number) is { } me) (me.WasOpen, me.Opened) = (true, DateTime.Now); });
        Configure();
        Tray?.Retitle();
        return host;
    }

    /// <summary>A profile has ended (Close profile, its Exit, its last window closed without keep running): dropped; with
    /// none left and keep running off the process ends, once the file operations are done.</summary>
    public void Ended(AppHost p)
    {
        if (open.GetValueOrDefault(p.Profile) != p) return;
        open.Remove(p.Profile);
        Configure();
        Tray?.Retitle();
        if (exiting) return;
        if (open.Count == 0 && !KeepRunning) ExitWhenOperationsDone();
        else if (!AllWindows.Any()) InBackground();
    }

    /// <summary>The last window of every profile closed, Foldex kept running: in the background.</summary>
    public void LastWindowClosed()
    {
        if (!AllWindows.Any()) InBackground();
    }

    // ---------- Starts (plan 57 3.2; docs/plans/executed/49-PLAN-background-and-tray.md 3.1) ----------

    /// <summary>
    /// A start of Foldex, this process's own or a later one's over the pipe. `profile`: given with --profile; `background`:
    /// started with Windows, no window. A plain start (no profile, no paths, no Shift) goes to the profile whose window on
    /// the desktop shown now was in front last; with none there, the one whose last window there was closed last (not one
    /// that never opens by itself); with none of those and no window of any profile: the profiles open at the last end
    /// come back, Default only when it was open too or nothing else comes back. Anything else: Default.
    /// </summary>
    public void Start(IReadOnlyList<string> paths, bool shift, int? profile, bool background)
    {
        var store = ProfileStore.Load(AppHost.ProfilesPath);
        if (background)
        {
            // Started with Windows (plan 49 3.6): the profiles open at the last end without a password, no window.
            if (open.Count > 0) return;
            foreach (var p in store.StartProfiles().Where(p => !p.Locked).Prepend(store.Get(ProfileStore.Default)).OfType<ProfileStore.Profile>())
                if (!p.Locked) Open(p.Number, ask: false);
            return;
        }
        if (profile is int n)
        {
            Show(n, paths, shift);
            return;
        }
        if (paths.Count == 0 && !shift)
        {
            if (Chosen(store) is int target)
            {
                Show(target, [], false);
                return;
            }
            if (!AllWindows.Any())
            {
                foreach (var p in store.StartProfiles()) Show(p.Number, [], false);
                if (!store.DefaultAtStart()) return;
            }
        }
        Show(ProfileStore.Default, paths, shift);
    }

    // The profile a plain start goes to on the desktop shown now (plan 49 3.1); null: none.
    int? Chosen(ProfileStore store)
    {
        // MaxBy of no element throws for a value type: the profile objects, not tuples.
        if (open.Values.Where(p => p.UsedHere() is not null).MaxBy(p => p.UsedHere()) is { } here) return here.Profile;
        return VirtualDesktop.Current() is { } desktop
            ? store.Listed.Where(p => !p.NeverOpen && p.ClosedOn.ContainsKey(desktop)).MaxBy(p => p.ClosedOn[desktop])?.Number
            : null;
    }

    /// <summary>A window of the profile (the one used last on this desktop, else a new one; with paths: showing them),
    /// the profile opened first when it is not. A profile still open in a process of a Foldex from before this one
    /// (plan 57 3.6) is handed the start.</summary>
    public void Show(int number, IReadOnlyList<string> paths, bool shift)
    {
        if (!open.ContainsKey(number) && ProfileProcesses.OldRunning(number)
            && Program.Send(ProfileProcesses.OldName(number), Program.Launch([.. paths], shift))) return;
        Open(number)?.Launch(paths, shift);
    }

    // Later starts hand their arguments over this pipe (Program.Send).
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
                var paths = msg["paths"]?.AsArray().Select(p => p!.GetValue<string>()).ToList() ?? [];
                Start(paths, msg["shift"]?.GetValue<bool>() == true, msg["profile"]?.GetValue<int>(), msg["background"]?.GetValue<bool>() == true);
            }
            catch (Exception ex) when (ex is IOException or JsonException or InvalidOperationException) { }
        }
    }

    // ---------- In the background (docs/plans/executed/49-PLAN-background-and-tray.md) ----------

    // Without a window (3.5): the cache cut to its background budget, read ahead paused, what .NET keeps given back to
    // Windows. A window opening (AppHost.Open) sets the normal budget again.
    void InBackground()
    {
        Diagnostics.Note("app.background", "cacheBytes", Cache.Info().Bytes);
        Configure();
        GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        SetProcessWorkingSetSize(System.Diagnostics.Process.GetCurrentProcess().Handle, -1, -1);
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern bool SetProcessWorkingSetSize(IntPtr process, nint min, nint max);

    bool exiting;

    /// <summary>Exit Foldex is under way: the profiles' windows close as Windows closes them.</summary>
    public bool Exiting => exiting;

    /// <summary>The file operations running, as a line each: the work Exit Foldex stops (3.4).</summary>
    public List<string> RunningOperations() => [.. FileOps.All.Where(o => !o.Finished).Select(o =>
    {
        var what = o.Kind switch { "copy" => "Copying", "move" => "Moving", "delete" or "deletePermanent" => "Deleting", _ => o.Kind };
        var first = o.Ids.FirstOrDefault();
        var done = o.Total > 0 ? $", {100L * o.Done / o.Total}% done" : "";
        return $"{what} {o.Items} item{(o.Items == 1 ? "" : "s")}{(first is null ? "" : $" ({Path.GetFileName(first.TrimEnd('\\'))}{(o.Items > 1 ? ", ..." : "")})")}{done}";
    })];

    // The work of every open profile (its macros) and the file operations, under their names.
    List<(string Profile, List<string> Work)> AllWork() =>
        [.. open.Values.Select(p => (p.ProfileName, p.RunningWork())), ("File operations", RunningOperations())];

    /// <summary>Asks before Exit when work runs (3.4): the work listed, per profile; true for Stop and close. Don't close
    /// is the default: Enter, Escape and closing the question answer it.
    /// `again`: the work as it is now, asked while the question is open, so what ends meanwhile goes off the list; when
    /// nothing is left the question goes and Exit goes on.</summary>
    public static bool ConfirmExit(AppHost? app, IWin32Window? owner, IReadOnlyList<(string Profile, List<string> Work)> work,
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
        return AskForm.Answer(app, owner, new AskForm.Question
        {
            Sign = AskForm.Sign.Warning, Heading = "Work is running", Text = text,
            Buttons = [(null, "Don't close", null), ("stop", "Stop and close", null)],
            Live = () => TextOf(again?.Invoke() ?? work), LiveDone = "stop",
        }) == "stop";
    }

    /// <summary>Exit Foldex (the tray): one warning for the work of every profile, then every profile ends as Windows
    /// ends it (its windows come back at the next start), the file operations stop, the process ends.</summary>
    public async void ExitAll()
    {
        var over = open.Values.Select(p => p.LastActive).FirstOrDefault(w => w is not null);
        if (!ConfirmExit(over is null ? null : open.Values.First(p => p.LastActive == over), over, AllWork(), AllWork)) return;
        exiting = true;
        Diagnostics.Note("app.exit", "windows", AllWindows.Count(), "running", FileOps.All.Count(o => !o.Finished));
        foreach (var p in open.Values.ToList()) p.Exit(ask: false);
        await FileOps.CancelAll(TimeSpan.FromSeconds(10));
        ExitThread();
    }

    /// <summary>The tray icon (Tray.cs).</summary>
    public Tray? Tray { get; set; }

    // The process ends: its tray icon goes at once (else it stays in the tray until the mouse passes over it).
    protected override void ExitThreadCore()
    {
        Tray?.Dispose();
        Tray = null;
        foreach (var p in open.Values) p.Use.Save();
        base.ExitThreadCore();
    }

    // No profile left (docs/plans/02-PLAN-ui-technology.md 3.9): the process ends, but not while file operations run: it
    // waits in the background, without a window, until they are done (Windows' progress dialogs stay), then ends. A start
    // of Foldex meanwhile opens a profile as a fresh start does.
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
                if (open.Count > 0) { exitWait.Stop(); return; }   // a profile opened meanwhile: running as ever
                if (FileOps.All.Any(o => !o.Finished)) return;
                exitWait.Stop();
                ExitThread();
            };
        }
        exitWait.Start();
    }
}
