using System.Text.Json;
using System.Text.Json.Nodes;

namespace Foldex;

/// <summary>
/// Column sets (docs/plans/executed/11-PLAN-columns.md 3.3): columnsets.json in defaults ships the sets; yours in the data folder
/// replaces a shipped set by name, adds sets, or takes a shipped one away ({ "name": ..., "deleted": true }). And
/// foldercolumns.json in the data folder: which folders use a set, with their subfolders or not (3.2). Reading keeps
/// what makes sense and reports the rest, as the ribbon does.
/// </summary>
static class ColumnSetsFile
{
    public const string SetsName = "columnsets.json", FoldersName = "foldercolumns.json";

    static readonly JsonDocumentOptions Options = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>{ sets: [set + shipped, mine], mine: [your entries as written], folders: [...], problems }.</summary>
    public static JsonObject Load(string dataDir, string shippedPath)
    {
        var problems = new JsonArray();
        var shipped = File.Exists(shippedPath) ? Sets(Read(shippedPath, problems, "the shipped " + SetsName), problems, "the shipped " + SetsName) : [];
        var minePath = Path.Combine(dataDir, SetsName);
        var mine = File.Exists(minePath) ? Sets(Read(minePath, problems, "your " + SetsName), problems, "your " + SetsName, true) : [];
        var merged = new JsonArray();
        foreach (var set in shipped)
        {
            var name = set["name"]!.GetValue<string>();
            var own = mine.FirstOrDefault(m => Same(m, name));
            if (own?["deleted"]?.GetValue<bool>() == true) continue;
            var s = (JsonObject)(own ?? set).DeepClone();
            s["shipped"] = true;
            s["mine"] = own is not null;
            merged.Add(s);
        }
        foreach (var own in mine)
        {
            if (own["deleted"]?.GetValue<bool>() == true || shipped.Any(s => Same(s, own["name"]!.GetValue<string>()))) continue;
            var s = (JsonObject)own.DeepClone();
            s["shipped"] = false;
            s["mine"] = true;
            merged.Add(s);
        }
        // Your order of the sets (plan 28 3.2): the ones named in it first, in that order; the others after, as they came.
        var order = File.Exists(minePath) ? Order(Read(minePath, new JsonArray(), "")) : [];
        // The shipped set Git became Source control (docs/plans/executed/50-PLAN-source-control-column.md 3.7): your order and your
        // folders' choices naming Git follow it, unless you have a set of your own named Git.
        string Renamed(string name) => name.Equals("Git", StringComparison.OrdinalIgnoreCase) && !merged.Any(m => Same((JsonObject)m!, name))
            ? "Source control" : name;
        order = [.. order.Select(Renamed)];
        int Place(JsonNode? s) { var k = order.FindIndex(n => Same((JsonObject)s!, n)); return k < 0 ? order.Count : k; }
        merged = new JsonArray(merged.Select((s, k) => (s, k)).OrderBy(x => Place(x.s)).ThenBy(x => x.k).Select(x => x.s!.DeepClone()).ToArray());
        var foldersPath = Path.Combine(dataDir, FoldersName);
        var folders = File.Exists(foldersPath) ? Folders(Read(foldersPath, problems, "your " + FoldersName), problems) : [];
        foreach (var f in folders) f["set"] = Renamed(f["set"]!.GetValue<string>());
        return new JsonObject
        {
            ["sets"] = merged,
            ["mine"] = new JsonArray(mine.Select(m => (JsonNode)m.DeepClone()).ToArray()),
            ["folders"] = new JsonArray(folders.Select(f => (JsonNode)f).ToArray()),
            ["problems"] = problems,
        };
    }

    // The column Git status became Source control (plan 50 3.5): its old id read as the new one.
    static string ScmId(string id) => id == "git" ? "scm" : id;

    static bool Same(JsonObject set, string name) => string.Equals(set["name"]!.GetValue<string>(), name, StringComparison.OrdinalIgnoreCase);

    /// <summary>The order of the sets in your file: their names.</summary>
    static List<string> Order(JsonNode? root) =>
        root?["order"] is JsonArray order ? [.. order.Where(n => n?.GetValueKind() == JsonValueKind.String).Select(n => n!.GetValue<string>())] : [];

    /// <summary>The ways a column fits (plan 28 3.6).</summary>
    public static readonly string[] FitModes = ["never", "manual", "enlarge", "shrink", "both"];

