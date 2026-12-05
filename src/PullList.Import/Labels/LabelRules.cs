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

    public const int MaxLabels = 500;
    public const int MaxRules = 10_000;
    public const int MaxDisabled = 10_000;

    private const int MaxName = 100;
    private const int MaxDescription = 200;
    private const string SlugRule = "use 1 to 64 lowercase letters, digits and single hyphens, starting with a letter and not ending with a hyphen";

    private static readonly string[] TopNames = ["format", "labels", "rules", "disable"];
    private static readonly string[] LabelNames = ["id", "name", "kind"];
    private static readonly string[] RuleNames = ["id", "label", "description", "when", "unless"];

    private const string ShippedResource = "rules/labels.json";
    // The self-check expects exactly these label ids, in this order; update the list whenever a shipped label is added.
    private static readonly string[] ShippedLabelIds =
    [
        "promo", "catalog", "store-exclusive", "tie-in", "custom-comic", "reference", "reprint-edition", "duplicate-edition", "kids-magazine", "foreign-arm",
        "vertigo", "wildstorm", "cmx", "johnny-dc", "americas-best-comics", "elseworlds", "cliffhanger", "homage", "focus", "paradox", "tangent", "minx",
        "milestone", "zuda", "helix", "marvel-knights", "max", "icon", "ultimate", "tsunami", "m-tech", "epic", "malibu-ultraverse",
    ];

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

    /// <summary>Loads the label rules file shipped inside the app.</summary>
    /// <exception cref="InvalidOperationException">The shipped file is missing or has a mistake, which is a bug.</exception>
    public static LabelRulesFile LoadShipped()
    {
        using var stream = typeof(LabelRules).Assembly.GetManifestResourceStream(ShippedResource)
            ?? throw new InvalidOperationException($"the shipped file {ShippedResource} isn't in the app");
        var (file, errors) = Load(ShippedResource, stream);
        if (file is null)
        {
            throw new InvalidOperationException("The shipped label rules have mistakes: " + string.Join("; ", errors.Select(e => $"{e.Origin}: {e.Path}: {e.Message}")));
        }

        return file;
    }

    /// <summary>
    /// The published app's self-check step: loads the shipped file and writes
    /// one line. Returns false, with a "self-check failed" line, instead of throwing.
    /// </summary>
    /// <remarks>
    /// It expects exactly the shipped label ids and no disabled rules, so a label
    /// dropped from the file fails the check. The rule count is only printed, so
    /// adding rules doesn't touch the check. Calling this from the app also keeps
    /// the trimmer from dropping the embedded file.
    /// </remarks>
    public static bool CheckShipped(TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(output);
        try
        {
            var file = LoadShipped();
            var ids = file.Labels.Select(l => l.Id.Value).ToList();
            if (!ids.SequenceEqual(ShippedLabelIds))
            {
                string missing = string.Join(", ", ShippedLabelIds.Except(ids, StringComparer.Ordinal));
                string extra = string.Join(", ", ids.Except(ShippedLabelIds, StringComparer.Ordinal));
                throw new InvalidOperationException($"expected the {ShippedLabelIds.Length} shipped labels in order but loaded {ids.Count}; missing: {(missing.Length == 0 ? "none" : missing)}; unexpected: {(extra.Length == 0 ? "none" : extra)}.");
            }

            if (file.Disabled.Count > 0)
            {
                throw new InvalidOperationException($"the shipped file disables rules ({string.Join(", ", file.Disabled)}); only user files may.");
            }

            output.WriteLine($"ok: label rules ({ids.Count} labels, {file.Rules.Count} rules)");
            return true;
        }
        catch (Exception ex)
        {
            output.WriteLine($"self-check failed: label rules: {ex.Message}");
            return false;
        }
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

        // Each id maps to the path of the entry that first defined it.
        var labelIds = new Dictionary<string, string>(StringComparer.Ordinal);
        var labels = Items(props, "labels", MaxLabels, "labels", errors)
            .Select(item => ReadLabel(item.Node, item.Path, labelIds, errors))
            .ToList();
        var ruleIds = new Dictionary<string, string>(StringComparer.Ordinal);
        var rules = Items(props, "rules", MaxRules, "rules", errors)
            .Select(item => ReadRule(item.Node, item.Path, labelIds, ruleIds, errors))
            .ToList();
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

        // Load hands out the file only when there are no errors, so no null entry is ever seen.
        return new LabelRulesFile([.. labels.OfType<LabelDefinition>()], [.. rules.OfType<LabelRule>()], disabled);
    }

    private static LabelDefinition? ReadLabel(JsonElement node, string path, Dictionary<string, string> labelIds, Errors errors)
    {
        if (Properties(node, path, LabelNames, errors, "a label must be an object") is not { } props)
        {
            return null;
        }

        string? id = SlugValue(props, path, "id", errors);
        if (id is not null && !labelIds.TryAdd(id, path))
        {
            errors.Add(($"{path}.id", $"label id \"{id}\" is already defined at {labelIds[id]}"));
            id = null;
        }

        string? name = Text(props, path, "name", MaxName, errors);
        LabelKind? kind = null;
        if (Required(props, path, "kind", errors) is { } value)
        {
            kind = value.ValueKind == JsonValueKind.String ? value.GetString() switch
            {
                "content" => LabelKind.Content,
                "imprint" => LabelKind.Imprint,
                _ => null,
            } : null;
            if (kind is null)
            {
                errors.Add(($"{path}.kind", $"kind {LabelText.Shorten(value.GetRawText())} isn't one of: content, imprint"));
            }
        }

        return id is null || name is null || kind is null ? null : new LabelDefinition(new LabelId(id), name, kind.Value);
    }

    private static LabelRule? ReadRule(JsonElement node, string path, Dictionary<string, string> labelIds, Dictionary<string, string> ruleIds, Errors errors)
    {
        if (Properties(node, path, RuleNames, errors, "a rule must be an object") is not { } props)
        {
            return null;
        }

        int before = errors.Count;
        string? id = SlugValue(props, path, "id", errors);
        if (id is not null && !ruleIds.TryAdd(id, path))
        {
            errors.Add(($"{path}.id", $"rule id \"{id}\" is already defined at {ruleIds[id]}"));
        }

        string? label = null;
        if (Required(props, path, "label", errors) is { } value)
        {
            label = value.ValueKind == JsonValueKind.String ? value.GetString() : null;
            if (label is null || !labelIds.ContainsKey(label))
            {
                // Cross-file lookup comes with user files (#126).
                errors.Add(($"{path}.label", $"rule uses label {LabelText.Shorten(value.GetRawText())}, which this file doesn't define"));
                label = null;
            }
        }

        string? description = Text(props, path, "description", MaxDescription, errors);
        var when = Required(props, path, "when", errors) is { } whenNode ? ConditionParser.Parse(whenNode, $"{path}.when", errors) : null;
        var unless = props.TryGetValue("unless", out var unlessNode) ? ConditionParser.Parse(unlessNode, $"{path}.unless", errors) : null;

        // With no new mistake, every check above passed, so nothing used here is null.
        return errors.Count == before ? new LabelRule(id!, new LabelId(label!), description!, when!, unless) : null;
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

    private static JsonElement? Required(Dictionary<string, JsonElement> props, string path, string name, Errors errors)
    {
        if (props.TryGetValue(name, out var value))
        {
            return value;
        }

        errors.Add((path, $"{name} is missing"));
        return null;
    }

    private static string? SlugValue(Dictionary<string, JsonElement> props, string path, string name, Errors errors)
    {
        if (Required(props, path, name, errors) is not { } value)
        {
            return null;
        }

        string? text = value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        if (Slug.IsValid(text))
        {
            return text;
        }

        errors.Add(($"{path}.{name}", $"{name} {LabelText.Shorten(value.GetRawText())} isn't valid: {SlugRule}"));
        return null;
    }

    private static string? Text(Dictionary<string, JsonElement> props, string path, string name, int max, Errors errors)
    {
        if (Required(props, path, name, errors) is not { } value)
        {
            return null;
        }

        string? text = value.ValueKind == JsonValueKind.String ? value.GetString()?.Trim() : null;
        if (text is { Length: > 0 } && text.Length <= max)
        {
            return text;
        }

        errors.Add(($"{path}.{name}", $"{name} must be text of 1 to {max} characters, not counting spaces at the ends"));
        return null;
    }
}
