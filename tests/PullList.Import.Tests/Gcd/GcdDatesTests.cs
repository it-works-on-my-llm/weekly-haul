using System.Globalization;
using PullList.Core;

namespace PullList.Import.Tests;

// Made-up values in the shapes a real dump has; no GCD rows are copied.
public sealed class GcdDatesTests
{
    [Theory]
    [InlineData("1987-03-15", "1987-03", "1987-03-15", GcdDateProblems.None)]
    [InlineData(" 1987-03-15 ", "1987-03", "1987-03-15", GcdDateProblems.None)]
    [InlineData("1987-03-00", "1987-03", null, GcdDateProblems.None)]
    [InlineData("1987-00-00", "1987", null, GcdDateProblems.None)]
    [InlineData("1987-00-15", "1987", null, GcdDateProblems.None)]
    [InlineData("1987-13-00", "1987", null, GcdDateProblems.None)]
    [InlineData("1987-13-15", "1987", null, GcdDateProblems.None)]
    [InlineData("2000-02-29", "2000-02", "2000-02-29", GcdDateProblems.None)]
    [InlineData("2001-02-29", "2001-02", null, GcdDateProblems.MalformedKeyDate)]
    [InlineData("1987-14-01", null, null, GcdDateProblems.MalformedKeyDate)]
    [InlineData("1987-03,15", null, null, GcdDateProblems.MalformedKeyDate)]
    [InlineData("1987-03 15", null, null, GcdDateProblems.MalformedKeyDate)]
    [InlineData("87-03-15", null, null, GcdDateProblems.MalformedKeyDate)]
    [InlineData("1784-03-15", null, null, GcdDateProblems.YearOutOfRange)]
    [InlineData("2201-01-00", null, null, GcdDateProblems.YearOutOfRange)]
    [InlineData("", null, null, GcdDateProblems.None)]
    [InlineData("   ", null, null, GcdDateProblems.None)]
    [InlineData(null, null, null, GcdDateProblems.None)]
    public void Key_dates(string? keyDate, string? cover, string? key, GcdDateProblems problems)
    {
        var dates = GcdDates.Parse(keyDate, null, null, null);

        Assert.Equal(cover, dates.Cover?.ToString());
        Assert.Equal(Date(key), dates.KeyDate);
        Assert.Equal(problems, dates.Problems);
        Assert.Null(dates.OnSale);
        Assert.Null(dates.PartialOnSale);
        Assert.False(dates.OnSaleUncertain);
    }

    [Theory]
    [InlineData("1991-07-15", "1991-07-15", null, GcdDateProblems.None)]
    [InlineData("1991-07-00", null, "1991-07", GcdDateProblems.None)]
    [InlineData("1991-07-??", null, "1991-07", GcdDateProblems.None)]
    [InlineData("1991-07", null, "1991-07", GcdDateProblems.None)]
    [InlineData("1991-00-00", null, "1991", GcdDateProblems.None)]
    [InlineData("1991-??-??", null, "1991", GcdDateProblems.None)]
    [InlineData("1991", null, "1991", GcdDateProblems.None)]
    [InlineData("1991-??-15", null, null, GcdDateProblems.MalformedOnSale)]
    [InlineData("????-07-15", null, null, GcdDateProblems.MalformedOnSale)]
    [InlineData("????-??-15", null, null, GcdDateProblems.MalformedOnSale)]
    [InlineData("????-07-??", null, null, GcdDateProblems.MalformedOnSale)]
    [InlineData("1991-02-30", null, null, GcdDateProblems.MalformedOnSale)]
    [InlineData("1991-13-01", null, null, GcdDateProblems.MalformedOnSale)]
    [InlineData("1991-13", null, null, GcdDateProblems.MalformedOnSale)]
    [InlineData("1991-00", null, null, GcdDateProblems.MalformedOnSale)]
    [InlineData("1991-??", null, null, GcdDateProblems.MalformedOnSale)]
    [InlineData("198?", null, null, GcdDateProblems.MalformedOnSale)]
    [InlineData("????-04", null, null, GcdDateProblems.MalformedOnSale)]
    [InlineData("198?-06", null, null, GcdDateProblems.MalformedOnSale)]
    [InlineData("19855-03", null, null, GcdDateProblems.MalformedOnSale)]
    [InlineData("198?-05-12", null, null, GcdDateProblems.MalformedOnSale)]
    [InlineData("1784-07-15", null, null, GcdDateProblems.YearOutOfRange)]
    [InlineData("1784", null, null, GcdDateProblems.YearOutOfRange)]
    [InlineData("", null, null, GcdDateProblems.None)]
    [InlineData(null, null, null, GcdDateProblems.None)]
    public void On_sale_dates(string? onSaleDate, string? onSale, string? partial, GcdDateProblems problems)
    {
        var dates = GcdDates.Parse(null, onSaleDate, null, null);

        Assert.Equal(Date(onSale), dates.OnSale);
        Assert.Equal(partial, dates.PartialOnSale?.ToString());
        Assert.Equal(problems, dates.Problems);
        Assert.Null(dates.Cover);
        Assert.Null(dates.KeyDate);
        Assert.False(dates.OnSaleUncertain);
    }

