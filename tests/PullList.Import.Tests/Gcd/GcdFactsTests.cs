using PullList.Data;

namespace PullList.Import.Tests;

public sealed class GcdFactsTests
{
    [Theory]
    [InlineData(10L, true)]
    [InlineData(0L, false)]
    [InlineData(1L, false)]
    [InlineData(2L, false)]
    [InlineData(3L, false)]
    [InlineData(null, false)]
    [InlineData(11L, false)]
    public void Only_full_indexing_counts_as_indexed(long? isIndexed, bool expected)
    {
        Assert.Equal(expected, GcdFacts.Indexed(isIndexed));
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("   ", true)]
    [InlineData("[none]", false)]
    [InlineData("0.00 FREE", false)]
    public void A_price_is_empty_only_when_missing_or_blank(string? price, bool expected)
    {
        Assert.Equal(expected, GcdFacts.PriceIsEmpty(price));
    }

    [Theory]
    [InlineData("0.00 FREE")]
    [InlineData("0.00 Free")]
    [InlineData("0.00  FREE")]
    [InlineData("[0.00 FREE]")]
    [InlineData("0.10 USD [0.00 FREE]")]
    [InlineData("0.00 FREE; 2.25 USD; 3.75 CAD")]
    [InlineData("0.12 USD [2.25 (indicia price); 0.00 FREE (actual price)]")]
    [InlineData("0.00 FREE (see notes)")]
    [InlineData("0.00 USD")]
    [InlineData("0.00 USD; 0.00 CAD")]
    [InlineData("0.00")]
    [InlineData("FREE")]
    [InlineData("[FREE]")]
    [InlineData("2.25 USD; FREE")]
    public void Free_prices_are_free(string price)
    {
        Assert.True(GcdFacts.PriceIsFree(price));
    }

    [Theory]
    [InlineData("0.75 USD")]
    [InlineData("[none]")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("free shipping offer")]
    [InlineData("freebie")]
    [InlineData("10.00 USD")]
    [InlineData("0.001 USD")]
    [InlineData("1.00 USD; 0.00 CAD")]
    public void Other_prices_are_not_free(string? price)
    {
        Assert.False(GcdFacts.PriceIsFree(price));
    }

    [Fact]
    public void The_reader_gives_each_issue_its_facts_in_fact_order()
    {
        const long Publisher = 54;
        using var fixture = new GcdTestDump();
        fixture.AddSeries(10, Publisher);
        fixture.AddIssue(1, 10);
        fixture.AddIssue(2, 10);
        fixture.Db.Execute(Sql.Of($"UPDATE gcd_issue SET is_indexed = 10, price = '0.00 FREE' WHERE id = 1"));
        fixture.Db.Execute(Sql.Of($"UPDATE gcd_issue SET is_indexed = 2, price = NULL WHERE id = 2"));
        using var dump = fixture.Open();

        var rows = dump.ReadIssues([Publisher], new GcdReadReport(), TestContext.Current.CancellationToken).ToList();

        Assert.Equal([Fact.Indexed, Fact.PriceIsFree], rows[0].Facts);
        Assert.Equal([Fact.PriceIsEmpty], rows[1].Facts);
    }
}
