using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GPBanner;

// CounterStrikeSharp writes a plugin's json only when the file does not exist yet: a setting added by an update works
// with its default value, but never shows up in the server's file. This appends every missing key with the value the
// plugin uses now and keeps everything the file already has (the owner's values are never overwritten).
// (The same idea as GP_Check's / GP_Zombie's ConfigFill.)
internal static class ConfigFill
{
    private static readonly JsonSerializerOptions Write = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly JsonDocumentOptions Read = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    // …/counterstrikesharp/configs/plugins/<Name>/<Name>.json for …/counterstrikesharp/plugins/<Name>
    public static string? ConfigPath(string moduleDirectory)
    {
        var trimmed = moduleDirectory.TrimEnd('/', '\\');
        var name = Path.GetFileName(trimmed);
        var root = Path.GetDirectoryName(Path.GetDirectoryName(trimmed));
        if (string.IsNullOrEmpty(name) || root is null) return null;
        return Path.Combine(root, "configs", "plugins", name, name + ".json");
    }

    // The keys of `config` the file does not have are added; returns their names
    public static List<string> AddMissing<T>(string? path, T config, Action<string> log)
    {
        var added = new List<string>();
        try
        {
            if (path is null || !File.Exists(path)) return added;
            if (JsonNode.Parse(File.ReadAllText(path), documentOptions: Read) is not JsonObject file) return added;
            if (JsonSerializer.SerializeToNode(config, Write) is not JsonObject current) return added;

            Merge(file, current, "", added);
            if (added.Count == 0) return added;

            File.WriteAllText(path, file.ToJsonString(Write));
            log($"config: new settings added to {Path.GetFileName(path)}: {string.Join(", ", added)}");
        }
        catch (Exception e)
        {
            log($"config: could not add the new settings to the json: {e.Message}");
        }
        return added;
    }

    // Writes one top-level key of the server's json (ConfigVersion after an upgrade)
    public static void SetKey<T>(string? path, string key, T value, Action<string> log)
    {
        try
        {
            if (path is null || !File.Exists(path)) return;
            if (JsonNode.Parse(File.ReadAllText(path), documentOptions: Read) is not JsonObject file) return;
            var existing = file.FirstOrDefault(p => string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase)).Key ?? key;
            file[existing] = JsonSerializer.SerializeToNode(value, Write);
            File.WriteAllText(path, file.ToJsonString(Write));
        }
        catch (Exception e)
        {
            log($"config: could not write {key}: {e.Message}");
        }
    }

    private static void Merge(JsonObject file, JsonObject current, string prefix, List<string> added)
    {
        foreach (var (key, value) in current)
        {
            if (value is null) continue;
            var existing = file.FirstOrDefault(p => string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase));
            if (existing.Key is null)
            {
                file[key] = value.DeepClone();
                added.Add(prefix + key);
            }
            else if (existing.Value is JsonObject inner && value is JsonObject innerCurrent)
            {
                Merge(inner, innerCurrent, prefix + existing.Key + ".", added);
            }
        }
    }
}
