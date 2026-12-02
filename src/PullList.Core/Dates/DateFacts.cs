namespace PullList.Core;

/// <summary>
/// What the importer knows about an item's on-sale date. The date chain decides
/// which of these facts gives the date.
/// </summary>
public sealed record DateFacts
{
    /// <summary>The item's physical format.</summary>
    public required Format Format { get; init; }

    /// <summary>The date printed on the cover.</summary>
    public CoverDate? CoverDate { get; init; }

    /// <summary>GCD's on-sale date, when it is a full, valid date.</summary>
    public DateOnly? GcdOnSale { get; init; }

    /// <summary>Whether GCD marks <see cref="GcdOnSale"/> as uncertain.</summary>
    public bool GcdOnSaleUncertain { get; init; }

    /// <summary>
    /// GCD's on-sale date when it is missing its day, and maybe its month. It has
    /// the same year and optional month shape as a cover date.
    /// </summary>
    public CoverDate? GcdPartialOnSale { get; init; }

    /// <summary>The release date from an exact Marvel Database match.</summary>
    public DateOnly? WikiExact { get; init; }

    /// <summary>The release date from any looser Marvel Database match.</summary>
    public DateOnly? WikiFallback { get; init; }

    /// <summary>GCD's key date, only when it has a full day.</summary>
    public DateOnly? GcdKeyDate { get; init; }

    /// <summary>
    /// The median offset in days from the cover month to the on-sale date of the
    /// series' dated issues (see <see cref="DateEstimates.MedianOffset"/>).
    /// </summary>
    public int? SeriesMedianOffset { get; init; }

    /// <summary>
    /// The item's place among its series' year-only items that year; set together
    /// with <see cref="YearSpreadCount"/> or not at all.
    /// </summary>
    public int? YearSpreadIndex { get; init; }

    /// <summary>
    /// How many year-only items its series has that year; set together with
    /// <see cref="YearSpreadIndex"/> or not at all.
    /// </summary>
    public int? YearSpreadCount { get; init; }
}