    static JsonNode? Read(string path, JsonArray problems, string source)
    {
        try
        {
            var node = JsonNode.Parse(File.ReadAllText(path), documentOptions: Options);
            FilterLines.WithoutOrEmpty(node);   // Show when's lines: "or ... is empty" as two lines (FilterLines.cs)
            return node;
        }
        catch (JsonException ex)
        {
            problems.Add($"{source}: {ex.Message}");
            return null;
        }
    }

    /// <summary>The sets of a file, cleaned: a name, columns of { id, label, width, hidden, fit, min, max, showWhen } (widths in em; the
    /// Icon column first when a set has none), a sort
    /// [{ id, desc }] (plan 28 3.9). Written before: a sort { id, desc } is a list of one, "fit": true makes every column
    /// fit both ways, a column without a fit has none (the page's default).</summary>
    public static List<JsonObject> Sets(JsonNode? root, JsonArray problems, string source, bool mine = false)
    {
        var clean = new List<JsonObject>();
        if (root is null) return clean;
        if (root["sets"] is not JsonArray sets)
        {
            problems.Add($"{source}: it must hold {{ \"sets\": [ ... ] }}.");
            return clean;
        }
        foreach (var set in sets)
        {
            var name = set?["name"]?.GetValueKind() == JsonValueKind.String ? set["name"]!.GetValue<string>().Trim() : "";
            if (name.Length == 0)
            {
                problems.Add($"{source}: a set needs a name.");
                continue;
            }
            if (mine && set!["deleted"]?.GetValueKind() == JsonValueKind.True)
            {
                clean.Add(new JsonObject { ["name"] = name, ["deleted"] = true });
                continue;
            }
            if (set!["columns"] is not JsonArray columns)
            {
                problems.Add($"{source}: set \"{name}\" needs its columns.");
                continue;
            }
            var fitAll = set["fit"]?.GetValueKind() == JsonValueKind.True;
            var cols = new JsonArray();
            foreach (var col in columns)
            {
                if (col?["id"]?.GetValueKind() != JsonValueKind.String)
                {
                    problems.Add($"{source}: set \"{name}\": a column needs an id.");
                    continue;
                }
                var c = new JsonObject { ["id"] = ScmId(col["id"]!.GetValue<string>()) };
                foreach (var size in new[] { "width", "min", "max" })
                    if (col[size]?.GetValueKind() == JsonValueKind.Number && col[size]!.GetValue<double>() > 0) c[size] = col[size]!.GetValue<double>();
                if (col["hidden"]?.GetValueKind() == JsonValueKind.True) c["hidden"] = true;
                // Give way (columns.js fittedWidths): a whole number, 1 first.
                if (col["giveWay"]?.GetValueKind() == JsonValueKind.Number && col["giveWay"]!.GetValue<double>() is var way && way >= 1 && way == Math.Floor(way))
                    c["giveWay"] = (int)way;
                // The first direction a click on its title sorts by (columns.js sortAfterClick): only "desc" is kept.
                if (col["first"]?.GetValueKind() == JsonValueKind.String && col["first"]!.GetValue<string>() == "desc") c["first"] = "desc";
                var fit = col["fit"]?.GetValueKind() == JsonValueKind.String ? col["fit"]!.GetValue<string>() : fitAll ? "both" : null;
                if (fit is not null && FitModes.Contains(fit)) c["fit"] = fit;
                // The name as shown (docs/plans/executed/53-PLAN-column-shown-names.md 3.1): kept trimmed, none when empty.
                if (col["label"]?.GetValueKind() == JsonValueKind.String && col["label"]!.GetValue<string>().Trim() is { Length: > 0 } label)
                    c["label"] = label;
                // A column group and its columns (docs/plans/executed/55-PLAN-tree-column.md 3.2, 3.4): the group's kind; a column's
                // group and what comes before it in there. Checked against the groups below.
                if (col["kind"]?.GetValueKind() == JsonValueKind.String && col["kind"]!.GetValue<string>() == "group" && IsGroupId(c["id"]!.GetValue<string>()))
                    c["kind"] = "group";
                else if (col["in"]?.GetValueKind() == JsonValueKind.String && IsGroupId(col["in"]!.GetValue<string>()))
                    c["in"] = col["in"]!.GetValue<string>();
                // What comes before it: in a group after another column the part between, else its lead
                // (docs/plans/executed/59-PLAN-column-lead.md); a group's too; Tree has none.
                if (c["id"]!.GetValue<string>() != "tree")
                {
                    if (col["between"]?.GetValueKind() == JsonValueKind.String && col["between"]!.GetValue<string>() == "text")
                    {
                        c["between"] = "text";
                        var text = col["betweenText"]?.GetValueKind() == JsonValueKind.String ? col["betweenText"]!.GetValue<string>() : "";
                        c["betweenText"] = text.Length > MaxBetweenText ? text[..MaxBetweenText] : text;
                    }
                    else if (col["betweenSpace"]?.GetValueKind() == JsonValueKind.Number)
                    {
                        c["between"] = "space";
                        c["betweenSpace"] = Math.Clamp(col["betweenSpace"]!.GetValue<double>(), 0, MaxBetweenSpace);
                    }
                    if (col["betweenColour"]?.GetValueKind() == JsonValueKind.String && col["betweenColour"]!.GetValue<string>() is "left" or "right" or "plain")
                        c["betweenColour"] = col["betweenColour"]!.GetValue<string>();
                }
                if (c["kind"] is null && IsGroupId(c["id"]!.GetValue<string>()))
                {
                    problems.Add($"{source}: set \"{name}\": {c["id"]} is a column group without \"kind\": \"group\".");
                    continue;
                }
                // Show when (plan 50 3.4): filter lines, as in filters.json; checked by the page as a filter's are.
                if (col["showWhen"] is JsonArray { Count: > 0 } when)
                {
                    var lines = (JsonArray)when.DeepClone();
                    foreach (var line in lines)
                        if (line?["field"]?.GetValueKind() == JsonValueKind.String) line["field"] = ScmId(line["field"]!.GetValue<string>());
                    c["showWhen"] = lines;
                }
                cols.Add(c);
            }
            // Sets of before the Icon column (docs/plans/executed/54-PLAN-icon-column.md 3.2): it first, shown, so a pane looks as it did.
            if (!cols.Any(c => c?["id"]?.GetValue<string>() == "icon")) cols.Insert(0, new JsonObject { ["id"] = "icon", ["width"] = 2.0 });
            cols = WithTreeGroup(cols);
            var s = new JsonObject { ["name"] = name, ["columns"] = cols };
            var sorts = set["sort"] switch { JsonArray list => list.ToArray(), JsonObject one => [one], _ => [] };
            var sort = new JsonArray();
            foreach (var by in sorts)
                if (by?["id"]?.GetValueKind() == JsonValueKind.String)
                    sort.Add(new JsonObject { ["id"] = ScmId(by["id"]!.GetValue<string>()), ["desc"] = by["desc"]?.GetValueKind() == JsonValueKind.True });
            if (sort.Count > 0) s["sort"] = sort;
            clean.Add(s);
        }
        return clean;
    }

