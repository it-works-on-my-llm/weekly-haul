using System.Text.Json;
using System.Text.RegularExpressions;
using PullList.Core;

namespace PullList.Import;

/// <summary>
/// Turns one condition node of a label rules file into a <see cref="Condition"/>,
/// walking the JSON tree by hand so every mistake can name its exact path.
/// </summary>
/// <remarks>
/// Every mistake found is added to the error list, not just the first; a node
/// with any mistake below it gives null.
/// </remarks>
internal static class ConditionParser
{
    public const int MaxDepth = 16;
    public const int MaxItems = 100;
    public const int MaxStrings = 500;
    public const int MaxStringLength = 500;
    public const int MaxIds = 10_000;

    /// <summary>
    /// How every pattern is compiled. NonBacktracking runs in time linear in the
    /// text, so no pattern in a rules file can hang an import.
    /// </summary>
    public const RegexOptions PatternOptions = RegexOptions.NonBacktracking | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    // Each name, with the shape it starts; "field" and the five operators make one shape together.
    private static readonly string[] Shapes = ["all", "any", "not", "field", "format", "language", "fact"];
    private static readonly string[] Operators = ["equals", "contains", "startsWith", "matches", "in"];

    public static Condition? Parse(JsonElement node, string path, List<(string Path, string Message)> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        return Parse(node, path, errors, 1);
    }

    private static Condition? Parse(JsonElement node, string path, List<(string Path, string Message)> errors, int depth)
    {
        if (depth > MaxDepth)
        {
            errors.Add((path, $"conditions can be nested at most {MaxDepth} deep"));
            return null;
        }

        if (node.ValueKind != JsonValueKind.Object)
        {
            errors.Add((path, "a condition must be an object"));
            return null;
        }

        int before = errors.Count;
        var props = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var prop in node.EnumerateObject())
        {
            if (!Shapes.Contains(prop.Name) && !Operators.Contains(prop.Name))
            {
                errors.Add(($"{path}.{LabelText.Shorten(prop.Name)}", $"unknown property \"{LabelText.Shorten(prop.Name)}\""));
            }
            else if (!props.TryAdd(prop.Name, prop.Value))
            {
                errors.Add(($"{path}.{prop.Name}", $"property \"{prop.Name}\" appears more than once"));
            }
        }

        string[] shapes = Shapes.Where(props.ContainsKey).ToArray();
        string[] operators = Operators.Where(props.ContainsKey).ToArray();
        if (operators.Length > 0 && !shapes.Contains("field"))
        {
            errors.Add((path, $"\"{operators[0]}\" needs a \"field\""));
            return null;
        }

        if (shapes.Length != 1)
        {
            errors.Add((path, shapes.Length == 0
                ? "a condition needs exactly one of: all, any, not, field, format, language, fact"
                : $"a condition has exactly one shape, but this one has {string.Join(" and ", shapes)}"));
            return null;
        }

