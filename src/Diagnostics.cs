using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Foldex;

/// <summary>
/// Investigating problems (docs/plans/47-PLAN-tree-trust-investigation.md): the host's part of the event record (3.2),
/// the snapshot's files (3.3) and the log (3.8). Only in a debug build (3.9): in a release build Note is compiled away
/// and On stays false, so nothing is kept. Under the setting investigateProblems (AppHost.ConfigureCache).
/// </summary>
static class Diagnostics
{
    // readonly, not const: a const false makes the code behind every test of it a warning in a release build.
#if DEBUG
    public static readonly bool Available = true;
#else
    public static readonly bool Available = false;
#endif

    /// <summary>Whether events are kept: a debug build with the setting investigateProblems on.</summary>
    public static volatile bool On;

    // The ring of the host's last events (3.2): plain records, made into text only when written.
    const int RingSize = 5000;
    readonly record struct Event(DateTime At, string Kind, object?[] Data);
    static readonly Event[] ring = new Event[RingSize];
    static int next;
    static readonly object gate = new();

    // The log (3.8): its folder and file while on, and the snapshots written into it.
    static StreamWriter? log;
    static string? logFolder;
    static int logSnapshots;

    /// <summary>One event of the host: its kind and name/value pairs ("location", path, "req", 3, ...). Compiled away
    /// in a release build, its arguments too.</summary>
    [Conditional("DEBUG")]
    public static void Note(string kind, params object?[] data)
    {
        if (!On) return;
        Add(new Event(DateTime.Now, kind, data));
    }

    static void Add(Event e)
    {
        lock (gate)
        {
            ring[next] = e;
            next = (next + 1) % RingSize;
            log?.WriteLine(Json(e).ToJsonString());
        }
    }

    // ---------- The start (time until the first window shows its page) ----------

    // Steps noted before the setting investigateProblems is read are held here until it is (Configured); null after.
    static List<Event>? early = [];
    static bool starting = true;
    static DateTime? processStart, chainStart;
    // A Foldex starting another one during its own start (the profiles that come back) passes its start time on, so
    // the other's steps also count from the first exe the user started.
    const string ChainVariable = "FOLDEX_START_CHAIN";
    // And its steps so far (it may end before it reads the setting, and its own would be lost): "kind|ticks|ms;...".
    const string StepsVariable = "FOLDEX_START_STEPS";

    /// <summary>A step of the start ("start." + step), with "ms" since this process started and, when a Foldex starting
    /// up started it, "chainMs" since that one started. Noted until the first window has its hello (StartupDone).
    /// Compiled away in a release build.</summary>
    [Conditional("DEBUG")]
    public static void Startup(string step, params object?[] data)
    {
        var at = DateTime.Now;
        ReadStart();
        var ms = (int)(at - processStart!.Value).TotalMilliseconds;
        object?[] times = chainStart is { } c ? ["ms", ms, "chainMs", (int)(at - c).TotalMilliseconds] : ["ms", ms];
        var e = new Event(at, "start." + step, [.. times, .. data]);
        lock (gate)
        {
            if (!starting) return;
            if (early is not null)
            {
                early.Add(e);
                return;
            }
        }
        if (On) Add(e);
    }

    /// <summary>The setting investigateProblems read (On set): the steps held so far go into the ring when it is on.</summary>
    [Conditional("DEBUG")]
    public static void Configured()
    {
        List<Event>? held;
        lock (gate) (held, early) = (early, null);
        if (On && held is not null)
            foreach (var e in held) Add(e);
    }

    /// <summary>For a test: as at the start of the process, the setting not read yet.</summary>
    internal static void RestartForTest()
    {
        lock (gate) (early, starting) = ([], true);
    }

    /// <summary>The first window has its hello: no more start steps.</summary>
    [Conditional("DEBUG")]
    public static void StartupDone()
    {
        lock (gate) starting = false;
    }