    const int MaxBetweenText = 20;          // characters: a choice, not measured
    const double MaxBetweenSpace = 5;       // em: a choice, not measured

    /// <summary>A column group's id: "group" and a number (columns.js isGroupId).</summary>
    public static bool IsGroupId(string id) => id.Length > 5 && id.StartsWith("group", StringComparison.Ordinal) && int.TryParse(id[5..], out _);

    /// <summary>
    /// The Tree column and the column groups made right (docs/plans/executed/55-PLAN-tree-column.md 3.1, 3.2, 3.6; as columns.js
    /// withTreeGroup): a column in a group that is not there is in none; a group holds no group. Without Tree (a set of
    /// before it): a group first holding Tree, Icon and, when it followed Icon, Name, with Name's width, Fit, minimum,
    /// maximum, Give way and name as shown, so a tree looks as it did. With it: shown, and first, or first in the first
    /// column when that is a group.
    /// </summary>
    public static JsonArray WithTreeGroup(JsonArray cols)
    {
        var list = cols.OfType<JsonObject>().ToList();
        var groups = list.Where(c => c["kind"]?.GetValue<string>() == "group").Select(c => c["id"]!.GetValue<string>()).ToHashSet();
        foreach (var c in list)
            if (c["in"]?.GetValue<string>() is { } g && (!groups.Contains(g) || c["kind"] is not null))
                c.Remove("in");   // what came before it stays: its lead now (plan 59)
        string Id(JsonObject c) => c["id"]!.GetValue<string>();
        // A group without a name of its own holding Name (made before groups took Name's name): named Name.
        foreach (var g in list.Where(c => c["kind"] is not null && c["label"] is null))
            if (list.Any(c => Id(c) == "name" && c["in"]?.GetValue<string>() == Id(g))) g["label"] = "Name";
        var tree = list.FirstOrDefault(c => Id(c) == "tree");
        if (tree is not null)
        {
            tree.Remove("hidden");
            var first = list[0];
            var isGroup = first["kind"] is not null;
            if (first != tree && !(isGroup && tree["in"]?.GetValue<string>() == Id(first) && list.First(c => c["in"]?.GetValue<string>() == Id(first)) == tree))
            {
                list.Remove(tree);
                if (isGroup) { tree["in"] = Id(first); list.Insert(1, tree); }
                else { tree.Remove("in"); list.Insert(0, tree); }
            }
        }
        else
        {
            var iconAt = list.FindIndex(c => Id(c) == "icon");
            var icon = iconAt >= 0 && list[iconAt]["in"] is null ? list[iconAt] : null;
            var name = iconAt >= 0 && iconAt + 1 < list.Count && Id(list[iconAt + 1]) == "name" && list[iconAt + 1]["in"] is null ? list[iconAt + 1] : null;
            var n = 1;
            while (list.Any(c => Id(c) == $"group{n}")) n++;
            var id = $"group{n}";
            // Its fields in the order Sets writes them, so it reads back the same.
            var group = new JsonObject { ["id"] = id, ["width"] = name?["width"]?.DeepClone() ?? 22.0 };
            foreach (var k in new[] { "min", "max", "giveWay" })
                if (name?[k] is { } v) group[k] = v.DeepClone();
            group["fit"] = name?["fit"]?.DeepClone() ?? "manual";
            // Its name as shown is Name's (a column's name in a group counts nowhere).
            if (name is not null) { group["label"] = name["label"]?.DeepClone() ?? "Name"; name.Remove("label"); }
            group["kind"] = "group";
            var parts = new List<JsonObject> { new() { ["id"] = "tree", ["width"] = 3.0, ["in"] = id } };
            foreach (var part in new[] { icon, name })
                if (part is not null) { part["in"] = id; part["between"] = "space"; part["betweenSpace"] = 0.0; parts.Add(part); }
            list = [group, .. parts, .. list.Where(c => !parts.Contains(c))];
        }
        foreach (var c in list) c.Parent?.AsArray().Remove(c);
        return new JsonArray([.. list]);
    }

