using System.Text.Json;

namespace Foldex.Tests;

// Filter sets (docs/plans/executed/32-PLAN-filter-sets.md 3.1, 3.2): web/filters.js under Jint. Items as a listing has
// them (name, folder, size, modified, attributes, props); "now" fixed.
public class FiltersTests
{
    static readonly string Source = File.ReadAllText(Path.Combine(AppHost.FindProjectFolder(AppContext.BaseDirectory, "web")!, "filters.js"));

    // Items: a folder, a text file, a photo with GPS and a date taken, a photo without (its location 0, 0: none), a
    // hidden temp file, a drive.
    const string Setup = """
        const now = new Date(2026, 10, 17, 12, 0).getTime(), day = 86400e3;
        const kinds = { name: 'text', size: 'size', modified: 'date', attributes: 'attrs', scm: 'list', scmSystem: 'list', gps: 'flag',
          'System.Photo.DateTaken': 'date', 'System.Image.HorizontalSize': 'number', ext: 'text', total: 'size' };
        const kindOf = id => kinds[id] ?? 'text';
        const items = [
          { name: 'src', folder: true, modified: now - 2 * day, attributes: 'D' },
          { name: 'notes.txt', folder: false, size: 1200, modified: now - 10 * day, attributes: 'A', ext: 'txt', props: {} },
          { name: 'beach.jpg', folder: false, size: 3e6, modified: now - day, attributes: 'A', ext: 'jpg',
            props: { 'System.GPS.LatitudeDecimal': ['52.0', 52.0], 'System.GPS.LongitudeDecimal': ['4.3', 4.3],
              'System.Photo.DateTaken': ['1-3-2025', new Date(2025, 2, 1).getTime()] } },
          { name: 'old.jpg', folder: false, size: 2e6, modified: now - 400 * day, attributes: 'A', ext: 'jpg',
            props: { 'System.GPS.LatitudeDecimal': ['0', 0], 'System.GPS.LongitudeDecimal': ['0', 0], 'System.Photo.DateTaken': null } },
          { name: 'x.tmp', folder: false, size: 10, modified: now - 3 * day, attributes: 'AH', ext: 'tmp', props: {} },
          { name: 'C:', folder: true, total: 5e11, attributes: '' },
        ];
        const L = (o, join = 'and') => ({ ...newFilterLine(join), ...o });
        const shown = set => items.filter(x => filterTestOf(set, kindOf, now)(x) === true).map(x => x.name);
        """;

    static JsonElement Run(string expr)
    {
        var engine = new Jint.Engine();
        engine.Execute(Source);
        engine.Execute(Setup);
        return JsonDocument.Parse(engine.Evaluate($"JSON.stringify({expr})").ToString()).RootElement;
    }

    static string Shown(string lines) => Run($"shown({{ lines: [{lines}] }})").GetRawText();

    // A line's "or ... is empty" (orEmpty) gone (FilterLines.cs): read as the line Or "has no value" in brackets; with
    // Not, Not the line And "has a value". The same items pass as the line did: Ext is txt or empty passed notes.txt and
    // what has no extension; with Not, the files with another one. A folder has no extension to test: the line left out,
    // so it passes (src, C:) either way, as before. After an And line, the brackets keep it.
    [Fact]
    public void ALinesOrEmptyIsTwoLinesThatPassTheSame()
    {
        static string Converted(bool not)
        {
            var lines = System.Text.Json.Nodes.JsonNode.Parse($$"""
                [ { "join": "and", "open": 0, "close": 0, "not": false, "folders": true, "files": true, "field": "name", "cond": { "op": "wild", "text": "*" } },
                  { "join": "and", "open": 0, "close": 0, "not": {{(not ? "true" : "false")}}, "folders": true, "files": true, "field": "ext",
                    "cond": { "op": "is", "text": "txt" }, "orEmpty": true } ]
                """)!;
            Assert.True(FilterLines.WithoutOrEmpty(lines));
            Assert.DoesNotContain("orEmpty", lines.ToJsonString());
            return lines.ToJsonString();
        }
        Assert.Equal("""["src","notes.txt","C:"]""", Shown(Converted(false)[1..^1]));
        Assert.Equal("""["src","beach.jpg","old.jpg","x.tmp","C:"]""", Shown(Converted(true)[1..^1]));
        // Off, or on a line that tests "has" or "has no value": only the key goes.
        var off = System.Text.Json.Nodes.JsonNode.Parse("""[ { "field": "ext", "cond": { "op": "is", "text": "txt" }, "orEmpty": false } ]""")!;
        Assert.True(FilterLines.WithoutOrEmpty(off));
        Assert.Equal("""[{"field":"ext","cond":{"op":"is","text":"txt"}}]""", off.ToJsonString());
    }

