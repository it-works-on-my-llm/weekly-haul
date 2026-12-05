namespace PullList.Core.Tests.Dates;

public sealed class DateChainTests
{
    // Test data only: Wednesday from Monday 1950-01-02. Real schedules come from the publisher config files.
    private static readonly NewComicDaySchedule Schedule = new(
        [new NewComicDayPeriod(new DateOnly(1950, 1, 2), DayOfWeek.Wednesday)]);

    private static readonly CoverDate March1999 = new(1999, 3);
    private static readonly DateOnly NearDate = new(1999, 1, 6); // Wed, 54 days before Mar 1 1999
    private static readonly DateOnly OtherNearDate = new(1999, 1, 7); // Thu, 53 days before
    private static readonly DateOnly FarDate = new(1999, 12, 1); // 275 days after Mar 1 1999

    private static DateFacts Single(CoverDate? cover = null)
    {
        return new DateFacts { Format = Format.SingleIssue, CoverDate = cover ?? March1999 };
    }

    private static DateFacts Collected(CoverDate? cover = null)
    {
        return new DateFacts { Format = Format.CollectedEdition, CoverDate = cover ?? March1999 };
    }

    private static void AssertDate(DateFacts facts, DateOnly expected, DateSource source, DateConfidence confidence)
    {
        var result = DateChain.Resolve(facts, Schedule);

        Assert.NotNull(result);
        Assert.Equal(new OnSaleDate(expected, source), result.Date);
        Assert.Equal(confidence, result.Date.Confidence);
        Assert.Null(result.SuggestedGcdCorrection);
    }

    public static TheoryData<DateFacts, DateOnly, DateSource, DateConfidence> EachTier => new()
    {
        { Single() with { GcdOnSale = OtherNearDate }, OtherNearDate, DateSource.GcdFirm, DateConfidence.Firm },
        { Single() with { WikiExact = NearDate }, NearDate, DateSource.MarvelDatabaseExact, DateConfidence.Firm },
        { Single() with { GcdOnSale = OtherNearDate, GcdOnSaleUncertain = true }, OtherNearDate, DateSource.GcdUncertain, DateConfidence.Uncertain },
        { Single() with { WikiFallback = NearDate }, NearDate, DateSource.MarvelDatabaseFallback, DateConfidence.Uncertain },
        // Fri Jan 15 1999 -> Wed Jan 13.
        { Single() with { GcdPartialOnSale = new CoverDate(1999, 1) }, new DateOnly(1999, 1, 13), DateSource.GcdMonthOnly, DateConfidence.Estimated },
        // Fri Mar 18 2005, kept as is.
        { Collected(new CoverDate(2005, 4)) with { GcdKeyDate = new DateOnly(2005, 3, 18) }, new DateOnly(2005, 3, 18), DateSource.GcdKeyDate, DateConfidence.Estimated },
        // Mar 1 1999 - 60 = Thu Dec 31 1998 -> Wed Dec 30.
        { Single() with { SeriesMedianOffset = -60 }, new DateOnly(1998, 12, 30), DateSource.PerSeriesRule, DateConfidence.Estimated },
        // Mar 1 1999 - 45 = Fri Jan 15 -> Wed Jan 13.
        { Single(), new DateOnly(1999, 1, 13), DateSource.FlatRule, DateConfidence.Estimated },
        // Sat Jun 15 1996 -> Wed Jun 12.
        { Collected(new CoverDate(1996, 6)), new DateOnly(1996, 6, 12), DateSource.CoverMonth, DateConfidence.Estimated },
        // Jan 1 1999 + 182 = Fri Jul 2 -> Wed Jun 30.
        { Single(new CoverDate(1999, null)), new DateOnly(1999, 6, 30), DateSource.YearSpread, DateConfidence.Estimated },
    };

    [Theory]
    [MemberData(nameof(EachTier))]
    public void Each_tier_wins_when_everything_above_it_is_missing(DateFacts facts, DateOnly expected, DateSource source, DateConfidence confidence)
    {
        AssertDate(facts, expected, source, confidence);
    }

    [Fact]
    public void Firm_gcd_beats_an_exact_wiki_match_near_the_cover_month()
    {
        AssertDate(Single() with { GcdOnSale = OtherNearDate, WikiExact = NearDate }, OtherNearDate, DateSource.GcdFirm, DateConfidence.Firm);
    }

