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

    /// <summary>A date estimated from a rule for this series.</summary>
    PerSeriesRule,

    /// <summary>A date estimated from the general rule for all series.</summary>
    FlatRule,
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
            DateSource.PerSeriesRule => DateConfidence.Estimated,
            DateSource.FlatRule => DateConfidence.Estimated,
            _ => throw new ArgumentOutOfRangeException(nameof(source), source, "Unknown date source."),
        };
    }
}
