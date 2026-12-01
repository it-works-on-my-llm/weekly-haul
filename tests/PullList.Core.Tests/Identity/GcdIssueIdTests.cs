namespace PullList.Core.Tests.Identity;

public sealed class GcdIssueIdTests
{
    [Theory]
    [InlineData(1, "1")]
    [InlineData(int.MaxValue, "2147483647")]
    public void Accepts_positive_values(int value, string expected)
    {
        var id = new GcdIssueId(value);

        Assert.Equal(value, id.Value);
        Assert.Equal(expected, id.ToString());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Rejects_zero_and_negative_values(int value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GcdIssueId(value));
    }
}
