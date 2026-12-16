using System.Diagnostics;
using System.Drawing;
using System.Text.Json;
using System.Text.Json.Nodes;
using Foldex.Shell;

namespace Foldex.Tests;

// Columns (docs/plans/executed/11-PLAN-columns.md): the column sets and the folders' choices (ColumnSetsFile), the rules of the
// page (web/columns.js under Jint) and a property read from a file; the source control letters: SourceControlTests.
public class ColumnsTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "foldex-columns-" + Guid.NewGuid().ToString("N"));

    public ColumnsTests() => Directory.CreateDirectory(dir);

    public void Dispose()
    {
        // A test repository's files are read-only in places (.git/objects).
        foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
        Directory.Delete(dir, true);
    }

    static string Shipped => Path.Combine(AppHost.FindProjectFolder(AppContext.BaseDirectory, "defaults")!, ColumnSetsFile.SetsName);

    static string[] Names(JsonObject r) => r["sets"]!.AsArray().Select(s => s!["name"]!.GetValue<string>()).ToArray();

    [Fact]
    public void TheShippedSetsAreThere()
    {
        var r = ColumnSetsFile.Load(dir, Shipped);
        Assert.Empty(r["problems"]!.AsArray());
        Assert.Equal(["Generic", "Folder tree", "Dates", "Pictures", "Music", "Films", "Documents", "Source control"], Names(r));
        // A group first with Tree, Icon and Name (docs/plans/executed/55-PLAN-tree-column.md 3.6).
        Assert.Equal(["group1", "tree", "icon", "name"], r["sets"]![0]!["columns"]!.AsArray().Take(4).Select(c => c!["id"]!.GetValue<string>()));
        Assert.Equal("group1", r["sets"]![0]!["columns"]![3]!["in"]!.GetValue<string>());
    }

    [Fact]
    public void YoursReplaceAShippedSetByNameAddAndDelete()
    {
        File.WriteAllText(Path.Combine(dir, ColumnSetsFile.SetsName), """
            { "sets": [
              { "name": "source control", "columns": [ { "id": "name" }, { "id": "git", "width": 5 } ] },
              { "name": "Films", "deleted": true },
              { "name": "Mine", "columns": [ { "id": "name", "width": 30 } ], "sort": { "id": "name", "desc": true }, "fit": true } ] }
            """);
        var r = ColumnSetsFile.Load(dir, Shipped);
        Assert.Equal(["Generic", "Folder tree", "Dates", "Pictures", "Music", "Documents", "source control", "Mine"], Names(r));
        var scm = r["sets"]!.AsArray().First(s => s!["name"]!.GetValue<string>() == "source control")!;
        Assert.True(scm["shipped"]!.GetValue<bool>() && scm["mine"]!.GetValue<bool>());
        // After the group of Tree, Icon and Name (plan 54 3.2, plan 55 3.6).
        Assert.Equal(5, scm["columns"]![4]!["width"]!.GetValue<double>());
        Assert.Equal("scm", scm["columns"]![4]!["id"]!.GetValue<string>());   // the column Git status by its old id (plan 50 3.5)
        var mine = r["sets"]!.AsArray().Last()!;
        // Written before plan 28: its sort a list of one, "fit": true every column fitting both ways (3.9).
        Assert.True(mine["sort"]![0]!["desc"]!.GetValue<bool>() && mine["columns"]![3]!["fit"]!.GetValue<string>() == "both"
            && !mine["shipped"]!.GetValue<bool>());
    }

    [Fact]
    public void AWrongEntryIsReportedAndSkipped()
    {
        var problems = new JsonArray();
        var sets = ColumnSetsFile.Sets(JsonNode.Parse("""
            { "sets": [ { "columns": [] }, { "name": "A" }, { "name": "B", "columns": [ { "width": 3 }, { "id": "size", "width": -1 } ] } ] }
            """), problems, "yours");
        Assert.Single(sets);
        Assert.Equal("""{"name":"B","columns":[{"id":"group1","width":22,"fit":"manual","kind":"group"},{"id":"tree","width":3,"in":"group1"},{"id":"icon","width":2,"in":"group1","between":"space","betweenSpace":0},{"id":"size"}]}""", sets[0].ToJsonString());
        Assert.Equal(3, problems.Count);   // no name, no columns, a column without an id
    }

    [Fact]
    public void SetsAndFoldersAreWrittenAndReadBack()
    {
        ColumnSetsFile.SaveSets(dir, JsonNode.Parse("""[ { "name": "Mine", "columns": [ { "id": "name", "width": 20 }, { "id": "ext" } ] } ]""")!);
        ColumnSetsFile.SaveFolders(dir, JsonNode.Parse("""[ { "path": "C:\\src", "set": "Git", "subfolders": true } ]""")!);
        var r = ColumnSetsFile.Load(dir, Shipped);
        Assert.Empty(r["problems"]!.AsArray());
        Assert.Contains("Mine", Names(r));
        // The shipped set Git became Source control (plan 50 3.7): a folder's choice of it follows.
        Assert.Equal("""[{"path":"C:\\src","set":"Source control","subfolders":true}]""", r["folders"]!.ToJsonString());
    }

    // ---------- web/columns.js ----------

    static readonly string Source = File.ReadAllText(Path.Combine(AppHost.FindProjectFolder(AppContext.BaseDirectory, "web")!, "columns.js"));

    static JsonElement Run(string expr)
    {
        var engine = new Jint.Engine();
        engine.Execute(Source);
        return JsonDocument.Parse(engine.Evaluate($"JSON.stringify({expr})").ToString()).RootElement;
    }

    // Show when (docs/plans/executed/50-PLAN-source-control-column.md 3.4): a column with a filter is left out while no item of the
    // pane passes it, brought in when one does; a slow field not read yet keeps what was decided for that place; no lines
    // or a problem: shown; a hidden column stays hidden.
    [Fact]
    public void ShowWhenLeavesOutAColumnNoItemOfThePanePasses()
    {
        var engine = new Jint.Engine();
        engine.Execute(Source);
        engine.Execute(File.ReadAllText(Path.Combine(AppHost.FindProjectFolder(AppContext.BaseDirectory, "web")!, "filters.js")));
        var r = engine.Evaluate("""
            JSON.stringify((() => {
              const L = o => ({ ...newFilterLine(), ...o });
              const has = field => [L({ field, cond: { op: 'has' } })];
              const view = { location: 'C:\a', cols: { sort: [], columns: [{ id: 'name' },
                { id: 'scm', showWhen: has('scmSystem') },
                { id: 'ext', showWhen: [L({ field: 'folderHolds', cond: { op: 'wild', text: '*.csproj' } })] },
                { id: 'System.Photo.DateTaken', showWhen: has('System.Photo.DateTaken') },
                { id: 'size' }, { id: 'type', showWhen: [L({ open: 1 })] }, { id: 'modified', hidden: true, showWhen: has('scmSystem') }] } };
              const ids = () => shownColumns(view.cols).map(c => c.id);
              const inRepo = { scm: 'git', holds: { 'folderHolds:*.csproj': false } }, outside = { scm: null, holds: { 'folderHolds:*.csproj': true } };
              const step = items => [showWhenChanged(view, items), ids()];
              return [
                step([{ name: 'a.cs', facts: inRepo, props: { 'System.Photo.DateTaken': null } }]),
                step([{ name: 'p.jpg', facts: outside, props: { 'System.Photo.DateTaken': ['1-3-2025', 1] } }]),
                step([{ name: 'p.jpg', facts: outside }]),
                step([]),
              ];
            })())
            """).ToString();
        Assert.Equal("""[[true,["name","scm","size","type"]],[true,["name","ext","System.Photo.DateTaken","size","type"]],""" +
            """[false,["name","ext","System.Photo.DateTaken","size","type"]],[true,["name","size","type"]]]""", r);
    }

    // Column groups (docs/plans/executed/55-PLAN-tree-column.md 3.2, 3.6, 3.9): what a pane draws (a group with its shown columns,
    // one hidden left out, a group with none left out, Tree left out of a list); the page's migration as the host's; Tree
    // put back at the start.
    [Fact]
    public void ColumnGroupsDrawTheirShownColumnsAndTreeStaysAtTheStart()
    {
        var r = Run("""
            [(() => {
              const cols = { columns: [{ id: 'group1', kind: 'group', width: 20 }, { id: 'tree', in: 'group1' }, { id: 'icon', in: 'group1' },
                { id: 'name', in: 'group1' }, { id: 'size', hidden: true, in: 'group1' }, { id: 'group2', kind: 'group' }, { id: 'ext' },
                { id: 'type', in: 'nogroup' }], sort: [] };
              const show = slots => slots.map(s => s.parts ? `${s.id}(${s.parts.map(p => p.id).join(' ')})` : s.id).join(' ');
              return [show(shownSlots(cols)), show(shownSlots(cols, false))];
            })(),
            withTreeGroup({ columns: [{ id: 'icon', width: 2 }, { id: 'name', width: 30, fit: 'both', label: 'File' }, { id: 'size' }] }).columns,
            withTreeGroup({ columns: [{ id: 'size' }, { id: 'tree', hidden: true }] }).columns.map(c => c.id + (c.hidden ? '-' : ''))]
            """);
        Assert.Equal("""[["group1(tree icon name) ext type","group1(icon name) ext type"],""" +
            """[{"id":"group1","kind":"group","width":30,"fit":"both","label":"File"},{"id":"tree","width":3,"in":"group1"},""" +
            """{"id":"icon","width":2,"in":"group1","between":"space","betweenSpace":0},{"id":"name","width":30,"fit":"both","in":"group1","between":"space","betweenSpace":0},{"id":"size"}],""" +
            """["tree","size"]]""", r.GetRawText());
    }

    // Moving a column with Tree in the first group (plan 55 6.x): that group moved, Tree joins what is first then (a new
    // group with a plain column, the between kept); another put first takes Tree; Tree alone stays alone at the start.
    [Fact]
    public void MovingTheGroupWithTreeOrPuttingAColumnFirstKeepsTreeAtTheStart()
    {
        var r = Run("""
            (() => {
              const show = list => list.map(c => c.kind === 'group' ? `[${c.id}${c.label ? ':' + c.label : ''}` : c.id + (c.in ? '' : ']') + (c.between ? `/${c.between}${c.betweenText ?? c.betweenSpace ?? ''}` : '')).join(' ');
              const set = () => [{ id: 'group1', kind: 'group', label: 'Name' }, { id: 'tree', in: 'group1' }, { id: 'icon', in: 'group1', between: 'text', betweenText: '|' },
                { id: 'name', in: 'group1', between: 'space', betweenSpace: 0 }, { id: 'size', width: 8 }, { id: 'group2', kind: 'group' }, { id: 'ext', in: 'group2' }, { id: 'type', in: 'group2', between: 'space', betweenSpace: 1 }];
              const a = set(); placeColumn(a, a[0], null);                       // the group with Tree to the end
              const b = set(); placeColumn(b, b[5], b[0]);                       // group2 first
              const c = set(); placeColumn(c, c[4], c[0]);                       // size first
              const d = [{ id: 'tree' }, { id: 'name' }, { id: 'size' }]; placeColumn(d, d[2], d[0]);   // Tree alone: size after it
              return [show(a), show(b), show(c), show(d)];
            })()
            """);
        Assert.Equal(string.Join(",",
            """["[group3:Size tree size/text| [group2 ext type/space1 [group1:Name icon/text| name/space0" """.Trim(),
            """ "[group2 tree ext/text| type/space1 [group1:Name icon/text| name/space0 size]" """.Trim(),
            """ "[group3:Size tree size/text| [group1:Name icon/text| name/space0 [group2 ext type/space1" """.Trim(),
            """ "tree] size] name]"] """.Trim()), r.GetRawText());
    }

    // What comes before a column (docs/plans/executed/59-PLAN-column-lead.md): the host keeps it for a column in no group
    // (its lead), a group and a column whose group is not there (in none now, its lead kept), not for Tree; the page draws
    // a column with a lead as a group of that one column, its lead the group's.
    [Fact]
    public void AColumnsLeadIsKeptAndDrawnAsAGroupOfIt()
    {
        var sets = ColumnSetsFile.Sets(JsonNode.Parse("""
            { "sets": [ { "name": "A", "columns": [ { "id": "group1", "kind": "group", "between": "text", "betweenText": "|" },
              { "id": "tree", "in": "group1", "between": "space", "betweenSpace": 1 }, { "id": "icon", "in": "group1" },
              { "id": "size", "between": "space", "betweenSpace": 9, "betweenColour": "right" },
              { "id": "ext", "in": "group7", "between": "text", "betweenText": "." } ] } ] }
            """), new JsonArray(), "yours");
        Assert.Equal("""[{"id":"group1","kind":"group","between":"text","betweenText":"|"},{"id":"tree","in":"group1"},{"id":"icon","in":"group1"},""" +
            """{"id":"size","between":"space","betweenSpace":5,"betweenColour":"right"},{"id":"ext","between":"text","betweenText":"."}]""", sets[0]["columns"]!.ToJsonString());
        var r = Run("""
            [withLeadAsGroup({ id: 'size', width: 80, between: 'space', betweenSpace: 1, betweenColour: 'right' }),
             withLeadAsGroup({ id: 'size', width: 80 }).parts ?? null]
            """);
        Assert.Equal("""[{"between":"space","betweenSpace":1,"betweenColour":"right","width":80,"lone":true,"parts":[{"id":"size","width":80}]},null]""", r.GetRawText());
    }

    // The Icon column (docs/plans/executed/54-PLAN-icon-column.md 3.2): a set without it gets it first, shown; a set with it, hidden
    // or moved, keeps it as it is; the page does the same for a pane's own columns.
    [Fact]
    public void ASetWithoutTheIconColumnGetsItFirst()
    {
        var sets = ColumnSetsFile.Sets(JsonNode.Parse("""
            { "sets": [ { "name": "A", "columns": [ { "id": "name" } ] }, { "name": "B", "columns": [ { "id": "name" }, { "id": "icon", "hidden": true } ] } ] }
            """), new JsonArray(), "yours");
        // And then the group of Tree, Icon and Name (plan 55 3.6): Icon in it wherever it stood, Name when it followed it.
        Assert.Equal("""[{"id":"group1","width":22,"fit":"manual","label":"Name","kind":"group"},{"id":"tree","width":3,"in":"group1"},{"id":"icon","width":2,"in":"group1","between":"space","betweenSpace":0},{"id":"name","in":"group1","between":"space","betweenSpace":0}]""", sets[0]["columns"]!.ToJsonString());
        Assert.Equal("""[{"id":"group1","width":22,"fit":"manual","kind":"group"},{"id":"tree","width":3,"in":"group1"},{"id":"icon","hidden":true,"in":"group1","between":"space","betweenSpace":0},{"id":"name"}]""", sets[1]["columns"]!.ToJsonString());
        var r = Run("""[withIconColumn({ columns: [{ id: 'scm' }, { id: 'name' }] }).columns.map(c => c.id), withIconColumn({ columns: [{ id: 'name' }, { id: 'icon' }] }).columns.map(c => c.id)]""");
        Assert.Equal("""[["icon","scm","name"],["name","icon"]]""", r.GetRawText());
    }

    // A column's name as shown (docs/plans/executed/53-PLAN-column-shown-names.md): the host keeps it trimmed and drops an empty one;
    // the same name twice (case not counting, a column without one by its own title) is found, not refused.
    [Fact]
    public void AColumnsNameAsShownIsKeptAndTheSameNameTwiceFound()
    {
        var sets = ColumnSetsFile.Sets(JsonNode.Parse("""
            { "sets": [ { "name": "A", "columns": [ { "id": "icon" }, { "id": "scm", "label": " scm " }, { "id": "ext", "label": "  " } ] } ] }
            """), new JsonArray(), "yours");
        Assert.Equal("""[{"id":"group1","width":22,"fit":"manual","kind":"group"},{"id":"tree","width":3,"in":"group1"},{"id":"icon","in":"group1","between":"space","betweenSpace":0},{"id":"scm","label":"scm"},{"id":"ext"}]""", sets[0]["columns"]!.ToJsonString());
        var engine = new Jint.Engine();
        engine.Execute(Source);
        engine.Execute(File.ReadAllText(Path.Combine(AppHost.FindProjectFolder(AppContext.BaseDirectory, "web")!, "filters.js")));
        var r = engine.Evaluate("""
            JSON.stringify((() => {
              const titleOf = id => columnInfo(id).title;
              const cols = [{ id: 'name' }, { id: 'scm', label: 'NAME' }, { id: 'ext', label: 'x' }, { id: 'type', label: 'X' }, { id: 'size' }];
              return [[...shownNameClashes(cols, titleOf)], shownColumnName(cols[1], titleOf), shownColumnName(cols[4], titleOf)];
            })())
            """).ToString();
        Assert.Equal("""[[["name",["Source control value"]],["scm",["Name"]],["ext",["Type"]],["type",["Extension"]]],"NAME","Size"]""", r);
    }

    [Fact]
    public void AFolderUsesItsOwnSetOrTheNearestAboveItWithSubfolders()
    {
        var r = Run("""
            (() => {
              const folders = [{ path: 'C:\\src', set: 'Git', subfolders: true }, { path: 'C:\\src\\app', set: 'Dates', subfolders: false },
                { path: 'C:\\pics', set: 'Pictures', subfolders: false }];
              return ['C:\\src', 'C:\\src\\app', 'C:\\src\\app\\deep', 'C:\\SRC\\lib', 'C:\\pics\\2024', 'C:\\srcx']
                .map(p => setFor(folders, p)?.set ?? null);
            })()
            """);
        Assert.Equal("""["Git","Dates","Git","Git",null,null]""", r.GetRawText());
    }

    [Fact]
    public void SortingByKind()
    {
        var r = Run("""
            (() => {
              const items = [
                { name: 'file10', size: 5, modified: 300, folder: false }, { name: 'file2', size: 50, modified: 100, folder: false },
                { name: 'b', folder: true, modified: 200 }, { name: 'file1', folder: false, modified: 200 },
                { name: 'v', folder: false, props: { 'System.Media.Duration': ['0:03', 1800000000] } },
                { name: 'w', folder: false, props: { 'System.Media.Duration': ['0:01', 600000000] } } ];
              const by = (id, desc) => [...items].sort(columnComparer(id, '', desc)).map(x => x.name).join(' ');
              return [by('name', false), by('size', false), by('size', true), by('modified', true), by('System.Media.Duration', false)];
            })()
            """);
        Assert.Equal(["b file1 file2 file10 v w", "b file10 file2 file1 v w", "b file2 file10 file1 v w",
            "b file10 file1 file2 v w", "b w v file1 file2 file10"], r.EnumerateArray().Select(x => x.GetString()));
    }

    // Fitting all (Ctrl+Shift+R; docs/plans/executed/28-PLAN-column-sets-window.md 3.6): each as wide as its values need,
    // whatever the room; drawn, the name without a weight gives way: 10 too little, the name 20; far too little, the
    // name at NameMinEm (8), the rest scrolls.
    [Fact]
    public void FittingTakesWhatTheValuesNeedTheNameGivesWayAsDrawn()
    {
        var r = Run("""
            (() => {
              const cols = [{ id: 'name', width: 22 }, { id: 'size', width: 7 }, { id: 'type', width: 12 }];
              const fitted = fittedWidths(cols, [30, 8, 12], 'all');
              return [fitted, ...[60, 40, 25].map(room => giveWayWidths(cols, fitted, room))];
            })()
            """);
        Assert.Equal("[[30,8,12],[30,8,12],[20,8,12],[8,8,12]]", r.GetRawText());
    }

    // Give way (3.6) is a weight: the columns with one narrow together, each by a share in proportion to 1 / its
    // weight, and stop at their minimum, the rest going to the others; then the name without a weight; a column without
    // one keeps its width. The user's set: name 100, size 50, modified 1, type 5.
    [Fact]
    public void ColumnsGiveWayByTheirWeightsEachStoppingAtItsMinimum()
    {
        var r = Run("""
            (() => {
              const cols = [{ id: 'name', width: 30, giveWay: 100, min: 10 }, { id: 'size', width: 8, giveWay: 50, min: 5 },
                { id: 'modified', width: 14, giveWay: 1, min: 6 }, { id: 'type', width: 12, giveWay: 5, min: 6 }];
              const widths = cols.map(c => c.width);   // 64 em
              const noName = cols.map(c => c.id === 'name' ? { id: 'name', width: 30 } : c);
              const plain = cols.map(c => c.id === 'type' ? { id: 'type', width: 12 } : c);
              return [giveWayWidths(cols, widths, 70), giveWayWidths(cols, widths, 58), giveWayWidths(cols, widths, 50),
                giveWayWidths(cols, widths, 30), giveWayWidths(noName, widths, 40), giveWayWidths(plain, widths, 58),
                giveWayWidths(cols, widths, 58, 'modified')];
            })()
            """);
        Assert.Equal("[[30,8,14,12],[29.95,7.9,9.12,11.02],[29.74,7.48,6,6.78],[13,5,6,6],[23,5,6,6],[29.94,7.88,8.17,12],[29.74,7.48,14,6.78]]",
            r.GetRawText());
    }

    // A drag goes past the minimum and the maximum, which bind fitting only; down to 2 em.
    [Fact]
    public void LimitsBindFittingOnly()
    {
        var r = Run("[withinLimits({ min: 10, max: 11 }, 4), withinLimits({ min: 10, max: 11 }, 20), DragMinEm]");
        Assert.Equal("[10,11,2]", r.GetRawText());
    }

    // Fit per column: Ctrl+R fits manual and auto columns (the name alone when all are never), within min and max;
    // auto-enlarge only widens, auto-shrink only narrows; the name can be anywhere.
    [Fact]
    public void EachColumnFitsAsItsFitSays()
    {
        var r = Run("""
            (() => {
              const cols = [{ id: 'git', width: 8, fit: 'enlarge' }, { id: 'name', width: 22, fit: 'never' },
                { id: 'size', width: 7, fit: 'shrink' }, { id: 'type', width: 12, fit: 'manual', min: 10, max: 11 }];
              const never = cols.map(c => ({ ...c, fit: 'never' }));
              return [fittedWidths(cols, [6, 30, 5, 20], 'fit', 100), fittedWidths(cols, [6, 30, 5, 20], 'auto', 100),
                fittedWidths(cols, [10, 30, 9, 4], 'auto', 100), fittedWidths(never, [6, 30, 5, 20], 'fit', 100)];
            })()
            """);
        Assert.Equal("[[6,22,5,11],[8,22,5,12],[10,22,7,12],[8,30,7,12]]", r.GetRawText());
    }

    // Sorting on several columns (3.4): by the first, then the second where the first is equal; folders first, empty
    // values last, by name at the end.
    [Fact]
    public void SortingOnSeveralColumns()
    {
        var r = Run("""
            (() => {
              const items = [
                { name: 'c', type: 'Text', size: 5, folder: false }, { name: 'a', type: 'Text', size: 9, folder: false },
                { name: 'b', type: 'Image', size: 9, folder: false }, { name: 'd', folder: false, size: 1 },
                { name: 'z', folder: true, type: 'Folder' } ];
              const by = sort => [...items].sort(sortComparer(sort)).map(x => x.name).join(' ');
              return [by([{ id: 'type', desc: false }, { id: 'size', desc: true }]), by([{ id: 'size', desc: true }, { id: 'type', desc: false }]),
                by([{ id: 'size', desc: false }, { id: 'name', desc: true }])];
            })()
            """);
        Assert.Equal(["z b a c d", "z b a c d", "z d c b a"], r.EnumerateArray().Select(x => x.GetString()));
    }

    // Folders mixed with the files (settings foldersFirstByName and foldersFirst, or a pane's own): a folder with a size (plan 37) sorts among
    // the files by it; folders first: before them whatever its size.
    [Fact]
    public void FoldersMixedWithTheFiles()
    {
        var r = Run("""
            (() => {
              folderSizes.set('c:\\z', { size: 7, files: 1, folders: 0 });
              const items = [
                { name: 'c', size: 5, folder: false }, { name: 'a', size: 9, folder: false },
                { id: 'C:\\z', name: 'z', folder: true }, { id: 'C:\\y', name: 'y', folder: true } ];
              const by = (first, desc) => [...items].sort(sortComparer([{ id: 'size', desc }], first)).map(x => x.name).join(' ');
              return [by(true, true), by(false, true), by(false, false)];
            })()
            """);
        Assert.Equal(["z y a c", "a z c y", "c z a y"], r.EnumerateArray().Select(x => x.GetString()));
    }

    // Grouping folders: one choice sorted on name (no sort, or name first: foldersFirstByName), one sorted on another
    // column (foldersFirst); a pane's own choice (grouping) over them, whatever the sort.
    [Fact]
    public void GroupingFoldersSortedOnNameAndOnOtherColumns()
    {
        var r = Run("""
            (() => {
              globalThis.settings = { foldersFirstByName: 'first', foldersFirst: 'mixed' };
              const panes = { p: {}, q: { grouping: 'mixed' } };
              globalThis.layout = { pane: id => panes[id] };
              const size = [{ id: 'size', desc: true }], name = [{ id: 'name', desc: false }, { id: 'size', desc: false }];
              return [foldersFirstIn('p', []), foldersFirstIn('p', name), foldersFirstIn('p', size),
                foldersFirstIn('q', []), foldersFirstIn('q', name), foldersFirstIn('q', size)];
            })()
            """);
        Assert.Equal([true, true, false, false, false, false], r.EnumerateArray().Select(x => x.GetBoolean()));
    }

    // Archives shown as folders (docs/plans/executed/46-PLAN-colouring-sets.md 3.10): among the folders, after them or among the
    // files, by the setting or the pane's own; sorted there as any item; with folders mixed, everything together.
    [Fact]
    public void ArchivesAmongTheFoldersAfterThemOrAmongTheFiles()
    {
        var r = Run("""
            (() => {
              globalThis.settings = { archivesSort: 'after' };
              const panes = { p: {}, q: { archivesSort: 'files' }, r: { archivesSort: 'nonsense' } };
              globalThis.layout = { pane: id => panes[id] };
              const items = [
                { name: 'm.txt', size: 5, folder: false }, { name: 'b.zip', size: 9, folder: true, archive: true },
                { name: 'z', folder: true }, { name: 'a.txt', size: 1, folder: false }, { name: 'c', folder: true } ];
              const by = (archives, first = true) => [...items].sort(sortComparer([{ id: 'name', desc: false }], first, archives)).map(x => x.name).join(' ');
              return [by('folders'), by('after'), by('files'), by('files', false),
                archivesSortIn('p'), archivesSortIn('q'), archivesSortIn('r')];
            })()
            """);
        Assert.Equal(["b.zip c z a.txt m.txt", "c z b.zip a.txt m.txt", "c z a.txt b.zip m.txt", "a.txt b.zip c m.txt z",
            "after", "files", "after"], r.EnumerateArray().Select(x => x.GetString()));
    }

    // A click on a title (3.4): one column (or none) sorts by it, again the other way; several: only that one turned,
    // or null (the Sort window) for a column not in the sort.
    [Fact]
    public void AClickOnATitle()
    {
        var r = Run("""
            (() => {
              const two = [{ id: 'type', desc: false }, { id: 'size', desc: false }];
              return [sortAfterClick([], 'size'), sortAfterClick([{ id: 'size', desc: false }], 'size'),
                sortAfterClick([{ id: 'size', desc: false }], 'name'), sortAfterClick(two, 'size'), sortAfterClick(two, 'name'),
                sortAfterClick([{ id: 'name', desc: false }], 'modified', true), sortAfterClick([{ id: 'modified', desc: true }], 'modified', true)];
            })()
            """);
        Assert.Equal("""[[{"id":"size","desc":false}],[{"id":"size","desc":true}],[{"id":"name","desc":false}],[{"id":"type","desc":false},{"id":"size","desc":true}],null,"""
            + """[{"id":"modified","desc":true}],[{"id":"modified","desc":false}]]""",
            r.GetRawText());
    }

    // Written before (3.9): one sort as a list of one, "fit": true as every column fitting both ways.
    [Fact]
    public void OldColumnsAreReadAsMeant()
    {
        var r = Run("""normalColumns({ columns: [{ id: 'name', width: 20 }, { id: 'size' }], sort: { id: 'size', desc: true }, fit: true })""");
        Assert.Equal("""{"columns":[{"id":"name","width":20,"fit":"both"},{"id":"size","fit":"both"}],"sort":[{"id":"size","desc":true}]}""", r.GetRawText());
    }

    // The host (3.9): an old set read into the new form; the new fields and your order written and read back.
    [Fact]
    public void TheHostKeepsTheNewFieldsAndTheOrder()
    {
        var problems = new JsonArray();
        var old = ColumnSetsFile.Sets(JsonNode.Parse("""
            { "sets": [ { "name": "Old", "columns": [ { "id": "name" }, { "id": "size" } ], "sort": { "id": "size", "desc": true }, "fit": true } ] }
            """), problems, "yours");
        Assert.Equal("""{"name":"Old","columns":[{"id":"group1","width":22,"fit":"both","label":"Name","kind":"group"},{"id":"tree","width":3,"in":"group1"},{"id":"icon","width":2,"in":"group1","between":"space","betweenSpace":0},{"id":"name","fit":"both","in":"group1","between":"space","betweenSpace":0},{"id":"size","fit":"both"}],"sort":[{"id":"size","desc":true}]}""",
            old[0].ToJsonString());
        ColumnSetsFile.SaveSets(dir, JsonNode.Parse("""
            [ { "name": "Mine", "columns": [ { "id": "git", "fit": "enlarge", "min": 4, "max": 9, "giveWay": 2, "first": "desc" }, { "id": "name", "giveWay": 0.5, "first": "up" }, { "id": "ext", "hidden": true } ],
                "sort": [ { "id": "git" }, { "id": "name", "desc": true } ] } ]
            """)!, JsonNode.Parse("""[ "Git", "Mine" ]"""));
        var r = ColumnSetsFile.Load(dir, Shipped);
        Assert.Empty(r["problems"]!.AsArray());
        Assert.Equal(["Source control", "Mine", "Generic", "Folder tree", "Dates", "Pictures", "Music", "Films", "Documents"], Names(r));   // Git: its old name (plan 50 3.7)
        Assert.Equal("""[{"id":"group1","width":22,"fit":"manual","kind":"group"},{"id":"tree","width":3,"in":"group1"},{"id":"icon","width":2,"in":"group1","between":"space","betweenSpace":0},{"id":"scm","min":4,"max":9,"giveWay":2,"first":"desc","fit":"enlarge"},{"id":"name"},{"id":"ext","hidden":true}]""", r["sets"]![1]!["columns"]!.ToJsonString());
        Assert.Equal("""[{"id":"scm","desc":false},{"id":"name","desc":true}]""", r["sets"]![1]!["sort"]!.ToJsonString());
        // Your sets written again without an order keep it.
        ColumnSetsFile.SaveSets(dir, JsonNode.Parse("""[ { "name": "Mine", "columns": [ { "id": "name" } ] } ]""")!);
        Assert.Equal("Source control", Names(ColumnSetsFile.Load(dir, Shipped))[0]);
    }

    // ---------- The host ----------

    [Fact]
    public async Task APropertyReadForAFile()
    {
        var picture = Path.Combine(dir, "dot.png");
        using (var bitmap = new Bitmap(37, 21)) bitmap.Save(picture, System.Drawing.Imaging.ImageFormat.Png);
        var values = await StaWorker.Once("t", () => ShellProps.Values([picture], ["System.Image.HorizontalSize", "System.Image.VerticalSize", "System.Nope"]));
        var mine = values[picture]!;
        Assert.Equal(37, mine["System.Image.HorizontalSize"]![1]!.GetValue<double>());
        Assert.Equal(21, mine["System.Image.VerticalSize"]![1]!.GetValue<double>());
        Assert.Null(mine["System.Nope"]);
        var list = await StaWorker.Once("t", ShellProps.List);
        Assert.Contains(list, p => p!["name"]!.GetValue<string>() == "System.Media.Duration");
    }

    // Select columns' Up and Down: the chosen shown columns move together past the next shown one (a hidden one passed
    // over); at an end, nothing moves.
    [Fact]
    public void ShownColumnsMovedUpAndDownTogether()
    {
        var r = Run("""
            (() => {
              const make = () => ({ columns: [{ id: 'name' }, { id: 'size' }, { id: 'type', hidden: true }, { id: 'modified' }, { id: 'ext' }] });
              const ids = c => c.columns.map(x => x.id + (x.hidden ? '-' : '')).join(' ');
              const a = make(); moveShownColumns(a, ['modified', 'ext'], -1);
              const b = make(); moveShownColumns(b, ['name'], 1);
              const c = make(); moveShownColumns(c, ['name', 'size'], -1);
              const d = make(); moveShownColumns(d, ['size'], 1);
              return [ids(a), ids(b), ids(c), ids(d)];
            })()
            """);
        Assert.Equal("""["name modified type- ext size","size name type- modified ext","name size type- modified ext","name modified type- size ext"]""", r.GetRawText());
    }
}