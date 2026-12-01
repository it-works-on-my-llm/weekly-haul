using System.Globalization;

namespace PullList.Core;

/// <summary>
/// Identifies one issue in the Grand Comics Database (GCD).
/// </summary>
public readonly record struct GcdIssueId(int Value)
{
    /// <summary>The GCD issue number, always greater than zero.</summary>
    public int Value { get; } = Value > 0
        ? Value
        : throw new ArgumentOutOfRangeException(nameof(Value), Value, "A GCD issue ID must be greater than zero.");

    public override string ToString()
    {
        return Value.ToString(CultureInfo.InvariantCulture);
    }
}
