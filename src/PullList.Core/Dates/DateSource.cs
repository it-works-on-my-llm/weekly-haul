namespace PullList.Core;

/// <summary>
/// Where an issue's on-sale date came from.
/// </summary>
/// <remarks>
/// The values are in date-chain order: to date an issue, the sources are
/// tried from first to last and the first one that has a date wins.
/// </remarks>
public enum DateSource
{
    /// <summary>An on-sale date recorded in GCD and not marked as uncertain.</summary>
    GcdFirm,

    /// <summary>An exact on-sale date from the Marvel Database.</summary>
    MarvelDatabaseExact,

    /// <summary>An on-sale date recorded in GCD but marked as uncertain.</summary>
    GcdUncertain,

    /// <summary>A less precise date from the Marvel Database.</summary>
    MarvelDatabaseFallback,

    /// <summary>The 15th of a month GCD recorded without a day.</summary>
    GcdMonthOnly,

    /// <summary>GCD's key date, used for collected editions when it has a full day.</summary>
    GcdKeyDate,

    /// <summary>A date estimated from a rule for this series.</summary>
    PerSeriesRule,

    /// <summary>A date estimated from the general rule for all series.</summary>
    FlatRule,

    /// <summary>The 15th of the cover month, for collected editions with no other date.</summary>
    CoverMonth,

    /// <summary>Spread evenly across the year, for items with only a year.</summary>
    YearSpread,
}

/// <summary>
/// Facts about each <see cref="DateSource"/>.
/// </summary>
public static class DateSourceExtensions
{
    /// <summary>How far a date from this source can be trusted.</summary>
    public static DateConfidence Confidence(this DateSource source)
    {
        return source switch
        {
            DateSource.GcdFirm => DateConfidence.Firm,
            DateSource.MarvelDatabaseExact => DateConfidence.Firm,
            DateSource.GcdUncertain => DateConfidence.Uncertain,
            DateSource.MarvelDatabaseFallback => DateConfidence.Uncertain,
            DateSource.GcdMonthOnly => DateConfidence.Estimated,
            DateSource.GcdKeyDate => DateConfidence.Estimated,
            DateSource.PerSeriesRule => DateConfidence.Estimated,
            DateSource.FlatRule => DateConfidence.Estimated,
            DateSource.CoverMonth => DateConfidence.Estimated,
            DateSource.YearSpread => DateConfidence.Estimated,
            _ => throw new ArgumentOutOfRangeException(nameof(source), source, "Unknown date source."),
        };
    }
}
