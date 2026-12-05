namespace PullList.Core;

/// <summary>
/// Picks each item's on-sale date from what the importer knows about it.
/// </summary>
/// <remarks>
/// <para>
/// The sources are tried in a fixed order and the first one that has a date
/// wins, as the importer rules describe: a firm GCD date; an exact Marvel
/// Database date (single issues and magazines only); an uncertain GCD date; any
/// other plausible Marvel Database date; a GCD date with only a month; GCD's key
/// date for collected editions; the per-series and flat rules for single issues
/// and magazines; the cover month for collected editions; and finally a place in
/// the year when only the year is known.
/// </para>
/// <para>
/// Graphic novels follow the collected-edition rules everywhere (decision #95):
/// key dates and cover months for estimates, Marvel Database matches as
/// uncertain, and never the per-series or flat rules.
/// </para>
/// <para>
/// Recorded dates are used as they are; only estimates are moved to their
/// week's new-comic day. A Marvel Database date counts only when it is within
/// 183 days of the cover month, if that is known. A firm GCD date far from the
/// cover month gives way to a near exact Marvel Database date, since it is
/// almost always a typo.
/// </para>
/// </remarks>
public static class DateChain
{
    /// <summary>
    /// The on-sale date for an item, or null when not even its year is known (it
    /// then goes to the Undated list).
    /// </summary>
    /// <exception cref="ArgumentException">Only one of the year-spread index and count is set.</exception>
    public static DateResolution? Resolve(DateFacts facts, NewComicDaySchedule schedule)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(schedule);
        if (facts.YearSpreadIndex.HasValue != facts.YearSpreadCount.HasValue)
        {
            throw new ArgumentException("Set both the year-spread index and count, or neither.", nameof(facts));
        }

        bool collected = UsesTradeRules(facts.Format);
        CoverDate? cover = facts.CoverDate;

        if (facts.GcdOnSale is DateOnly firm && !facts.GcdOnSaleUncertain)
        {
            if (!collected && cover is { Month: int month } c
                && !DateEstimates.IsNearCoverMonth(firm, c.Year, month)
                && facts.WikiExact is DateOnly wiki && DateEstimates.IsNearCoverMonth(wiki, c.Year, month))
            {
                return new DateResolution(new OnSaleDate(wiki, DateSource.MarvelDatabaseExact), firm);
            }

            return Found(firm, DateSource.GcdFirm);
        }

        if (!collected && Plausible(facts.WikiExact, cover) is DateOnly exact)
        {
            return Found(exact, DateSource.MarvelDatabaseExact);
        }

        if (facts.GcdOnSale is DateOnly uncertain)
        {
            return Found(uncertain, DateSource.GcdUncertain);
        }

        if ((Plausible(facts.WikiExact, cover) ?? Plausible(facts.WikiFallback, cover)) is DateOnly fallback)
        {
            return Found(fallback, DateSource.MarvelDatabaseFallback);
        }

        if (facts.GcdPartialOnSale is { Month: int partialMonth } partial)
        {
            return Found(DateEstimates.MidMonth(partial.Year, partialMonth, schedule), DateSource.GcdMonthOnly);
        }

        if (collected && facts.GcdKeyDate is DateOnly keyDate)
        {
            return Found(keyDate, DateSource.GcdKeyDate);
        }

        if (cover is { Month: int coverMonth } known)
        {
            if (collected)
            {
                return Found(DateEstimates.MidMonth(known.Year, coverMonth, schedule), DateSource.CoverMonth);
            }

            return facts.SeriesMedianOffset is int offset
                ? Found(DateEstimates.FromSeriesOffset(known.Year, coverMonth, offset, schedule), DateSource.PerSeriesRule)
                : Found(DateEstimates.FlatRule(known.Year, coverMonth, schedule), DateSource.FlatRule);
        }

        if ((facts.GcdPartialOnSale?.Year ?? cover?.Year) is int year)
        {
            DateOnly spread = DateEstimates.YearSpread(year, facts.YearSpreadIndex ?? 0, facts.YearSpreadCount ?? 1, schedule);
            return Found(spread, DateSource.YearSpread);
        }

        return null;
    }

    // Collected editions and graphic novels share the book rules (decision #95).
    private static bool UsesTradeRules(Format format)
    {
        return format is Format.CollectedEdition or Format.GraphicNovel;
    }

    private static DateResolution Found(DateOnly date, DateSource source)
    {
        return new DateResolution(new OnSaleDate(date, source), null);
    }

    // A Marvel Database date counts only when it is near the cover month, if that is known.
    private static DateOnly? Plausible(DateOnly? wikiDate, CoverDate? cover)
    {
        return wikiDate is DateOnly date && cover is { Month: int month } c && !DateEstimates.IsNearCoverMonth(date, c.Year, month)
            ? null
            : wikiDate;
    }
}
