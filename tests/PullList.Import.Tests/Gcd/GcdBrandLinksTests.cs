using Microsoft.Data.Sqlite;
using PullList.Data;

namespace PullList.Import.Tests;

public sealed class GcdBrandLinksTests : IDisposable
{
    private const long Publisher = 54;
    private const string IssueLinks = "gcd_issue_brand_emblem";
    private const string GroupLinks = "gcd_brand_emblem_group";
    private readonly GcdTestDump _dump = new();
    private readonly GcdReadReport _report = new();

    public GcdBrandLinksTests()
    {
        _dump.AddSeries(10, Publisher);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _dump.Dispose();
    }

    private List<GcdIssueRow> ReadAll()
    {
        using var dump = _dump.Open();
        return [.. dump.ReadIssues([Publisher], _report, Ct)];
    }

    [Fact]
    public void Brands_and_the_union_of_their_groups_come_sorted_without_repeats()
    {
        _dump.AddIssue(1, 10);
        _dump.AddIssue(2, 10);
        foreach (long id in new long[] { 7, 3 })
        {
            _dump.AddBrand(id);
        }

        foreach (long id in new long[] { 40, 20, 30 })
        {
            _dump.AddGroup(id);
        }

        _dump.LinkIssue(1, 7);
        _dump.LinkIssue(1, 3);
        _dump.LinkBrand(7, 40);
        _dump.LinkBrand(7, 30);
        _dump.LinkBrand(3, 20);
        _dump.LinkBrand(3, 30);

        var rows = ReadAll();

        Assert.Equal([3L, 7L], rows[0].BrandIds);
        Assert.Equal([20L, 30L, 40L], rows[0].BrandGroupIds);
        Assert.Equal([], rows[1].BrandIds);
        Assert.Equal([], rows[1].BrandGroupIds);
        Assert.Equal(new Dictionary<string, long> { [IssueLinks] = 2, [GroupLinks] = 4 }, _report.LinksRead);
    }

    [Fact]
    public void The_group_union_is_ascending_even_when_the_lower_brand_has_the_higher_group()
    {
        _dump.AddIssue(1, 10);
        _dump.AddBrand(3);
        _dump.AddBrand(7);
        _dump.AddGroup(90);
        _dump.AddGroup(10);
        _dump.LinkIssue(1, 3);
        _dump.LinkIssue(1, 7);
        _dump.LinkBrand(3, 90);
        _dump.LinkBrand(7, 10);

        var row = Assert.Single(ReadAll());

        Assert.Equal([10L, 90L], row.BrandGroupIds);
    }

    [Fact]
    public void Deleted_brands_and_groups_are_left_out()
    {
        _dump.AddIssue(1, 10);
        _dump.AddBrand(7);
        _dump.AddBrand(8, deleted: 1);
        _dump.AddGroup(20);
        _dump.AddGroup(21, deleted: 1);
        _dump.LinkIssue(1, 7);
        _dump.LinkIssue(1, 8);
        _dump.LinkBrand(7, 20);
        _dump.LinkBrand(7, 21);
        _dump.LinkBrand(8, 20);

        var row = Assert.Single(ReadAll());

        Assert.Equal([7L], row.BrandIds);
        Assert.Equal([20L], row.BrandGroupIds);
    }

    [Fact]
    public void Links_of_issues_outside_the_listed_publishers_are_not_loaded()
    {
        _dump.AddSeries(12, publisherId: 99);
        _dump.AddIssue(1, 10);
        _dump.AddIssue(2, 12);
        _dump.AddIssue(3, 10, deleted: 1);
        _dump.AddBrand(7);
        _dump.LinkIssue(1, 7);
        _dump.LinkIssue(2, 7);
        _dump.LinkIssue(3, 7);

        var row = Assert.Single(ReadAll());

        Assert.Equal([7L], row.BrandIds);
        Assert.Equal(1, _report.LinksRead[IssueLinks]);
    }

    [Fact]
    public void Links_with_bad_ids_are_skipped_and_counted_and_repeats_are_kept_once()
    {
        _dump.AddIssue(1, 10);
        _dump.AddBrand(7);
        _dump.AddBrand(8);
        _dump.AddGroup(20);
        _dump.LinkIssue(1, 7);
        _dump.LinkIssue(1, 7);
        _dump.LinkBrand(7, 20);
        _dump.LinkBrand(7, 20);
        _dump.Db.Execute(Sql.Of($"INSERT INTO gcd_issue_brand_emblem (issue_id, brand_id) VALUES (1, 8.0), (1.0, 8)"));
        _dump.Db.Execute(Sql.Of($"INSERT INTO gcd_brand_emblem_group (brand_id, brandgroup_id) VALUES (7, 20.0)"));

        var row = Assert.Single(ReadAll());

        Assert.Equal([7L], row.BrandIds);
        Assert.Equal([20L], row.BrandGroupIds);
        Assert.Equal(new Dictionary<string, long> { [IssueLinks] = 2, [GroupLinks] = 1 }, _report.LinksSkipped);
        Assert.Equal(
            new Dictionary<string, long>
            {
                ["gcd_issue_brand_emblem.brand_id"] = 1,
                ["gcd_issue_brand_emblem.issue_id"] = 1,
                ["gcd_brand_emblem_group.brandgroup_id"] = 1,
            },
            _report.BadValues);
    }

