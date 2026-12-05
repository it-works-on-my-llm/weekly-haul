using System.Collections.Frozen;
using System.Globalization;
using System.Text;
using PullList.Core;

namespace PullList.Import;

/// <summary>
/// The short "why it's hidden" text for a rule that applied: what in the item
/// matched the rule's <c>when</c>, using the names from rules files.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Text: <c>series.name is "x"</c>, <c>contains "x"</c>, <c>starts with "x"</c>, with the value that matched; <c>matches /p/</c>.</item>
/// <item>Ids, format and language give the item's own value: <c>brand.id is 7</c> (the item's first id that the rule lists), <c>format is magazine</c>, <c>language is en</c>.</item>
/// <item>A fact: <c>fact indexed</c>.</item>
/// <item><c>all</c> joins its parts with "; ", and <c>any</c> gives the first part that matched.</item>
/// <item><c>not</c> describes the rule's inner condition, since the item didn't match it:
/// <c>not (series.name contains "a", "b")</c>, with nested groups as <c>all (a; b)</c> and <c>any (a; b)</c>.</item>
/// </list>
/// </remarks>
internal static class LabelEvidence
{
    private static readonly FrozenDictionary<TextField, string> TextNames = Reverse(ConditionNames.TextFields);
    private static readonly FrozenDictionary<IdField, string> IdNames = Reverse(ConditionNames.IdFields);
    private static readonly FrozenDictionary<Fact, string> FactNames = Reverse(ConditionNames.Facts);
    private static readonly FrozenDictionary<Format, string> FormatNames = Reverse(ConditionNames.Formats);

    /// <summary>Evidence for <paramref name="when"/>, which must match <paramref name="subject"/>, cut to <paramref name="length"/> characters.</summary>
    public static string Explain(CompiledCondition when, LabelSubject subject, int length)
    {
        var text = new StringBuilder();
        Explain(when, subject, text, length);
        return LabelText.Shorten(text.ToString(), length);
    }

    private static void Explain(CompiledCondition node, LabelSubject subject, StringBuilder text, int length)
    {
        switch (node)
        {
            case CompiledCondition.All all:
                for (int i = 0; i < all.Items.Count && text.Length <= length; i++)
                {
                    text.Append(i == 0 ? "" : "; ");
                    Explain(all.Items[i], subject, text, length);
                }

                break;
            case CompiledCondition.Any any:
                Explain(any.Items.First(item => item.Matches(subject)), subject, text, length);
                break;
            default:
                Leaf(node.Source ?? throw new ArgumentException("Only compiled rule conditions can be explained.", nameof(node)), subject, text, length);
                break;
        }
    }

    private static void Leaf(Condition condition, LabelSubject subject, StringBuilder text, int length)
    {
        switch (condition)
        {
            case TextCondition { Pattern: null } textCondition:
                string value = subject.Text(textCondition.Field) is string itemText
                    ? textCondition.Values.First(candidate => CompiledCondition.TextHit(textCondition.Operator, itemText, candidate))
                    : "";
                text.Append(TextNames[textCondition.Field]).Append(' ').Append(Operator(textCondition.Operator)).Append(" \"").Append(value).Append('"');
                break;
            case IdCondition id:
                // The item's order decides which listed id is named, not the rule's.
                long matched = subject.Ids(id.Field).First(candidate => id.Ids.Contains(candidate));
                text.Append(IdNames[id.Field]).Append(" is ").Append(matched.ToString(CultureInfo.InvariantCulture));
                break;
            case FormatCondition:
                text.Append("format is ").Append(FormatNames[subject.Format]);
                break;
            case LanguageCondition:
                text.Append("language is ").Append(subject.Language?.Value);
                break;
            default:
                // Not, a pattern and a fact read the same whether or not the item is known.
                Describe(condition, text, length);
                break;
        }
    }

    // The rule's own condition, with lists written out; used under "not".
    private static void Describe(Condition condition, StringBuilder text, int length)
    {
        switch (condition)
        {
            case AllOf all:
                Group("all", all.Items, text, length);
                break;
            case AnyOf any:
                Group("any", any.Items, text, length);
                break;
            case Not not:
                text.Append("not (");
                Describe(not.Item, text, length);
                text.Append(')');
                break;
            case TextCondition { Pattern: { } pattern } textCondition:
                text.Append(TextNames[textCondition.Field]).Append(" matches /").Append(pattern).Append('/');
                break;
            case TextCondition textCondition:
                text.Append(TextNames[textCondition.Field]).Append(' ').Append(Operator(textCondition.Operator)).Append(' ');
                List(textCondition.Values, value => $"\"{value}\"", text, length);
                break;
            case IdCondition id:
                text.Append(IdNames[id.Field]).Append(" is ");
                List(id.Ids, value => value.ToString(CultureInfo.InvariantCulture), text, length);
                break;
            case FormatCondition format:
                text.Append("format is ");
                List(format.Formats, value => FormatNames[value], text, length);
                break;
            case LanguageCondition language:
                text.Append("language is ");
                List(language.Languages, value => value.Value, text, length);
                break;
            case FactCondition fact:
                text.Append("fact ").Append(FactNames[fact.Fact]);
                break;
            default:
                // The set of condition kinds is closed (see Condition), so this is a bug.
                throw new ArgumentException("Unknown condition kind.", nameof(condition));
        }
    }

    private static void Group(string name, IReadOnlyList<Condition> items, StringBuilder text, int length)
    {
        text.Append(name).Append(" (");
        for (int i = 0; i < items.Count && text.Length <= length; i++)
        {
            text.Append(i == 0 ? "" : "; ");
            Describe(items[i], text, length);
        }

        text.Append(')');
    }

    // Stops once the text is past the cut, so a list of thousands of ids isn't written out in full.
    private static void List<T>(IReadOnlyList<T> values, Func<T, string> show, StringBuilder text, int length)
    {
        for (int i = 0; i < values.Count && text.Length <= length; i++)
        {
            text.Append(i == 0 ? "" : ", ").Append(show(values[i]));
        }
    }

    private static string Operator(TextOperator op)
    {
        return op switch
        {
            TextOperator.Equal => "is",
            TextOperator.Contains => "contains",
            TextOperator.StartsWith => "starts with",
            _ => "matches",
        };
    }

    private static FrozenDictionary<TValue, string> Reverse<TValue>(FrozenDictionary<string, TValue> names)
        where TValue : notnull
    {
        return names.ToFrozenDictionary(pair => pair.Value, pair => pair.Key);
    }
}
