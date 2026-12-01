namespace PullList.Core;

/// <summary>
/// The day of the week new comics arrived in shops, starting from a given date.
/// </summary>
public readonly record struct NewComicDayPeriod(DateOnly From, DayOfWeek? Day)
{
    /// <summary>
    /// The new-comic day, or null when there was no stable day in this period;
    /// the shelf then shows those years by month.
    /// </summary>
    public DayOfWeek? Day { get; } = Day is null || Enum.IsDefined(Day.Value)
        ? Day
        : throw new ArgumentOutOfRangeException(nameof(Day), Day, "Unknown day of the week.");
}
