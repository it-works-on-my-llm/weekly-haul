using PullList.Core;

namespace PullList.Import;

/// <summary>
/// Applies label rules to items: each rule whose <c>when</c> matches and whose
/// <c>unless</c> (if any) doesn't gives the item its label, with the rule's id
/// and short evidence of what matched.
/// </summary>
/// <remarks>
/// <para>
/// Rules are tried in the order given. The first rule that applies a label
/// wins: later rules for a label the item already has are skipped without being
/// evaluated, so each label appears at most once, in the order of the rules that
/// won.
/// </para>
/// <para>
/// The matcher uses exactly the rules it is given. Leaving out disabled rules
/// (a rules file's <c>disable</c> list) is the job of whoever merges rules files
/// (#126), before the matcher is built.
/// </para>
/// <para>
/// Each rule's conditions are compiled once, when the matcher is built. After
/// that the matcher never changes, so one matcher can be shared by any number
/// of threads.
/// </para>
/// </remarks>
public sealed class LabelMatcher
{
    /// <summary>The longest evidence kept; longer evidence is cut and ends with an ellipsis.</summary>
    public const int MaxEvidence = 300;

    private readonly Compiled[] _rules;

    /// <summary>Compiles <paramref name="rules"/> and keeps them in order.</summary>
    public LabelMatcher(IEnumerable<LabelRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        _rules = [.. rules.Select(rule => new Compiled(
            rule ?? throw new ArgumentException("A rule is null.", nameof(rules)),
            CompiledCondition.Compile(rule.When),
            rule.Unless is null ? null : CompiledCondition.Compile(rule.Unless)))];
    }

    /// <summary>
    /// The labels the rules give <paramref name="subject"/>, at most one per label,
    /// ordered by the rules that applied them. When none apply, the same empty
    /// list is returned every time.
    /// </summary>
    public IReadOnlyList<AppliedLabel> Apply(LabelSubject subject)
    {
        ArgumentNullException.ThrowIfNull(subject);
        List<AppliedLabel>? applied = null;
        foreach (var (rule, when, unless) in _rules)
        {
            if (Has(applied, rule.Label) || !when.Matches(subject) || (unless is not null && unless.Matches(subject)))
            {
                continue;
            }

            applied ??= [];
            applied.Add(new AppliedLabel(rule.Label, rule.Id, LabelEvidence.Explain(when, subject, MaxEvidence)));
        }

        return applied is null ? Array.Empty<AppliedLabel>() : applied;
    }

    // An item gets few labels, so a scan is cheaper than a set.
    private static bool Has(List<AppliedLabel>? applied, LabelId label)
    {
        if (applied is null)
        {
            return false;
        }

        foreach (var item in applied)
        {
            if (item.Label == label)
            {
                return true;
            }
        }

        return false;
    }

    private sealed record Compiled(LabelRule Rule, CompiledCondition When, CompiledCondition? Unless);
}