        string at = $"{path}.{shapes[0]}";
        JsonElement value = props[shapes[0]];
        Condition? result = shapes[0] switch
        {
            "all" => Items(value, at, errors, depth) is { } all ? new AllOf(all) : null,
            "any" => Items(value, at, errors, depth) is { } any ? new AnyOf(any) : null,
            "not" => Parse(value, at, errors, depth + 1) is { } item ? new Not(item) : null,
            "format" => Names(value, at, errors, ConditionNames.Formats, "format") is { } formats ? new FormatCondition(formats) : null,
            "language" => Languages(value, at, errors) is { } languages ? new LanguageCondition(languages) : null,
            "fact" => Name(value, at, errors, ConditionNames.Facts, "fact") is Fact fact ? new FactCondition(fact) : null,
            _ => FieldCondition(props, path, operators, errors),
        };
        return errors.Count == before ? result : null;
    }

    private static List<Condition>? Items(JsonElement value, string path, List<(string Path, string Message)> errors, int depth)
    {
        if (!IsList(value, path, errors, MaxItems, "conditions"))
        {
            return null;
        }

        var items = new List<Condition>();
        int i = 0;
        foreach (var element in value.EnumerateArray())
        {
            // Keep walking after a bad item, so every mistake is reported.
            if (Parse(element, $"{path}[{i++}]", errors, depth + 1) is { } item)
            {
                items.Add(item);
            }
        }

        return items.Count == i ? items : null;
    }

    private static Condition? FieldCondition(Dictionary<string, JsonElement> props, string path, string[] operators, List<(string Path, string Message)> errors)
    {
        if (operators.Length != 1)
        {
            errors.Add((path, operators.Length == 0
                ? "\"field\" needs one operator: equals, contains, startsWith, matches or in"
                : $"use one operator per condition, but this one has {string.Join(" and ", operators)}"));
            return null;
        }

        string op = operators[0];
        string at = $"{path}.{op}";
        string fieldPath = $"{path}.field";
        if (props["field"].ValueKind != JsonValueKind.String)
        {
            errors.Add((fieldPath, "field must be a string that names a field"));
            return null;
        }

        // GetString can't give null here: the value kind was just checked to be String.
        string field = props["field"].GetString()!;
        bool isText = ConditionNames.TextFields.TryGetValue(field, out var textField);
        bool isId = ConditionNames.IdFields.TryGetValue(field, out var idField);
        if (op == "in")
        {
            if (!isId)
            {
                errors.Add((fieldPath, isText
                    ? $"\"in\" needs an id field such as series.id, not the text field \"{field}\""
                    : $"unknown field \"{LabelText.Shorten(field)}\"; id fields are: {Keys(ConditionNames.IdFields)}"));
                return null;
            }

            return Ids(props[op], at, errors) is { } ids ? new IdCondition(idField, ids) : null;
        }

        if (!isText)
        {
            errors.Add((fieldPath, isId
                ? $"\"{op}\" needs a text field such as series.name, not the id field \"{field}\""
                : $"unknown field \"{LabelText.Shorten(field)}\"; text fields are: {Keys(ConditionNames.TextFields)}"));
            return null;
        }

        if (op == "matches")
        {
            return Pattern(props[op], at, errors) is { } regex ? new TextCondition(textField, TextOperator.Matches, [], regex) : null;
        }

        return Strings(props[op], at, errors) is { } values ? new TextCondition(textField, ConditionNames.ListOperators[op], values, null) : null;
    }

    private static List<string>? Strings(JsonElement value, string path, List<(string Path, string Message)> errors)
    {
        if (!IsList(value, path, errors, MaxStrings, "strings"))
        {
            return null;
        }

        var strings = new List<string>();
        int i = 0;
        foreach (var element in value.EnumerateArray())
        {
            string at = $"{path}[{i++}]";
            string? text = element.ValueKind == JsonValueKind.String ? element.GetString() : null;
            if (text is null)
            {
                errors.Add((at, "must be a string"));
            }
            else if (text.Length is 0 or > MaxStringLength)
            {
                errors.Add((at, $"must be 1 to {MaxStringLength} characters, not {text.Length}"));
            }
            else if (LabelText.Normalize(text).Length == 0)
            {
                // Checked here so the mistake gets a path; TextCondition would only throw.
                errors.Add((at, "must not be blank"));
            }
            else
            {
                strings.Add(text);
            }
        }

        return strings.Count == i ? strings : null;
    }

    private static List<long>? Ids(JsonElement value, string path, List<(string Path, string Message)> errors)
    {
        if (!IsList(value, path, errors, MaxIds, "ids"))
        {
            return null;
        }

        var ids = new List<long>();
        int i = 0;
        foreach (var element in value.EnumerateArray())
        {
            // TryGetInt64 refuses fractions, exponents and numbers past long.
            if (element.ValueKind == JsonValueKind.Number && element.TryGetInt64(out long id) && id > 0)
            {
                ids.Add(id);
            }
            else
            {
                errors.Add(($"{path}[{i}]", $"{LabelText.Shorten(element.GetRawText())} isn't an id: use a whole number from 1 to {long.MaxValue}"));
            }

            i++;
        }

        return ids.Count == i ? ids : null;
    }

    private static Regex? Pattern(JsonElement value, string path, List<(string Path, string Message)> errors)
    {
        if (value.ValueKind != JsonValueKind.String)
        {
            errors.Add((path, "must be one pattern in a string"));
            return null;
        }

        // GetString can't give null here: the value kind was just checked to be String.
        string pattern = value.GetString()!;
        if (pattern.Length is 0 or > MaxStringLength)
        {
            errors.Add((path, $"the pattern must be 1 to {MaxStringLength} characters, not {pattern.Length}"));
            return null;
        }

        try
        {
            return new Regex(pattern, PatternOptions);
        }
        catch (ArgumentException ex)
        {
            string reason = ex is RegexParseException parse ? $"{parse.Error} at character {parse.Offset}" : LabelText.Shorten(ex.Message);
            errors.Add((path, $"pattern can't be used: {reason}"));
        }
        catch (NotSupportedException)
        {
            errors.Add((path, "pattern can't be used: it needs backtracking (backreferences, lookarounds, atomic groups and similar)"));
        }

        return null;
    }

    private static string Keys<T>(IReadOnlyDictionary<string, T> names)
    {
        return string.Join(", ", names.Keys.Order(StringComparer.Ordinal));
    }

    private static List<LanguageCode>? Languages(JsonElement value, string path, List<(string Path, string Message)> errors)
    {
        if (!IsList(value, path, errors, MaxStrings, "codes"))
        {
            return null;
        }

        var codes = new List<LanguageCode>();
        int i = 0;
        foreach (var element in value.EnumerateArray())
        {
            string at = $"{path}[{i++}]";
            string? text = element.ValueKind == JsonValueKind.String ? element.GetString() : null;
            // Strict: the code must already be in the form LanguageCode keeps, such as "en".
            if (text is { Length: 2 or 3 } && text.All(c => c is >= 'a' and <= 'z'))
            {
                codes.Add(new LanguageCode(text));
            }
            else
            {
                errors.Add((at, $"{LabelText.Shorten(element.GetRawText())} isn't a language code: use 2 or 3 lowercase letters, such as \"en\""));
            }
        }

        return codes.Count == i ? codes : null;
    }

    private static List<T>? Names<T>(JsonElement value, string path, List<(string Path, string Message)> errors, IReadOnlyDictionary<string, T> names, string what)
        where T : struct
    {
        if (!IsList(value, path, errors, MaxStrings, "names"))
        {
            return null;
        }

        var result = new List<T>();
        int i = 0;
        foreach (var element in value.EnumerateArray())
        {
            if (Name(element, $"{path}[{i++}]", errors, names, what) is T item)
            {
                result.Add(item);
            }
        }

        return result.Count == i ? result : null;
    }

    private static T? Name<T>(JsonElement value, string path, List<(string Path, string Message)> errors, IReadOnlyDictionary<string, T> names, string what)
        where T : struct
    {
        // GetString can't give null here: the value kind was just checked to be String.
        if (value.ValueKind == JsonValueKind.String && names.TryGetValue(value.GetString()!, out T item))
        {
            return item;
        }

        errors.Add((path, $"unknown {what} {LabelText.Shorten(value.GetRawText())}; use one of: {Keys(names)}"));
        return null;
    }

    private static bool IsList(JsonElement value, string path, List<(string Path, string Message)> errors, int max, string what)
    {
        if (value.ValueKind != JsonValueKind.Array)
        {
            errors.Add((path, $"must be a list of {what}"));
            return false;
        }

        int count = value.GetArrayLength();
        if (count is 0 || count > max)
        {
            errors.Add((path, $"must list 1 to {max} {what}, not {count}"));
            return false;
        }

        return true;
    }
}
