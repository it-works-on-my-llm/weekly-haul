namespace PullList.Core;

/// <summary>
/// A label on one item, with the rule that applied it and the evidence it matched.
/// </summary>
/// <remarks>
/// Shown to the user as the reason an item is hidden.
/// </remarks>
public sealed record AppliedLabel(LabelId Label, string RuleId, string Evidence)
{
    /// <summary>The label applied; never <c>default(LabelId)</c>.</summary>
    public LabelId Label { get; } = Label.Value is not null
        ? Label
        : throw new ArgumentException("The label must be set; default(LabelId) is not a label.", nameof(Label));

    /// <summary>The ID of the rule in the rules file that applied the label.</summary>
    public string RuleId { get; } = RequireRuleId(RuleId);

    /// <summary>What the rule matched, trimmed; never empty.</summary>
    public string Evidence { get; } = RequireEvidence(Evidence);

    private static string RequireRuleId(string ruleId)
    {
        Slug.Require(ruleId, nameof(RuleId));
        return ruleId;
    }

    private static string RequireEvidence(string evidence)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(evidence, nameof(Evidence));
        return evidence.Trim();
    }
}
