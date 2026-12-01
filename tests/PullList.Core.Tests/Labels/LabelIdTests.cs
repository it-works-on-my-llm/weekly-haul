namespace PullList.Core.Tests.Labels;

public sealed class LabelIdTests
{
    [Theory]
    [MemberData(nameof(SlugCases.Valid), MemberType = typeof(SlugCases))]
    public void Accepts_valid_ids_unchanged(string value)
    {
        var id = new LabelId(value);

        Assert.Equal(value, id.Value);
        Assert.Equal(value, id.ToString());
    }

    [Theory]
    [MemberData(nameof(SlugCases.Invalid), MemberType = typeof(SlugCases))]
    public void Rejects_invalid_ids(string value)
    {
        var error = Assert.Throws<ArgumentException>(() => new LabelId(value));
        Assert.Contains($"\"{value}\"", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Rejects_null()
    {
        Assert.Throws<ArgumentNullException>(() => new LabelId(null!));
    }

    [Fact]
    public void Equal_values_are_equal()
    {
        Assert.Equal(new LabelId("store-exclusive"), new LabelId("store-exclusive"));
        Assert.NotEqual(new LabelId("promo"), new LabelId("store-exclusive"));
    }

    [Fact]
    public void Default_formats_as_empty()
    {
        Assert.Equal("", default(LabelId).ToString());
    }
}
