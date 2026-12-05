using System.Collections.Frozen;
using System.Text.RegularExpressions;
using PullList.Core;

namespace PullList.Import;

/// <summary>
/// A label rule condition turned, once, into a fast yes/no check against a
/// <see cref="LabelSubject"/>.
/// </summary>
/// <remarks>
/// Compiling does the per-rule work up front (id lists become sets, so each
/// check is one lookup), and <c>all</c> and <c>any</c> stop as soon as the
/// answer is known. Compiled conditions are immutable, and <see cref="Regex.IsMatch(string)"/>
/// is thread-safe, so one compiled condition can be shared across threads.
/// </remarks>
internal abstract class CompiledCondition
{
    private protected CompiledCondition()
    {
    }

    /// <summary>The rule condition this was compiled from; null only for nodes made directly, as tests do.</summary>
    internal Condition? Source { get; private init; }

    /// <summary>Whether the condition holds for <paramref name="subject"/>.</summary>
    public abstract bool Matches(LabelSubject subject);

    /// <summary>Compiles <paramref name="condition"/> and everything below it.</summary>
    public static CompiledCondition Compile(Condition condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        return condition switch
        {
            AllOf all => new All([.. all.Items.Select(Compile)]) { Source = all },
            AnyOf any => new Any([.. any.Items.Select(Compile)]) { Source = any },
            Not not => new Negation(Compile(not.Item)) { Source = not },
            TextCondition { Pattern: { } pattern } text => new TextPattern(text.Field, pattern) { Source = text },
            TextCondition text => new TextValues(text.Field, text.Operator, [.. text.Values]) { Source = text },
            IdCondition id => new IdSet(id.Field, id.Ids.ToFrozenSet()) { Source = id },
            FormatCondition format => new FormatSet(format.Formats.ToFrozenSet()) { Source = format },
            LanguageCondition language => new LanguageSet(language.Languages.ToFrozenSet()) { Source = language },
            FactCondition fact => new FactCheck(fact.Fact) { Source = fact },
            // The set of condition kinds is closed (see Condition), so this is a bug.
            _ => throw new ArgumentException("Unknown condition kind.", nameof(condition)),
        };
    }

    /// <summary>Whether normalized <paramref name="text"/> passes a list operator's test against one normalized <paramref name="value"/>.</summary>
    internal static bool TextHit(TextOperator op, string text, string value)
    {
        return op switch
        {
            TextOperator.Equal => string.Equals(text, value, StringComparison.Ordinal),
            TextOperator.Contains => text.Contains(value, StringComparison.Ordinal),
            TextOperator.StartsWith => text.StartsWith(value, StringComparison.Ordinal),
            _ => throw new ArgumentOutOfRangeException(nameof(op), op, "A pattern operator never reaches here."),
        };
    }

    /// <summary>Every item holds; stops at the first that doesn't.</summary>
    internal sealed class All(CompiledCondition[] items) : CompiledCondition
    {
        internal IReadOnlyList<CompiledCondition> Items => items;

        public override bool Matches(LabelSubject subject)
        {
            foreach (var item in items)
            {
                if (!item.Matches(subject))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>At least one item holds; stops at the first that does.</summary>
    internal sealed class Any(CompiledCondition[] items) : CompiledCondition
    {
        internal IReadOnlyList<CompiledCondition> Items => items;

        public override bool Matches(LabelSubject subject)
        {
            foreach (var item in items)
            {
                if (item.Matches(subject))
                {
                    return true;
                }
            }

            return false;
        }
    }

    private sealed class Negation(CompiledCondition item) : CompiledCondition
    {
        public override bool Matches(LabelSubject subject) => !item.Matches(subject);
    }

    // Both sides are normalized: the subject when it is built, the values by TextCondition.
    private sealed class TextValues(TextField field, TextOperator op, string[] values) : CompiledCondition
    {
        public override bool Matches(LabelSubject subject)
        {
            if (subject.Text(field) is not string text)
            {
                return false;
            }

            foreach (string value in values)
            {
                if (TextHit(op, text, value))
                {
                    return true;
                }
            }

            return false;
        }
    }

    private sealed class TextPattern(TextField field, Regex pattern) : CompiledCondition
    {
        public override bool Matches(LabelSubject subject) => subject.Text(field) is string text && pattern.IsMatch(text);
    }

    // Matches when any of the item's ids is listed.
    private sealed class IdSet(IdField field, FrozenSet<long> ids) : CompiledCondition
    {
        public override bool Matches(LabelSubject subject)
        {
            var mine = subject.Ids(field);
            for (int i = 0; i < mine.Count; i++)
            {
                if (ids.Contains(mine[i]))
                {
                    return true;
                }
            }

            return false;
        }
    }

    private sealed class FormatSet(FrozenSet<Format> formats) : CompiledCondition
    {
        public override bool Matches(LabelSubject subject) => formats.Contains(subject.Format);
    }

    private sealed class LanguageSet(FrozenSet<LanguageCode> languages) : CompiledCondition
    {
        public override bool Matches(LabelSubject subject) => subject.Language is LanguageCode language && languages.Contains(language);
    }

    private sealed class FactCheck(Fact fact) : CompiledCondition
    {
        public override bool Matches(LabelSubject subject) => subject.Has(fact);
    }
}
