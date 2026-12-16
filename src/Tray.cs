namespace Foldex;

/// <summary>
/// The tray icon (docs/plans/executed/49-PLAN-background-and-tray.md 3.3): one for every profile, shown by the one Foldex
/// process (docs/plans/executed/57-PLAN-one-process-for-all-profiles.md 3.5). Its menu, Windows' own, is made when it opens
/// from the open profiles with a window on the virtual desktop shown now: per profile New window, the projects closed
/// last, Settings... and Exit (a submenu each when more than one is there), and Exit Foldex (every profile).
/// </summary>
sealed class Tray : IDisposable
{
    readonly FoldexApp app;
    readonly NotifyIcon icon;

    Tray(FoldexApp app)
    {
        this.app = app;
        var menu = new ContextMenuStrip();
        menu.Opening += (_, e) => { Fill(menu); e.Cancel = false; };
        icon = new NotifyIcon
        {
            Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? Application.ExecutablePath) ?? SystemIcons.Application,
            Text = "Foldex", ContextMenuStrip = menu, Visible = true,
        };
        // A click: as a plain start (a window of the profile used last on this desktop, else as the start rules say).
        icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) app.Start([], false, null, false); };
        Retitle();
    }

    /// <summary>Shows the icon.</summary>
    public static void Start(FoldexApp app) => app.Tray = new Tray(app);

    /// <summary>The open profiles with a window on the virtual desktop shown now (plan 49 3.3): the menu's.</summary>
    List<AppHost> Here() =>
        [.. app.Profiles.Where(p => p.Windows.Any(w => w.IsHandleCreated && w.Visible && VirtualDesktop.OnCurrentDesktop(w.Handle)))
            .OrderBy(p => p.Profile == ProfileStore.Default ? 0 : 1).ThenBy(p => p.ProfileName, StringComparer.CurrentCultureIgnoreCase)];

    /// <summary>The names of the open profiles as the icon's text.</summary>
    public void Retitle()
    {
        var names = app.Profiles.Select(p => p.ProfileName).ToList();
        var text = names.Count > 1 ? "Foldex: " + string.Join(", ", names) : "Foldex";
        icon.Text = text.Length > 63 ? text[..60] + "..." : text;
    }

    void Fill(ContextMenuStrip menu)
    {
        menu.Items.Clear();
        var here = Here();
        foreach (var p in here)
        {
            // New window, the projects closed last (each opened in a window), Settings..., Exit.
            var recent = p.RecentProjects().OfType<System.Text.Json.Nodes.JsonObject>()
                .Select(o => (Id: o["id"]!.GetValue<int>(), Display: o["display"]?.GetValue<string>() ?? "")).ToList();
            var items = new List<ToolStripItem> { new ToolStripMenuItem("New window", null, (_, _) => p.Launch([], p.Windows.Count > 0)) };
            if (recent.Count > 0) items.Add(new ToolStripSeparator());
            foreach (var (id, display) in recent)
                items.Add(new ToolStripMenuItem(display.Replace("&", "&&"), null,
                    (_, _) => p.ProjectCommand(null, "open", new System.Text.Json.Nodes.JsonObject { ["project"] = id })));
            items.Add(new ToolStripSeparator());
            items.Add(new ToolStripMenuItem("Settings...", null, (_, _) => p.OpenSettings()));
            items.Add(new ToolStripMenuItem("Exit", null, (_, _) => p.Exit()));   // it asks itself when work runs
            if (here.Count == 1) menu.Items.AddRange([.. items]);
            else menu.Items.Add(new ToolStripMenuItem(p.ProfileName, null, [.. items]));
        }
        if (here.Count > 0) menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Exit Foldex", null, (_, _) => app.ExitAll()));
        Retitle();
    }

    public void Dispose()
    {
        icon.Visible = false;
        icon.Dispose();
    }
}
