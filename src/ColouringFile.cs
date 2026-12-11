using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Foldex;

/// <summary>
/// colouring.json (docs/plans/46-PLAN-colouring-sets.md 3.1): the colouring sets, in the order Manage colouring gives
/// them, each { name, key, colourings }; a colouring { name, off, columns, text, back, bold, italic, lines }: a colour is
/// { named } (one of the theme's colours, ThemeColours, or a Contrast colour, ThemeFile.ContrastNames; a { slot } kept
/// before is the Contrast colour of that place) or { colour: "#rrggbb" }, with an intensity 0 to 100;
/// bold and italic true, false or absent (unset); lines in the filter set format (web/filters.js), kept as they come.
/// And the set new panes get (default: a set's name, or null). The one in defaults is shipped; a colouring.json in the
/// data folder replaces it whole, written by Foldex through a temporary file. A file that cannot be read counts as
/// the shipped one; anything not right in it is left out.
/// </summary>
static partial class ColouringFile
{
    public const string Name = "colouring.json";

    static readonly JsonDocumentOptions Options = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex Hex();

    /// <summary>{ sets: [{ name, key, colourings: [...] }], default }: yours, else the shipped one.</summary>
    public static JsonObject Load(string dataDir, string defaultsPath)
    {
        var mine = Path.Combine(dataDir, Name);
        return Clean(Read(File.Exists(mine) ? mine : defaultsPath));
    }

    static JsonNode? Read(string path)
    {
        try { return JsonNode.Parse(File.ReadAllText(path), documentOptions: Options); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    internal static JsonObject Clean(JsonNode? root)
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
        return new JsonObject { ["sets"] = sets, ["default"] = chosen is not null && names.Contains(chosen) ? chosen : null };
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

    public static JsonObject Save(string dataDir, JsonNode colouring)
    {
        var clean = Clean(colouring);
        var path = Path.Combine(dataDir, Name);
        Directory.CreateDirectory(dataDir);
        File.WriteAllText(path + ".tmp", "// The colouring sets and the set new panes get (docs/plans/46-PLAN-colouring-sets.md). Written by Foldex.\n" +
            clean.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
        File.Move(path + ".tmp", path, true);
        return clean;
    }
}
