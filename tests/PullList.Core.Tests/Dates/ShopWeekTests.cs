using System.Globalization;

namespace PullList.Core.Tests.Dates;

public sealed class ShopWeekTests
{
    [Theory]
    [InlineData(2026, 11, 30)]
    [InlineData(2026, 12, 1)]
    [InlineData(2026, 12, 2)]
    [InlineData(2026, 12, 3)]
    [InlineData(2026, 12, 4)]
    [InlineData(2026, 12, 5)]
    [InlineData(2026, 12, 6)]
    public void Every_day_of_a_week_has_the_same_monday_start(int year, int month, int day)
    {
        var week = ShopWeek.Containing(new DateOnly(year, month, day));

        Assert.Equal(new DateOnly(2026, 11, 30), week.Start);
        Assert.Equal(DayOfWeek.Monday, week.Start.DayOfWeek);
        Assert.Equal(new DateOnly(2026, 12, 6), week.End);
    }

    [Theory]
    [InlineData("2025-12-31", "2025-12-29", "2026-01-04")] // year boundary
    [InlineData("2024-02-29", "2024-02-26", "2024-03-03")] // leap day
    [InlineData("1996-06-19", "1996-06-17", "1996-06-23")] // historical Wednesday
    public void Finds_the_week_across_boundaries(string date, string start, string end)
    {
        var week = ShopWeek.Containing(DateOnly.Parse(date, CultureInfo.InvariantCulture));

        Assert.Equal(DateOnly.Parse(start, CultureInfo.InvariantCulture), week.Start);
        Assert.Equal(DateOnly.Parse(end, CultureInfo.InvariantCulture), week.End);
    }

    [Fact]
    public void Next_and_previous_move_exactly_seven_days()
    {
        var week = ShopWeek.Containing(new DateOnly(2026, 12, 2));

        Assert.Equal(new DateOnly(2026, 12, 7), week.Next().Start);
        Assert.Equal(new DateOnly(2026, 11, 23), week.Previous().Start);
        Assert.Equal(week, week.Next().Previous());
    }

    [Fact]
    public void Contains_includes_start_and_end_only()
    {
        var week = ShopWeek.Containing(new DateOnly(2026, 12, 2));

        Assert.True(week.Contains(new DateOnly(2026, 11, 30)));
        Assert.True(week.Contains(new DateOnly(2026, 12, 6)));
        Assert.False(week.Contains(new DateOnly(2026, 11, 29)));
        Assert.False(week.Contains(new DateOnly(2026, 12, 7)));
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("de-DE")]
    [InlineData("ar-SA")]
    public void Does_not_depend_on_the_current_culture(string cultureName)
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);

            var week = ShopWeek.Containing(new DateOnly(2026, 12, 6));

            Assert.Equal(new DateOnly(2026, 11, 30), week.Start);
            Assert.Equal("2026-11-30/2026-12-06", week.ToString());
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void Handles_the_edges_of_the_date_range()
    {
        var first = ShopWeek.Containing(DateOnly.MinValue);

        Assert.Equal(DateOnly.MinValue, first.Start);
        Assert.Throws<ArgumentOutOfRangeException>(() => first.Previous());
        Assert.Throws<ArgumentOutOfRangeException>(() => ShopWeek.Containing(DateOnly.MaxValue));
    }

    [Fact]
    public void Formats_as_start_slash_end()
    {
        Assert.Equal("2025-12-29/2026-01-04", ShopWeek.Containing(new DateOnly(2025, 12, 31)).ToString());
    }
}
