using System.Globalization;
using System.Text.RegularExpressions;
using PullList.Core;

namespace PullList.Import;

/// <summary>Problems found while reading an issue's GCD dates, counted for the import report.</summary>
[Flags]
public enum GcdDateProblems
{
    /// <summary>No problems.</summary>
    None = 0,

    /// <summary>on_sale_date has a shape no rule covers, an impossible date, or a month outside 01–12; it was ignored.</summary>
    MalformedOnSale = 1,

    /// <summary>key_date has a shape no rule covers, or an impossible day.</summary>
    MalformedKeyDate = 2,

    /// <summary>A year outside 1800–2200; that field gave nothing.</summary>
    YearOutOfRange = 4,

    /// <summary>The cover year came from publication_date because key_date gave no cover.</summary>
    CoverYearFromPublicationDate = 8,
}

/// <summary>
/// An issue's GCD dates turned into the date chain's inputs.
/// </summary>
/// <remarks>
/// <para>
/// Every input is trimmed and empty means missing. Years must be 1800–2200,
/// the range a <see cref="CoverDate"/> allows; outside it the field gives nothing.
/// The rules follow the importer rules' section on partial and malformed dates
/// and the audit's finding that GCD writes 00 for an unknown part. They cover
/// every shape found in a real dump; anything else is malformed and ignored.
/// </para>
/// <para>
/// key_date (YYYY-MM-DD): month 00 or 13 means the cover shows only a year
/// (13 is GCD's mark for a cover with a season or no month), so the day is
/// ignored. Month 01–12 gives the cover month; a real day also gives the key
/// date, day 00 doesn't, and an impossible day is malformed.
/// </para>
/// <para>
/// on_sale_date: a valid full date is the on-sale date. Day 00 or ??, or no day,
/// gives a month-only partial; month 00 or ?? with an unknown day, or a year
/// alone, gives a year-only partial. A known day without a known month or year,
/// an impossible date or any other shape is malformed and ignored, since a day
/// can't be placed without them.
/// </para>
/// <para>
/// publication_date is used only when key_date gave no cover: if it holds
/// exactly one four-digit number, that is the cover year. Month names aren't
/// read from it.
/// </para>
/// </remarks>
public sealed partial record GcdDates
{
    private GcdDates()
    {
    }

    /// <summary>The cover year and, when known, month.</summary>
    public CoverDate? Cover { get; private init; }

    /// <summary>GCD's on-sale date, when it is a full, valid date.</summary>
    public DateOnly? OnSale { get; private init; }

    /// <summary>Whether GCD marks the on-sale date as uncertain; it matters only when <see cref="OnSale"/> is set.</summary>
    public bool OnSaleUncertain { get; private init; }

    /// <summary>GCD's on-sale date when it has only a year, or a year and month.</summary>
    public CoverDate? PartialOnSale { get; private init; }

    /// <summary>GCD's key date, only when it has a real day.</summary>
    public DateOnly? KeyDate { get; private init; }

    /// <summary>What was wrong with the inputs, if anything.</summary>
    public GcdDateProblems Problems { get; private init; }

    /// <summary>Reads GCD's key_date, on_sale_date, on_sale_date_uncertain and publication_date.</summary>
    public static GcdDates Parse(string? keyDate, string? onSaleDate, long? onSaleUncertain, string? publicationDate)
    {
        var problems = GcdDateProblems.None;
        var (cover, key) = ParseKeyDate(keyDate?.Trim(), ref problems);
        var (onSale, partial) = ParseOnSale(onSaleDate?.Trim(), ref problems);
        string? publication = publicationDate?.Trim();
        if (cover is null && !string.IsNullOrEmpty(publication))
        {
            var years = FourDigits().Matches(publication);
            if (years.Count == 1)
            {
                int year = int.Parse(years[0].Value, CultureInfo.InvariantCulture);
                if (InRange(year, ref problems))
                {
                    cover = new CoverDate(year, null);
                    problems |= GcdDateProblems.CoverYearFromPublicationDate;
                }
            }
        }

        return new GcdDates
        {
            Cover = cover,
            OnSale = onSale,
            OnSaleUncertain = onSaleUncertain == 1,
            PartialOnSale = partial,
            KeyDate = key,
            Problems = problems,
        };
    }