    // This process's start, and the chain's as passed to it; read once, before PassStart sets the variable.
    static void ReadStart()
    {
        if (processStart is not null) return;
        processStart = Process.GetCurrentProcess().StartTime;
        if (long.TryParse(Environment.GetEnvironmentVariable(ChainVariable), out var ticks)) chainStart = new DateTime(ticks);
        // The steps of the Foldex that started this one, ahead of this one's own ("process": "starter").
        foreach (var step in (Environment.GetEnvironmentVariable(StepsVariable) ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
            if (step.Split('|') is [var kind, var at, var ms] && long.TryParse(at, out var t) && int.TryParse(ms, out var m))
                lock (gate) early?.Add(new Event(new DateTime(t), kind, ["ms", m, "process", "starter"]));
        Environment.SetEnvironmentVariable(StepsVariable, null);
    }

    /// <summary>A Foldex about to be started during the start: it gets the steps held so far.</summary>
    [Conditional("DEBUG")]
    public static void PassSteps(ProcessStartInfo info)
    {
        lock (gate)
            if (starting && early is { Count: > 0 } held)
                info.Environment[StepsVariable] = string.Join(";", held.Select(e => $"{e.Kind}|{e.At.Ticks}|{e.Data[1]}"));
    }

    /// <summary>Processes started from now on (until StopPassingStart) get the start time of the chain: the one passed
    /// to this process, or its own.</summary>
    [Conditional("DEBUG")]
    public static void PassStart()
    {
        ReadStart();
        Environment.SetEnvironmentVariable(ChainVariable, (chainStart ?? processStart!.Value).Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>The start is decided: processes started later are not part of it.</summary>
    [Conditional("DEBUG")]
    public static void StopPassingStart() => Environment.SetEnvironmentVariable(ChainVariable, null);

    /// <summary>A self check of the host failed (3.4): noted, and every window told (AppHost), which writes a snapshot.</summary>
    public static Action<string>? CheckFailed;

    [Conditional("DEBUG")]
    public static void Failed(string what, params object?[] data)
    {
        if (!On) return;
        Note("check.failed", [.. new object?[] { "what", what }, .. data]);
        CheckFailed?.Invoke(what);
    }

    static JsonObject Json(Event e)
    {
        var o = new JsonObject { ["t"] = e.At.ToString("HH:mm:ss.fff"), ["from"] = "host", ["kind"] = e.Kind };
        for (var i = 0; i + 1 < e.Data.Length; i += 2)
            o[e.Data[i]?.ToString() ?? "?"] = e.Data[i + 1] is { } v ? JsonSerializer.SerializeToNode(v, v.GetType()) : null;
        return o;
    }

    /// <summary>The ring, oldest first.</summary>
    public static JsonArray Ring()
    {
        lock (gate)
        {
            var all = new JsonArray();
            for (var i = 0; i < RingSize; i++)
                if (ring[(next + i) % RingSize] is { Kind: not null } e) all.Add(Json(e));
            return all;
        }
    }

    /// <summary>Where snapshots and logs go: Diagnostics in the top data folder (Default's), the one process's for every
    /// profile (docs/plans/executed/57-PLAN-one-process-for-all-profiles.md); a test sets its own.</summary>
    public static Func<string> Root = () => Path.Combine(AppHost.TopDir, "Diagnostics");

    // A new folder under Root, named by the time.
    static string NewFolder()
    {
        var at = Path.Combine(Root(), DateTime.Now.ToString("yyyy-MM-dd HHmmss"));
        var folder = at;
        for (var n = 2; Directory.Exists(folder); n++) folder = $"{at}-{n}";
        Directory.CreateDirectory(folder);
        return folder;
    }

    /// <summary>Where a snapshot goes: into the log's folder while a log is on (numbered), else a folder of its own.</summary>
    public static string SnapshotFolder()
    {
        lock (gate)
        {
            if (logFolder is null) return NewFolder();
            var folder = Path.Combine(logFolder, $"snapshot-{++logSnapshots}");
            Directory.CreateDirectory(folder);
            return folder;
        }
    }

    /// <summary>The log on (3.8): a new folder, `log.jsonl` in it written from now on. Its folder.</summary>
    public static string StartLog()
    {
        lock (gate)
        {
            if (logFolder is not null) return logFolder;
            logFolder = NewFolder();
            logSnapshots = 0;
            log = new StreamWriter(Path.Combine(logFolder, "log.jsonl")) { AutoFlush = true };   // a crash keeps what came before
            return logFolder;
        }
    }

    /// <summary>The log off; its folder, or null when none was on.</summary>
    public static string? StopLog()
    {
        lock (gate)
        {
            var folder = logFolder;
            log?.Dispose();
            log = null;
            logFolder = null;
            return folder;
        }
    }

    /// <summary>Lines of the pages (their events, clicks and keys) into the log, while it is on.</summary>
    public static void LogLines(JsonArray lines)
    {
        lock (gate)
            if (log is not null)
                foreach (var line in lines) log.WriteLine(line?.ToJsonString());
    }

    /// <summary>The window as it is, drawn by itself (PrintWindow with PW_RENDERFULLCONTENT: WebView2's content too),
    /// not read from the screen. On the UI thread. Null when it cannot be drawn.</summary>
    public static byte[]? Picture(Form form)
    {
        if (form.ClientSize.Width <= 0 || form.ClientSize.Height <= 0) return null;
        using var bitmap = new Bitmap(form.Width, form.Height);
        using (var g = Graphics.FromImage(bitmap))
        {
            var hdc = g.GetHdc();
            try { if (!PrintWindow(form.Handle, hdc, 2)) return null; }
            finally { g.ReleaseHdc(hdc); }
        }
        using var png = new MemoryStream();
        bitmap.Save(png, ImageFormat.Png);
        return png.ToArray();
    }

    [DllImport("user32.dll")]
    static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

    /// <summary>A snapshot's files (3.3): page.json (what the page sent), host.json (the host's state and its ring),
    /// window.png, disk.json (each folder shown, as it is on disk now: the names, so a half-read folder shows as the
    /// difference). Off the UI thread.</summary>
    public static void Write(string folder, JsonNode page, JsonObject host, byte[]? picture, IEnumerable<string> shown)
    {
        static void Text(string path, JsonNode node) => File.WriteAllText(path, node.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        Text(Path.Combine(folder, "page.json"), page);
        host["ring"] = Ring();
        Text(Path.Combine(folder, "host.json"), host);
        if (picture is not null) File.WriteAllBytes(Path.Combine(folder, "window.png"), picture);
        var disk = new JsonObject();
        foreach (var path in shown.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = 0 };
                disk[path] = new JsonArray([.. Directory.EnumerateFileSystemEntries(path, "*", options).Select(p => (JsonNode)Path.GetFileName(p)!)]);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Security.SecurityException)
            {
                disk[path] = ex.Message;
            }
        }
        Text(Path.Combine(folder, "disk.json"), disk);
    }
}
