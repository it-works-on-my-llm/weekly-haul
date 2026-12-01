namespace PullList.Core.Tests.Identity;

public sealed class IssueDescriptorTests
{
    [Fact]
    public void Trims_text_fields()
    {
        var issue = new IssueDescriptor("  Uncanny X-Men ", " 141 ", new CoverDate(1981, 1), " 07159 ");

        Assert.Equal("Uncanny X-Men", issue.SeriesName);
        Assert.Equal("141", issue.IssueNumber);
        Assert.Equal(new CoverDate(1981, 1), issue.CoverDate);
        Assert.Equal("07159", issue.Barcode);
    }

    [Fact]
    public void Rejects_null_series_name()
    {
        Assert.Throws<ArgumentNullException>(() => new IssueDescriptor(null!, "1", null, null));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Rejects_empty_or_whitespace_series_name(string seriesName)
    {
        Assert.Throws<ArgumentException>(() => new IssueDescriptor(seriesName, "1", null, null));
    }

    [Theory]
    [InlineData("½")]
    [InlineData("41 (386)")]
    [InlineData("[nn]")]
    [InlineData("")]
    public void Keeps_issue_number_text_as_given(string issueNumber)
    {
        var issue = new IssueDescriptor("Series", issueNumber, null, null);

        Assert.Equal(issueNumber, issue.IssueNumber);
    }

    [Fact]
    public void Rejects_null_issue_number()
    {
        Assert.Throws<ArgumentNullException>(() => new IssueDescriptor("Series", null!, null, null));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Missing_barcode_becomes_null(string? barcode)
    {
        Assert.Null(new IssueDescriptor("Series", "1", null, barcode).Barcode);
    }
}