    [Fact]
    public void TextByWildcardsRegexContainsAndIs()
    {
        Assert.Equal("""["notes.txt","x.tmp"]""", Shown("L({ folders: false, cond: { op: 'wild', text: '*.txt;*.tmp' } })"));
        Assert.Equal("""["beach.jpg","old.jpg"]""", Shown("L({ folders: false, cond: { op: 'regex', text: '\\\\.JPG$' } })"));
        Assert.Equal("""["beach.jpg"]""", Shown("L({ cond: { op: 'contains', text: 'EAC' } })"));
        Assert.Equal("""["notes.txt"]""", Shown("L({ cond: { op: 'is', text: 'Notes.TXT' } })"));
        // As in Windows: ".*" at the end matches a name without a dot too.
        Assert.Equal("[true,true,false,false]", Run("['KING_568', 'king_1.txt', 'kong_1', 'txt'].map((n, k) => wildTest(k < 3 ? 'king_*.*' : '*.txt')(n))").GetRawText());
    }

    // An archive shown as a folder is a file to a filter, with the attribute Z (docs/plans/executed/46-PLAN-colouring-sets.md 3.4).
    [Fact]
    public void AnArchiveIsAFileWithAnAttributeOfItsOwn()
    {
        var r = Run("""
            (() => {
              const zip = { name: 'b.zip', folder: true, archive: true, size: 900, attributes: 'AZ', ext: 'zip', props: {} };
              const test = lines => [zip, items[0], items[1]].map(x => filterTestOf({ lines }, kindOf, now)(x) === true);
              return [test([L({ folders: false, cond: { op: 'wild', text: '*' } })]),
                test([L({ files: false, cond: { op: 'wild', text: '*' } })]),
                test([L({ field: 'attributes', cond: { op: 'attrs', attrs: { Z: 'has' } } })]),
                test([L({ field: 'attributes', cond: { op: 'attrs', attrs: { Z: 'not' } } })]),
                test([L({ field: 'size', cond: { op: 'range', from: 500, to: null } })]),
                FilterAttributes.map(a => a[0]).join('')];
            })()
            """);
        Assert.Equal("""[[true,false,true],[false,true,false],[true,false,false],[false,true,true],[true,true,true],"RHSACELJWXKOZ"]""", r.GetRawText());
    }

    // A folder has no size: a line on Size is left out for it (it shows); a drive's Total size is only a drive's.
    [Fact]
    public void NumberRangesAndFieldsThatDoNotApply()
    {
        Assert.Equal("""["src","notes.txt","x.tmp","C:"]""", Shown("L({ field: 'size', cond: { op: 'range', from: null, to: 1e6 } })"));
        Assert.Equal("""["src","notes.txt","beach.jpg","old.jpg","x.tmp","C:"]""", Shown("L({ field: 'total', cond: { op: 'range', from: 1e11, to: null } })"));
        Assert.Equal("""["src","notes.txt","beach.jpg","old.jpg","x.tmp"]""", Shown("L({ field: 'total', cond: { op: 'range', from: 1e12, to: null } })"));
    }

    [Fact]
    public void DatesAbsoluteAndRelativeEitherEndOpen()
    {
        Assert.Equal("""["src","beach.jpg","x.tmp","C:"]""", Shown("L({ field: 'modified', cond: { op: 'range', from: { rel: 7, unit: 'days' }, to: null } })"));
        Assert.Equal("""["old.jpg","C:"]""", Shown("L({ field: 'modified', cond: { op: 'range', from: null, to: { rel: 1, unit: 'years' } } })"));
        Assert.Equal("""["notes.txt","C:"]""", Shown("L({ field: 'modified', cond: { op: 'range', from: { abs: '2026-11-07' }, to: { abs: '2026-11-07' } } })"));
        Assert.Equal("""["src","C:"]""", Shown("L({ field: 'modified', cond: { op: 'range', from: { abs: '2026-11-15T00:00' }, to: { abs: '2026-11-15T23:59' } } })"));
    }

