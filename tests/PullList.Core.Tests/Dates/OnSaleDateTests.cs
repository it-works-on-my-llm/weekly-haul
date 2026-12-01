namespace PullList.Core.Tests.Dates;

public sealed class OnSaleDateTests
{
    [Fact]
    public void Confidence_and_week_come_from_source_and_date()
    {
        var onSale = new OnSaleDate(new DateOnly(1996, 6, 19), DateSource.PerSeriesRule);

        Assert.Equal(DateConfidence.Estimated, onSale.Confidence);
        Assert.Equal(new DateOnly(1996, 6, 17), onSale.Week.Start);
    }

    [Fact]
    public void Undefined_source_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new OnSaleDate(new DateOnly(2026, 12, 2), (DateSource)99));
    }
}
