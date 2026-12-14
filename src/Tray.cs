using System.Text.Json.Nodes;

namespace Foldex;

/// <summary>
/// The tray icon (docs/plans/49-PLAN-background-and-tray.md 3.3): one for every profile of this exe, shown by the process
/// that holds the tray's mutex; when that one ends, another running profile takes it over (it tries now and then). Its
/// menu, Windows' own, is made when it opens from the profiles with a window on the virtual desktop shown now: per
/// profile New window and Exit (a submenu each when more than one is there), and Exit Foldex (every profile).
/// </summary>
sealed class Tray : IDisposable
{
    readonly AppHost app;
    readonly Mutex mutex;
    readonly NotifyIcon icon;

    Tray(AppHost app, Mutex mutex)
    {
        this.app = app;
        this.mutex = mutex;
        var menu = new ContextMenuStrip();
        menu.Opening += (_, e) => { Fill(menu); e.Cancel = false; };
        icon = new NotifyIcon
        {
            Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? Application.ExecutablePath) ?? SystemIcons.Application,
            Text = "Foldex", ContextMenuStrip = menu, Visible = true,
        };
        // A click: a window of this profile (the one used last on this desktop, else a new one).
        icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) app.Launch([], false); };
        Retitle();
    }

    static string MutexName => @"Local\" + ProfileProcesses.Name(ProfileStore.Default) + "-tray";
    static System.Windows.Forms.Timer? waiting;

    /// <summary>Shows the icon when no other process does; else tries again now and then, to take over when it ends.</summary>
    public static void Start(AppHost app)
    {
        if (TryTake(app)) return;
        waiting = new System.Windows.Forms.Timer { Interval = 3000 };
        waiting.Tick += (_, _) =>
        {
            if (!TryTake(app)) return;
            waiting.Stop();
            waiting.Dispose();
            waiting = null;
        };
        waiting.Start();
    }

    static bool TryTake(AppHost app)
    {
        var m = new Mutex(true, MutexName, out var owner);
        if (!owner)
        {
            try { owner = m.WaitOne(0); }
            catch (AbandonedMutexException) { owner = true; }
        }
        if (!owner) { m.Dispose(); return false; }
        app.Tray = new Tray(app, m);
        return true;
    }

    /// <summary>The profiles running: this one and every other whose process runs.</summary>
    static List<ProfileStore.Profile> Running() =>
        [.. ProfileStore.Load(AppHost.ProfilesPath).Listed.Where(p => p.Number == AppHost.Profile || ProfileProcesses.Running(p.Number))];

    /// <summary>The profiles running with a window on the virtual desktop shown now (plan 49 3.3): the menu's.</summary>
    List<ProfileStore.Profile> Here() =>
        [.. Running().Where(p => p.Number == AppHost.Profile
            ? app.Windows.Any(w => w.IsHandleCreated && w.Visible && VirtualDesktop.OnCurrentDesktop(w.Handle))
            : ProfileProcesses.UsedHere(p.Number) is not null)];

    void Retitle()
    {
        var names = Running().Select(p => p.Name).ToList();
        var text = names.Count > 1 ? "Foldex: " + string.Join(", ", names) : "Foldex";
        icon.Text = text.Length > 63 ? text[..60] + "..." : text;
    }

    void Fill(ContextMenuStrip menu)
    {
        menu.Items.Clear();
        var running = Here();
        foreach (var p in running)
        {
            var items = new ToolStripItem[]
            {
                new ToolStripMenuItem("New window", null, (_, _) => NewWindow(p.Number)),
                new ToolStripMenuItem("Exit", null, (_, _) => ExitProfile(p.Number)),
            };
            if (running.Count == 1) menu.Items.AddRange(items);
            else menu.Items.Add(new ToolStripMenuItem(p.Name, null, items));
        }
        if (running.Count > 0) menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Exit Foldex", null, (_, _) => ExitAll()));
        Retitle();
    }

    void NewWindow(int profile)
    {
        if (profile == AppHost.Profile) app.Launch([], app.Windows.Count > 0);
        else ProfileProcesses.Send(profile, new JsonObject { ["op"] = "newWindow" });
    }

    // A profile's Exit: it asks itself when work runs.
    void ExitProfile(int profile)
    {
        if (profile == AppHost.Profile) app.Exit();
        else ProfileProcesses.Send(profile, new JsonObject { ["op"] = "exit" });
    }

    // Exit Foldex: one warning for the work of every profile running, then each ends; this one last.
    void ExitAll()
    {
        var others = Running().Where(p => p.Number != AppHost.Profile).ToList();
        var work = new List<(string, List<string>)> { (AppHost.ProfileName, app.RunningWork()) };
        foreach (var p in others)
        {
            var answer = Program.Ask(ProfileProcesses.Name(p.Number), new JsonObject { ["op"] = "work" });
            var list = answer?["work"] is JsonArray a ? a.Select(n => n!.GetValue<string>()).ToList() : [];
            work.Add((p.Name, list));
        }
        if (!app.ConfirmExit(null, work)) return;
        foreach (var p in others) ProfileProcesses.Send(p.Number, new JsonObject { ["op"] = "exit", ["ask"] = false });
        app.Exit(ask: false);
    }

    public void Dispose()
    {
        icon.Visible = false;
        icon.Dispose();
        mutex.ReleaseMutex();
        mutex.Dispose();
    }
}