    [Fact]
    public void A_far_gcd_date_gives_way_to_a_near_exact_wiki_date()
    {
        var result = DateChain.Resolve(Single() with { GcdOnSale = FarDate, WikiExact = NearDate }, Schedule);

        Assert.Equal(new DateResolution(new OnSaleDate(NearDate, DateSource.MarvelDatabaseExact), FarDate), result);
    }

    public static TheoryData<DateFacts> NoTypoOverride => new()
    {
        Single() with { GcdOnSale = FarDate },
        Single() with { GcdOnSale = FarDate, WikiExact = new DateOnly(1999, 11, 3) },
        Collected() with { GcdOnSale = FarDate, WikiExact = NearDate },
        Single(new CoverDate(1999, null)) with { GcdOnSale = FarDate, WikiExact = NearDate },
    };

    [Theory]
    [MemberData(nameof(NoTypoOverride))]
    public void The_typo_override_needs_a_single_a_cover_month_and_a_near_wiki_date(DateFacts facts)
    {
        AssertDate(facts, FarDate, DateSource.GcdFirm, DateConfidence.Firm);
    }

    [Fact]
    public void Exact_wiki_beats_uncertain_gcd_only_for_singles()
    {
        var single = Single() with { GcdOnSale = OtherNearDate, GcdOnSaleUncertain = true, WikiExact = NearDate };
        var collected = Collected() with { GcdOnSale = OtherNearDate, GcdOnSaleUncertain = true, WikiExact = NearDate };

        AssertDate(single, NearDate, DateSource.MarvelDatabaseExact, DateConfidence.Firm);
        AssertDate(collected, OtherNearDate, DateSource.GcdUncertain, DateConfidence.Uncertain);
        AssertDate(Collected() with { WikiExact = NearDate }, NearDate, DateSource.MarvelDatabaseFallback, DateConfidence.Uncertain);
    }

    [Fact]
    public void Implausible_wiki_dates_are_ignored()
    {
        var flat = new DateOnly(1999, 1, 13);

        AssertDate(Single() with { WikiExact = FarDate }, flat, DateSource.FlatRule, DateConfidence.Estimated);
        AssertDate(Single() with { WikiFallback = FarDate }, flat, DateSource.FlatRule, DateConfidence.Estimated);
        // With no cover month, any wiki date counts.
        AssertDate(Single(new CoverDate(1999, null)) with { WikiExact = FarDate }, FarDate, DateSource.MarvelDatabaseExact, DateConfidence.Firm);
    }

    [Fact]
    public void Format_decides_between_key_date_and_estimate_rules()
    {
        AssertDate(Single() with { GcdKeyDate = new DateOnly(1999, 1, 20) }, new DateOnly(1999, 1, 13), DateSource.FlatRule, DateConfidence.Estimated);
        AssertDate(Collected(new CoverDate(1996, 6)) with { SeriesMedianOffset = -60 }, new DateOnly(1996, 6, 12), DateSource.CoverMonth, DateConfidence.Estimated);
    }

    [Fact]
    public void A_year_only_cover_skips_the_cover_month_rules()
    {
        AssertDate(Single(new CoverDate(1999, null)) with { SeriesMedianOffset = -60 }, new DateOnly(1999, 6, 30), DateSource.YearSpread, DateConfidence.Estimated);
    }

    [Fact]
    public void Year_spread_prefers_the_gcd_partial_year()
    {
        var facts = Single(new CoverDate(1999, null)) with { GcdPartialOnSale = new CoverDate(2000, null) };

        // Jan 1 2000 + 183 = Sun Jul 2 -> Wed Jun 28.
        AssertDate(facts, new DateOnly(2000, 6, 28), DateSource.YearSpread, DateConfidence.Estimated);
    }

    [Fact]
    public void Year_spread_uses_the_given_place_in_the_year()
    {
        var yearOnly = Single(new CoverDate(1999, null));

        DateOnly first = DateChain.Resolve(yearOnly with { YearSpreadIndex = 0, YearSpreadCount = 4 }, Schedule)!.Date.Date;
        DateOnly last = DateChain.Resolve(yearOnly with { YearSpreadIndex = 3, YearSpreadCount = 4 }, Schedule)!.Date.Date;

        Assert.True(last > first);
        Assert.Throws<ArgumentException>(() => DateChain.Resolve(yearOnly with { YearSpreadIndex = 1 }, Schedule));
        Assert.Throws<ArgumentException>(() => DateChain.Resolve(yearOnly with { YearSpreadCount = 4 }, Schedule));
    }

