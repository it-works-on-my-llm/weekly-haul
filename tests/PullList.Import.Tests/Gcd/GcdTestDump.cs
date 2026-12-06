using Microsoft.Data.Sqlite;
using PullList.Data;

namespace PullList.Import.Tests;

/// <summary>
/// A small, made-up copy of the GCD tables in a temp file. Most columns have no
/// declared type, so tests can store any storage class, as a hostile dump could.
/// </summary>
internal sealed class GcdTestDump : IDisposable
{
    // Escapes work only in regular strings, so the Unicode values go in as parameters.
    private const string SeriesName = "Caf\u00E9 Zorbo\u2019s Quarterly";
    private const string IssueTitle = "Kip\u2019s Big Day";

    private readonly string _folder;

    public GcdTestDump()
    {
        _folder = Path.Combine(Path.GetTempPath(), "pulllist-gcd-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
        FilePath = Path.Combine(_folder, "dump.db");
        Db = SqliteSetup.Open(FilePath, pooling: false);
        Db.Execute(Sql.Of($"CREATE TABLE stddata_language (id INTEGER PRIMARY KEY, code)"));
        Db.Execute(Sql.Of($"CREATE TABLE gcd_series (id INTEGER, name, sort_name, format, publishing_format, publication_type_id, publisher_id, language_id, notes, deleted)"));
        Db.Execute(Sql.Of($"""
            CREATE TABLE gcd_issue (id, number, series_id, indicia_publisher_id, no_brand, publication_date, key_date, on_sale_date,
                on_sale_date_uncertain, sort_code, price, page_count, notes, deleted, is_indexed, isbn, variant_of_id, variant_name, barcode, title)
            """));
        Db.Execute(Sql.Of($"INSERT INTO stddata_language (id, code) VALUES (1, 'en'), (2, 'fr')"));
        Db.Execute(Sql.Of($"CREATE TABLE gcd_brand (id INTEGER, deleted)"));
        Db.Execute(Sql.Of($"CREATE TABLE gcd_brand_group (id INTEGER, deleted)"));
        Db.Execute(Sql.Of($"CREATE TABLE gcd_issue_brand_emblem (id INTEGER PRIMARY KEY, issue_id, brand_id)"));
        Db.Execute(Sql.Of($"CREATE TABLE gcd_brand_emblem_group (id INTEGER PRIMARY KEY, brand_id, brandgroup_id)"));
        Db.Execute(Sql.Of($"CREATE TABLE gcd_story_type (id INTEGER, name)"));
        Db.Execute(Sql.Of($"CREATE TABLE gcd_story (id INTEGER, issue_id, type_id, page_count, deleted)"));
        Db.Execute(Sql.Of($"CREATE TABLE gcd_reprint (id INTEGER PRIMARY KEY, origin_id, target_id, origin_issue_id, target_issue_id)"));
        Db.Execute(Sql.Of($"""
            INSERT INTO gcd_story_type (id, name)
            VALUES ({ComicStory}, 'comic story'), ({PhotoStory}, 'photo story'), ({Cover}, 'cover'), ({Advertisement}, 'advertisement'), ({TextArticle}, 'text article')
            """));
    }

    // Made-up ids for the story types the tests use.
    public const long ComicStory = 1;
    public const long PhotoStory = 2;
    public const long Cover = 3;
    public const long Advertisement = 4;
    public const long TextArticle = 5;

    public string FilePath { get; }

    /// <summary>The writing connection; closed by <see cref="Open"/>.</summary>
    public SqliteConnection Db { get; }

    public void AddSeries(long id, long publisherId, long deleted = 0, long languageId = 1)
    {
        Db.Execute(Sql.Of($"""
            INSERT INTO gcd_series (id, name, sort_name, format, publishing_format, publication_type_id, publisher_id, language_id, notes, deleted)
            VALUES ({id}, {SeriesName}, 'Cafe Zorbo''s Quarterly', 'Standard', 'Was ongoing series', 1, {publisherId}, {languageId}, 'A made-up series.', {deleted})
            """));
    }

    public void AddIssue(long id, long seriesId, long deleted = 0)
    {
        Db.Execute(Sql.Of($"""
            INSERT INTO gcd_issue (id, number, series_id, indicia_publisher_id, no_brand, publication_date, key_date, on_sale_date,
                on_sale_date_uncertain, sort_code, price, page_count, notes, deleted, is_indexed, isbn, variant_of_id, variant_name, barcode, title)
            VALUES ({id}, '7', {seriesId}, 31, 0, 'May 1987', '1987-05-00', '1987-02-10', 0, 7, '0.75 USD', 36, 'First appearance of Kip.',
                {deleted}, 1, '', NULL, '', '07001234567801', {IssueTitle})
            """));
    }

    public void AddBrand(long id, long deleted = 0)
    {
        Db.Execute(Sql.Of($"INSERT INTO gcd_brand (id, deleted) VALUES ({id}, {deleted})"));
    }

    public void AddGroup(long id, long deleted = 0)
    {
        Db.Execute(Sql.Of($"INSERT INTO gcd_brand_group (id, deleted) VALUES ({id}, {deleted})"));
    }

    public void LinkIssue(long issueId, long brandId)
    {
        Db.Execute(Sql.Of($"INSERT INTO gcd_issue_brand_emblem (issue_id, brand_id) VALUES ({issueId}, {brandId})"));
    }

    public void LinkBrand(long brandId, long groupId)
    {
        Db.Execute(Sql.Of($"INSERT INTO gcd_brand_emblem_group (brand_id, brandgroup_id) VALUES ({brandId}, {groupId})"));
    }

    public void AddStory(long id, long issueId, long typeId, double? pageCount = 10, long deleted = 0)
    {
        Db.Execute(Sql.Of($"INSERT INTO gcd_story (id, issue_id, type_id, page_count, deleted) VALUES ({id}, {issueId}, {typeId}, {pageCount}, {deleted})"));
    }

    /// <summary>Links a story (or, with no story, the whole issue) to its origin issue.</summary>
    public void AddReprint(long originIssueId, long? targetStoryId, long targetIssueId)
    {
        Db.Execute(Sql.Of($"INSERT INTO gcd_reprint (target_id, origin_issue_id, target_issue_id) VALUES ({targetStoryId}, {originIssueId}, {targetIssueId})"));
    }

    /// <summary>Closes the writing connection and opens the file as a dump.</summary>
    public GcdDump Open()
    {
        Db.Dispose();
        return GcdDump.Open(FilePath, TestContext.Current.CancellationToken);
    }

    public void Dispose()
    {
        Db.Dispose();
        Directory.Delete(_folder, recursive: true);
    }
}
