namespace PullList.Core;

/// <summary>
/// The details that describe an issue independently of its GCD ID.
/// </summary>
/// <remarks>
/// Stored alongside every saved GCD ID so user data can be re-matched when
/// GCD deletes or merges issues: by barcode first, then by series name, issue
/// number and cover date.
/// </remarks>
public sealed record IssueDescriptor(string SeriesName, string IssueNumber, CoverDate? CoverDate, string? Barcode)
{
    /// <summary>The series name, trimmed; never empty.</summary>
    public string SeriesName { get; } = RequireText(SeriesName, nameof(SeriesName));

    /// <summary>
    /// The issue number as printed, trimmed but otherwise unchanged ("½",
    /// "41 (386)", "[nn]"). Empty for unnumbered issues.
    /// </summary>
    public string IssueNumber { get; } = (IssueNumber ?? throw new ArgumentNullException(nameof(IssueNumber))).Trim();

    /// <summary>The barcode, trimmed, or null when there is none.</summary>
    public string? Barcode { get; } = string.IsNullOrWhiteSpace(Barcode) ? null : Barcode.Trim();

    private static string RequireText(string value, string paramName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);
        return value.Trim();
    }
}
