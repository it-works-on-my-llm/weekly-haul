using PullList.Core;
using PullList.Data;

namespace PullList.Import.Tests;

public sealed class GcdDumpTests : IDisposable
{
    private const long Publisher = 54;
    private readonly GcdTestDump _dump = new();
    private readonly GcdReadReport _report = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _dump.Dispose();
    }

    private List<GcdIssueRow> ReadAll(params long[] publishers)
    {
        using var dump = _dump.Open();
        return [.. dump.ReadIssues(publishers, _report, Ct)];
    }

    [Fact]
    public void Only_the_listed_publishers_are_read_in_issue_id_order()
    {
        _dump.AddSeries(10, Publisher);
        _dump.AddSeries(12, publisherId: 99);
        _dump.AddIssue(5, 10);
        _dump.AddIssue(4, 12);
        _dump.AddIssue(1, 10);

        using var dump = _dump.Open();

        Assert.Equal([1L, 5L], dump.ReadIssues([Publisher], _report, Ct).Select(row => row.IssueId));
        Assert.Equal([1L, 4L, 5L], dump.ReadIssues([Publisher, 99], _report, Ct).Select(row => row.IssueId));
        Assert.Equal(5, _report.RowsRead);
    }

    [Fact]
    public void Deleted_issues_and_issues_in_deleted_series_are_left_out()
    {
        _dump.AddSeries(10, Publisher);
        _dump.AddSeries(11, Publisher, deleted: 1);
        _dump.AddIssue(1, 10);
        _dump.AddIssue(2, 10, deleted: 1);
        _dump.AddIssue(3, 11);

        Assert.Equal([1L], ReadAll(Publisher).Select(row => row.IssueId));
    }

    [Fact]
    public void Every_field_comes_through_unchanged()
    {
        _dump.AddSeries(10, Publisher, languageId: 2);
        _dump.AddIssue(1, 10);

        var row = Assert.Single(ReadAll(Publisher));

        Assert.Equal(
            new GcdIssueRow(
                1, "7", 10, 31, 0, "May 1987", "1987-05-00", "1987-02-10", 0, 7, "0.75 USD", 36m, "First appearance of Kip.", 1, "", null, "", "07001234567801", "Kip\u2019s Big Day",
                "Caf\u00E9 Zorbo\u2019s Quarterly", "Cafe Zorbo's Quarterly", "Standard", "Was ongoing series", 1, Publisher, 2, "A made-up series.", new LanguageCode("fr"), [], [], []),
            row);
        Assert.Empty(row.Facts);
        Assert.Equal((1, 0), (_report.RowsRead, _report.RowsSkipped));
        Assert.Empty(_report.BadValues);
        Assert.Empty(_report.CutText);
    }

    [Fact]
    public void Nulls_are_unknown_and_not_counted()
    {
        _dump.Db.Execute(Sql.Of($"INSERT INTO gcd_series (id, publisher_id, deleted) VALUES (10, {Publisher}, 0)"));
        _dump.Db.Execute(Sql.Of($"INSERT INTO gcd_issue (id, series_id, deleted) VALUES (1, 10, 0)"));

        var row = Assert.Single(ReadAll(Publisher));

        // A missing price is an empty price; the list is compared here, then by reference in the record.
        Assert.Equal([Fact.PriceIsEmpty], row.Facts);
        Assert.Equal(
            new GcdIssueRow(
                1, null, 10, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null,
                null, null, null, null, null, Publisher, null, null, null, [], [], row.Facts),
            row);
        Assert.Empty(_report.BadValues);
        Assert.Empty(_report.CutText);
    }

    [Fact]
    public void Wrong_values_and_long_text_reach_the_report_under_their_columns()
    {
        _dump.AddSeries(10, Publisher);
        _dump.AddIssue(1, 10);
        _dump.AddIssue(2, 10);
        _dump.Db.Execute(Sql.Of($"UPDATE gcd_issue SET price = 'free', page_count = 'thirty-six', notes = CAST('Kip' AS BLOB), is_indexed = 1.0 WHERE id = 1"));
        _dump.Db.Execute(Sql.Of($"UPDATE gcd_issue SET page_count = 36.5, title = {new string('t', 600)} WHERE id = 2"));

        var rows = ReadAll(Publisher);

        Assert.Equal(("free", null, null, null), (rows[0].Price, rows[0].PageCount, rows[0].Notes, rows[0].IsIndexed));
        Assert.Equal(36.5m, rows[1].PageCount);
        Assert.Equal(new string('t', 499) + "\u2026", rows[1].Title);
        Assert.Equal(
            new Dictionary<string, long> { ["gcd_issue.page_count"] = 1, ["gcd_issue.notes"] = 1, ["gcd_issue.is_indexed"] = 1 },
            _report.BadValues);
        Assert.Equal(new Dictionary<string, long> { ["gcd_issue.title"] = 1 }, _report.CutText);
    }

    [Fact]
    public void Rows_without_a_positive_whole_issue_id_or_series_id_are_skipped_and_counted()
    {
        _dump.AddSeries(10, Publisher);
        _dump.AddIssue(1, 10);
        _dump.Db.Execute(Sql.Of($"INSERT INTO gcd_issue (id, series_id, deleted) VALUES ('x', 10, 0), (-3, 10, 0), (0, 10, 0), (4, '10', 0), (5, 10.0, 0)"));

        var rows = ReadAll(Publisher);

        Assert.Equal([1L], rows.Select(row => row.IssueId));
        Assert.Equal((1, 5), (_report.RowsRead, _report.RowsSkipped));
        Assert.Equal(new Dictionary<string, long> { ["gcd_issue.id"] = 1, ["gcd_issue.series_id"] = 2 }, _report.BadValues);
    }

    [Fact]
    public void An_empty_publisher_list_reads_nothing_and_runs_no_query()
    {
        _dump.AddSeries(10, Publisher);
        _dump.AddIssue(1, 10);
        var dump = _dump.Open();
        dump.Dispose();

        // A query on the closed connection would throw.
        Assert.Empty(dump.ReadIssues([], _report, Ct));
    }

    [Fact]
    public void Cancelling_between_rows_stops_the_read()
    {
        _dump.AddSeries(10, Publisher);
        _dump.AddIssue(1, 10);
        _dump.AddIssue(2, 10);
        using var dump = _dump.Open();
        using var cts = new CancellationTokenSource();

        Assert.Throws<OperationCanceledException>(void () =>
        {
            foreach (var row in dump.ReadIssues([Publisher], _report, cts.Token))
            {
                cts.Cancel();
            }
        });

        Assert.Equal(1, _report.RowsRead);
    }

    [Fact]
    public void Cancelling_during_a_long_step_interrupts_sqlite_and_throws_cancelled()
    {
        // 4,000,000 rows of another publisher come before the one row that matches, so the first step scans them
        // all (about 0.4 s on a fast machine) and the cancel at 50 ms lands inside it.
        _dump.AddSeries(10, Publisher);
        _dump.AddSeries(12, publisherId: 99);
        _dump.Db.Execute(Sql.Of($"""
            WITH RECURSIVE n(x) AS (SELECT 1 UNION ALL SELECT x + 1 FROM n WHERE x < 4000000)
            INSERT INTO gcd_issue (id, series_id, deleted) SELECT x, 12, 0 FROM n
            """));
        _dump.AddIssue(4_000_001, 10);
        using var dump = _dump.Open();
        using var cts = new CancellationTokenSource();
        var rows = dump.ReadIssues([Publisher], _report, cts.Token);

        cts.CancelAfter(TimeSpan.FromMilliseconds(50));
        var thrown = Assert.Throws<OperationCanceledException>(() => rows.ToList());

        Assert.IsType<Microsoft.Data.Sqlite.SqliteException>(thrown.InnerException);
    }

    [Fact]
    public void Stopping_early_leaves_the_dump_usable()
    {
        _dump.AddSeries(10, Publisher);
        _dump.AddIssue(1, 10);
        _dump.AddIssue(2, 10);
        using var dump = _dump.Open();

        Assert.Equal(1, dump.ReadIssues([Publisher], _report, Ct).First().IssueId);
        Assert.Equal([1L, 2L], dump.ReadIssues([Publisher], _report, Ct).Select(row => row.IssueId));
    }

    [Fact]
    public void A_dump_missing_a_required_column_is_refused()
    {
        _dump.Db.Execute(Sql.Of($"ALTER TABLE gcd_issue DROP COLUMN barcode"));

        var refused = Assert.Throws<UntrustedDatabaseException>(() => _dump.Open());

        Assert.Equal("table gcd_issue has no column barcode", refused.Reason);
    }
}