    // Relative to now in the future too (ahead): from 3 days ago to 1 day from now; nothing is modified from tomorrow on.
    [Fact]
    public void DatesFromNow()
    {
        Assert.Equal("""["src","beach.jpg","x.tmp","C:"]""", Shown("L({ field: 'modified', cond: { op: 'range', from: { rel: 3, unit: 'days' }, to: { rel: 1, unit: 'days', ahead: true } } })"));
        Assert.Equal("""["C:"]""", Shown("L({ field: 'modified', cond: { op: 'range', from: { rel: 1, unit: 'days', ahead: true } } })"));
        Assert.Equal("\"Date modified from 2 weeks from now\"", Run("filterLineText(L({ field: 'modified', cond: { op: 'range', from: { rel: 2, unit: 'weeks', ahead: true } } }), id => 'Date modified')").GetRawText());
    }

    // A value of its own: a date on a day (today, a day, n days ago or from now), a number that is one.
    [Fact]
    public void ADateOnADayAndANumberThatIs()
    {
        Assert.Equal("""["beach.jpg","C:"]""", Shown("L({ field: 'modified', cond: { op: 'on', day: { rel: 1 } } })"));
        Assert.Equal("""["C:"]""", Shown("L({ field: 'modified', cond: { op: 'on', day: { rel: 0 } } })"));
        Assert.Equal("""["notes.txt","C:"]""", Shown("L({ field: 'modified', cond: { op: 'on', day: { abs: '2026-11-07' } } })"));
        Assert.Equal("""["src","notes.txt","C:"]""", Shown("L({ field: 'size', cond: { op: 'is', value: 1200 } })"));
        Assert.Equal("""["Date modified is today","Size is 1200","Name is a.txt"]""", Run("""
            [filterLineText(L({ field: 'modified', cond: { op: 'on', day: { rel: 0 } } }), id => id === 'modified' ? 'Date modified' : 'Size'),
             filterLineText(L({ field: 'size', cond: { op: 'is', value: 1200 } }), id => 'Size'),
             filterLineText(L({ cond: { op: 'is', text: 'a.txt' } }), id => 'Name')]
            """).GetRawText());
    }

    // A photo without a date taken: only with "has no value" (on a line of its own, Or, in brackets); GPS: has a value.
    [Fact]
    public void EmptyValuesOrEmptyAndHasAValue()
    {
        Assert.Equal("""["src","beach.jpg"]""", Shown("L({ field: 'System.Photo.DateTaken', cond: { op: 'range', from: { abs: '2025-01-01' } } })").Replace(",\"C:\"", ""));
        Assert.Equal("""["src","beach.jpg","old.jpg","C:"]""", Shown("L({ field: 'System.Photo.DateTaken', cond: { op: 'range', from: { abs: '2025-01-01' } }, open: 1 }), L({ field: 'System.Photo.DateTaken', cond: { op: 'none' }, close: 1 }, 'or'), L({ field: 'ext', cond: { op: 'wild', text: 'jpg' } })"));
        Assert.Equal("""["src","beach.jpg","C:"]""", Shown("L({ field: 'gps', cond: { op: 'has' } })"));
        Assert.Equal("""["src","old.jpg","C:"]""", Shown("L({ field: 'gps', cond: { op: 'none' } })"));
    }

    [Fact]
    public void AttributesFoldersFilesAndNot()
    {
        Assert.Equal("""["x.tmp"]""", Shown("L({ field: 'attributes', cond: { op: 'attrs', attrs: { H: 'has' } } })"));
        Assert.Equal("""["src","notes.txt","beach.jpg","old.jpg","C:"]""", Shown("L({ not: true, folders: false, field: 'name', cond: { op: 'wild', text: '*.tmp;*.bak' } })"));
        Assert.Equal("""["src","C:"]""", Shown("L({ files: false, cond: { op: 'has' } })"));
    }

