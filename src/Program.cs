using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json.Nodes;

namespace Foldex;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        // The elevated helper (docs/plans/executed/05-PLAN-elevation.md 3.3): no window, no instance of its own.
        if (args.Length == 3 && args[0] == ElevatedHelper.Switch && int.TryParse(args[2], out var parent))
        {
            ElevatedHelper.Run(args[1], parent);
            return;
        }
        // The plugin helper (docs/plans/executed/33-PLAN-preview-plugins.md 3.2): the lister plugins' windows, unelevated.
        if (args.Length == 3 && args[0] == ListerHelper.Switch && int.TryParse(args[2], out var foldex))
        {
            ListerHelper.Run(args[1], foldex);
            return;
        }
        Diagnostics.Startup("main");
        // The profiles started below count their start from this one's (Diagnostics.Startup "chainMs").
        Diagnostics.PassStart();
        ApplicationConfiguration.Initialize();
        var (profileArg, afterProfile) = ParseProfile(args);
        // Started with Windows (docs/plans/executed/49-PLAN-background-and-tray.md 3.2): in the background, no window.
        var background = afterProfile.Contains(Startup.Switch);
        var (newWindow, rest) = ParseArgs([.. afterProfile.Where(a => a != Startup.Switch)]);
        var shift = newWindow || (Control.ModifierKeys & Keys.Shift) != 0;
        var paths = rest.Select(FullName).ToArray();

        // The profile (docs/plans/executed/41-PLAN-profiles.md 3.2): --profile <name or number>; none: the start rules
        // (FoldexApp.Start).
        var top = DataFolder.Resolve(Environment.GetEnvironmentVariable("FOLDEX_DATA"), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        var store = ProfileStore.Load(DataFolder.ProfilesPath(top));
        Diagnostics.Startup("profiles");
        int? profile = null;
        if (profileArg is not null)
        {
            if (store.Find(profileArg) is not { } named)
            {
                AskForm.Tell(null, null, AskForm.Sign.Error, $"There is no profile \"{profileArg}\".");
                return;
            }
            profile = named.Number;
        }

        // One process per user and exe, for every profile (docs/plans/executed/57-PLAN-one-process-for-all-profiles.md 3.2):
        // a debug build and the published one do not meet. Running already: the start is handed over.
        var name = ProfileProcesses.Name;
        using var mutex = new Mutex(true, @"Local\" + name, out var owner);
        Diagnostics.Startup("mutex", "owner", owner);
        if (!owner)
        {
            if (background) return;   // running already: nothing to start
            if (Send(name, Launch(paths, shift, profile))) return;
            // The running instance is closing: wait for it, then take over.
            try { owner = mutex.WaitOne(TimeSpan.FromSeconds(5)); }
            catch (AbandonedMutexException) { owner = true; }
        }

        Diagnostics.StopPassingStart();
        Diagnostics.Startup("decided");
        var app = new FoldexApp();
        Diagnostics.Startup("appHost");
        Shell.Archives.CleanUp(atStart: true);   // extractions left by a Foldex that ended without cleaning up (plan 45 3.7)
        app.Start(paths, shift, profile, background);
        if (owner) app.Listen(name);
        Tray.Start(app);   // the tray icon (plan 49 3.3)
        Diagnostics.Startup("run");
        Application.Run(app);
        Shell.Archives.CleanUp(atStart: false);
        if (owner) mutex.ReleaseMutex();
    }

    /// <summary>"--profile &lt;name or number&gt;" taken out (docs/plans/executed/41-PLAN-profiles.md 3.3): the profile (null: none
    /// given, Default) and the other arguments.</summary>
    internal static (string? Profile, string[] Others) ParseProfile(string[] args)
    {
        var at = Array.FindIndex(args, a => a == "--profile");
        if (at < 0 || at + 1 >= args.Length) return (null, at < 0 ? args : args[..at]);
        return (args[at + 1], [.. args[..at], .. args[(at + 2)..]]);
    }

    /// <summary>A start handed to the running process: its paths, Shift, and the profile given (null: none).</summary>
    internal static JsonObject Launch(string[] paths, bool shift, int? profile = null) => new()
    {
        ["paths"] = new JsonArray(paths.Select(p => (JsonNode?)p).ToArray()),
        ["shift"] = shift,
        ["profile"] = profile,
    };
    /// <summary>The name of the instance's mutex and pipe: per user and exe (the name Foldex had before profiles); with a
    /// profile, that profile's own process's name in a Foldex from before plan 57.</summary>
    internal static string PipeName(string exe, string? user, int profile = ProfileStore.Default)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(exe.ToLowerInvariant())))[..16];
        return profile == ProfileStore.Default ? $"Foldex-{user}-{hash}" : $"Foldex-{user}-{hash}-p{profile}";
    }
    // "-n" or "--new-window": a new window, as with Shift held. Everything else is a folder (or file) to show.
    internal static (bool NewWindow, string[] Paths) ParseArgs(string[] args)
    {
        static bool IsNewWindow(string a) => a is "-n" or "--new-window";
        return (args.Any(IsNewWindow), args.Where(a => !IsNewWindow(a)).ToArray());
    }

    /// <summary>A path against this process's current folder; a shell name ("::{guid}", "shell:RecycleBinFolder") as it is.</summary>
    internal static string FullName(string arg) =>
        arg.StartsWith("::", StringComparison.Ordinal) || arg.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) ? arg : Path.GetFullPath(arg);

    // Hands a message (the paths of a launch, or a profile's command) to the running instance; false when it does not
    // answer.
    internal static bool Send(string name, JsonObject msg)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
            client.Connect(3000);
            AllowSetForegroundWindow(-1);   // ASFW_ANY: let the running instance bring its window to the front
            client.Write(Encoding.UTF8.GetBytes(msg.ToJsonString() + "\n"));
            using var reader = new StreamReader(client);
            return reader.ReadLine() == "ok";
        }
        catch (Exception ex) when (ex is TimeoutException or IOException) { return false; }
    }
    /// <summary>A question to the running instance (plan 49 3.3: the work of another profile): its answer, the line after
    /// "ok"; null when it does not answer.</summary>
    internal static JsonNode? Ask(string name, JsonObject msg)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
            client.Connect(3000);
            client.Write(Encoding.UTF8.GetBytes(msg.ToJsonString() + "\n"));
            using var reader = new StreamReader(client);
            return reader.ReadLine() == "ok" && reader.ReadLine() is { } line ? JsonNode.Parse(line) : null;
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or System.Text.Json.JsonException) { return null; }
    }

    [DllImport("user32.dll")]
    static extern bool AllowSetForegroundWindow(int processId);
}
