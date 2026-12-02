namespace PullList.Core.Tests.Dates;

public sealed class DateEstimatesTests
{
    // Test data only: Wednesday from Monday 1950-01-02. Real schedules come from the publisher config files.
    private static readonly NewComicDaySchedule Schedule = new(
        [new NewComicDayPeriod(new DateOnly(1950, 1, 2), DayOfWeek.Wednesday)]);

    [Theory]
    [InlineData(3, 1999, 1, 13)] // Mar 1 1999 - 45 days = Fri Jan 15, snapped back to Wed Jan 13
    [InlineData(12, 1999, 10, 13)] // Wed Dec 1 1999 - 45 = Sun Oct 17 -> Wed Oct 13; -44 would be the next week
    public void Flat_rule_is_45_days_before_the_cover_month_on_new_comic_day(int coverMonth, int y, int m, int d)
    {
        Assert.Equal(new DateOnly(y, m, d), DateEstimates.FlatRule(1999, coverMonth, Schedule));
    }

    [Fact]
    public void Flat_rule_keeps_the_date_before_the_first_period()
    {
        // Mar 1 1949 - 45 days = Jan 15 1949; no new-comic day yet.
        Assert.Equal(new DateOnly(1949, 1, 15), DateEstimates.FlatRule(1949, 3, Schedule));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public void Flat_rule_rejects_invalid_months(int month)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DateEstimates.FlatRule(1999, month, Schedule));
    }

    [Fact]
    public void Rules_reject_a_null_schedule()
    {
        Assert.Throws<ArgumentNullException>(() => DateEstimates.FlatRule(1999, 3, null!));
        Assert.Throws<ArgumentNullException>(() => DateEstimates.MidMonth(1999, 3, null!));
    }

    [Theory]
    [InlineData(-60, 1998, 12, 30)] // Thu Dec 31 1998 -> Wed Dec 30
    [InlineData(0, 1999, 3, 3)] // Mon Mar 1 1999 -> Wed Mar 3
    public void Series_offset_counts_from_the_1st_of_the_cover_month(int offset, int y, int m, int d)
    {
        Assert.Equal(new DateOnly(y, m, d), DateEstimates.FromSeriesOffset(1999, 3, offset, Schedule));
    }

    [Theory]
    [InlineData(new[] { -50 }, -50)]
    [InlineData(new[] { 3, 1, 2 }, 2)]
    [InlineData(new[] { -44, -45 }, -44)] // -44.5 rounds to even
    [InlineData(new[] { -45, -46 }, -46)] // -45.5 rounds to even
    [InlineData(new[] { 1, 2 }, 2)] // 1.5 rounds to even
    [InlineData(new[] { int.MinValue, int.MinValue }, int.MinValue)]
    public void Median_offset_matches_the_research_scripts(int[] offsets, int expected)
    {
        Assert.Equal(expected, DateEstimates.MedianOffset(offsets));
    }

    [Fact]
    public void Median_offset_of_nothing_is_null()
    {
        Assert.Null(DateEstimates.MedianOffset([]));
        Assert.Throws<ArgumentNullException>(() => DateEstimates.MedianOffset(null!));
    }

    [Fact]
    public void Median_offset_ignores_order_and_leaves_the_input_alone()
    {
        int[] offsets = [-30, -60, -45, -50];

        Assert.Equal(-48, DateEstimates.MedianOffset(offsets)); // middle values -50 and -45 -> -47.5 -> -48
        Assert.Equal([-30, -60, -45, -50], offsets);
    }

    [Fact]
    public void Mid_month_is_the_15th_on_new_comic_day()
    {
        // Sat Jun 15 1996 -> Wed Jun 12.
        Assert.Equal(new DateOnly(1996, 6, 12), DateEstimates.MidMonth(1996, 6, Schedule));
    }

    [Fact]
    public void Year_spread_stays_in_its_year()
    {
        // Fri Jan 1 1999's Wednesday is Dec 30 1998, so the date is kept.
        Assert.Equal(new DateOnly(1999, 1, 1), DateEstimates.YearSpread(1999, 0, 365, Schedule));
    }

    [Theory]
    [InlineData(1999, 1999, 6, 30)] // Jan 1 + 182 = Fri Jul 2 -> Wed Jun 30
    [InlineData(2000, 2000, 6, 28)] // leap year: Jan 1 + 183 = Sun Jul 2 -> Wed Jun 28
    public void A_single_item_lands_mid_year(int year, int y, int m, int d)
    {
        Assert.Equal(new DateOnly(y, m, d), DateEstimates.YearSpread(year, 0, 1, Schedule));
    }

    [Fact]
    public void Year_spread_puts_items_in_increasing_separate_weeks()
    {
        var weeks = Enumerable.Range(0, 4)
            .Select(i => ShopWeek.Containing(DateEstimates.YearSpread(1999, i, 4, Schedule)))
            .ToList();

        Assert.Equal(4, weeks.Distinct().Count());
        Assert.True(weeks.Zip(weeks.Skip(1)).All(pair => pair.First.Start < pair.Second.Start));
    }

    [Theory]
    [InlineData(-1, 4)]
    [InlineData(4, 4)]
    [InlineData(0, 0)]
    public void Year_spread_rejects_invalid_positions(int index, int count)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DateEstimates.YearSpread(1999, index, count, Schedule));
    }

    [Theory]
    [InlineData(1998, 8, 30, true)] // 183 days before Mar 1 1999
    [InlineData(1999, 8, 31, true)] // 183 days after
    [InlineData(1998, 8, 29, false)] // 184 days before
    [InlineData(1999, 9, 1, false)] // 184 days after
    [InlineData(1999, 3, 1, true)] // the 1st itself
    public void Near_cover_month_means_within_183_days(int y, int m, int d, bool expected)
    {
        Assert.Equal(expected, DateEstimates.IsNearCoverMonth(new DateOnly(y, m, d), 1999, 3));
    }
}