    /// <summary>The folders' choices, cleaned: { path, set, subfolders }.</summary>
    public static List<JsonObject> Folders(JsonNode? root, JsonArray problems)
    {
        var clean = new List<JsonObject>();
        if (root?["folders"] is not JsonArray folders) return clean;
        foreach (var f in folders)
        {
            if (f?["path"]?.GetValueKind() != JsonValueKind.String || f["set"]?.GetValueKind() != JsonValueKind.String)
            {
                problems.Add($"your {FoldersName}: a folder needs a path and a set.");
                continue;
            }
            clean.Add(new JsonObject
            {
                ["path"] = f["path"]!.GetValue<string>(),
                ["set"] = f["set"]!.GetValue<string>(),
                ["subfolders"] = f["subfolders"]?.GetValueKind() == JsonValueKind.True,
            });
        }
        return clean;
    }

    /// <summary>Your sets written (cleaned first): the sets you made or changed, the shipped ones you deleted, and the
    /// order of all sets (plan 28 3.2; null: as it was).</summary>
    public static void SaveSets(string dataDir, JsonNode? mine, JsonNode? order = null)
    {
        var problems = new JsonArray();
        var path = Path.Combine(dataDir, SetsName);
        var before = File.Exists(path) ? Read(path, problems, "") : null;
        var clean = Sets(new JsonObject { ["sets"] = (mine ?? before?["sets"] ?? new JsonArray()).DeepClone() }, problems, "your sets", true);
        var names = order is not null ? Order(new JsonObject { ["order"] = order.DeepClone() }) : Order(before);
        var content = new JsonObject { ["sets"] = new JsonArray(clean.Select(s => (JsonNode)s).ToArray()) };
        if (names.Count > 0) content["order"] = new JsonArray(names.Select(n => (JsonNode)n).ToArray());
        Write(path, "// Your column sets (docs/plans/executed/11-PLAN-columns.md 3.3; docs/plans/executed/28-PLAN-column-sets-window.md 3.9): they replace shipped ones by name; \"order\": the order of all sets.",
            content);
    }

    /// <summary>The folders' choices written.</summary>
    public static void SaveFolders(string dataDir, JsonNode folders)
    {
        var problems = new JsonArray();
        var clean = Folders(new JsonObject { ["folders"] = folders.DeepClone() }, problems);
        Write(Path.Combine(dataDir, FoldersName), "// The folders that use a column set (docs/plans/executed/11-PLAN-columns.md 3.2).",
            new JsonObject { ["folders"] = new JsonArray(clean.Select(f => (JsonNode)f).ToArray()) });
    }

    static void Write(string path, string comment, JsonObject content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path + ".tmp", comment + "\n" + content.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
        File.Move(path + ".tmp", path, true);
    }
}