    // The plan's examples: images with GPS; every folder, files of this week; And before Or; brackets.
    [Fact]
    public void CombiningAndBeforeOrBracketsAndTheExamples()
    {
        Assert.Equal("""["beach.jpg"]""", Shown("L({ folders: false, field: 'ext', cond: { op: 'wild', text: 'jpg;heic' } }), L({ folders: false, field: 'gps', cond: { op: 'has' } })"));
        Assert.Equal("""["src","beach.jpg","x.tmp","C:"]""", Shown("L({ files: false, cond: { op: 'has' } }), L({ folders: false, field: 'modified', cond: { op: 'range', from: { rel: 7, unit: 'days' } } }, 'or')"));
        // A Or B And C: A Or (B And C).
        const string a = "L({ cond: { op: 'is', text: 'notes.txt' } })";
        const string b = "L({ cond: { op: 'wild', text: '*.jpg' } }, 'or')";
        const string c = "L({ field: 'size', cond: { op: 'range', from: 25e5 } })";
        Assert.Equal("""["notes.txt","beach.jpg"]""", Shown($"{a}, {b}, {c}"));
        Assert.Equal("""["beach.jpg"]""", Shown($"{{ ...{a}, open: 1 }}, {{ ...{b}, close: 1 }}, {c}"));
    }

    [Fact]
    public void ProblemsAndEmptySets()
    {
        var r = Run("""
            [filterProblem({ lines: [L({ close: 1 })] }), filterProblem({ lines: [L({ open: 2 }), L({ close: 1 })] }),
             filterProblem({ lines: [L({ cond: { op: 'regex', text: '(' } })] }) !== null, filterProblem({ lines: [] }),
             shown({ lines: [] }).length, shown({ lines: [L({ cond: { op: 'is', text: 'x' } })], off: true }).length,
             shown({ lines: [L({ close: 1 })] }).length]
            """);
        Assert.Equal("""["Line 1 closes a bracket that was not opened.","1 bracket is not closed.",true,null,6,6,6]""", r.GetRawText());
    }

    // filters.json: the kept sets (one without a name, or a second with the same name, left out), the temporary
    // filter's lines, defaults only of kept sets; the head's text of the temporary filter.
    [Fact]
    public void TheFileKeepsTheSetsTheTemporaryFilterAndTheDefaults()
    {
        var clean = FiltersFile.Clean(System.Text.Json.Nodes.JsonNode.Parse("""
            { "sets": [ { "name": "Exes", "lines": [ { "field": "ext" } ], "key": "ctrl+alt+e" }, { "name": "", "lines": [] },
                        { "name": "exes", "lines": [] } ],
              "temp": { "lines": [ { "field": "name" } ] }, "rootDefault": "Exes", "childDefault": "Gone" }
            """));
        var expected = System.Text.Json.Nodes.JsonNode.Parse("""
            {"sets":[{"name":"Exes","lines":[{"field":"ext"}],"key":"Ctrl+Alt+E"}],"temp":{"lines":[{"field":"name"}]},"rootDefault":"Exes","childDefault":null}
            """);
        Assert.True(System.Text.Json.Nodes.JsonNode.DeepEquals(expected, clean), clean.ToJsonString());
        Assert.Equal("\"temp\"", Run("filterHeadText({ temp: true, lines: [L({})] })").GetRawText());
    }

