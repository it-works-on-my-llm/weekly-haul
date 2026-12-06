using System.Runtime.InteropServices;
using Microsoft.Data.Sqlite;
using PullList.Data;

namespace PullList.Import;

/// <summary>
/// The GCD's many-to-many brand links for one read: issue to brand emblems
/// (<c>gcd_issue_brand_emblem</c>) and brand to brand groups
/// (<c>gcd_brand_emblem_group</c>), loaded once before the issues.
/// </summary>
/// <remarks>
/// Only live brands and groups count, and groups only for brands a loaded issue
/// uses. A link whose ids aren't positive whole numbers is skipped and counted;
/// repeated links are kept once; ids are kept in ascending order, and past
/// <see cref="MaxBrandsPerIssue"/> or <see cref="MaxGroupsPerBrand"/> the highest
/// are dropped and counted, while the links stream in, so memory stays bounded.
/// </remarks>
internal sealed class GcdBrandLinks
{
    public const int MaxBrandsPerIssue = 50;
    public const int MaxGroupsPerBrand = 50;
    public const string IssueLinks = "gcd_issue_brand_emblem";
    public const string GroupLinks = "gcd_brand_emblem_group";

    private readonly Dictionary<long, long[]> _issueBrands;
    private readonly Dictionary<long, long[]> _brandGroups;

    private GcdBrandLinks(Dictionary<long, long[]> issueBrands, Dictionary<long, long[]> brandGroups)
    {
        _issueBrands = issueBrands;
        _brandGroups = brandGroups;
    }

    /// <summary>
    /// Loads the links of the live issues of the publishers in <paramref name="publisherIds"/>
    /// (a JSON list) to live brands, then the live groups of the brands those issues use.
    /// </summary>
    public static GcdBrandLinks Load(SqliteConnection connection, string publisherIds, GcdReadReport report, CancellationToken cancellationToken)
    {
        var issueBrands = Collect(
            connection,
            Sql.Of($"""
                SELECT e.issue_id, e.brand_id
                FROM gcd_issue_brand_emblem e
                JOIN gcd_issue i ON i.id = e.issue_id
                JOIN gcd_series s ON s.id = i.series_id
                JOIN gcd_brand b ON b.id = e.brand_id
                WHERE i.deleted = 0 AND s.deleted = 0 AND b.deleted = 0
                  AND s.publisher_id IN (SELECT value FROM json_each({publisherIds}))
                """),
            IssueLinks,
            ("gcd_issue_brand_emblem.issue_id", "gcd_issue_brand_emblem.brand_id"),
            MaxBrandsPerIssue,
            keep: null,
            report,
            cancellationToken);
        var usedBrands = new HashSet<long>();
        foreach (long[] brands in issueBrands.Values)
        {
            usedBrands.UnionWith(brands);
        }

        var brandGroups = Collect(
            connection,
            Sql.Of($"""
                SELECT g.brand_id, g.brandgroup_id
                FROM gcd_brand_emblem_group g
                JOIN gcd_brand b ON b.id = g.brand_id
                JOIN gcd_brand_group bg ON bg.id = g.brandgroup_id
                WHERE b.deleted = 0 AND bg.deleted = 0
                """),
            GroupLinks,
            ("gcd_brand_emblem_group.brand_id", "gcd_brand_emblem_group.brandgroup_id"),
            MaxGroupsPerBrand,
            keep: usedBrands.Contains,
            report,
            cancellationToken);
        return new GcdBrandLinks(issueBrands, brandGroups);
    }

    /// <summary>How many brands' group lists were kept: only brands that a loaded issue uses.</summary>
    internal int BrandsWithGroups => _brandGroups.Count;

    /// <summary>The issue's live brands, ascending; empty when none.</summary>
    public IReadOnlyList<long> BrandIds(long issueId)
    {
        return _issueBrands.TryGetValue(issueId, out long[]? brands) ? brands : [];
    }

    /// <summary>The union of the brands' live groups, ascending and without repeats; empty when none.</summary>
    public IReadOnlyList<long> BrandGroupIds(IReadOnlyList<long> brandIds)
    {
        var union = new SortedSet<long>();
        foreach (long brand in brandIds)
        {
            if (_brandGroups.TryGetValue(brand, out long[]? groups))
            {
                union.UnionWith(groups);
            }
        }

        return union.Count == 0 ? [] : [.. union];
    }

    // Caps while streaming, so memory stays bounded whatever the dump holds:
    // each key holds at most max ids, and past that the highest goes.
    private static Dictionary<long, long[]> Collect(
        SqliteConnection connection,
        SqlStatement statement,
        string table,
        (string From, string To) columns,
        int max,
        Func<long, bool>? keep,
        GcdReadReport report,
        CancellationToken cancellationToken)
    {
        var links = new Dictionary<long, SortedSet<long>>();
        var rows = connection.QueryEach(
            statement,
            r => (From: GcdValues.Integer(r, 0, columns.From, report), To: GcdValues.Integer(r, 1, columns.To, report)),
            cancellationToken: cancellationToken);
        foreach (var (from, to) in GcdDump.Cancellable(rows, cancellationToken))
        {
            report.AddLinkRead(table);
            if (from is not > 0 || to is not > 0)
            {
                report.AddLinkSkipped(table);
                continue;
            }

            if (keep is not null && !keep(from.Value))
            {
                continue;
            }

            var targets = CollectionsMarshal.GetValueRefOrAddDefault(links, from.Value, out _) ??= new SortedSet<long>();
            if (targets.Add(to.Value) && targets.Count > max)
            {
                targets.Remove(targets.Max);
                report.AddLinksDropped(table, 1);
            }
        }

        var kept = new Dictionary<long, long[]>(links.Count);
        foreach (var (from, targets) in links)
        {
            kept.Add(from, [.. targets]);
        }

        return kept;
    }
}
