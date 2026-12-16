using System.Text.Json;
using System.Text.Json.Nodes;

namespace Foldex;

/// <summary>
/// settings.json: your settings (as LexPen's). The one in defaults holds every setting with its default (and a comment
/// per setting); the one in the data folder holds only what differs, so it is short and can be edited by hand or
/// copied to another PC. Comments (//) and trailing commas are allowed in both. A name that is not a setting, or a
/// value of another kind than the default (text, number, true / false), is reported and skipped. A default whose name
/// ends in ".*" stands for a family ("view.*": "view.list", "view.details", ...).
/// </summary>
static class SettingsFile
{
    public const string Name = "settings.json";

    static readonly JsonDocumentOptions Options = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
    static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    /// <summary>A setting that became others: its value in your file is theirs, unless your file sets them itself; the
    /// next time a setting is written, the file gets the new names in its place.</summary>
    static readonly Dictionary<string, string[]> Renamed = new()
    {
        ["ignorePaneActivationClick"] = ["ignoreRootPaneActivationClick", "ignoreChildPaneActivationClick"],
    };

    /// <summary>A setting that became another of another kind: its value in your file turned into the new one's, unless
    /// your file sets that itself; written back as the new one, as a renamed one is (null: nothing to keep).</summary>
    static readonly Dictionary<string, (string Name, Func<JsonNode?, JsonNode?> Convert)> Converted = new()
    {
        // docs/plans/executed/33-PLAN-preview-plugins.md 3.1: the types for Windows' handler, now the viewer kept per type.
        ["previewWindowsTypes"] = ("previewViewers", v =>
            Shell.Viewers.FromWindowsTypes(v?.GetValueKind() == JsonValueKind.String ? v.GetValue<string>() : null) is { Count: > 0 } o ? o : null),
    };

    // Your settings with an old name given to its new names (those your file does not set).
    static JsonObject Renaming(JsonObject own)
    {
        foreach (var (old, names) in Renamed)
        {
            if (!own.TryGetPropertyValue(old, out var value)) continue;
            own.Remove(old);
            foreach (var name in names) if (!own.ContainsKey(name)) own[name] = value?.DeepClone();
        }
        foreach (var (old, (name, convert)) in Converted)
        {
            if (!own.TryGetPropertyValue(old, out var value)) continue;
            own.Remove(old);
            if (!own.ContainsKey(name) && convert(value) is JsonNode now) own[name] = now;
        }
        return own;
    }

    /// <summary>{ values: every setting with its value, user: the names you set, defaults: { ... }, problems: [...] }.
    /// A user file that cannot be read leaves the defaults in place and says so.</summary>
    public static JsonObject Merge(string defaults, string? user, string userName = Name)
    {
        var problems = new JsonArray();
        var defaultValues = Parse(defaults, "the default " + Name, problems) ?? new JsonObject();
        var values = (JsonObject)defaultValues.DeepClone();
        var mine = new JsonArray();
        if (user is not null && Parse(user, userName, problems) is JsonObject own)
            foreach (var (name, value) in Renaming(own))
            {
                if (Problem(defaultValues, name, value) is string problem)
                {
                    problems.Add($"{userName}: {problem}");
                    continue;
                }
                values[name] = value!.DeepClone();
                if (!JsonNode.DeepEquals(value, Standard(defaultValues, name))) mine.Add(name);
            }
        return new JsonObject { ["values"] = values, ["user"] = mine, ["defaults"] = defaultValues, ["problems"] = problems };
    }

    /// <summary>The user file's text after setting one value: a value equal to the default leaves the file.
    /// Throws when the name or the kind of value is wrong.</summary>
    public static string Set(string defaults, string? user, string name, JsonNode? value)
    {
        var defaultValues = Parse(defaults, Name, new JsonArray()) ?? new JsonObject();
        var own = Renaming((user is null ? null : Parse(user, Name, new JsonArray())) ?? new JsonObject());
        if (Problem(defaultValues, name, value) is string problem) throw new ArgumentException(problem);        if (JsonNode.DeepEquals(value, Standard(defaultValues, name))) own.Remove(name);
        else own[name] = value!.DeepClone();
        return own.ToJsonString(Indented);
    }

    // The default of a setting, also of one of a family ("view.list": the default of "view.*").
    static JsonNode? Standard(JsonObject defaults, string name) =>
        defaults.TryGetPropertyValue(name, out var v) ? v
        : name.Contains('.') && defaults.TryGetPropertyValue(name[..name.LastIndexOf('.')] + ".*", out var family) ? family : null;