    /// <summary>The date chain's facts from GCD: format, cover date, on-sale date, its uncertainty, partial on-sale date and key date.</summary>
    public DateFacts ToFacts(Format format)
    {
        return new DateFacts
        {
            Format = format,
            CoverDate = Cover,
            GcdOnSale = OnSale,
            GcdOnSaleUncertain = OnSaleUncertain,
            GcdPartialOnSale = PartialOnSale,
            GcdKeyDate = KeyDate,
        };
    }

    private static (CoverDate? Cover, DateOnly? Key) ParseKeyDate(string? text, ref GcdDateProblems problems)
    {
        if (string.IsNullOrEmpty(text))
        {
            return default;
        }

        var match = KeyDateShape().Match(text);
        int month = match.Success ? Number(match.Groups[2].Value) : -1;
        if (month is < 0 or > 13)
        {
            problems |= GcdDateProblems.MalformedKeyDate;
            return default;
        }

        int year = Number(match.Groups[1].Value);
        if (!InRange(year, ref problems))
        {
            return default;
        }

        if (month is 0 or 13)
        {
            return (new CoverDate(year, null), null);
        }

        int day = Number(match.Groups[3].Value);
        var cover = new CoverDate(year, month);
        if (day == 0)
        {
            return (cover, null);
        }

        if (day > DateTime.DaysInMonth(year, month))
        {
            problems |= GcdDateProblems.MalformedKeyDate;
            return (cover, null);
        }

        return (cover, new DateOnly(year, month, day));
    }

    private static (DateOnly? OnSale, CoverDate? Partial) ParseOnSale(string? text, ref GcdDateProblems problems)
    {
        if (string.IsNullOrEmpty(text))
        {
            return default;
        }

        var match = OnSaleShape().Match(text);
        string yearText = match.Groups["y"].Value;
        string monthText = match.Groups["m"].Value;
        string dayText = match.Groups["d"].Value;
        bool dayUnknown = dayText is "" or "00" or "??";
        int month = monthText is "" or "??" ? -1 : Number(monthText);

        // What the shape gives: a year only, a year and month, or a full date.
        bool yearOnly = match.Success && yearText != "????"
            && (monthText == "" || (monthText == "??" && dayText == "??") || (month == 0 && dayText == "00"));
        bool withMonth = match.Success && yearText != "????" && month is >= 1 and <= 12;
        if (!yearOnly && !withMonth)
        {
            problems |= GcdDateProblems.MalformedOnSale;
            return default;
        }

        int year = Number(yearText);
        if (withMonth && !dayUnknown && Number(dayText) > DateTime.DaysInMonth(Math.Clamp(year, 1, 9999), month))
        {
            problems |= GcdDateProblems.MalformedOnSale;
            return default;
        }

        if (!InRange(year, ref problems))
        {
            return default;
        }

        if (yearOnly)
        {
            return (null, new CoverDate(year, null));
        }

        return dayUnknown ? (null, new CoverDate(year, month)) : (new DateOnly(year, month, Number(dayText)), null);
    }

    private static bool InRange(int year, ref GcdDateProblems problems)
    {
        if (year is >= 1800 and <= 2200)
        {
            return true;
        }

        problems |= GcdDateProblems.YearOutOfRange;
        return false;
    }

    private static int Number(string digits)
    {
        return int.Parse(digits, NumberStyles.None, CultureInfo.InvariantCulture);
    }

    [GeneratedRegex("^([0-9]{4})-([0-9]{2})-([0-9]{2})$", RegexOptions.CultureInvariant)]
    private static partial Regex KeyDateShape();

    [GeneratedRegex(@"^(?<y>[0-9]{4}|\?{4})(?:-(?<m>[0-9]{2}|\?{2})(?:-(?<d>[0-9]{2}|\?{2}))?)?$", RegexOptions.CultureInvariant)]
    private static partial Regex OnSaleShape();

    [GeneratedRegex("(?<![0-9])[0-9]{4}(?![0-9])", RegexOptions.CultureInvariant)]
    private static partial Regex FourDigits();
}
