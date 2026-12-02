namespace PullList.Core;

/// <summary>
/// The rules that estimate an on-sale date when no source records one.
/// </summary>
/// <remarks>
/// The date chain tries the recorded sources first and falls back on these
/// estimates only when none of them has a date. Every estimate is moved to the
/// new-comic day of its shop week; in eras with no stable new-comic day the
/// date is kept as it is.
/// </remarks>
public static class DateEstimates
{
    private const int FlatRuleOffsetDays = -45;
    private const int NearCoverMonthDays = 183;
    private const int MidMonthDay = 15;

    /// <summary>The flat rule: the 1st of the cover month minus 45 days, on its week's new-comic day.</summary>
    public static DateOnly FlatRule(int coverYear, int coverMonth, NewComicDaySchedule schedule)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        return Snap(FirstOfMonth(coverYear, coverMonth).AddDays(FlatRuleOffsetDays), schedule);
    }

    /// <summary>
    /// The per-series rule: the 1st of the cover month plus the series' typical
    /// offset in days, on its week's new-comic day.
    /// </summary>
    public static DateOnly FromSeriesOffset(int coverYear, int coverMonth, int offsetDays, NewComicDaySchedule schedule)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        return Snap(FirstOfMonth(coverYear, coverMonth).AddDays(offsetDays), schedule);
    }

    /// <summary>The median of a series' offsets in days, or null when there are none.</summary>
    /// <remarks>
    /// An even count takes the mean of the two middle values, rounded half to
    /// even. This matches the research scripts (Python's statistics.median
    /// followed by round).
    /// </remarks>
    public static int? MedianOffset(IEnumerable<int> offsets)
    {
        ArgumentNullException.ThrowIfNull(offsets);
        int[] sorted = [.. offsets];
        if (sorted.Length == 0)
        {
            return null;
        }

        Array.Sort(sorted);
        int middle = sorted.Length / 2;
        if (sorted.Length % 2 == 1)
        {
            return sorted[middle];
        }

        // A long sum can't overflow, and half of it is exact as a double.
        long sum = (long)sorted[middle - 1] + sorted[middle];
        return (int)Math.Round(sum / 2.0, MidpointRounding.ToEven);
    }

    /// <summary>The 15th of a month, on its week's new-comic day.</summary>
    public static DateOnly MidMonth(int year, int month, NewComicDaySchedule schedule)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        return Snap(FirstOfMonth(year, month).AddDays(MidMonthDay - 1), schedule);
    }

    /// <summary>
    /// Item <paramref name="index"/> of <paramref name="count"/> items that only
    /// have a year, spread evenly across that year.
    /// </summary>
    /// <remarks>
    /// Each item takes the middle of its equal share of the year and moves to its
    /// week's new-comic day, unless that would move it into another year.
    /// </remarks>
    public static DateOnly YearSpread(int year, int index, int count, NewComicDaySchedule schedule)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, count);
        DateOnly start = FirstOfMonth(year, 1);
        long daysInYear = DateTime.IsLeapYear(year) ? 366 : 365;

        // floor((index + 0.5) * daysInYear / count) in whole numbers.
        int dayOfYear = (int)(((2L * index) + 1) * daysInYear / (2L * count));
        DateOnly date = start.AddDays(dayOfYear);
        DateOnly snapped = Snap(date, schedule);
        return snapped.Year == year ? snapped : date;
    }

    /// <summary>
    /// Whether <paramref name="date"/> is within 183 days, either side, of the
    /// 1st of the cover month.
    /// </summary>
    /// <remarks>Used to check that a wiki date is plausible, and for the typo override.</remarks>
    public static bool IsNearCoverMonth(DateOnly date, int coverYear, int coverMonth)
    {
        int days = date.DayNumber - FirstOfMonth(coverYear, coverMonth).DayNumber;
        return Math.Abs(days) <= NearCoverMonthDays;
    }

    private static DateOnly FirstOfMonth(int year, int month)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(year, DateOnly.MinValue.Year);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(year, DateOnly.MaxValue.Year);
        ArgumentOutOfRangeException.ThrowIfLessThan(month, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(month, 12);
        return new DateOnly(year, month, 1);
    }

    private static DateOnly Snap(DateOnly date, NewComicDaySchedule schedule)
    {
        return schedule.Snap(date) ?? date;
    }
}