    static JsonObject? Parse(string text, string source, JsonArray problems)
    {
        try
        {
            if (JsonNode.Parse(text, documentOptions: Options) is JsonObject o) return o;
            problems.Add($"{source}: the file must hold one {{ ... }} of settings.");
        }
        catch (JsonException ex) { problems.Add($"{source}: {ex.Message}"); }
        return null;
    }

    static string? Problem(JsonObject defaults, string name, JsonNode? value)
    {
        if (!defaults.TryGetPropertyValue(name, out var standard)
            && !(name.Contains('.') && defaults.TryGetPropertyValue(name[..name.LastIndexOf('.')] + ".*", out standard)))
            return $"\"{name}\" is not a setting.";
        if (value is null || Kind(value) != Kind(standard)) return $"\"{name}\" needs {Describe(standard)}.";
        return null;
    }

    static string Kind(JsonNode? node) => node?.GetValueKind() switch
    {
        JsonValueKind.True or JsonValueKind.False => "bool",
        JsonValueKind.Number => "number",
        JsonValueKind.String => "text",
        var k => k.ToString() ?? "null",
    };

    static string Describe(JsonNode? node) => Kind(node) switch
    {
        "bool" => "true or false",
        "number" => "a number",
        "text" => "a text in quotes",
        var k => k,
    };

    public static string DefaultsPath => Path.Combine(AppHost.DefaultsDir, Name);

    /// <summary>The settings of every profile, not of one (docs/plans/executed/49-PLAN-background-and-tray.md 3.2): how Foldex
    /// runs and starts, and what the one process does for every profile (docs/plans/executed/57-PLAN-one-process-for-all-profiles.md
    /// 3.3): the folder cache, the elevated helper, investigate problems. Kept in the top data folder's settings.json
    /// (Default's), whichever profile sets or reads them.</summary>
    public static readonly string[] Shared = ["keepRunning", "startWithWindows", "keepWindowReady", "folderCacheMB", "backgroundCacheMB",
        "cacheNetwork", "helperMinutes", "investigateProblems"];

    /// <summary>The folder whose settings.json holds a setting: the top data folder for a shared one, else this one.</summary>
    public static string FolderOf(string dataDir, string name) => Shared.Contains(name) ? AppHost.TopDir : dataDir;

    static string? ReadUser(string userPath)
    {
        try { return File.Exists(userPath) ? File.ReadAllText(userPath) : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>The merged settings for this installation: defaults\settings.json and yours in the data folder; the
    /// shared ones from the top data folder's (`shared`: their names, for the settings window).</summary>
    public static JsonObject Load(string dataDir)
    {
        var userPath = Path.Combine(dataDir, Name);
        var defaults = File.ReadAllText(DefaultsPath);
        var merged = Merge(defaults, ReadUser(userPath), userPath);
        if (!string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(dataDir)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(AppHost.TopDir)),
            StringComparison.OrdinalIgnoreCase))
        {
            var topPath = Path.Combine(AppHost.TopDir, Name);
            var top = Merge(defaults, ReadUser(topPath), topPath);
            var values = merged["values"]!.AsObject();
            var mine = merged["user"]!.AsArray();
            var topMine = top["user"]!.AsArray().Select(n => n!.GetValue<string>()).ToHashSet();
            foreach (var name in Shared)
            {
                values[name] = top["values"]![name]?.DeepClone();
                foreach (var n in mine.Where(n => n!.GetValue<string>() == name).ToList()) mine.Remove(n);
                if (topMine.Contains(name)) mine.Add(name);
            }
        }
        merged["shared"] = new JsonArray([.. Shared.Select(n => (JsonNode?)n)]);
        merged["userFile"] = userPath;
        // Windows' short date and short time, as the regional settings have them: the dates as System (dates.js).
        var format = System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat;
        merged["systemDate"] = $"{format.ShortDatePattern} {format.ShortTimePattern}";
        // A debug build: the setting investigateProblems and its means are there (plan 47 3.9).
        merged["investigate"] = Diagnostics.Available;
        return merged;
    }

    /// <summary>Sets one value in your file (written whole, as plain JSON: comments in it do not survive).</summary>
    public static void Write(string dataDir, string name, JsonNode? value)
    {
        dataDir = FolderOf(dataDir, name);
        var userPath = Path.Combine(dataDir, Name);
        var user = File.Exists(userPath) ? File.ReadAllText(userPath) : null;
        var text = Set(File.ReadAllText(DefaultsPath), user, name, value);
        Directory.CreateDirectory(dataDir);
        File.WriteAllText(userPath, text);
    }
}
