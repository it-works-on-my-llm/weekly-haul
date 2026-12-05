using System.Text.Json;
using PullList.Core;
using Errors = System.Collections.Generic.List<(string Path, string Message)>;

namespace PullList.Import;

/// <summary>
/// Reads label rules files (format 1) and checks them strictly.
/// </summary>
/// <remarks>
/// The JSON tree is walked by hand, so every mistake names its exact path, and
/// walking goes on after a mistake, so a person fixing a file sees every mistake
/// at once. A file with any mistake gives no file at all rather than half of one.
/// </remarks>
public static class LabelRules
{
    /// <summary>The rules format this version reads.</summary>
    public const int FormatVersion = 1;

    /// <summary>The largest file read; anything bigger is refused before parsing.</summary>
    public const int MaxBytes = 4 * 1024 * 1024;

    public const int MaxDisabled = 10_000;

    private const string SlugRule = "use 1 to 64 lowercase letters, digits and single hyphens, starting with a letter and not ending with a hyphen";

    private static readonly string[] TopNames = ["format", "labels", "rules", "disable"];

    /// <summary>Reads and checks one rules file; <c>File</c> is null whenever there's any error.</summary>
    /// <param name="origin">Where the file came from, such as its name; copied into every error.</param>
    /// <param name="json">The file's contents.</param>
    public static (LabelRulesFile? File, IReadOnlyList<LabelRulesError> Errors) Load(string origin, Stream json)
    {
        ArgumentNullException.ThrowIfNull(origin);
        ArgumentNullException.ThrowIfNull(json);
        var errors = new Errors();
        var file = Read(json, errors);
        return (errors.Count == 0 ? file : null, errors.Select(e => new LabelRulesError(origin, e.Path, e.Message)).ToList());
    }

    private static LabelRulesFile? Read(Stream json, Errors errors)
    {
        byte[]? bytes = StreamInput.ReadCapped(json, MaxBytes);
        if (bytes is null)
        {
            errors.Add(("$", "the file is over 4 MiB, so it wasn't read"));
            return null;
        }

        try
        {
            // The reader's depth limit (64) leaves room for rule conditions, which nest at most 16 deep.
            using var document = JsonDocument.Parse(bytes, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = false });
            return ReadFile(document.RootElement, errors);
        }
        catch (JsonException ex)
        {
            errors.Add(("$", $"JSON syntax error on line {(ex.LineNumber ?? 0) + 1}"));
            return null;
        }
    }

    private static LabelRulesFile? ReadFile(JsonElement root, Errors errors)
    {
        if (Properties(root, "", TopNames, errors, "the file doesn't hold a rules object") is not { } props)
        {
            return null;
        }

        if (!props.TryGetValue("format", out var format))
        {
            errors.Add(("$", "format is missing"));
        }
        else if (!(format.ValueKind == JsonValueKind.Number && format.TryGetInt32(out int version) && version == FormatVersion))
        {
            errors.Add(("format", $"format {LabelText.Shorten(format.GetRawText())} isn't supported; this version of Weekly Haul reads format {FormatVersion}"));
        }

        // Label definitions and rules are read in the next change; until then only empty lists pass.
        foreach (string name in (string[])["labels", "rules"])
        {
            if (props.TryGetValue(name, out var list) && (list.ValueKind != JsonValueKind.Array || list.GetArrayLength() > 0))
            {
                errors.Add((name, list.ValueKind == JsonValueKind.Array ? $"{name} come in the next change" : $"must be a list of {name}"));
            }
        }

        var disabled = new List<string>();
        // Each id maps to the path of the entry that first listed it.
        var disabledIds = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (node, path) in Items(props, "disable", MaxDisabled, "rule ids", errors))
        {
            string? id = node.ValueKind == JsonValueKind.String ? node.GetString() : null;
            if (!Slug.IsValid(id))
            {
                errors.Add((path, $"{LabelText.Shorten(node.GetRawText())} isn't a valid rule id: {SlugRule}"));
            }
            else if (!disabledIds.TryAdd(id, path))
            {
                errors.Add((path, $"rule id \"{id}\" is already listed at {disabledIds[id]}"));
            }
            else
            {
                disabled.Add(id);
            }
        }

        return new LabelRulesFile([], [], disabled);
    }

    /// <summary>The object's properties; unknown and repeated names are mistakes.</summary>
    private static Dictionary<string, JsonElement>? Properties(JsonElement node, string path, string[] allowed, Errors errors, string notObject)
    {
        if (node.ValueKind != JsonValueKind.Object)
        {
            errors.Add((path.Length == 0 ? "$" : path, notObject));
            return null;
        }

        var props = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var prop in node.EnumerateObject())
        {
            string name = LabelText.Shorten(prop.Name);
            string at = path.Length == 0 ? name : $"{path}.{name}";
            if (!allowed.Contains(prop.Name))
            {
                errors.Add((at, $"unknown property \"{name}\""));
            }
            else if (!props.TryAdd(prop.Name, prop.Value))
            {
                errors.Add((at, $"property \"{name}\" appears more than once"));
            }
        }

        return props;
    }

    /// <summary>The entries of an optional list property, each with its path; none when it's missing or wrong.</summary>
    private static List<(JsonElement Node, string Path)> Items(Dictionary<string, JsonElement> props, string name, int max, string what, Errors errors)
    {
        if (!props.TryGetValue(name, out var list))
        {
            return [];
        }

        if (list.ValueKind != JsonValueKind.Array)
        {
            errors.Add((name, $"must be a list of {what}"));
            return [];
        }

        int count = list.GetArrayLength();
        if (count > max)
        {
            errors.Add((name, $"must list at most {max} {what}, not {count}"));
            return [];
        }

        return [.. list.EnumerateArray().Select((node, i) => (node, $"{name}[{i}]"))];
    }
}
