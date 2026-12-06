using Microsoft.Data.Sqlite;
using PullList.Data;
using static PullList.Import.Tests.GcdTestDump;

namespace PullList.Import.Tests;

public sealed class GcdStoryFactsTests : IDisposable
{
    private const long Publisher = 54;
    private const long OtherPublisher = 99;
    private readonly GcdTestDump _dump = new();
    private readonly GcdReadReport _report = new();

    public GcdStoryFactsTests()
    {
        // Issue 1 is read: 36 pages, key date 1987-05-00, language 1. Issue 900, from
        // another publisher, is the origin of the reprints and isn't read itself.
        _dump.AddSeries(10, Publisher);
        _dump.AddSeries(20, OtherPublisher);
        _dump.AddIssue(1, 10);
        _dump.AddIssue(900, 20);
    }

    public void Dispose()
    {
        _dump.Dispose();
    }

    private IReadOnlyList<Fact> Facts()
    {
        using var dump = _dump.Open();
        return Assert.Single(dump.ReadIssues([Publisher], _report, TestContext.Current.CancellationToken)).Facts;
    }

    [Theory]
    [InlineData(ComicStory, true)]
    [InlineData(PhotoStory, true)]
    [InlineData(Cover, false)]
    public void A_comic_or_photo_story_makes_has_comic_story(long type, bool expected)
    {
        _dump.AddStory(11, 1, type);

        Assert.Equal(expected, Facts().Contains(Fact.HasComicStory));
    }

    [Theory]
    [InlineData(10L, new[] { TextArticle }, true)]
    [InlineData(2L, new[] { TextArticle }, false)]
    [InlineData(10L, new[] { Cover, Advertisement }, false)]
    [InlineData(10L, new[] { TextArticle, ComicStory }, false)]
    public void Only_non_story_content_needs_full_indexing_no_comic_story_and_some_content(long isIndexed, long[] types, bool expected)
    {
        _dump.Db.Execute(Sql.Of($"UPDATE gcd_issue SET is_indexed = {isIndexed} WHERE id = 1"));
        for (int i = 0; i < types.Length; i++)
        {
            _dump.AddStory(11 + i, 1, types[i]);
        }

        Assert.Equal(expected, Facts().Contains(Fact.OnlyNonStoryContent));
    }

    // Two comic stories, 20 and 8 pages, both reprinted from issue 900: 28 of 36 pages.
    [Theory]
    [InlineData("all reprinted", true)]
    [InlineData("one not reprinted", false)]
    [InlineData("origin deleted", false)]
    [InlineData("origin later", false)]
    [InlineData("origin date empty", true)]
    [InlineData("origin date null", true)]
    [InlineData("target date null", true)]
    [InlineData("origin language other", false)]
    [InlineData("origin language null", true)]
    [InlineData("target language null", true)]
    [InlineData("under half", false)]
    [InlineData("exactly half", true)]
    [InlineData("story pages missing", false)]
    [InlineData("issue pages 0", false)]
    [InlineData("issue pages null", false)]
    public void All_comic_stories_reprinted_needs_every_story_reprinted_by_a_counting_link_over_half_the_pages(string change, bool expected)
    {
        _dump.AddStory(11, 1, ComicStory, pageCount: 20);
        _dump.AddStory(12, 1, ComicStory, pageCount: 8);
        _dump.AddReprint(900, 11, 1);
        if (change != "one not reprinted")
        {
            _dump.AddReprint(900, 12, 1);
        }

        _dump.Db.Execute(change switch
        {
            "origin deleted" => Sql.Of($"UPDATE gcd_issue SET deleted = 1 WHERE id = 900"),
            "origin later" => Sql.Of($"UPDATE gcd_issue SET key_date = '1987-06-00' WHERE id = 900"),
            "origin date empty" => Sql.Of($"UPDATE gcd_issue SET key_date = '' WHERE id = 900"),
            "origin date null" => Sql.Of($"UPDATE gcd_issue SET key_date = NULL WHERE id = 900"),
            "target date null" => Sql.Of($"UPDATE gcd_issue SET key_date = NULL WHERE id = 1"),
            "origin language other" => Sql.Of($"UPDATE gcd_series SET language_id = 2 WHERE id = 20"),
            "origin language null" => Sql.Of($"UPDATE gcd_series SET language_id = NULL WHERE id = 20"),
            "target language null" => Sql.Of($"UPDATE gcd_series SET language_id = NULL WHERE id = 10"),
            // 10 + 7.5 = 17.5 pages; twice that is 35, under 36.
            "under half" => Sql.Of($"UPDATE gcd_story SET page_count = CASE id WHEN 11 THEN 10 ELSE 7.5 END"),
            // 10 + 8 = 18 pages, exactly half of 36.
            "exactly half" => Sql.Of($"UPDATE gcd_story SET page_count = 10 WHERE id = 11"),
            // Story 11's 20 pages alone would be over half; the missing count still blocks the fact.
            "story pages missing" => Sql.Of($"UPDATE gcd_story SET page_count = NULL WHERE id = 12"),
            "issue pages 0" => Sql.Of($"UPDATE gcd_issue SET page_count = 0 WHERE id = 1"),
            "issue pages null" => Sql.Of($"UPDATE gcd_issue SET page_count = NULL WHERE id = 1"),
            _ => Sql.Of($"SELECT 1"),
        });

        Assert.Equal(expected, Facts().Contains(Fact.AllComicStoriesReprinted));
    }

