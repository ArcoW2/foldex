using System.Text;
using System.Text.Json;
using Foldex.Shell;

namespace Foldex.Tests;

// Merge (docs/plans/executed/44-PLAN-merge-files.md): Shell/FileMerge.cs on files in a folder of their own, and the page's part
// (web/merge.js: the headers, the order, the destination) under Jint.
public sealed class FileMergeTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "foldex-merge-" + Guid.NewGuid().ToString("N"));

    public FileMergeTests() => Directory.CreateDirectory(dir);
    public void Dispose() => Directory.Delete(dir, true);

    static readonly byte[] Utf8Bom = [0xEF, 0xBB, 0xBF];
    static readonly Encoding Cp1252 = FileMerge.Ansi();

    string Make(string name, params byte[][] parts)
    {
        var path = Path.Combine(dir, name);
        File.WriteAllBytes(path, [.. parts.SelectMany(p => p)]);
        return path;
    }
    static byte[] U8(string s) => Encoding.UTF8.GetBytes(s);

    byte[] Merge(IEnumerable<string> paths, bool lineBreak = false, IReadOnlyList<string>? headers = null, string dest = "merged.txt")
    {
        var to = Path.Combine(dir, dest);
        FileMerge.Merge([.. paths.Select(FileMerge.Inspect)], to, lineBreak, headers, null, CancellationToken.None);
        return File.ReadAllBytes(to);
    }

    [Fact]
    public void InspectTellsEncodingBomAsciiAndLineBreak()
    {
        var plain = FileMerge.Inspect(Make("a.txt", U8("one\ntwo")));
        Assert.Equal((FileMerge.Kind.Utf8, false, true, "\n"), (plain.Kind, plain.Bom, plain.Ascii, plain.LineBreak));
        var bom = FileMerge.Inspect(Make("b.txt", Utf8Bom, U8("caf\u00e9\r\n")));
        Assert.Equal((FileMerge.Kind.Utf8, true, false, "\r\n"), (bom.Kind, bom.Bom, bom.Ascii, bom.LineBreak));
        var ansi = FileMerge.Inspect(Make("c.txt", Cp1252.GetBytes("\u20ac 5")));
        Assert.Equal((FileMerge.Kind.Ansi, false, "\r\n"), (ansi.Kind, ansi.Bom, ansi.LineBreak));
        var le = FileMerge.Inspect(Make("d.txt", [0xFF, 0xFE], Encoding.Unicode.GetBytes("x\ry")));
        Assert.Equal((FileMerge.Kind.Utf16LE, true, "\r"), (le.Kind, le.Bom, le.LineBreak));
        var be = FileMerge.Inspect(Make("e.txt", [0xFE, 0xFF], Encoding.BigEndianUnicode.GetBytes("x")));
        Assert.Equal(FileMerge.Kind.Utf16BE, be.Kind);
        Assert.Equal(FileMerge.Kind.Binary, FileMerge.Inspect(Make("f.bin", [0, 1, 2, 0, 0, 3])).Kind);
        Assert.True(FileMerge.Inspect(Make("g.txt")).Text);   // empty: text
    }

    [Fact]
    public void BytesInOrderAndOnlyTheFirstBom()
    {
        var a = Make("a.txt", Utf8Bom, U8("A"));
        var b = Make("b.txt", Utf8Bom, U8("B"));
        var c = Make("c.txt", U8("C"));
        Assert.Equal(U8("CAB"), Merge([c, a, b]));   // the first without a BOM: none
        Assert.Equal([.. Utf8Bom, .. U8("ABC")], Merge([a, b, c]));
    }

    [Fact]
    public void MixedEncodingsConvertedToTheFirstFiles()
    {
        var le = Make("le.txt", [0xFF, 0xFE], Encoding.Unicode.GetBytes("\u00e9"));
        var u8 = Make("u8.txt", U8("\u20ac"));
        var ansi = Make("ansi.txt", Cp1252.GetBytes("\u00fc"));
        var be = Make("be.txt", [0xFE, 0xFF], Encoding.BigEndianUnicode.GetBytes("z"));
        Assert.Equal([0xFF, 0xFE, .. Encoding.Unicode.GetBytes("\u00e9\u20ac\u00fcz")], Merge([le, u8, ansi, be]));
        // ANSI first and Unicode beyond ASCII after it: UTF-8, no BOM, nothing lost.
        Assert.Equal(U8("\u00fc\u00e9\u20ac"), Merge([ansi, le, u8]));
        // ANSI first and ASCII alone after it: ANSI stays.
        var ascii = Make("ascii.txt", U8("ok"));
        Assert.Equal(Cp1252.GetBytes("\u00fcok"), Merge([ansi, ascii]));
    }

    [Fact]
    public void LineBreakOnlyWhereMissingInTheFilesOwnStyle()
    {
        var a = Make("a.txt", U8("a\nb"));
        var b = Make("b.txt", U8("c\r\n"));
        var c = Make("c.txt", U8("d"));
        Assert.Equal(U8("a\nbc\r\nd"), Merge([a, b, c]));
        Assert.Equal(U8("a\nb\nc\r\nd"), Merge([a, b, c], lineBreak: true));
        Assert.Equal(U8("d\r\na\nb"), Merge([c, a], lineBreak: true));   // none in d: CRLF; none after the last
    }

    [Fact]
    public void HeadersBeforeEachFile()
    {
        var a = Make("a.txt", U8("x\n"));
        var b = Make("b.txt", U8("y"));
        Assert.Equal(U8("== a.txt\nx\n== b.txt\r\ny"), Merge([a, b], headers: ["== a.txt", "== b.txt"]));
        Assert.False(FileMerge.Fits(FileMerge.Kind.Ansi, "\u4e2d"));
        Assert.True(FileMerge.Fits(FileMerge.Kind.Ansi, "caf\u00e9"));
        Assert.True(FileMerge.Fits(FileMerge.Kind.Utf8, "\u4e2d"));
    }

    [Fact]
    public void BinaryFilesMergedAsTheyAre()
    {
        var bin = Make("a.bin", [0, 1, 2, 0]);
        var txt = Make("b.txt", Utf8Bom, U8("t"));
        Assert.Equal([0, 1, 2, 0, .. Utf8Bom, .. U8("t")], Merge([bin, txt], lineBreak: true, headers: ["h", "h"]));
    }

    [Fact]
    public void ACancelLeavesNothingAndAnExistingDestinationAsItWas()
    {
        var a = Make("a.txt", U8("a"));
        var dest = Make("merged.txt", U8("old"));
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => FileMerge.Merge([FileMerge.Inspect(a)], dest, false, null, null, cancel.Token));
        Assert.Equal(U8("old"), File.ReadAllBytes(dest));
        Assert.Equal(["a.txt", "merged.txt"], Directory.GetFiles(dir).Select(f => Path.GetFileName(f)!).Order().ToArray());
    }

    [Fact]
    public void AFileGoneMeanwhileFailsAndLeavesNothing()
    {
        var a = Make("a.txt", U8("a"));
        var info = FileMerge.Inspect(a);
        File.Delete(a);
        Assert.ThrowsAny<IOException>(() => FileMerge.Merge([info], Path.Combine(dir, "merged.txt"), false, null, null, CancellationToken.None));
        Assert.Empty(Directory.GetFiles(dir));
    }

    // ---------- web/merge.js ----------

    static readonly string Web = AppHost.FindProjectFolder(AppContext.BaseDirectory, "web")!;

    static JsonElement Js(string expr)
    {
        var engine = new Jint.Engine();
        engine.Execute(File.ReadAllText(Path.Combine(Web, "renamer.js")));
        engine.Execute(File.ReadAllText(Path.Combine(Web, "merge.js")));
        engine.Execute("""
            const item = name => ({ id: 'C:\\Logs\\Day\\' + name, name, folder: false, parent: 'Day', grandparent: 'Logs', value: () => '', raw: () => null });
            """);
        return JsonDocument.Parse(engine.Evaluate($"JSON.stringify({expr})").ToString()).RootElement;
    }

    [Fact]
    public void HeadersExpandTokensInMergeOrder()
    {
        Assert.Equal("""["--- a.log (Day) 01","--- b.txt (Day) 02"]""",
            Js("mergeHeaders([item('a.log'), item('b.txt')], '--- $N ($P) $01', 'dollar')").GetRawText());
        Assert.Equal("""["a.log 1","b.txt 2"]""", Js("mergeHeaders([item('a.log'), item('b.txt')], '[N].[E] [C]', 'bracket')").GetRawText());
    }

    [Fact]
    public void MoveKeepsTheRowInBounds()
    {
        Assert.Equal("""{"order":["b","a","c"],"at":0}""", Js("mergeMove(['a', 'b', 'c'], 1, -1)").GetRawText());
        Assert.Equal("""{"order":["a","c","b"],"at":2}""", Js("mergeMove(['a', 'b', 'c'], 1, 5)").GetRawText());
        Assert.Equal("""{"order":["a","b","c"],"at":0}""", Js("mergeMove(['a', 'b', 'c'], 0, -1)").GetRawText());
    }

    [Fact]
    public void DestinationProblems()
    {
        Assert.Equal("""[null,null,"not a full path to a file","not a full path to a file","not a name Windows takes","one of the files merged"]""",
            Js("""
                [mergeDestProblem('C:\\x\\merged.txt', []), mergeDestProblem('\\\\srv\\share\\m.txt', []), mergeDestProblem('merged.txt', []),
                 mergeDestProblem('C:\\x\\', []), mergeDestProblem('C:\\x\\a?.txt', []), mergeDestProblem('C:\\X\\A.TXT', ['c:\\x\\a.txt'])]
                """).GetRawText());
    }
}
