using System.Text.Json;
using System.Text.Json.Nodes;

namespace Foldex.Tests;

// Colouring sets (docs/plans/46-PLAN-colouring-sets.md): colouring.json (ColouringFile), the shipped set, the theme's
// colouring palette (ThemeFile), and the matching (web/colouring.js with web/filters.js under Jint).
public class ColouringTests : IDisposable
{
    static readonly string Web = AppHost.FindProjectFolder(AppContext.BaseDirectory, "web")!;
    static readonly string Defaults = AppHost.FindProjectFolder(AppContext.BaseDirectory, "defaults")!;
    readonly string dir = Path.Combine(Path.GetTempPath(), "foldex-colouring-" + Guid.NewGuid().ToString("N"));

    public ColouringTests() => Directory.CreateDirectory(dir);
    public void Dispose()
    {
        try { Directory.Delete(dir, true); } catch (IOException) { }
    }

    // A file cleaned: a set without a name or a second of a name left out; a colour that is no slot or #rrggbb left
    // out, an intensity kept between 0 and 100 (none: 100); bold and italic only when true or false; a default that
    // names no set: none.
    [Fact]
    public void TheFileIsCleaned()
    {
        var clean = ColouringFile.Clean(JsonNode.Parse("""
            { "sets": [
                { "name": " A ", "key": "Ctrl+Alt+1", "colourings": [
                  { "name": "x", "off": true, "text": { "slot": 2, "intensity": 140 }, "back": { "colour": "#AABBCC" },
                    "bold": true, "italic": "yes", "lines": [{ "field": "name" }] },
                  { "name": "y", "text": { "slot": 8 }, "back": { "colour": "red" } },
                  "not a colouring" ] },
                { "name": "a", "colourings": [] },
                { "colourings": [] } ],
              "default": "nope" }
            """));
        var sets = clean["sets"]!.AsArray();
        Assert.Single(sets);
        Assert.Equal("A", sets[0]!["name"]!.GetValue<string>());
        var c = sets[0]!["colourings"]!.AsArray();
        Assert.Equal(2, c.Count);
        Assert.Equal("""{"slot":2,"intensity":100}""", c[0]!["text"]!.ToJsonString());
        Assert.Equal("""{"colour":"#aabbcc","intensity":100}""", c[0]!["back"]!.ToJsonString());
        Assert.True(c[0]!["bold"]!.GetValue<bool>());
        Assert.Null(c[0]!["italic"]);
        Assert.True(c[0]!["off"]!.GetValue<bool>());
        Assert.Null(c[1]!["text"]);
        Assert.Null(c[1]!["back"]);
        Assert.Empty(c[1]!["lines"]!.AsArray());
        Assert.Null(clean["default"]);
    }

    // Yours replaces the shipped file whole; written, it is read back the same.
    [Fact]
    public void YoursReplacesTheShippedOne()
    {
        var shipped = Path.Combine(Defaults, ColouringFile.Name);
        Assert.Equal("Standard", ColouringFile.Load(dir, shipped)["sets"]![0]!["name"]!.GetValue<string>());
        var saved = ColouringFile.Save(dir, JsonNode.Parse("""{ "sets": [{ "name": "Mine", "colourings": [] }], "default": "Mine" }""")!);
        var loaded = ColouringFile.Load(dir, shipped);
        Assert.Equal(saved.ToJsonString(), loaded.ToJsonString());
        Assert.Equal("Mine", loaded["default"]!.GetValue<string>());
    }

    // The shipped set: archive files, hidden, system, compressed, encrypted, each by its attribute, from the palette.
    [Fact]
    public void TheShippedSetColoursByAttribute()
    {
        var set = ColouringFile.Load(dir, Path.Combine(Defaults, ColouringFile.Name))["sets"]![0]!;
        var attrs = set["colourings"]!.AsArray().Select(c => string.Concat(c!["lines"]![0]!["cond"]!["attrs"]!.AsObject().Select(a => a.Key))).ToList();
        Assert.Equal(["Z", "H", "S", "C", "E"], attrs);
        Assert.All(set["colourings"]!.AsArray(), c => Assert.NotNull(c!["text"]!["slot"]));
    }

