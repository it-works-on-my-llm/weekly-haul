using System.Collections.Frozen;
using PullList.Core;

namespace PullList.Import;

/// <summary>The text fields a condition can read (format 1).</summary>
public enum TextField
{
    SeriesName,
    SeriesNotes,
    SeriesFormat,
    SeriesPublishingFormat,
    IssueNumber,
    IssueTitle,
    IssueVariantName,
    IssueNotes,
    IssuePrice,
    BrandName,
}

/// <summary>How a text field is compared.</summary>
public enum TextOperator
{
    Equal,
    Contains,
    StartsWith,
    Matches,
}

/// <summary>The GCD id fields a condition can read (format 1).</summary>
public enum IdField
{
    IssueId,
    SeriesId,
    PublisherId,
    BrandId,
    BrandGroupId,
    IndiciaPublisherId,
}

/// <summary>Facts the importer works out about an item (format 1).</summary>
public enum Fact
{
    Indexed,
    HasComicStory,
    OnlyNonStoryContent,
    AllComicStoriesReprinted,
    PriceIsFree,
    PriceIsEmpty,
}

/// <summary>The one place that maps the names used in rules files to their values.</summary>
public static class ConditionNames
{
    public static FrozenDictionary<string, TextField> TextFields { get; } = new Dictionary<string, TextField>
    {
        ["series.name"] = TextField.SeriesName,
        ["series.notes"] = TextField.SeriesNotes,
        ["series.format"] = TextField.SeriesFormat,
        ["series.publishing-format"] = TextField.SeriesPublishingFormat,
        ["issue.number"] = TextField.IssueNumber,
        ["issue.title"] = TextField.IssueTitle,
        ["issue.variant-name"] = TextField.IssueVariantName,
        ["issue.notes"] = TextField.IssueNotes,
        ["issue.price"] = TextField.IssuePrice,
        ["brand.name"] = TextField.BrandName,
    }.ToFrozenDictionary(StringComparer.Ordinal);

    // "matches" isn't here: it takes one pattern, not a list.
    public static FrozenDictionary<string, TextOperator> ListOperators { get; } = new Dictionary<string, TextOperator>
    {
        ["equals"] = TextOperator.Equal,
        ["contains"] = TextOperator.Contains,
        ["startsWith"] = TextOperator.StartsWith,
    }.ToFrozenDictionary(StringComparer.Ordinal);

    public static FrozenDictionary<string, IdField> IdFields { get; } = new Dictionary<string, IdField>
    {
        ["issue.id"] = IdField.IssueId,
        ["series.id"] = IdField.SeriesId,
        ["publisher.id"] = IdField.PublisherId,
        ["brand.id"] = IdField.BrandId,
        ["brand-group.id"] = IdField.BrandGroupId,
        ["indicia-publisher.id"] = IdField.IndiciaPublisherId,
    }.ToFrozenDictionary(StringComparer.Ordinal);

    public static FrozenDictionary<string, Fact> Facts { get; } = new Dictionary<string, Fact>
    {
        ["indexed"] = Fact.Indexed,
        ["has-comic-story"] = Fact.HasComicStory,
        ["only-non-story-content"] = Fact.OnlyNonStoryContent,
        ["all-comic-stories-reprinted"] = Fact.AllComicStoriesReprinted,
        ["price-is-free"] = Fact.PriceIsFree,
        ["price-is-empty"] = Fact.PriceIsEmpty,
    }.ToFrozenDictionary(StringComparer.Ordinal);

    public static FrozenDictionary<string, Format> Formats { get; } = new Dictionary<string, Format>
    {
        ["single-issue"] = Format.SingleIssue,
        ["collected-edition"] = Format.CollectedEdition,
        ["magazine"] = Format.Magazine,
        ["graphic-novel"] = Format.GraphicNovel,
    }.ToFrozenDictionary(StringComparer.Ordinal);
}