    // Shown in the list: a set left out of the drop-down and the menus kept as hidden: true through a save and a load;
    // shown, no mark at all (never hidden: false).
    [Fact]
    public void ASetNotShownInTheListKeepsItsMark()
    {
        var dir = Path.Combine(Path.GetTempPath(), "foldex-filters-" + Guid.NewGuid().ToString("N"));
        try
        {
            FiltersFile.Save(dir, System.Text.Json.Nodes.JsonNode.Parse("""
                { "sets": [ { "name": "A", "lines": [], "hidden": true }, { "name": "B", "lines": [], "hidden": false } ] }
                """)!);
            var sets = FiltersFile.Load(dir)["sets"]!.AsArray();
            Assert.True(sets[0]!["hidden"]!.GetValue<bool>());
            Assert.Null(sets[1]!["hidden"]);
            Assert.DoesNotContain("false", File.ReadAllText(Path.Combine(dir, FiltersFile.Name)));
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    // A value not read yet (a property, the source control letters): the item waits; a filter of before is Folders Or Files by name.
    [Fact]
    public void WaitingForAValueAndAFilterOfBefore()
    {
        var r = Run("""
            [filterTestOf({ lines: [L({ field: 'System.Photo.DateTaken', cond: { op: 'has' } })] }, kindOf, now)({ name: 'a.jpg', folder: false }),
             filterTestOf({ lines: [L({ field: 'scm', cond: { op: 'in', values: ['Locked'] } })] }, kindOf, now)({ name: 'a.cs', folder: false, scm: 'ML' }),
             shown(filterOfPattern('*.txt')), filterHeadText(filterOfPattern('*.txt')), filterHeadText({ name: 'Sources', lines: [L({})] }),
             filterLineText(L({ not: true, folders: false, cond: { op: 'wild', text: '*.tmp' } }), id => id === 'name' ? 'Name' : id)]
            """);
        Assert.Equal("""["wait",true,["src","notes.txt","C:"],"Filter","Sources","Not Files, Name matches *.tmp"]""", r.GetRawText());
    }

    // The facts of an item's folder (docs/plans/executed/50-PLAN-source-control-column.md 3.6): Source control system, Folder holds,
    // Above holds, each waiting while not known; an item with two words; the old id git read as scm (3.5).
    [Fact]
    public void FolderFactsTwoWordsAndTheOldId()
    {
        var r = Run("""
            (() => {
              const facts = { scm: 'svn', holds: { 'folderHolds:*.csproj': true, 'aboveHolds:*.sln': false } };
              const a = { name: 'a.cs', folder: false, facts, scm: 'ML' }, b = { name: 'b', folder: true, facts: { scm: null, holds: {} } },
                c = { name: 'c.cs', folder: false };
              const t = lines => [a, b, c].map(x => filterTestOf({ lines }, kindOf, now)(x));
              return [
                t([L({ field: 'scmSystem', cond: { op: 'has' } })]),
                t([L({ field: 'scmSystem', cond: { op: 'in', values: ['SVN'] } })]),
                t([L({ field: 'folderHolds', cond: { op: 'wild', text: '*.csproj' } })]),
                t([L({ field: 'aboveHolds', cond: { op: 'wild', text: '*.sln' } }), L({ field: 'folderHolds', cond: { op: 'wild', text: '*.csproj' } }, 'or')]),
                t([L({ field: 'scm', cond: { op: 'in', values: ['Modified'] } })]),
                filterLineText(L({ field: 'aboveHolds', cond: { op: 'wild', text: '*.sln' } }), id => id),
                gitToScm({ columns: [{ id: 'git' }], sort: [{ id: 'git' }], lines: [{ field: 'git' }], colourings: [{ columns: ['git', 'name'] }] }),
                // Outside any working copy, its folder's facts not asked: its letters came (none, no system), so it has none.
                filterTestOf({ lines: [L({ field: 'scmSystem', cond: { op: 'none' } })] }, kindOf, now)({ name: 'd', folder: true, scm: null, scmSystem: null }),
              ];
            })()
            """);
        Assert.Equal("""[[true,false,"wait"],[true,false,"wait"],[true,"wait","wait"],[true,"wait","wait"],[true,"wait","wait"],"aboveHolds *.sln",{"columns":[{"id":"scm"}],"sort":[{"id":"scm"}],"lines":[{"field":"scm"}],"colourings":[{"columns":["scm","name"]}]},true]""",
            r.GetRawText());
    }

    // The full path as one text (wildcards, a regex); folders that pass with what they hold, as deep as it goes, and
    // with another line for the files in them; Not: none of it; a line of a field the path does not give: as before.
    [Fact]
    public void TheFullPathAndFoldersWithWhatTheyHold()
    {
        var r = Run("""
            (() => {
              const tree = [
                { id: 'D:\\KING_568', name: 'KING_568', folder: true },
                { id: 'D:\\KING_568\\src', name: 'src', folder: true },
                { id: 'D:\\KING_568\\src\\a.pas', name: 'a.pas', folder: false, ext: 'pas' },
                { id: 'D:\\KING_568\\b.txt', name: 'b.txt', folder: false, ext: 'txt' },
                { id: 'D:\\other', name: 'other', folder: true },
                { id: 'D:\\other\\king_9.pas', name: 'king_9.pas', folder: false, ext: 'pas' },
                { id: '\\\\nas\\share\\king_1\\c.pas', name: 'c.pas', folder: false, ext: 'pas' },
              ];
              const pass = lines => tree.filter(x => filterTestOf({ lines }, kindOf, now)(x) === true).map(x => x.name);
              const king = o => L({ files: false, cond: { op: 'wild', text: 'king_*' }, inside: true, ...o });
              return [
                pass([L({ field: 'fullPath', cond: { op: 'wild', text: '*\\king_*\\*' } })]),
                pass([L({ field: 'fullPath', cond: { op: 'regex', text: '^D:\\\\king_\\d+\\\\[^\\\\]+$' } })]),
                pass([king()]),
                pass([king(), L({ field: 'ext', folders: false, cond: { op: 'is', text: 'pas' } }), L({ files: false, cond: { op: 'has' } }, 'or')]),
                pass([king({ not: true })]),
                pass([L({ field: 'ext', files: false, cond: { op: 'is', text: 'x' }, inside: true })]),
                filterLineText(king(), id => id === 'name' ? 'Name' : id),
                filterAncestors('\\\\nas\\share\\a\\b\\c.txt').map(x => x.id),
              ];
            })()
            """);
        Assert.Equal("""[["src","a.pas","b.txt","c.pas"],["src","b.txt"],["KING_568","src","a.pas","b.txt","c.pas"],"""
            + """["KING_568","src","a.pas","other","c.pas"],["other","king_9.pas"],["KING_568","src","other"],"""
            + "\"Folders, Name matches king_*, with what they hold\"," + """["\\\\nas\\share\\a\\b","\\\\nas\\share\\a"]]""", r.GetRawText());
    }

    // Starts with; whether anything under a folder can pass, from its path alone (a tree does not look through one that
    // cannot): Full path contains a drive's text, starts with, wildcards; Not; And / Or with a line the path does not
    // give; a folder with what it holds.
    [Fact]
    public void StartsWithAndWhatCanPassUnderAFolder()
    {
        var r = Run("""
            (() => {
              const P = (op, text, o) => L({ field: 'fullPath', cond: { op, text }, ...o });
              const can = (lines, ...folders) => folders.map(f => filterCanHold({ lines }, f));
              return [
                shown({ lines: [L({ cond: { op: 'starts', text: 'NO' } })] }),
                can([P('contains', 'd:\\king_', { inside: true })], 'D:\\', 'D:\\Projects', 'D:\\King_568', 'D:\\King_568\\src', 'C:\\', '\\\\nas\\share'),
                can([P('contains', 'king_')], 'D:\\Projects'),
                can([P('starts', 'D:\\king_')], 'D:\\', 'D:\\kin', 'D:\\Projects', 'D:\\king_1\\x'),
                can([P('wild', 'd:\\king_*\\*.pas')], 'D:\\', 'D:\\Projects', 'D:\\king_1'),
                can([P('starts', 'D:\\king_', { not: true })], 'D:\\Projects', 'D:\\king_1'),
                can([P('starts', 'D:\\king_'), L({ field: 'ext', cond: { op: 'is', text: 'pas' } })], 'D:\\Projects', 'D:\\king_1'),
                can([P('starts', 'D:\\king_'), L({ field: 'ext', cond: { op: 'is', text: 'pas' } }, 'or')], 'D:\\Projects'),
                can([L({ files: false, cond: { op: 'wild', text: 'king_*' }, inside: true }), L({ field: 'ext', folders: false, cond: { op: 'is', text: 'x' } })], 'D:\\King_9\\a'),
              ];
            })()
            """);
        Assert.Equal("[[\"notes.txt\"],[true,false,true,true,false,false],[true],[true,false,false,true],[true,false,true],"
            + "[true,false],[false,true],[true],[true]]", r.GetRawText());
    }
}