    [Theory]
    [InlineData(null, "Spring 1991", "1991", GcdDateProblems.CoverYearFromPublicationDate)]
    [InlineData("", "March 1991", "1991", GcdDateProblems.CoverYearFromPublicationDate)]
    [InlineData(null, "1990-1991", null, GcdDateProblems.None)]
    [InlineData(null, "Summer 1500", null, GcdDateProblems.YearOutOfRange)]
    [InlineData(null, "no year here", null, GcdDateProblems.None)]
    [InlineData("1987-03-00", "1991", "1987-03", GcdDateProblems.None)]
    [InlineData("1987-03,15", "1987", "1987", GcdDateProblems.MalformedKeyDate | GcdDateProblems.CoverYearFromPublicationDate)]
    public void Publication_dates_give_a_cover_year_only_when_key_date_gave_none(string? keyDate, string publicationDate, string? cover, GcdDateProblems problems)
    {
        var dates = GcdDates.Parse(keyDate, null, null, publicationDate);

        Assert.Equal(cover, dates.Cover?.ToString());
        Assert.Equal(problems, dates.Problems);
    }

    [Theory]
    [InlineData(1L, true)]
    [InlineData(0L, false)]
    [InlineData(null, false)]
    [InlineData(2L, false)]
    public void Uncertain_means_exactly_1(long? uncertain, bool expected)
    {
        var dates = GcdDates.Parse(null, "1991-07-15", uncertain, null);

        Assert.Equal(expected, dates.OnSaleUncertain);
    }

    [Theory]
    [InlineData(null, "1991-13", null, GcdDateProblems.MalformedOnSale)]
    [InlineData("1987-14-01", null, null, GcdDateProblems.MalformedKeyDate)]
    [InlineData("1784-01-01", null, null, GcdDateProblems.YearOutOfRange)]
    [InlineData(null, null, "1991", GcdDateProblems.CoverYearFromPublicationDate)]
    [InlineData("1987-03-15", "1987-01-20", null, GcdDateProblems.None)]
    public void Each_problem_flag_is_set_on_its_own(string? keyDate, string? onSaleDate, string? publicationDate, GcdDateProblems problems)
    {
        Assert.Equal(problems, GcdDates.Parse(keyDate, onSaleDate, 0, publicationDate).Problems);
    }

    [Fact]
    public void ToFacts_copies_exactly_the_six_fields_and_feeds_the_date_chain()
    {
        var dates = GcdDates.Parse("1991-09-14", "1991-06-12", 0, null);

        var facts = dates.ToFacts(Format.SingleIssue);

        Assert.Equal(
            new DateFacts
            {
                Format = Format.SingleIssue,
                CoverDate = new CoverDate(1991, 9),
                GcdOnSale = new DateOnly(1991, 6, 12),
                GcdOnSaleUncertain = false,
                GcdKeyDate = new DateOnly(1991, 9, 14),
            },
            facts);
        Assert.Equal(new CoverDate(1991, 7), GcdDates.Parse(null, "1991-07", null, null).ToFacts(Format.Magazine).GcdPartialOnSale);
        Assert.True(GcdDates.Parse(null, "1991-07-15", 1, null).ToFacts(Format.Magazine).GcdOnSaleUncertain);

        var schedule = new NewComicDaySchedule([new NewComicDayPeriod(new DateOnly(1988, 1, 4), DayOfWeek.Wednesday)]);
        var resolution = DateChain.Resolve(facts, schedule);

        Assert.NotNull(resolution);
        Assert.Equal(new OnSaleDate(new DateOnly(1991, 6, 12), DateSource.GcdFirm), resolution.Date);
    }

    private static DateOnly? Date(string? text)
    {
        return text is null ? null : DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
}
