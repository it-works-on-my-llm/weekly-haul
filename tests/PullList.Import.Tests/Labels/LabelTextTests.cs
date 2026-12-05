namespace PullList.Import.Tests;

public sealed class LabelTextTests
{
    [Theory]
    [InlineData("Free Comic Book Day", "free comic book day")]
    [InlineData("  padded  ", "padded")]
    [InlineData("tabs\tand\r\nnew  lines", "tabs and new lines")]
    [InlineData("no\u00A0break", "no break")]
    [InlineData("\u2018single\u2019 \u201Adown\u201B", "'single' 'down'")]
    [InlineData("\u201Cdouble\u201D \u201Edown\u201F", "\"double\" \"down\"")]
    [InlineData("Don\u2019t", "don't")]
    [InlineData("\u00C9DITION", "\u00E9dition")]
    [InlineData("TITLE", "title")] // invariant: no Turkish dotless i
    [InlineData(" \t ", "")]
    [InlineData("", "")]
    public void Normalize(string text, string expected)
    {
        Assert.Equal(expected, LabelText.Normalize(text));
    }

    [Fact]
    public void Shorten_keeps_80_characters_and_cuts_longer_ones()
    {
        string eighty = new('a', 80);

        Assert.Equal(eighty, LabelText.Shorten(eighty));
        Assert.Equal(eighty + "\u2026", LabelText.Shorten(eighty + "b"));
    }
}
