using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Foldex;

/// <summary>
/// colouring.json (docs/plans/executed/46-PLAN-colouring-sets.md 3.1): the colouring sets, in the order Manage colouring gives
/// them, each { name, key, colourings }; a colouring { name, off, columns, text, back, bold, italic, lines }: a colour is
/// { named } (one of the theme's colours, ThemeColours, or a Contrast colour, ThemeFile.ContrastNames; a { slot } kept
/// before is the Contrast colour of that place) or { colour: "#rrggbb" }, with an intensity 0 to 100;
/// bold and italic true, false or absent (unset); lines in the filter set format (web/filters.js), kept as they come.
/// And the set new panes get (default: a set's name, or null), and the sets left out of the drop-down and the menus
/// (hidden: their names, shipped and own; absent when none). The one in defaults is shipped: its sets always there,
/// read-only, new with every version; a colouring.json in the data folder holds your own sets beside them and the
/// default, written by Foldex through a temporary file. A file that cannot be read holds none; anything not right in
/// it is left out.
/// </summary>
static partial class ColouringFile
{
    public const string Name = "colouring.json";

    static readonly JsonDocumentOptions Options = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex Hex();

    /// <summary>{ sets: [{ name, key, shipped, colourings: [...] }], default } (plan 46 3.9): the shipped sets first,
    /// marked `shipped` (read-only, new with every version), then yours from your colouring.json; a set of yours with a
    /// shipped set's name is yours and the shipped one is left out. The default: yours once you have the file, else the
    /// shipped one's.</summary>
    public static JsonObject Load(string dataDir, string defaultsPath)
    {
        var shipped = Clean(Read(defaultsPath));
        var path = Path.Combine(dataDir, Name);
        if (!File.Exists(path))
        {
            foreach (var set in shipped["sets"]!.AsArray()) set!["shipped"] = true;
            return shipped;
        }
        var shippedNames = shipped["sets"]!.AsArray().Select(s => s!["name"]!.GetValue<string>()).ToList();
        var mine = Clean(Read(path), shippedNames);
        var mineNames = mine["sets"]!.AsArray().Select(s => s!["name"]!.GetValue<string>()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var sets = new JsonArray();
        foreach (var set in shipped["sets"]!.AsArray().Where(s => !mineNames.Contains(s!["name"]!.GetValue<string>())).ToList())
        {
            shipped["sets"]!.AsArray().Remove(set);
            set!["shipped"] = true;
            sets.Add(set);
        }
        foreach (var set in mine["sets"]!.AsArray().ToList())
        {
            mine["sets"]!.AsArray().Remove(set);
            sets.Add(set);
        }
        var all = new JsonObject { ["sets"] = sets, ["default"] = mine["default"]?.DeepClone() };
        if (mine["hidden"] is JsonArray hidden) all["hidden"] = hidden.DeepClone();   // yours, for shipped sets too
        return all;
    }

    static JsonNode? Read(string path)
    {
        try
        {
            var node = JsonNode.Parse(File.ReadAllText(path), documentOptions: Options);
            FilterLines.WithoutOrEmpty(node);   // a line's "or ... is empty" as two lines (FilterLines.cs)
            return node;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    /// <summary>`others`: the names of sets kept elsewhere (the shipped ones) that the default may name too.</summary>
    internal static JsonObject Clean(JsonNode? root, IEnumerable<string>? others = null)
    {
        var sets = new JsonArray();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in root?["sets"] as JsonArray ?? [])
        {
            var name = Text(s?["name"])?.Trim() ?? "";
            if (name.Length == 0 || !names.Add(name)) continue;
            var colourings = new JsonArray();
            foreach (var c in s!["colourings"] as JsonArray ?? []) if (Colouring(c) is { } kept) colourings.Add(kept);
            var set = new JsonObject { ["name"] = name, ["colourings"] = colourings };
            if (Text(s["key"]) is { } k && KeysFile.Normalize(k) is string key) set["key"] = key;
            sets.Add(set);
        }
        var chosen = Text(root?["default"]);
        var known = new HashSet<string>(names.Concat(others ?? []), StringComparer.OrdinalIgnoreCase);
        var clean = new JsonObject { ["sets"] = sets, ["default"] = chosen is not null && known.Contains(chosen) ? chosen : null };
        // The sets not shown in the list (Manage colouring's Shown box: left out of the drop-down and the menus only), by
        // name: a shipped set is not saved, so it cannot carry a mark of its own; one list for shipped and own sets alike.
        // A name of no set is left out; absent when none.
        // Each as its set has it (the page compares names as they are).
        var byName = names.Concat(others ?? []).GroupBy(n => n, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var hidden = (root?["hidden"] as JsonArray ?? []).Select(Text).OfType<string>().Select(n => byName.GetValueOrDefault(n.Trim()))
            .OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (hidden.Count > 0) clean["hidden"] = new JsonArray([.. hidden.Select(n => (JsonNode)n)]);
        return clean;
    }

    static string? Text(JsonNode? n) => n?.GetValueKind() == JsonValueKind.String ? n.GetValue<string>() : null;

    static JsonObject? Colouring(JsonNode? c)
    {
        if (c is not JsonObject o) return null;
        var kept = new JsonObject
        {
            ["name"] = Text(o["name"])?.Trim() ?? "",
            ["lines"] = o["lines"] is JsonArray lines ? lines.DeepClone() : new JsonArray(),
        };
        if (o["off"]?.GetValueKind() == JsonValueKind.True) kept["off"] = true;
        // The columns it is for (plan 46 3.1): absent, the full line; a list of column ids and "icon", the ones named.
        if (o["columns"] is JsonArray columns)
            kept["columns"] = new JsonArray([.. columns.Select(Text).OfType<string>().Where(id => id.Length > 0).Distinct().Select(id => (JsonNode)id)]);
        foreach (var field in new[] { "text", "back" }) if (Colour(o[field]) is { } colour) kept[field] = colour;
        // The background's corners, 0 (square) to 100 (fully round, a pill); left out when square.
        if (kept["back"] is JsonObject back && o["back"]?["round"]?.GetValueKind() == JsonValueKind.Number
            && Math.Clamp((int)Math.Round(o["back"]!["round"]!.GetValue<double>()), 0, 100) is > 0 and var round)
            back["round"] = round;
        foreach (var field in new[] { "bold", "italic" })
            if (o[field]?.GetValueKind() is JsonValueKind.True or JsonValueKind.False) kept[field] = o[field]!.GetValue<bool>();
        return kept;
    }

    /// <summary>The theme's own colours a colouring can take (plan 46 3.3, the Theme group; web/colouring.js
    /// ColouringNames has their CSS variables).</summary>
    public static readonly string[] ThemeColours = ["text", "dimText", "accent", "warning", "background", "sideBackground", "bar", "selection",
        "pane1", "pane2", "pane3"];

    // { named, intensity } or { colour, intensity }; the intensity 0 to 100, 100 when not given.
    static JsonObject? Colour(JsonNode? n)
    {
        if (n is not JsonObject o) return null;
        var intensity = o["intensity"]?.GetValueKind() == JsonValueKind.Number ? Math.Clamp((int)Math.Round(o["intensity"]!.GetValue<double>()), 0, 100) : 100;
        if (Text(o["named"]) is { } name && (ThemeColours.Contains(name) || ThemeFile.ContrastNames.Contains(name)))
            return new JsonObject { ["named"] = name, ["intensity"] = intensity };
        if (o["slot"]?.GetValueKind() == JsonValueKind.Number && o["slot"]!.GetValue<double>() is var slot
            && slot == Math.Floor(slot) && slot >= 0 && slot < ThemeFile.ContrastNames.Length)
            return new JsonObject { ["named"] = ThemeFile.ContrastNames[(int)slot], ["intensity"] = intensity };
        if (Text(o["colour"]) is { } hex && Hex().IsMatch(hex))
            return new JsonObject { ["colour"] = hex.ToLowerInvariant(), ["intensity"] = intensity };
        return null;
    }

    /// <summary>Yours written: the sets not marked shipped, and the default (a shipped set's name too); returned as
    /// Load gives it, the shipped sets with yours.</summary>
    public static JsonObject Save(string dataDir, JsonNode colouring, string defaultsPath)
    {
        var shippedNames = Clean(Read(defaultsPath))["sets"]!.AsArray().Select(s => s!["name"]!.GetValue<string>()).ToList();
        var own = new JsonObject
        {
            ["sets"] = new JsonArray([.. (colouring["sets"] as JsonArray ?? []).Where(s => s?["shipped"]?.GetValueKind() != JsonValueKind.True).Select(s => s!.DeepClone())]),
            ["default"] = colouring["default"]?.DeepClone(),
            ["hidden"] = colouring["hidden"]?.DeepClone(),   // shipped sets' names too (Clean)
        };
        var clean = Clean(own, shippedNames);
        var path = Path.Combine(dataDir, Name);
        Directory.CreateDirectory(dataDir);
        File.WriteAllText(path + ".tmp", "// The colouring sets and the set new panes get (docs/plans/executed/46-PLAN-colouring-sets.md). Written by Foldex.\n" +
            clean.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
        File.Move(path + ".tmp", path, true);
        return Load(dataDir, defaultsPath);
    }
}
