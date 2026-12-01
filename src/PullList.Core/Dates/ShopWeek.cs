using System.Globalization;

namespace PullList.Core;

/// <summary>
/// A week of new comics in the shop, Monday to Sunday.
/// </summary>
/// <remarks>
/// Shop weeks always run Monday to Sunday, whatever the user's locale. The
/// actual new-comic day inside the week varies by era and publisher; that is
/// handled elsewhere.
/// </remarks>
public readonly record struct ShopWeek
{
    private const int DaysPerWeek = 7;

    private ShopWeek(DateOnly start)
    {
        Start = start;
    }

    /// <summary>The Monday the week starts on.</summary>
    public DateOnly Start { get; }

    /// <summary>The Sunday the week ends on.</summary>
    public DateOnly End => Start.AddDays(DaysPerWeek - 1);

    /// <summary>The shop week that contains <paramref name="date"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The week would end after <see cref="DateOnly.MaxValue"/>.</exception>
    public static ShopWeek Containing(DateOnly date)
    {
        // DayOfWeek numbers Sunday as 0; this counts days back to Monday.
        int daysSinceMonday = ((int)date.DayOfWeek + DaysPerWeek - 1) % DaysPerWeek;
        return FromStartDayNumber(date.DayNumber - daysSinceMonday);
    }

    /// <summary>Whether <paramref name="date"/> falls in this week.</summary>
    public bool Contains(DateOnly date)
    {
        return date >= Start && date <= End;
    }

    /// <summary>The week after this one.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The week would end after <see cref="DateOnly.MaxValue"/>.</exception>
    public ShopWeek Next()
    {
        return FromStartDayNumber(Start.DayNumber + DaysPerWeek);
    }

    /// <summary>The week before this one.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The week would start before <see cref="DateOnly.MinValue"/>.</exception>
    public ShopWeek Previous()
    {
        return FromStartDayNumber(Start.DayNumber - DaysPerWeek);
    }

    public override string ToString()
    {
        return string.Create(CultureInfo.InvariantCulture, $"{Start:yyyy-MM-dd}/{End:yyyy-MM-dd}");
    }

    private static ShopWeek FromStartDayNumber(int startDayNumber)
    {
        if (startDayNumber < DateOnly.MinValue.DayNumber
            || startDayNumber > DateOnly.MaxValue.DayNumber - (DaysPerWeek - 1))
        {
            throw new ArgumentOutOfRangeException(
                nameof(startDayNumber),
                startDayNumber,
                "The shop week would fall outside the range of DateOnly.");
        }

        return new ShopWeek(DateOnly.FromDayNumber(startDayNumber));
    }
}
