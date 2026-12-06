using System.Globalization;
using Microsoft.Data.Sqlite;
using PullList.Data;
using SQLitePCL;

namespace PullList.Import;

/// <summary>
/// A GCD dump opened through <see cref="UntrustedSqlite"/>, read-only. It owns
/// the connection; dispose it when done.
/// </summary>
/// <remarks>
/// The dump is hostile input. Every value is read through <see cref="GcdValues"/>,
/// by its SQLite storage class: a value of the wrong class is read as unknown,
/// long text is cut, and both are counted in a <see cref="GcdReadReport"/>.
/// One read at a time.
/// </remarks>
public sealed class GcdDump : IDisposable
{
    internal static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> RequiredColumns = new Dictionary<string, IReadOnlyList<string>>
    {
        ["gcd_issue"] =
        [
            "id", "number", "series_id", "indicia_publisher_id", "no_brand", "publication_date", "key_date", "on_sale_date",
            "on_sale_date_uncertain", "sort_code", "price", "page_count", "notes", "deleted", "is_indexed", "isbn",
            "variant_of_id", "variant_name", "barcode", "title",
        ],
        ["gcd_series"] = ["id", "name", "sort_name", "format", "publishing_format", "publication_type_id", "publisher_id", "language_id", "notes", "deleted"],
        ["stddata_language"] = ["id", "code"],
        ["gcd_issue_brand_emblem"] = ["issue_id", "brand_id"],
        ["gcd_brand_emblem_group"] = ["brand_id", "brandgroup_id"],
        ["gcd_brand"] = ["id", "deleted"],
        ["gcd_brand_group"] = ["id", "deleted"],
        ["gcd_story"] = ["id", "issue_id", "type_id", "page_count", "deleted"],
        ["gcd_story_type"] = ["id", "name"],
        ["gcd_reprint"] = ["target_id", "origin_issue_id"],
    };

    private readonly SqliteConnection _connection;

    private GcdDump(SqliteConnection connection)
    {
        _connection = connection;
    }

    /// <summary>Opens and checks the dump at <paramref name="path"/>; see <see cref="UntrustedSqlite.Open"/> for what can be thrown.</summary>
    public static GcdDump Open(string path, CancellationToken cancellationToken = default)
    {
        return new GcdDump(UntrustedSqlite.Open(path, RequiredColumns, cancellationToken));
    }

    /// <summary>
    /// The live issues (not deleted, in a series that isn't deleted) of the series
    /// whose publisher is in <paramref name="gcdPublisherIds"/>, in issue id order,
    /// read one at a time as they are enumerated.
    /// </summary>
    /// <remarks>
    /// The brand links (<see cref="GcdBrandLinks"/>) and the stories
    /// (<see cref="GcdStoryFacts"/>) load on the first row requested, before any issue.
    /// <paramref name="cancellationToken"/> is checked between rows and also interrupts
    /// SQLite mid-step, in those loads as in the issue read;
    /// either way the read ends with <see cref="OperationCanceledException"/>.
    /// An empty publisher list reads nothing.
    /// </remarks>
    public IEnumerable<GcdIssueRow> ReadIssues(IReadOnlyCollection<long> gcdPublisherIds, GcdReadReport report, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(gcdPublisherIds);
        ArgumentNullException.ThrowIfNull(report);
        return gcdPublisherIds.Count == 0 ? [] : Read(gcdPublisherIds, report, cancellationToken);
    }

    public void Dispose()
    {
        _connection.Dispose();
    }

    /// <summary>Enumerates <paramref name="rows"/>, turning SQLite's interrupt after a cancel into <see cref="OperationCanceledException"/>.</summary>
    internal static IEnumerable<T> Cancellable<T>(IEnumerable<T> rows, CancellationToken cancellationToken)
    {
        using var enumerator = rows.GetEnumerator();
        while (true)
        {
            try
            {
                if (!enumerator.MoveNext())
                {
                    yield break;
                }
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == raw.SQLITE_INTERRUPT && cancellationToken.IsCancellationRequested)
            {
                throw new OperationCanceledException("The GCD dump read was cancelled.", ex, cancellationToken);
            }

            yield return enumerator.Current;
        }
    }

