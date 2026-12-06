using System.Collections.Frozen;
using System.Runtime.InteropServices;
using Microsoft.Data.Sqlite;
using PullList.Data;

namespace PullList.Import;

/// <summary>What one issue's live stories say, for the story facts.</summary>
internal struct StoryTally
{
    /// <summary>Comic and photo stories.</summary>
    public int ComicStories;

    /// <summary>Comic and photo stories with a reprint link that counts.</summary>
    public int Reprinted;

    /// <summary>The page counts of the comic and photo stories, added up.</summary>
    public decimal ComicPages;

    /// <summary>A comic or photo story has a missing, zero or negative page count.</summary>
    public bool MissingPages;

    /// <summary>The issue has a content sequence, such as an article or a letters page.</summary>
    public bool HasContent;
}

/// <summary>
/// The live stories of one read, tallied per issue, loaded once before the issues.
/// </summary>
/// <remarks>
/// A comic or photo story counts as reprinted when a link targets it from a live
/// origin issue that isn't dated after the story's issue and isn't in another
/// language. A missing date or language never stops a link from counting.
/// Story types outside the three lists are ignored and counted in
/// <see cref="GcdReadReport.UnknownStoryTypes"/>.
/// </remarks>
internal sealed class GcdStoryFacts
{
    public static readonly FrozenSet<string> ComicTypes = FrozenSet.Create(StringComparer.Ordinal, "comic story", "photo story");

    public static readonly FrozenSet<string> ContentTypes = FrozenSet.Create(
        StringComparer.Ordinal,
        "activity",
        "biography (nonfictional)",
        "cartoon",
        "cover reprint (on interior page)",
        "filler",
        "foreword, introduction, preface, afterword",
        "illustration",
        "character profile",
        "recap",
        "text article",
        "text story",
        "preview (from the publisher)",
        "about comics",
        "in-house column",
        "letters page");

    public static readonly FrozenSet<string> StructuralTypes = FrozenSet.Create(
        StringComparer.Ordinal,
        "advertisement",
        "cover",
        "credits, title page",
        "insert or dust jacket",
        "promo (ad from the publisher)",
        "public service announcement",
        "statement of ownership",
        "blank page(s)",
        "table of contents",
        "comics-form advertising",
        "(backcovers) *do not use* / *please fix*",
        "(unknown)");

    private readonly Dictionary<long, StoryTally> _issues;

    private GcdStoryFacts(Dictionary<long, StoryTally> issues)
    {
        _issues = issues;
    }

    /// <summary>Loads the live stories of the live issues of the publishers in <paramref name="publisherIds"/> (a JSON list).</summary>
    public static GcdStoryFacts Load(SqliteConnection connection, string publisherIds, GcdReadReport report, CancellationToken cancellationToken)
    {
        // The reprinted flag is worked out only for comic and photo stories. The COALESCE
        // and IS NOT NULL guards keep a missing date or language from hiding a link.
        var statement = Sql.Of($"""
            SELECT st.issue_id, t.name, st.page_count,
                   CASE WHEN lower(trim(t.name)) IN ('comic story', 'photo story') THEN EXISTS (
                       SELECT 1
                       FROM gcd_reprint r
                       JOIN gcd_issue oi ON oi.id = r.origin_issue_id
                       JOIN gcd_series os ON os.id = oi.series_id
                       WHERE r.target_id = st.id AND oi.deleted = 0
                         AND NOT (COALESCE(oi.key_date, '') <> '' AND COALESCE(i.key_date, '') <> '' AND oi.key_date > i.key_date)
                         AND NOT (os.language_id IS NOT NULL AND s.language_id IS NOT NULL AND os.language_id <> s.language_id))
                   ELSE 0 END
            FROM gcd_story st
            JOIN gcd_story_type t ON t.id = st.type_id
            JOIN gcd_issue i ON i.id = st.issue_id
            JOIN gcd_series s ON s.id = i.series_id
            WHERE st.deleted = 0 AND i.deleted = 0 AND s.deleted = 0
              AND s.publisher_id IN (SELECT value FROM json_each({publisherIds}))
            """);
        var rows = connection.QueryEach(
            statement,
            r => (
                IssueId: GcdValues.Integer(r, 0, "gcd_story.issue_id", report),
                Type: GcdValues.Text(r, 1, "gcd_story_type.name", GcdValues.MaxText, report),
                Pages: GcdValues.Number(r, 2, "gcd_story.page_count", report),
                Reprinted: GcdValues.Integer(r, 3, "gcd_reprint (reprinted)", report)),
            cancellationToken: cancellationToken);
        var issues = new Dictionary<long, StoryTally>();
        foreach (var story in GcdDump.Cancellable(rows, cancellationToken))
        {
            report.AddStoryRead();
            if (story.IssueId is not > 0)
            {
                continue;
            }

            string type = story.Type is null ? "(none)" : LabelText.Normalize(story.Type);
            ref StoryTally tally = ref CollectionsMarshal.GetValueRefOrAddDefault(issues, story.IssueId.Value, out _);
            if (ComicTypes.Contains(type))
            {
                tally.ComicStories++;
                if (story.Reprinted == 1)
                {
                    tally.Reprinted++;
                }

                if (story.Pages is > 0)
                {
                    tally.ComicPages += story.Pages.Value;
                }
                else
                {
                    tally.MissingPages = true;
                }
            }
            else if (ContentTypes.Contains(type))
            {
                tally.HasContent = true;
            }
            else if (!StructuralTypes.Contains(type))
            {
                report.AddUnknownStoryType(type);
            }
        }

        return new GcdStoryFacts(issues);
    }

    /// <summary>The issue's tally; all zero when it has no live stories.</summary>
    public StoryTally For(long issueId)
    {
        return _issues.GetValueOrDefault(issueId);
    }
}