    [Fact]
    public void Year_spread_facts_are_checked_even_when_an_earlier_tier_wins()
    {
        Assert.Throws<ArgumentException>(() => DateChain.Resolve(Single() with { GcdOnSale = OtherNearDate, YearSpreadIndex = 1 }, Schedule));
    }

    // Graphic novels follow the collected-edition rules (decision #95); each case runs for both formats.
    private static DateFacts Book(Format format, CoverDate? cover = null)
    {
        return new DateFacts { Format = format, CoverDate = cover ?? March1999 };
    }

    [Theory]
    [InlineData(Format.CollectedEdition)]
    [InlineData(Format.GraphicNovel)]
    public void Books_use_the_gcd_key_date(Format format)
    {
        // Fri Mar 18 2005, kept as is.
        AssertDate(Book(format, new CoverDate(2005, 4)) with { GcdKeyDate = new DateOnly(2005, 3, 18) }, new DateOnly(2005, 3, 18), DateSource.GcdKeyDate, DateConfidence.Estimated);
    }

    [Theory]
    [InlineData(Format.CollectedEdition)]
    [InlineData(Format.GraphicNovel)]
    public void Books_with_no_key_date_use_the_middle_of_the_cover_month(Format format)
    {
        // Sat Jun 15 1996 -> Wed Jun 12.
        AssertDate(Book(format, new CoverDate(1996, 6)), new DateOnly(1996, 6, 12), DateSource.CoverMonth, DateConfidence.Estimated);
    }

    [Theory]
    [InlineData(Format.CollectedEdition)]
    [InlineData(Format.GraphicNovel)]
    public void Books_never_use_the_per_series_or_flat_rules(Format format)
    {
        var withOffset = DateChain.Resolve(Book(format, new CoverDate(1996, 6)) with { SeriesMedianOffset = -60 }, Schedule);
        var withKeyDate = DateChain.Resolve(Book(format) with { SeriesMedianOffset = -60, GcdKeyDate = new DateOnly(1999, 1, 20) }, Schedule);

        Assert.Equal(new OnSaleDate(new DateOnly(1996, 6, 12), DateSource.CoverMonth), withOffset!.Date);
        Assert.Equal(new OnSaleDate(new DateOnly(1999, 1, 20), DateSource.GcdKeyDate), withKeyDate!.Date);
        Assert.DoesNotContain(withOffset.Date.Source, (DateSource[])[DateSource.PerSeriesRule, DateSource.FlatRule]);
        Assert.DoesNotContain(withKeyDate.Date.Source, (DateSource[])[DateSource.PerSeriesRule, DateSource.FlatRule]);
    }

    [Theory]
    [InlineData(Format.CollectedEdition)]
    [InlineData(Format.GraphicNovel)]
    public void Books_take_an_exact_wiki_date_only_as_uncertain(Format format)
    {
        AssertDate(Book(format) with { WikiExact = NearDate }, NearDate, DateSource.MarvelDatabaseFallback, DateConfidence.Uncertain);
        AssertDate(Book(format) with { GcdOnSale = OtherNearDate, GcdOnSaleUncertain = true, WikiExact = NearDate }, OtherNearDate, DateSource.GcdUncertain, DateConfidence.Uncertain);
    }

    [Theory]
    [InlineData(Format.CollectedEdition)]
    [InlineData(Format.GraphicNovel)]
    public void Books_keep_a_firm_gcd_date(Format format)
    {
        AssertDate(Book(format) with { GcdOnSale = OtherNearDate, WikiExact = NearDate }, OtherNearDate, DateSource.GcdFirm, DateConfidence.Firm);
        // No typo override for books: a far firm date still wins over a near exact wiki date.
        AssertDate(Book(format) with { GcdOnSale = FarDate, WikiExact = NearDate }, FarDate, DateSource.GcdFirm, DateConfidence.Firm);
    }

    [Fact]
    public void Nothing_known_gives_no_date()
    {
        Assert.Null(DateChain.Resolve(new DateFacts { Format = Format.Magazine }, Schedule));
    }

    [Fact]
    public void Rejects_null_arguments()
    {
        Assert.Throws<ArgumentNullException>(() => DateChain.Resolve(null!, Schedule));
        Assert.Throws<ArgumentNullException>(() => DateChain.Resolve(Single(), null!));
    }
}
