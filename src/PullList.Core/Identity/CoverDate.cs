using System.Globalization;

namespace PullList.Core;

/// <summary>
/// The year and, when known, the month printed on an issue's cover.
/// </summary>
/// <remarks>
/// A cover date is printed on the cover; it is not the release date. Issues
/// usually went on sale weeks or months before their cover date.
/// </remarks>
public readonly record struct CoverDate(int Year, int? Month)
{
    /// <summary>The cover year, 1800 to 2200.</summary>
    public int Year { get; } = Year is >= 1800 and <= 2200
        ? Year
        : throw new ArgumentOutOfRangeException(nameof(Year), Year, "The cover year must be between 1800 and 2200.");

    /// <summary>The cover month, 1 to 12, or null when the cover shows only a year.</summary>
    public int? Month { get; } = Month is null or (>= 1 and <= 12)
        ? Month
        : throw new ArgumentOutOfRangeException(nameof(Month), Month, "The cover month must be between 1 and 12.");

    public override string ToString()
    {
        return Month is int month
            ? string.Create(CultureInfo.InvariantCulture, $"{Year:D4}-{month:D2}")
            : Year.ToString(CultureInfo.InvariantCulture);
    }
}
