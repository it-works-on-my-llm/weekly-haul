using System.Text.RegularExpressions;
using PullList.Core;

namespace PullList.Import;

/// <summary>
/// One condition in a label rule's "when" or "unless". The set of kinds is
/// closed: only the records in this file derive from it.
/// </summary>
public abstract record Condition
{
    private protected Condition()
    {
    }
}

/// <summary>Every item in <paramref name="Items"/> must hold.</summary>
public sealed record AllOf(IReadOnlyList<Condition> Items) : Condition
{
    public IReadOnlyList<Condition> Items { get; } = [.. Items];
}

/// <summary>At least one item in <paramref name="Items"/> must hold.</summary>
public sealed record AnyOf(IReadOnlyList<Condition> Items) : Condition
{
    public IReadOnlyList<Condition> Items { get; } = [.. Items];
}

/// <summary><paramref name="Item"/> must not hold.</summary>
public sealed record Not(Condition Item) : Condition;

/// <summary>
/// A text field compared with <paramref name="Values"/> or, for
/// <see cref="TextOperator.Matches"/>, with the compiled <paramref name="Pattern"/>.
/// </summary>
public sealed record TextCondition(TextField Field, TextOperator Operator, IReadOnlyList<string> Values, Regex? Pattern) : Condition
{
    /// <summary>The values, held normalized (see <see cref="LabelText.Normalize"/>); empty for Matches.</summary>
    public IReadOnlyList<string> Values { get; } = NormalizeValues(Values, Operator);

    /// <summary>The compiled pattern for Matches; null for every other operator.</summary>
    public Regex? Pattern { get; } = (Operator == TextOperator.Matches) == (Pattern is not null)
        ? Pattern
        : throw new ArgumentException("A pattern is given exactly when the operator is Matches.", nameof(Pattern));

    private static IReadOnlyList<string> NormalizeValues(IReadOnlyList<string> values, TextOperator op)
    {
        ArgumentNullException.ThrowIfNull(values);
        string[] normal = [.. values.Select(LabelText.Normalize)];
        if ((op == TextOperator.Matches) != (normal.Length == 0) || normal.Contains(string.Empty))
        {
            throw new ArgumentException("Matches takes no values; every other operator takes at least one, and none may be blank.", nameof(Values));
        }

        return Array.AsReadOnly(normal);
    }
}

/// <summary>An id field that must be one of <paramref name="Ids"/>.</summary>
public sealed record IdCondition(IdField Field, IReadOnlyList<long> Ids) : Condition
{
    public IReadOnlyList<long> Ids { get; } = [.. Ids];
}

/// <summary>The item's format must be one of <paramref name="Formats"/>.</summary>
public sealed record FormatCondition(IReadOnlyList<Format> Formats) : Condition
{
    public IReadOnlyList<Format> Formats { get; } = [.. Formats];
}

/// <summary>The item's language must be one of <paramref name="Languages"/>.</summary>
public sealed record LanguageCondition(IReadOnlyList<LanguageCode> Languages) : Condition
{
    public IReadOnlyList<LanguageCode> Languages { get; } = [.. Languages];
}

/// <summary>A fact the importer works out about the item must be true.</summary>
public sealed record FactCondition(Fact Fact) : Condition;
