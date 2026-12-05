using System.Collections.ObjectModel;
using System.Runtime.InteropServices;

namespace PullList.Import;

/// <summary>
/// What a GCD dump read found wrong, for the import report: rows skipped, and per
/// column (such as <c>gcd_issue.page_count</c>) the values of the wrong type that
/// became unknown and the text that was cut.
/// </summary>
/// <remarks>Not thread-safe: use one report per import, filled by one read at a time.</remarks>
public sealed class GcdReadReport
{
    private readonly Dictionary<string, long> _badValues = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> _cutText = new(StringComparer.Ordinal);

    public GcdReadReport()
    {
        BadValues = new ReadOnlyDictionary<string, long>(_badValues);
        CutText = new ReadOnlyDictionary<string, long>(_cutText);
    }

    /// <summary>Rows returned to the caller.</summary>
    public long RowsRead { get; private set; }

    /// <summary>
    /// Rows left out because the issue id or series id wasn't a positive whole number.
    /// A skipped row whose id was of the wrong type is also counted under <see cref="BadValues"/> for that column.
    /// </summary>
    public long RowsSkipped { get; private set; }

    /// <summary>Per column: values of the wrong type, or invalid, that were read as unknown.</summary>
    public IReadOnlyDictionary<string, long> BadValues { get; }

    /// <summary>Per column: text values cut to the length limit.</summary>
    public IReadOnlyDictionary<string, long> CutText { get; }

    internal void AddRead()
    {
        RowsRead++;
    }

    internal void AddSkipped()
    {
        RowsSkipped++;
    }

    internal void AddBadValue(string column)
    {
        CollectionsMarshal.GetValueRefOrAddDefault(_badValues, column, out _)++;
    }

    internal void AddCut(string column)
    {
        CollectionsMarshal.GetValueRefOrAddDefault(_cutText, column, out _)++;
    }
}
