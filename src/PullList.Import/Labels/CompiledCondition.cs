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

    /// <summary>Whether the condition holds for <paramref name="subject"/>.</summary>
    public abstract bool Matches(LabelSubject subject);

    /// <summary>Compiles <paramref name="condition"/> and everything below it.</summary>
    public static CompiledCondition Compile(Condition condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        return condition switch
        {
            AllOf all => new All([.. all.Items.Select(Compile)]),
            AnyOf any => new Any([.. any.Items.Select(Compile)]),
            Not not => new Negation(Compile(not.Item)),
            TextCondition { Pattern: { } pattern } text => new TextPattern(text.Field, pattern),
            TextCondition text => new TextValues(text.Field, text.Operator, [.. text.Values]),
            IdCondition id => new IdSet(id.Field, id.Ids.ToFrozenSet()),
            FormatCondition format => new FormatSet(format.Formats.ToFrozenSet()),
            LanguageCondition language => new LanguageSet(language.Languages.ToFrozenSet()),
            FactCondition fact => new FactCheck(fact.Fact),
            // The set of condition kinds is closed (see Condition), so this is a bug.
            _ => throw new ArgumentException("Unknown condition kind.", nameof(condition)),
        };
    }

    /// <summary>Every item holds; stops at the first that doesn't.</summary>
    internal sealed class All(CompiledCondition[] items) : CompiledCondition
    {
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
                bool hit = op switch
                {
                    TextOperator.Equal => string.Equals(text, value, StringComparison.Ordinal),
                    TextOperator.Contains => text.Contains(value, StringComparison.Ordinal),
                    _ => text.StartsWith(value, StringComparison.Ordinal),
                };
                if (hit)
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

    private sealed class IdSet(IdField field, FrozenSet<long> ids) : CompiledCondition
    {
        public override bool Matches(LabelSubject subject) => subject.Id(field) is long id && ids.Contains(id);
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
