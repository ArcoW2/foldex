using System.Text.Json.Nodes;

namespace Foldex.Tests;

// Investigating problems, the host's part (docs/plans/47-PLAN-tree-trust-investigation.md 3.2, 3.3, 3.8): the ring, the
// log and a snapshot's files, in a folder of the test's own (never the data folder). The tests run a debug build.
public class DiagnosticsTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "foldex-diag-" + Guid.NewGuid().ToString("N"));
    readonly Func<string> root = Diagnostics.Root;

    public DiagnosticsTests()
    {
        Directory.CreateDirectory(Path.Combine(dir, "shown"));
        File.WriteAllText(Path.Combine(dir, "shown", "a.txt"), "a");
        Diagnostics.Root = () => Path.Combine(dir, "Diagnostics");
        Diagnostics.On = true;
    }

    public void Dispose()
    {
        Diagnostics.StopLog();
        Diagnostics.On = false;
        Diagnostics.Root = root;
        try { Directory.Delete(dir, true); } catch (IOException) { }
    }

    [Fact]
    public void NotesGoIntoTheRingAndWhileOnIntoTheLog()
    {
        Assert.True(Diagnostics.Available);
        var mark = Guid.NewGuid().ToString("N");
        Diagnostics.Note("test.ring", "mark", mark, "n", 3);
        Assert.Contains(Diagnostics.Ring(), e => e?["mark"]?.GetValue<string>() == mark && e["n"]!.GetValue<int>() == 3);

        var folder = Diagnostics.StartLog();
        Diagnostics.Note("test.log", "mark", mark);
        Diagnostics.LogLines(new JsonArray(new JsonObject { ["kind"] = "click", ["el"] = "button" }));
        // A snapshot while the log is on goes into the log's folder, numbered.
        var snapshot = Diagnostics.SnapshotFolder();
        Assert.Equal(Path.Combine(folder, "snapshot-1"), snapshot);
        Assert.Equal(folder, Diagnostics.StopLog());
        Assert.Null(Diagnostics.StopLog());

        var lines = File.ReadAllLines(Path.Combine(folder, "log.jsonl")).Select(l => JsonNode.Parse(l)!).ToList();
        Assert.Contains(lines, l => l["kind"]!.GetValue<string>() == "test.log" && l["mark"]!.GetValue<string>() == mark);
        Assert.Contains(lines, l => l["kind"]!.GetValue<string>() == "click");
        // Off: nothing more is written to it.
        Diagnostics.Note("test.after", "mark", mark);
        Assert.DoesNotContain(File.ReadAllLines(Path.Combine(folder, "log.jsonl")), l => l.Contains("test.after"));
    }

    [Fact]
    public void ASnapshotWritesThePageTheHostAndTheDisk()
    {
        var folder = Diagnostics.SnapshotFolder();
        Assert.StartsWith(Path.Combine(dir, "Diagnostics"), folder);
        var shown = Path.Combine(dir, "shown");
        Diagnostics.Write(folder, new JsonObject { ["reason"] = "test" }, new JsonObject { ["version"] = "x" }, null, [shown, Path.Combine(dir, "gone")]);
        Assert.Equal("test", JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "page.json")))!["reason"]!.GetValue<string>());
        Assert.NotNull(JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "host.json")))!["ring"]);
        var disk = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "disk.json")))!;
        Assert.Equal(["a.txt"], disk[shown]!.AsArray().Select(n => n!.GetValue<string>()));
        Assert.Equal("String", JsonValueKind(disk[Path.Combine(dir, "gone")]));   // a folder not there: why not
        Assert.False(File.Exists(Path.Combine(folder, "window.png")));
    }

    [Fact]
    public void StartStepsAreHeldUntilTheSettingIsReadAndEndAtTheFirstHello()
    {
        Diagnostics.RestartForTest();
        var mark = Guid.NewGuid().ToString("N");
        Diagnostics.Startup("test.early", "mark", mark);
        Assert.DoesNotContain(Diagnostics.Ring(), e => e?["mark"]?.GetValue<string>() == mark);   // held: the setting not read
        Diagnostics.Configured();
        var early = Assert.Single(Diagnostics.Ring(), e => e?["mark"]?.GetValue<string>() == mark)!;
        Assert.Equal("start.test.early", early["kind"]!.GetValue<string>());
        Assert.True(early["ms"]!.GetValue<int>() >= 0);   // since this process started

        Diagnostics.Startup("test.late", "mark", mark);
        Assert.Contains(Diagnostics.Ring(), e => e?["kind"]?.GetValue<string>() == "start.test.late" && e["mark"]?.GetValue<string>() == mark);
        Diagnostics.StartupDone();
        Diagnostics.Startup("test.after", "mark", mark);
        Assert.DoesNotContain(Diagnostics.Ring(), e => e?["kind"]?.GetValue<string>() == "start.test.after");
    }

    [Fact]
    public void StartStepsHeldAreDroppedWhenTheSettingIsOff()
    {
        Diagnostics.RestartForTest();
        var mark = Guid.NewGuid().ToString("N");
        Diagnostics.Startup("test.off", "mark", mark);
        Diagnostics.On = false;
        Diagnostics.Configured();
        Diagnostics.On = true;
        Assert.DoesNotContain(Diagnostics.Ring(), e => e?["mark"]?.GetValue<string>() == mark);
    }

    static string JsonValueKind(JsonNode? node) => node?.GetValueKind().ToString() ?? "null";
}
