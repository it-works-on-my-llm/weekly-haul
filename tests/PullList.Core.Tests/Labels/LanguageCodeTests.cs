using System.Globalization;

namespace PullList.Core.Tests.Labels;

public sealed class LanguageCodeTests
{
    [Theory]
    [InlineData("en", "en")]
    [InlineData("EN", "en")]
    [InlineData(" fr ", "fr")]
    [InlineData("zxx", "zxx")]
    public void Accepts_two_or_three_letters_as_lowercase(string value, string expected)
    {
        var code = new LanguageCode(value);

        Assert.Equal(expected, code.Value);
        Assert.Equal(expected, code.ToString());
    }

    [Theory]
    [InlineData("e")]
    [InlineData("engl")]
    [InlineData("e1")]
    [InlineData("")]
    [InlineData("é")]
    public void Rejects_invalid_codes(string value)
    {
        Assert.Throws<ArgumentException>(() => new LanguageCode(value));
    }

    [Fact]
    public void Rejects_null()
    {
        Assert.Throws<ArgumentNullException>(() => new LanguageCode(null!));
    }

    [Theory]
    [InlineData("ID", "id")]
    [InlineData("IT", "it")]
    public void Lowercases_the_same_way_in_turkish_culture(string value, string expected)
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");

            Assert.Equal(expected, new LanguageCode(value).Value);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }
}
