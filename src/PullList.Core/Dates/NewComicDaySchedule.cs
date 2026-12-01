using System.Globalization;

namespace PullList.Core;

/// <summary>
/// When new comics arrived in shops over time, used to place estimated dates
/// on the right day of their shop week.
/// </summary>
/// <remarks>
/// The actual periods come from the publisher config files, not from code.
/// The period in effect on a week's Monday decides the whole week. Holiday
/// weeks, when new comics often came a day late, aren't modelled yet.
/// </remarks>
public sealed class NewComicDaySchedule
{
    private readonly NewComicDayPeriod[] _periods;

    /// <exception cref="ArgumentNullException"><paramref name="periods"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="periods"/> is empty, or the start dates don't strictly increase.
    /// </exception>
    public NewComicDaySchedule(IEnumerable<NewComicDayPeriod> periods)
    {
        ArgumentNullException.ThrowIfNull(periods);
        _periods = [.. periods];
        if (_periods.Length == 0)
        {
            throw new ArgumentException("A schedule needs at least one period.", nameof(periods));
        }

        for (int i = 1; i < _periods.Length; i++)
        {
            if (_periods[i].From <= _periods[i - 1].From)
            {
                throw new ArgumentException(
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"The period from {_periods[i].From:yyyy-MM-dd} must start after the period before it ({_periods[i - 1].From:yyyy-MM-dd})."),
                    nameof(periods));
            }
        }

        Periods = Array.AsReadOnly(_periods);
    }

    /// <summary>The periods, in date order.</summary>
    public IReadOnlyList<NewComicDayPeriod> Periods { get; }

    /// <summary>
    /// The new-comic day in <paramref name="week"/>, or null when the week is
    /// before the first period or falls in a period with no stable day.
    /// </summary>
    public DayOfWeek? DayFor(ShopWeek week)
    {
        return DayOn(week.Start);
    }

    /// <summary>The new-comic date in <paramref name="week"/>, or null when it has no new-comic day.</summary>
    public DateOnly? NewComicDateIn(ShopWeek week)
    {
        return DateIn(week, DayFor(week));
    }

    /// <summary>
    /// Moves <paramref name="date"/> to the new-comic day of its own shop week,
    /// which can be earlier or later in that week; null when the week has none.
    /// </summary>
    public DateOnly? Snap(DateOnly date)
    {
        return NewComicDateIn(ShopWeek.Containing(date));
    }

    private DayOfWeek? DayOn(DateOnly date)
    {
        for (int i = _periods.Length - 1; i >= 0; i--)
        {
            if (_periods[i].From <= date)
            {
                return _periods[i].Day;
            }
        }

        return null;
    }

    private static DateOnly? DateIn(ShopWeek week, DayOfWeek? day)
    {
        if (day is not DayOfWeek newComicDay)
        {
            return null;
        }

        // DayOfWeek numbers Sunday as 0; shop weeks start on Monday.
        int daysAfterMonday = ((int)newComicDay + 6) % 7;
        return week.Start.AddDays(daysAfterMonday);
    }
}
