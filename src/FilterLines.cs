using System.Text.Json.Nodes;

namespace Foldex;

/// <summary>
/// A filter line's "or ... is empty" (`orEmpty`) is gone: it was an Or hidden in one line. Wherever filter lines are kept
/// (filters.json, colouring.json, columnsets.json, searches.json, the panes' filters in projects.json) a line with it is
/// read as two, in brackets: the line, Or the field has no value; with Not on the line: Not the line, And the field has a
/// value. The same items pass.
/// </summary>
static class FilterLines
{
    /// <summary>Every array of filter lines in `node` (any depth) without orEmpty, in place; true when one changed.</summary>
    public static bool WithoutOrEmpty(JsonNode? node)
    {
        var changed = false;
        switch (node)
        {
            case JsonArray a:
                if (a.Any(IsLine)) changed |= Convert(a);
                foreach (var item in a.ToList()) changed |= WithoutOrEmpty(item);
                break;
            case JsonObject o:
                foreach (var (_, v) in o.ToList()) changed |= WithoutOrEmpty(v);
                break;
        }
        return changed;
    }

    static bool IsLine(JsonNode? n) => n is JsonObject o && o.ContainsKey("field") && o["cond"] is JsonObject;

    static int Count(JsonNode? n) => n is JsonValue v && v.TryGetValue<double>(out var d) ? (int)d : 0;

    // One array of lines.
    static bool Convert(JsonArray lines)
    {
        var changed = false;
        for (var k = 0; k < lines.Count; k++)
        {
            if (lines[k] is not JsonObject line || !line.ContainsKey("orEmpty")) continue;
            var on = line["orEmpty"] is JsonValue v && v.TryGetValue<bool>(out var b) && b;
            line.Remove("orEmpty");
            changed = true;
            var op = line["cond"]?["op"]?.GetValue<string>();
            if (!on || op is "has" or "none") continue;   // nothing it added
            var not = line["not"] is JsonValue n && n.TryGetValue<bool>(out var nb) && nb;
            var close = Count(line["close"]);
            line["open"] = Count(line["open"]) + 1;
            line["close"] = 0;
            var empty = new JsonObject
            {
                ["join"] = not ? "and" : "or", ["open"] = 0, ["close"] = close + 1, ["not"] = false,
                ["folders"] = line["folders"]?.DeepClone() ?? true, ["files"] = line["files"]?.DeepClone() ?? true,
                ["field"] = line["field"]!.DeepClone(), ["cond"] = new JsonObject { ["op"] = not ? "has" : "none" },
            };
            lines.Insert(k + 1, empty);
            k++;
        }
        return changed;
    }
}
