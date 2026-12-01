using System.Globalization;

namespace PullList.Core.Tests.Dates;

public sealed class NewComicDayScheduleTests
{
    // Test data only: the real periods come from the publisher config files.
    private static readonly NewComicDaySchedule Schedule = new(
    [
        new NewComicDayPeriod(new DateOnly(1955, 6, 6), null),
        new NewComicDayPeriod(new DateOnly(1977, 1, 3), DayOfWeek.Tuesday),
        new NewComicDayPeriod(new DateOnly(1988, 1, 4), DayOfWeek.Thursday),
        new NewComicDayPeriod(new DateOnly(1996, 1, 1), DayOfWeek.Wednesday),
    ]);

    private static ShopWeek WeekOf(int year, int month, int day)
    {
        return ShopWeek.Containing(new DateOnly(year, month, day));
    }

    [Theory]
    [InlineData(1950, null)] // before the first period
    [InlineData(1960, null)] // period with no stable day
    [InlineData(1980, DayOfWeek.Tuesday)]
    [InlineData(1990, DayOfWeek.Thursday)]
    [InlineData(2005, DayOfWeek.Wednesday)]
    public void Day_comes_from_the_period_in_effect(int year, DayOfWeek? expected)
    {
        Assert.Equal(expected, Schedule.DayFor(WeekOf(year, 6, 6)));
    }

    [Fact]
    public void New_comic_date_is_that_day_inside_the_week()
    {
        Assert.Equal(new DateOnly(1980, 6, 3), Schedule.NewComicDateIn(WeekOf(1980, 6, 4)));
        Assert.Null(Schedule.NewComicDateIn(WeekOf(1960, 6, 6)));
    }

    [Fact]
    public void A_period_starting_mid_week_takes_effect_the_next_week()
    {
        var schedule = new NewComicDaySchedule(
        [
            new NewComicDayPeriod(new DateOnly(1988, 1, 4), DayOfWeek.Thursday),
            new NewComicDayPeriod(new DateOnly(1996, 1, 3), DayOfWeek.Wednesday),
        ]);

        Assert.Equal(DayOfWeek.Thursday, schedule.DayFor(WeekOf(1996, 1, 1)));
        Assert.Equal(DayOfWeek.Wednesday, schedule.DayFor(WeekOf(1996, 1, 8)));
        // Friday 1996-01-05 is after the new period starts, but its week began before it.
        Assert.Equal(new DateOnly(1996, 1, 4), schedule.Snap(new DateOnly(1996, 1, 5)));
    }

    [Theory]
    [InlineData(2026, 11, 30, 2026, 12, 2)] // Monday -> later Wednesday
    [InlineData(2026, 12, 2, 2026, 12, 2)] // Wednesday -> itself
    [InlineData(2026, 12, 6, 2026, 12, 2)] // Sunday -> earlier Wednesday
    [InlineData(1990, 6, 8, 1990, 6, 7)] // Friday -> earlier Thursday
    public void Snap_moves_a_date_to_its_weeks_new_comic_day(int y, int m, int d, int ey, int em, int ed)
    {
        Assert.Equal(new DateOnly(ey, em, ed), Schedule.Snap(new DateOnly(y, m, d)));
    }

    [Fact]
    public void Snap_is_null_in_a_period_with_no_stable_day()
    {
        Assert.Null(Schedule.Snap(new DateOnly(1960, 5, 4)));
    }

    [Fact]
    public void Rejects_null_periods()
    {
        Assert.Throws<ArgumentNullException>(() => new NewComicDaySchedule(null!));
    }

    [Fact]
    public void Rejects_an_empty_schedule()
    {
        Assert.Throws<ArgumentException>(() => new NewComicDaySchedule([]));
    }

    [Theory]
    [InlineData(1977, 1, 3)] // duplicate start
    [InlineData(1970, 1, 5)] // earlier start
    public void Rejects_periods_that_do_not_strictly_increase(int year, int month, int day)
    {
        var second = new DateOnly(year, month, day);

        var error = Assert.Throws<ArgumentException>(() => new NewComicDaySchedule(
        [
            new NewComicDayPeriod(new DateOnly(1977, 1, 3), DayOfWeek.Tuesday),
            new NewComicDayPeriod(second, DayOfWeek.Thursday),
        ]));
        Assert.Contains(second.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Rejects_an_undefined_day()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new NewComicDayPeriod(new DateOnly(1977, 1, 3), (DayOfWeek)7));
    }

    [Fact]
    public void Later_changes_to_the_source_list_have_no_effect()
    {
        var source = new List<NewComicDayPeriod> { new(new DateOnly(1977, 1, 3), DayOfWeek.Tuesday) };
        var schedule = new NewComicDaySchedule(source);

        source[0] = new NewComicDayPeriod(new DateOnly(1977, 1, 3), DayOfWeek.Friday);
        source.Add(new NewComicDayPeriod(new DateOnly(1990, 1, 1), DayOfWeek.Wednesday));

        Assert.Equal([new NewComicDayPeriod(new DateOnly(1977, 1, 3), DayOfWeek.Tuesday)], schedule.Periods);
        Assert.Equal(DayOfWeek.Tuesday, schedule.DayFor(WeekOf(2005, 6, 6)));
    }
}
