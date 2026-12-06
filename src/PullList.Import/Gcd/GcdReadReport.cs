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
    private readonly Dictionary<string, long> _linksRead = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> _linksSkipped = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> _linksDropped = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> _unknownStoryTypes = new(StringComparer.Ordinal);
    private int _unknownNames;

    public GcdReadReport()
    {
        BadValues = new ReadOnlyDictionary<string, long>(_badValues);
        CutText = new ReadOnlyDictionary<string, long>(_cutText);
        LinksRead = new ReadOnlyDictionary<string, long>(_linksRead);
        LinksSkipped = new ReadOnlyDictionary<string, long>(_linksSkipped);
        LinksDropped = new ReadOnlyDictionary<string, long>(_linksDropped);
        UnknownStoryTypes = new ReadOnlyDictionary<string, long>(_unknownStoryTypes);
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

    /// <summary>
    /// Per link table (such as <c>gcd_issue_brand_emblem</c>): rows that passed the SQL filters
    /// (live rows; for issue links, the listed publishers). Group links of brands no loaded issue
    /// uses are counted here too, then not kept.
    /// </summary>
    public IReadOnlyDictionary<string, long> LinksRead { get; }

    /// <summary>Per link table: links skipped because an id wasn't a positive whole number.</summary>
    public IReadOnlyDictionary<string, long> LinksSkipped { get; }

    /// <summary>
    /// Per link table: links dropped past the cap of 50 brands per issue or 50 groups per brand.
    /// A later repeat of an id that was already dropped is counted again.
    /// </summary>
    public IReadOnlyDictionary<string, long> LinksDropped { get; }

    /// <summary>Issues marked as having no brand (no_brand = 1) that still have brand links; the links are kept.</summary>
    public long NoBrandIssuesWithLinks { get; private set; }

    /// <summary>Live stories of the listed publishers' live issues that were read for the story facts.</summary>
    public long StoriesRead { get; private set; }

    /// <summary>
    /// Stories per type name that isn't a known comic, content or structural type; they are
    /// ignored. After <see cref="MaxUnknownStoryTypes"/> distinct names the rest count under
    /// "(other)", and a missing name counts as "(none)".
    /// </summary>
    public IReadOnlyDictionary<string, long> UnknownStoryTypes { get; }

    /// <summary>How many distinct unknown story type names <see cref="UnknownStoryTypes"/> keeps.</summary>
    public const int MaxUnknownStoryTypes = 100;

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

    internal void AddLinkRead(string table)
    {
        CollectionsMarshal.GetValueRefOrAddDefault(_linksRead, table, out _)++;
    }

    internal void AddLinkSkipped(string table)
    {
        CollectionsMarshal.GetValueRefOrAddDefault(_linksSkipped, table, out _)++;
    }

    internal void AddLinksDropped(string table, long count)
    {
        CollectionsMarshal.GetValueRefOrAddDefault(_linksDropped, table, out _) += count;
    }

    internal void AddNoBrandIssueWithLinks()
    {
        NoBrandIssuesWithLinks++;
    }

    internal void AddStoryRead()
    {
        StoriesRead++;
    }

    internal void AddUnknownStoryType(string name)
    {
        if (!_unknownStoryTypes.ContainsKey(name))
        {
            if (_unknownNames >= MaxUnknownStoryTypes)
            {
                name = "(other)";
            }
            else
            {
                _unknownNames++;
            }
        }

        CollectionsMarshal.GetValueRefOrAddDefault(_unknownStoryTypes, name, out _)++;
    }
}