    [Fact]
    public void A_reprinted_cover_does_not_make_a_new_comic_story_reprinted()
    {
        _dump.AddStory(11, 1, Cover);
        _dump.AddStory(12, 1, ComicStory, pageCount: 30);
        _dump.AddReprint(900, 11, 1);

        Assert.Equal([Fact.HasComicStory], Facts());
    }

    [Fact]
    public void Deleted_stories_and_other_publishers_stories_do_not_count()
    {
        _dump.AddStory(11, 1, ComicStory, deleted: 1);
        _dump.AddStory(12, 900, ComicStory);
        _dump.AddStory(13, 1, Cover);

        Assert.Empty(Facts());
        Assert.Equal(1, _report.StoriesRead);
    }

    [Fact]
    public void Unknown_story_types_are_ignored_and_counted_up_to_a_limit()
    {
        // 102 unknown types: 100 keep their names, the last 2 count under "(other)".
        for (int i = 0; i < 102; i++)
        {
            _dump.Db.Execute(Sql.Of($"INSERT INTO gcd_story_type (id, name) VALUES ({100 + i}, {"Mystery " + i})"));
            _dump.AddStory(100 + i, 1, 100 + i);
        }

        Assert.Empty(Facts());
        Assert.Equal(101, _report.UnknownStoryTypes.Count);
        Assert.Equal(1, _report.UnknownStoryTypes["mystery 0"]);
        Assert.Equal(2, _report.UnknownStoryTypes["(other)"]);
        Assert.Equal(102, _report.UnknownStoryTypes.Values.Sum());
    }

    [Fact]
    public void Cancelling_during_the_story_load_throws_cancelled()
    {
        // 4,000,000 deleted stories make the story load's first step scan them all
        // (about 0.4 s on a fast machine), so the cancel at 50 ms lands inside it.
        _dump.Db.Execute(Sql.Of($"""
            WITH RECURSIVE n(x) AS (SELECT 1 UNION ALL SELECT x + 1 FROM n WHERE x < 4000000)
            INSERT INTO gcd_story (id, issue_id, type_id, page_count, deleted) SELECT x, 1, 1, 10, 1 FROM n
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
    [InlineData("gcd_story", "type_id")]
    [InlineData("gcd_story_type", "name")]
    [InlineData("gcd_reprint", "target_id")]
    public void A_dump_missing_a_new_column_is_refused(string table, string column)
    {
        _dump.Db.Execute(table switch
        {
            "gcd_story" => Sql.Of($"ALTER TABLE gcd_story DROP COLUMN type_id"),
            "gcd_story_type" => Sql.Of($"ALTER TABLE gcd_story_type DROP COLUMN name"),
            _ => Sql.Of($"ALTER TABLE gcd_reprint DROP COLUMN target_id"),
        });

        var refused = Assert.Throws<UntrustedDatabaseException>(() => _dump.Open());

        Assert.Equal($"table {table} has no column {column}", refused.Reason);
    }
}
