namespace PullList.Core.Tests.Labels;

public sealed class ImprintIdTests
{
    [Theory]
    [MemberData(nameof(SlugCases.Valid), MemberType = typeof(SlugCases))]
    public void Accepts_valid_ids_unchanged(string value)
    {
        var id = new ImprintId(value);

        Assert.Equal(value, id.Value);
        Assert.Equal(value, id.ToString());
    }

    [Theory]
    [MemberData(nameof(SlugCases.Invalid), MemberType = typeof(SlugCases))]
    public void Rejects_invalid_ids(string value)
    {
        Assert.Throws<ArgumentException>(() => new ImprintId(value));
    }

    [Fact]
    public void Rejects_null()
    {
        Assert.Throws<ArgumentNullException>(() => new ImprintId(null!));
    }

    [Fact]
    public void Equal_values_are_equal()
    {
        Assert.Equal(new ImprintId("vertigo"), new ImprintId("vertigo"));
    }

    [Fact]
    public void Default_formats_as_empty()
    {
        Assert.Equal("", default(ImprintId).ToString());
    }
}
