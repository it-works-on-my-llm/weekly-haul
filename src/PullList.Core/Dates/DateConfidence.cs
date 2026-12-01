namespace PullList.Core;

/// <summary>
/// How far an on-sale date can be trusted.
/// </summary>
public enum DateConfidence
{
    /// <summary>A recorded date from a reliable source.</summary>
    Firm,

    /// <summary>A recorded date that a source marks as doubtful or approximate.</summary>
    Uncertain,

    /// <summary>A date worked out from a rule, not recorded anywhere.</summary>
    Estimated,
}
