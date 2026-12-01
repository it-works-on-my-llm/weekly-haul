namespace PullList.Core.Tests.Identity;

public sealed class CoverDateTests
{
    [Theory]
    [InlineData(1999, 1, "1999-01")]
    [InlineData(1800, 12, "1800-12")]
    [InlineData(2200, null, "2200")]
    [InlineData(1999, null, "1999")]
    public void Accepts_valid_dates_and_formats_them(int year, int? month, string expected)
    {
        var date = new CoverDate(year, month);

        Assert.Equal(year, date.Year);
        Assert.Equal(month, date.Month);
        Assert.Equal(expected, date.ToString());
    }

    [Theory]
    [InlineData(1999, 0)]
    [InlineData(1999, 13)]
    [InlineData(1799, 1)]
    [InlineData(2201, null)]
    public void Rejects_out_of_range_year_or_month(int year, int? month)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CoverDate(year, month));
    }
}
