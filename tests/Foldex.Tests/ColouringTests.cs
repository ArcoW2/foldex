using System.Text.Json;
using System.Text.Json.Nodes;

namespace Foldex.Tests;

// Colouring sets (docs/plans/executed/46-PLAN-colouring-sets.md): colouring.json (ColouringFile), the shipped set, the theme's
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

    // A file cleaned: a set without a name or a second of a name left out; a colour that is no known name, slot or
    // #rrggbb left out, a slot kept before read as its Contrast name, an intensity kept between 0 and 100 (none: 100);
    // bold and italic only when true or false; a default that names no set: none.
    [Fact]
    public void TheFileIsCleaned()
    {
        var clean = ColouringFile.Clean(JsonNode.Parse("""
            { "sets": [
                { "name": " A ", "key": "Ctrl+Alt+1", "colourings": [
                  { "name": "x", "off": true, "text": { "slot": 2, "intensity": 140 }, "back": { "colour": "#AABBCC" },
                    "bold": true, "italic": "yes", "lines": [{ "field": "name" }] },
                  { "name": "y", "text": { "slot": 8 }, "back": { "colour": "red" } },
                  { "name": "z", "columns": ["size", "icon", 3, "size"], "text": { "named": "dimText", "intensity": 40 }, "back": { "named": "pink" } },
                  "not a colouring" ] },
                { "name": "a", "colourings": [] },
                { "colourings": [] } ],
              "default": "nope" }
            """));
        var sets = clean["sets"]!.AsArray();
        Assert.Single(sets);
        Assert.Equal("A", sets[0]!["name"]!.GetValue<string>());
        var c = sets[0]!["colourings"]!.AsArray();
        Assert.Equal(3, c.Count);
        Assert.Equal("""{"named":"orange","intensity":100}""", c[0]!["text"]!.ToJsonString());
        Assert.Equal("""{"colour":"#aabbcc","intensity":100}""", c[0]!["back"]!.ToJsonString());
        Assert.True(c[0]!["bold"]!.GetValue<bool>());
        Assert.Null(c[0]!["italic"]);
        Assert.True(c[0]!["off"]!.GetValue<bool>());
        Assert.Null(c[1]!["text"]);
        Assert.Null(c[1]!["back"]);
        Assert.Empty(c[1]!["lines"]!.AsArray());
        Assert.Equal("""{"named":"dimText","intensity":40}""", c[2]!["text"]!.ToJsonString());
        Assert.Null(c[2]!["back"]);
        Assert.Equal("""["size","icon"]""", c[2]!["columns"]!.ToJsonString());
        Assert.Null(c[0]!["columns"]);
        Assert.Null(clean["default"]);
    }

    // A background's corners (0 square to 100 fully round): kept as a whole number within 0 to 100, left out when
    // square or not a number; only on a background that is kept.
    [Fact]
    public void ABackgroundsCornersAreKept()
    {
        var clean = ColouringFile.Clean(JsonNode.Parse("""
            { "sets": [ { "name": "A", "colourings": [
                { "name": "a", "back": { "colour": "#112233", "round": 40.4 } },
                { "name": "b", "back": { "named": "accent", "round": 250 } },
                { "name": "c", "back": { "colour": "#112233", "round": 0 } },
                { "name": "d", "back": { "colour": "#112233", "round": "much" } },
                { "name": "e", "back": { "colour": "nope", "round": 50 } } ] } ] }
            """));
        var c = clean["sets"]![0]!["colourings"]!.AsArray();
        Assert.Equal("""{"colour":"#112233","intensity":100,"round":40}""", c[0]!["back"]!.ToJsonString());
        Assert.Equal("""{"named":"accent","intensity":100,"round":100}""", c[1]!["back"]!.ToJsonString());
        Assert.Null(c[2]!["back"]!["round"]);
        Assert.Null(c[3]!["back"]!["round"]);
        Assert.Null(c[4]!["back"]);
    }

    // The shipped sets stand beside yours (3.9): marked shipped and first; yours after them, written without them; a set
    // of yours with a shipped set's name is yours; the default may be a shipped set's; without a file of yours, the
    // shipped default.
    [Fact]
    public void TheShippedSetsStandBesideYours()
    {
        var shipped = Path.Combine(Defaults, ColouringFile.Name);
        var first = ColouringFile.Load(dir, shipped);
        Assert.Equal("Standard", first["sets"]![0]!["name"]!.GetValue<string>());
        Assert.True(first["sets"]![0]!["shipped"]!.GetValue<bool>());
        Assert.Equal("Standard", first["default"]!.GetValue<string>());
        // Saved as the page sends it: the shipped set with yours; only yours written.
        var sets = first["sets"]!.AsArray().Select(x => x!.DeepClone()).ToList();
        sets.Add(JsonNode.Parse("""{ "name": "Mine", "colourings": [] }"""));
        var saved = ColouringFile.Save(dir, new JsonObject { ["sets"] = new JsonArray([.. sets]), ["default"] = "Standard" }, shipped);
        Assert.DoesNotContain("\"Standard\"", File.ReadAllText(Path.Combine(dir, ColouringFile.Name)).Replace("\"default\": \"Standard\"", ""));
        Assert.Equal(["Standard", "Mine"], saved["sets"]!.AsArray().Select(x => x!["name"]!.GetValue<string>()));
        Assert.Equal("Standard", saved["default"]!.GetValue<string>());
        Assert.Null(saved["sets"]![1]!["shipped"]);
        Assert.Equal(saved.ToJsonString(), ColouringFile.Load(dir, shipped).ToJsonString());
        // A set of yours named as a shipped one: yours, the shipped one left out.
        var own = ColouringFile.Save(dir, JsonNode.Parse("""{ "sets": [{ "name": "standard", "colourings": [] }], "default": null }""")!, shipped);
        Assert.Single(own["sets"]!.AsArray());
        Assert.Null(own["sets"]![0]!["shipped"]);
        Assert.Null(own["default"]);
    }

    // Shown in the list: the sets left out of the drop-down and the menus, by name in colouring.json's hidden, a shipped
    // set's too (it is not saved); kept through a save and a load, each as its set has it; a name of no set left out;
    // absent when none.
    [Fact]
    public void TheSetsNotShownInTheListAreKeptByName()
    {
        var shipped = Path.Combine(Defaults, ColouringFile.Name);
        var sets = ColouringFile.Load(dir, shipped)["sets"]!.AsArray().Select(x => x!.DeepClone()).ToList();
        sets.Add(JsonNode.Parse("""{ "name": "Mine", "colourings": [] }""")!);
        var saved = ColouringFile.Save(dir, new JsonObject { ["sets"] = new JsonArray([.. sets]), ["default"] = null,
            ["hidden"] = JsonNode.Parse("""["standard", "Mine", "Gone", "mine"]""") }, shipped);
        Assert.Equal("""["Standard","Mine"]""", saved["hidden"]!.ToJsonString());
        Assert.Equal(saved.ToJsonString(), ColouringFile.Load(dir, shipped).ToJsonString());
        var shown = ColouringFile.Save(dir, new JsonObject { ["sets"] = new JsonArray([.. sets.Select(x => x.DeepClone())]), ["hidden"] = new JsonArray() }, shipped);
        Assert.Null(shown["hidden"]);
        Assert.DoesNotContain("hidden", File.ReadAllText(Path.Combine(dir, ColouringFile.Name)));
    }

    // The shipped set (3.9): Standard, the default for new panes; every colouring with lines and a named text colour,
    // so it reads in every theme; the attribute ones as they were.
    [Fact]
    public void TheShippedSetIsStandardWithNamedColours()
    {
        var file = ColouringFile.Load(dir, Path.Combine(Defaults, ColouringFile.Name));
        var set = file["sets"]![0]!;
        Assert.Equal("Standard", file["default"]!.GetValue<string>());
        Assert.All(set["colourings"]!.AsArray(), c =>
        {
            Assert.NotEmpty(c!["lines"]!.AsArray());
            Assert.NotNull(c["text"]!["named"]);
        });
        var names = set["colourings"]!.AsArray().Select(c => c!["name"]!.GetValue<string>()).ToList();
        Assert.Contains("Archive files", names);
        Assert.Contains("Hidden", names);
    }

    // Every theme has every Contrast colour (the base themes set them, the others build on them), and each reads as
    // text on the theme's background: a contrast ratio of at least 4.5:1 (WCAG's for normal text); a wrong name or
    // colour is reported, a name a theme changes is its own and the rest its base's.
    [Fact]
    public void EveryThemeHasTheContrastColoursAndTheyRead()
    {
        var loaded = ThemeFile.Load(dir);
        var themes = loaded["themes"]!.AsObject();
        Assert.NotEmpty(themes);
        Assert.Empty(loaded["problems"]!.AsArray());
        var poor = new List<string>();
        foreach (var (id, theme) in themes)
        {
            var bg = theme!["vars"]!["--bg"]!.GetValue<string>();
            foreach (var name in ThemeFile.ContrastNames)
            {
                var colour = theme["vars"]![$"--colouring-{name}"]!.GetValue<string>();
                if (Contrast(colour, bg) < 4.5) poor.Add($"{id} {name} {colour} on {bg}: {Contrast(colour, bg):0.0}");
            }
        }
        Assert.Empty(poor);
        var names = ThemeFile.Names(File.ReadAllText(Path.Combine(Web, "app.css")));
        Assert.DoesNotContain(names.Keys, n => n.StartsWith("colouring", StringComparison.Ordinal));
        var r = ThemeFile.Resolve(new Dictionary<string, (string, bool)>
        {
            ["b"] = ("""{ "name": "B", "colouringColours": { "blue": "#000001", "green": "#000002", "orange": "#000003", "red": "#000004", "purple": "#000005", "teal": "#000006", "gold": "#000007", "grey": "#000008" } }""", false),
            ["t"] = ("""{ "name": "T", "base": "b", "colouringColours": { "gold": "#112233", "pink": "#ff00ff", "red": "nope" } }""", false),
        }, names);
        Assert.Equal(2, r["problems"]!.AsArray().Count);
        var t = r["themes"]!["t"]!["vars"]!;
        Assert.Equal("#112233", t["--colouring-gold"]!.GetValue<string>());
        Assert.Equal("#000004", t["--colouring-red"]!.GetValue<string>());
    }

    // The WCAG contrast ratio of two #rrggbb colours.
    static double Contrast(string a, string b)
    {
        static double Lum(string h)
        {
            double C(int i) { var c = Convert.ToInt32(h.Substring(1 + 2 * i, 2), 16) / 255.0; return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
            return 0.2126 * C(0) + 0.7152 * C(1) + 0.0722 * C(2);
        }
        var (x, y) = (Lum(a), Lum(b));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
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
            const Places = ['icon', 'name', 'size'];
            const look = (colourings, x, places = Places) => colouringLook(colouringTests({ colourings }, kindOf), x, places);
            const line = (colourings, x) => look(colourings, x).parts?.line ?? {};
            const at = (colourings, x, col) => look(colourings, x).parts?.at(col) ?? {};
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
              return [at(set, sql, 'name'), at(set, txt, 'size')];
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
             colouringCss({ slot: 2 }), colouringCss({ named: 'gold' }), colouringCss({ named: 'dimText' }), colouringCss({ named: 'pink' }), colouringCss({ colour: '#123456' })]
            """);
        Assert.Equal("""[{"parts":null,"wait":true},"var(--colouring-orange)","var(--colouring-gold)","var(--fg-dim)",null,"#123456"]""", r.GetRawText());
    }

    // A colouring for a selection of columns (3.1, 3.7): its look only there, not on the full line; for the others the
    // full line's colourings; one item two colours in two columns; the icon a place of its own; nothing ticked: nowhere.
    [Fact]
    public void AColouringForColumnsColoursOnlyThose()
    {
        var r = Run("""
            (() => {
              const x = { name: 'a.cs', folder: false, attributes: 'A' };
              const set = [
                { name: 'size', columns: ['size'], text: { named: 'red' }, back: { named: 'gold', intensity: 20 }, lines: [name('*.cs')] },
                { name: 'icon', columns: ['icon'], back: { named: 'teal' }, lines: [name('*')] },
                { name: 'none', columns: [], text: { named: 'grey' }, lines: [name('*')] },
                { name: 'all', text: { named: 'blue' }, bold: true, lines: [name('*')] },
              ];
              return [line(set, x), at(set, x, 'size'), at(set, x, 'name'), at(set, x, 'icon')];
            })()
            """);
        Assert.Equal("""[{},{"text":{"named":"red"},"back":{"named":"gold","intensity":20},"bold":true},{"text":{"named":"blue"},"bold":true},{"back":{"named":"teal"}}]""",
            r.GetRawText());
    }

    // A colouring is tested only while it could still fill something empty in a place drawn (3.6): once every place
    // has what the later colourings set, their filters do not run; a place not drawn does not keep them running.
    [Fact]
    public void ACellThatHasItsColourIsDoneAndSoIsTheItem()
    {
        var r = Run("""
            (() => {
              const calls = [];
              const t = (name, c) => ({ test: () => { calls.push(name); return true; }, c: { name, ...c } });
              const tests = [
                t('all', { text: { named: 'blue' }, back: { named: 'grey' } }),
                t('size text', { columns: ['size'], text: { named: 'red' } }),
                t('size bold', { columns: ['size'], bold: true }),
                t('hidden column', { columns: ['modified'], italic: true }),
                t('all text', { text: { named: 'gold' } }),
              ];
              const r = colouringLook(tests, {}, ['icon', 'name', 'size']);
              return [calls, r.parts.at('size'), r.parts.line];
            })()
            """);
        Assert.Equal("""[["all","size bold"],{"text":{"named":"blue"},"back":{"named":"grey"},"bold":true},{"back":{"named":"grey"}}]""",
            r.GetRawText());
    }

    // A hard link (3.13) is a slow attribute: a line on K waits for Foldex.HardLinks, then takes a file with more than
    // one name; a folder never has it; the line needs that property read.
    [Fact]
    public void AHardLinkIsASlowAttribute()
    {
        var r = Run("""
            (() => {
              const k = attr('K'), notK = attr('K', 'not');
              const t = (line, x) => filterLine(line, x, kindOf, Date.now());
              const file = (n) => ({ name: 'a.txt', folder: false, attributes: 'A', ...(n ? { props: { 'Foldex.HardLinks': [String(n), n] } } : {}) });
              return [t(k, file()), t(k, file(2)), t(k, file(1)), t(notK, file(1)), t(k, { name: 'd', folder: true, attributes: '' }),
                filterLineFields(k), filterLineFields(attr('R'))];
            })()
            """);
        Assert.Equal("""["wait",true,false,true,false,["attributes","Foldex.HardLinks"],["attributes"]]""", r.GetRawText());
    }

    // Selection contrast (3.7): the ratio of two computed colours, rgb() or color(srgb); black on white 21, a colour on
    // itself 1, what cannot be read none.
    [Fact]
    public void TheContrastOfComputedColours()
    {
        var r = Run("""
            [colouringContrast('rgb(0, 0, 0)', 'rgb(255, 255, 255)'), colouringContrast('color(srgb 0.5 0.5 0.5)', 'rgba(128, 128, 128, 0.5)') < 1.01,
             colouringContrast('rgb(0, 0, 0)', 'transparent')]
            """);
        Assert.Equal("""[21,true,null]""", r.GetRawText());
    }
}
