using System.Globalization;

namespace PullList.Import.Tests;

/// <summary>
/// Compares condition trees by content. The records' own equality compares
/// list properties by reference, so two equal trees built apart aren't Equal.
/// </summary>
internal static class ConditionTree
{
    public static void AssertSame(Condition expected, Condition? actual)
    {
        Assert.NotNull(actual);
        Assert.Equal(Show(expected), Show(actual));
    }

    /// <summary>One line that holds everything in the tree, such as "all(fact(Indexed), not(format(Magazine)))".</summary>
    public static string Show(Condition condition)
    {
        return condition switch
        {
            AllOf all => $"all({List(all.Items.Select(Show))})",
            AnyOf any => $"any({List(any.Items.Select(Show))})",
            Not not => $"not({Show(not.Item)})",
            FormatCondition format => $"format({List(format.Formats.Select(f => f.ToString()))})",
            LanguageCondition language => $"language({List(language.Languages.Select(l => l.Value))})",
            FactCondition fact => $"fact({fact.Fact})",
            TextCondition { Pattern: { } pattern } text => $"{text.Field} matches /{pattern}/ {pattern.Options}",
            TextCondition text => $"{text.Field} {text.Operator}({List(text.Values.Select(v => $"\"{v}\""))})",
            IdCondition id => $"{id.Field} in({List(id.Ids.Select(i => i.ToString(CultureInfo.InvariantCulture)))})",
            _ => throw new ArgumentOutOfRangeException(nameof(condition), condition.GetType().Name, "A condition kind the test helper doesn't know."),
        };
    }

    private static string List(IEnumerable<string> items)
    {
        return string.Join(", ", items);
    }
}