    private IEnumerable<GcdIssueRow> Read(IReadOnlyCollection<long> gcdPublisherIds, GcdReadReport report, CancellationToken cancellationToken)
    {
        string ids = "[" + string.Join(",", gcdPublisherIds.Select(id => id.ToString(CultureInfo.InvariantCulture))) + "]";
        var statement = Sql.Of($"""
            SELECT i.id, i.number, i.series_id, i.indicia_publisher_id, i.no_brand, i.publication_date, i.key_date,
                   i.on_sale_date, i.on_sale_date_uncertain, i.sort_code, i.price, i.page_count, i.notes, i.is_indexed,
                   i.isbn, i.variant_of_id, i.variant_name, i.barcode, i.title,
                   s.name, s.sort_name, s.format, s.publishing_format, s.publication_type_id, s.publisher_id,
                   s.language_id, s.notes, l.code
            FROM gcd_issue i
            JOIN gcd_series s ON s.id = i.series_id
            LEFT JOIN stddata_language l ON l.id = s.language_id
            WHERE i.deleted = 0 AND s.deleted = 0 AND s.publisher_id IN (SELECT value FROM json_each({ids}))
            ORDER BY i.id
            """);

        // The connection is open, so SQLite has a handle; Handle is only null before opening.
        sqlite3 db = _connection.Handle!;
        using var interrupt = cancellationToken.Register(() => raw.sqlite3_interrupt(db));
        var links = GcdBrandLinks.Load(_connection, ids, report, cancellationToken);
        var stories = GcdStoryFacts.Load(_connection, ids, report, cancellationToken);
        var rows = _connection.QueryEach(statement, r => Map(r, links, stories, report), cancellationToken: cancellationToken);
        foreach (var row in Cancellable(rows, cancellationToken))
        {
            if (row is not null)
            {
                report.AddRead();
                yield return row;
            }
        }
    }

    private static GcdIssueRow? Map(SqliteDataReader r, GcdBrandLinks links, GcdStoryFacts stories, GcdReadReport report)
    {
        long? issueId = GcdValues.Integer(r, 0, "gcd_issue.id", report);
        long? seriesId = GcdValues.Integer(r, 2, "gcd_issue.series_id", report);
        if (issueId is not > 0 || seriesId is not > 0)
        {
            report.AddSkipped();
            return null;
        }

        long? noBrand = GcdValues.Integer(r, 4, "gcd_issue.no_brand", report);
        var brandIds = links.BrandIds(issueId.Value);
        if (noBrand == 1 && brandIds.Count > 0)
        {
            report.AddNoBrandIssueWithLinks();
        }

        string? price = GcdValues.Text(r, 10, "gcd_issue.price", GcdValues.MaxText, report);
        decimal? pageCount = GcdValues.Number(r, 11, "gcd_issue.page_count", report);
        long? isIndexed = GcdValues.Integer(r, 13, "gcd_issue.is_indexed", report);
        return new GcdIssueRow(
            issueId.Value,
            GcdValues.Text(r, 1, "gcd_issue.number", GcdValues.MaxText, report),
            seriesId.Value,
            GcdValues.Integer(r, 3, "gcd_issue.indicia_publisher_id", report),
            noBrand,
            GcdValues.Text(r, 5, "gcd_issue.publication_date", GcdValues.MaxText, report),
            GcdValues.Text(r, 6, "gcd_issue.key_date", GcdValues.MaxText, report),
            GcdValues.Text(r, 7, "gcd_issue.on_sale_date", GcdValues.MaxText, report),
            GcdValues.Integer(r, 8, "gcd_issue.on_sale_date_uncertain", report),
            GcdValues.Integer(r, 9, "gcd_issue.sort_code", report),
            price,
            pageCount,
            GcdValues.Text(r, 12, "gcd_issue.notes", GcdValues.MaxNotes, report),
            isIndexed,
            GcdValues.Text(r, 14, "gcd_issue.isbn", GcdValues.MaxText, report),
            GcdValues.Integer(r, 15, "gcd_issue.variant_of_id", report),
            GcdValues.Text(r, 16, "gcd_issue.variant_name", GcdValues.MaxText, report),
            GcdValues.Text(r, 17, "gcd_issue.barcode", GcdValues.MaxText, report),
            GcdValues.Text(r, 18, "gcd_issue.title", GcdValues.MaxText, report),
            GcdValues.Text(r, 19, "gcd_series.name", GcdValues.MaxText, report),
            GcdValues.Text(r, 20, "gcd_series.sort_name", GcdValues.MaxText, report),
            GcdValues.Text(r, 21, "gcd_series.format", GcdValues.MaxText, report),
            GcdValues.Text(r, 22, "gcd_series.publishing_format", GcdValues.MaxText, report),
            GcdValues.Integer(r, 23, "gcd_series.publication_type_id", report),
            GcdValues.Integer(r, 24, "gcd_series.publisher_id", report),
            GcdValues.Integer(r, 25, "gcd_series.language_id", report),
            GcdValues.Text(r, 26, "gcd_series.notes", GcdValues.MaxNotes, report),
            GcdValues.Language(r, 27, "stddata_language.code", report),
            brandIds,
            links.BrandGroupIds(brandIds),
            GcdFacts.ForIssue(isIndexed, price, pageCount, stories.For(issueId.Value)));
    }
}
