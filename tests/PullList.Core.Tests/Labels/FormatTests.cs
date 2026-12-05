namespace PullList.Core.Tests.Labels;

public sealed class FormatTests
{
    // Later stored data may rely on these numbers, so new members go last.
    [Fact]
    public void Members_keep_their_numeric_values()
    {
        Assert.Equal(0, (int)Format.SingleIssue);
        Assert.Equal(1, (int)Format.CollectedEdition);
        Assert.Equal(2, (int)Format.Magazine);
        Assert.Equal(3, (int)Format.GraphicNovel);
    }

    [Fact]
    public void Graphic_novel_is_the_last_member()
    {
        Assert.Equal(Format.GraphicNovel, Enum.GetValues<Format>()[^1]);
    }
}
