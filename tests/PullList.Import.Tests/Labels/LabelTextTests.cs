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

    [Fact]
    public void Shorten_never_splits_a_surrogate_pair()
    {
        string face = char.ConvertFromUtf32(0x1F600); // two UTF-16 units

        // The pair would straddle the cut, so the cut moves one character earlier.
        Assert.Equal(new string('a', 79) + "\u2026", LabelText.Shorten(new string('a', 79) + face + "zz"));
        // The pair ends exactly at the cut, so it stays.
        Assert.Equal(new string('a', 78) + face + "\u2026", LabelText.Shorten(new string('a', 78) + face + "zz"));
    }

    [Fact]
    public void Shorten_takes_a_length()
    {
        string face = char.ConvertFromUtf32(0x1F600);

        Assert.Equal("abc", LabelText.Shorten("abc", 3));
        Assert.Equal("abc\u2026", LabelText.Shorten("abcd", 3));
        Assert.Equal("a\u2026", LabelText.Shorten("a" + face, 2));
        Assert.Equal(new string('a', 300) + "\u2026", LabelText.Shorten(new string('a', 301), 300));
        Assert.Throws<ArgumentOutOfRangeException>(() => LabelText.Shorten("abc", 0));
    }
}