    // Every theme has the palette (the base themes set it, the others build on them); a wrong one is reported.
    [Fact]
    public void EveryThemeHasThePalette()
    {
        var themes = ThemeFile.Load(dir)["themes"]!.AsObject();
        Assert.NotEmpty(themes);
        foreach (var (id, theme) in themes)
            for (var i = 0; i < ThemeFile.PaletteCount; i++) Assert.NotNull(theme!["vars"]![$"--colouring-{i}"]);
        var names = ThemeFile.Names(File.ReadAllText(Path.Combine(Web, "app.css")));
        Assert.DoesNotContain(names.Keys, n => n.StartsWith("colouring", StringComparison.Ordinal));
        var r = ThemeFile.Resolve(new Dictionary<string, (string, bool)> { ["t"] = ("""{ "name": "T", "colouringPalette": ["#000000"] }""", false) }, names);
        Assert.Contains(r["problems"]!.AsArray(), p => p!.GetValue<string>().Contains("colouringPalette"));
    }

    static JsonElement Run(string expr)
    {
        var engine = new Jint.Engine();
        engine.Execute(File.ReadAllText(Path.Combine(Web, "filters.js")));
        engine.Execute(File.ReadAllText(Path.Combine(Web, "colouring.js")));
        engine.Execute("""
            const kinds = { name: 'text', attributes: 'attrs', 'System.Title': 'text' };
            const kindOf = id => kinds[id] ?? 'text';
            const L = o => ({ ...newFilterLine(), ...o });
            const attr = (a, how = 'has') => L({ field: 'attributes', cond: { op: 'attrs', attrs: { [a]: how } } });
            const name = text => L({ cond: { op: 'wild', text } });
            const look = (colourings, x) => colouringLook(colouringTests({ colourings }, kindOf), x);
            """);
        return JsonDocument.Parse(engine.Evaluate($"JSON.stringify({expr})").ToString()).RootElement;
    }

    // The first colouring that matches and sets a property sets it; the others still set what it leaves unset; a
    // colouring switched off, without lines, with a problem or a Contents line colours nothing.
    [Fact]
    public void TheFirstColouringThatMatchesSetsEachProperty()
    {
        var r = Run("""
            (() => {
              const sql = { name: 'a.sql', folder: false, attributes: 'AR' }, txt = { name: 'b.txt', folder: false, attributes: 'A' };
              const set = [
                { name: 'off', off: true, text: { slot: 7 }, lines: [name('*')] },
                { name: 'none', text: { slot: 6 }, lines: [] },
                { name: 'broken', text: { slot: 5 }, lines: [L({ open: 1, cond: { op: 'wild', text: '*' } })] },
                { name: 'contents', text: { slot: 4 }, lines: [L({ field: 'contents', cond: { op: 'contains', text: 'x' } })] },
                { name: 'sql read-only', text: { slot: 3, intensity: 80 }, bold: true, lines: [name('*.sql'), attr('R')] },
                { name: 'all', text: { slot: 1 }, back: { colour: '#112233', intensity: 30 }, bold: false, italic: true, lines: [name('*')] },
              ];
              return [look(set, sql).look, look(set, txt).look];
            })()
            """);
        Assert.Equal("""[{"text":{"slot":3,"intensity":80},"bold":true,"back":{"colour":"#112233","intensity":30},"italic":true},{"text":{"slot":1},"back":{"colour":"#112233","intensity":30},"bold":false,"italic":true}]""",
            r.GetRawText());
    }

    // A filter waiting for a value not read yet (a Windows property): no look from it, and `wait` so it is not kept.
    [Fact]
    public void AWaitingFilterIsNotKept()
    {
        var r = Run("""
            [look([{ name: 't', text: { slot: 0 }, lines: [L({ field: 'System.Title', cond: { op: 'has' } })] }], { name: 'a.doc', folder: false, attributes: '' }),
             colouringCss({ slot: 2 }), colouringCss({ colour: '#123456' })]
            """);
        Assert.Equal("""[{"look":{},"wait":true},"var(--colouring-2)","#123456"]""", r.GetRawText());
    }
}
