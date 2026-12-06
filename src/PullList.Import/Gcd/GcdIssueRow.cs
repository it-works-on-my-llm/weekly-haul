using PullList.Core;

namespace PullList.Import;

/// <summary>
/// One live issue from a GCD dump, with its series and language, as read: every
/// value is checked for its type and null when unknown or of the wrong type.
/// Dates stay as the dump's text; <see cref="GcdDates"/> reads them later.
/// </summary>
/// <remarks>
/// The issue and series ids are always positive: a row without them is skipped.
/// Text longer than <see cref="GcdValues.MaxNotes"/> characters for notes, or
/// <see cref="GcdValues.MaxText"/> for everything else, is cut: it ends in an
/// ellipsis and stays within the limit.
/// <see cref="BrandIds"/> holds the issue's live brands and <see cref="BrandGroupIds"/>
/// the union of their live groups, both ascending without repeats and empty when
/// none (see <see cref="GcdBrandLinks"/>). <see cref="Facts"/> holds the label facts
/// true for the issue, worked out from its own fields and its live stories (see
/// <see cref="GcdFacts"/> and <see cref="GcdStoryFacts"/>), in <see cref="Fact"/>
/// order and empty when none.
/// Record equality compares these three lists by reference.
/// </remarks>
public sealed record GcdIssueRow(
    long IssueId,
    string? Number,
    long SeriesId,
    long? IndiciaPublisherId,
    long? NoBrand,
    string? PublicationDate,
    string? KeyDate,
    string? OnSaleDate,
    long? OnSaleDateUncertain,
    long? SortCode,
    string? Price,
    decimal? PageCount,
    string? Notes,
    long? IsIndexed,
    string? Isbn,
    long? VariantOfId,
    string? VariantName,
    string? Barcode,
    string? Title,
    string? SeriesName,
    string? SeriesSortName,
    string? SeriesFormat,
    string? SeriesPublishingFormat,
    long? SeriesPublicationTypeId,
    long? SeriesPublisherId,
    long? SeriesLanguageId,
    string? SeriesNotes,
    LanguageCode? Language,
    IReadOnlyList<long> BrandIds,
    IReadOnlyList<long> BrandGroupIds,
    IReadOnlyList<Fact> Facts);
