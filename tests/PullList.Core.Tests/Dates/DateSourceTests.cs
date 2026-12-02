namespace PullList.Core.Tests.Dates;

public sealed class DateSourceTests
{
    [Fact]
    public void Every_source_has_a_confidence()
    {
        foreach (DateSource source in Enum.GetValues<DateSource>())
        {
            Assert.True(Enum.IsDefined(source.Confidence()), $"{source} has no valid confidence.");
        }
    }

    [Theory]
    [InlineData(DateSource.GcdFirm, DateConfidence.Firm)]
    [InlineData(DateSource.MarvelDatabaseExact, DateConfidence.Firm)]
    [InlineData(DateSource.GcdUncertain, DateConfidence.Uncertain)]
    [InlineData(DateSource.MarvelDatabaseFallback, DateConfidence.Uncertain)]
    [InlineData(DateSource.PerSeriesRule, DateConfidence.Estimated)]
    [InlineData(DateSource.FlatRule, DateConfidence.Estimated)]
    [InlineData(DateSource.GcdMonthOnly, DateConfidence.Estimated)]
    [InlineData(DateSource.GcdKeyDate, DateConfidence.Estimated)]
    [InlineData(DateSource.CoverMonth, DateConfidence.Estimated)]
    [InlineData(DateSource.YearSpread, DateConfidence.Estimated)]
    public void Maps_each_source_to_its_confidence(DateSource source, DateConfidence expected)
    {
        Assert.Equal(expected, source.Confidence());
    }

    [Fact]
    public void Unknown_source_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ((DateSource)99).Confidence());
    }
}