    [Fact]
    public void Each_issue_keeps_its_lowest_50_brands_and_each_brand_its_lowest_50_groups()
    {
        _dump.AddIssue(1, 10);
        for (long id = 151; id >= 101; id--)
        {
            _dump.AddBrand(id);
            _dump.LinkIssue(1, id);
        }

        for (long id = 251; id >= 201; id--)
        {
            _dump.AddGroup(id);
            _dump.LinkBrand(101, id);
        }

        var row = Assert.Single(ReadAll());

        Assert.Equal([.. Enumerable.Range(101, 50).Select(id => (long)id)], row.BrandIds);
        Assert.Equal([.. Enumerable.Range(201, 50).Select(id => (long)id)], row.BrandGroupIds);
        Assert.Equal(new Dictionary<string, long> { [IssueLinks] = 1, [GroupLinks] = 1 }, _report.LinksDropped);
    }

    [Fact]
    public void Group_links_of_brands_no_loaded_issue_uses_are_not_kept()
    {
        _dump.AddIssue(1, 10);
        _dump.AddBrand(7);
        _dump.AddBrand(9);
        _dump.AddGroup(20);
        _dump.AddGroup(21);
        _dump.LinkIssue(1, 7);
        _dump.LinkBrand(7, 20);
        _dump.LinkBrand(9, 21);
        _dump.Db.Dispose();
        using var connection = UntrustedSqlite.Open(_dump.FilePath, GcdDump.RequiredColumns, Ct);

        var links = GcdBrandLinks.Load(connection, "[54]", _report, Ct);

        Assert.Equal(1, links.BrandsWithGroups);
        Assert.Equal([20L], links.BrandGroupIds([7L]));
        Assert.Equal([], links.BrandGroupIds([9L]));
        Assert.Equal(2, _report.LinksRead[GroupLinks]);
    }

    [Fact]
    public void Repeated_links_cost_nothing_and_the_cap_still_keeps_the_lowest_50()
    {
        _dump.AddIssue(1, 10);
        for (long id = 101; id <= 151; id++)
        {
            _dump.AddBrand(id);
        }

        _dump.Db.Execute(Sql.Of($"""
            WITH RECURSIVE n(x) AS (SELECT 1 UNION ALL SELECT x + 1 FROM n WHERE x < 10000)
            INSERT INTO gcd_issue_brand_emblem (issue_id, brand_id) SELECT 1, 101 FROM n
            """));
        for (long id = 101; id <= 151; id++)
        {
            _dump.LinkIssue(1, id);
        }

        var row = Assert.Single(ReadAll());

        Assert.Equal([.. Enumerable.Range(101, 50).Select(id => (long)id)], row.BrandIds);
        Assert.Equal(1, _report.LinksDropped[IssueLinks]);
        Assert.Equal(10_051, _report.LinksRead[IssueLinks]);
    }

    [Fact]
    public void A_no_brand_issue_with_links_keeps_them_and_is_counted()
    {
        _dump.AddIssue(1, 10);
        _dump.AddIssue(2, 10);
        _dump.Db.Execute(Sql.Of($"UPDATE gcd_issue SET no_brand = 1"));
        _dump.AddBrand(7);
        _dump.LinkIssue(1, 7);

        var rows = ReadAll();

        Assert.Equal([7L], rows[0].BrandIds);
        Assert.Equal(1, _report.NoBrandIssuesWithLinks);
    }

    [Fact]
    public void Cancelling_during_the_link_load_throws_cancelled()
    {
        // 4,000,000 links of a deleted brand come first, so the link load's one step scans
        // them all (about 0.4 s on a fast machine) and the cancel at 50 ms lands inside it.
        _dump.AddIssue(1, 10);
        _dump.AddBrand(8, deleted: 1);
        _dump.Db.Execute(Sql.Of($"""
            WITH RECURSIVE n(x) AS (SELECT 1 UNION ALL SELECT x + 1 FROM n WHERE x < 4000000)
            INSERT INTO gcd_issue_brand_emblem (issue_id, brand_id) SELECT 1, 8 FROM n
            """));
        using var dump = _dump.Open();
        using var cts = new CancellationTokenSource();
        var rows = dump.ReadIssues([Publisher], _report, cts.Token);

        cts.CancelAfter(TimeSpan.FromMilliseconds(50));
        var thrown = Assert.Throws<OperationCanceledException>(() => rows.ToList());

        Assert.IsType<SqliteException>(thrown.InnerException);
        Assert.Equal(0, _report.RowsRead);
    }

    [Theory]
    [InlineData("gcd_issue_brand_emblem", "brand_id")]
    [InlineData("gcd_brand_emblem_group", "brandgroup_id")]
    [InlineData("gcd_brand", "deleted")]
    [InlineData("gcd_brand_group", "deleted")]
    public void A_dump_missing_a_new_column_is_refused(string table, string column)
    {
        _dump.Db.Execute(table switch
        {
            "gcd_issue_brand_emblem" => Sql.Of($"ALTER TABLE gcd_issue_brand_emblem DROP COLUMN brand_id"),
            "gcd_brand_emblem_group" => Sql.Of($"ALTER TABLE gcd_brand_emblem_group DROP COLUMN brandgroup_id"),
            "gcd_brand" => Sql.Of($"ALTER TABLE gcd_brand DROP COLUMN deleted"),
            _ => Sql.Of($"ALTER TABLE gcd_brand_group DROP COLUMN deleted"),
        });

        var refused = Assert.Throws<UntrustedDatabaseException>(() => _dump.Open());

        Assert.Equal($"table {table} has no column {column}", refused.Reason);
    }
}
