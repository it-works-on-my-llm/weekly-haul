namespace PullList.Core.Tests.Labels;

public sealed class AppliedLabelTests
{
    private static readonly LabelId Promo = new("promo");

    [Fact]
    public void Keeps_label_and_rule_and_trims_evidence()
    {
        var applied = new AppliedLabel(Promo, "promo-title", "  title contains \"ashcan\" ");

        Assert.Equal(Promo, applied.Label);
        Assert.Equal("promo-title", applied.RuleId);
        Assert.Equal("title contains \"ashcan\"", applied.Evidence);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Rejects_empty_or_whitespace_evidence(string evidence)
    {
        Assert.Throws<ArgumentException>(() => new AppliedLabel(Promo, "promo-title", evidence));
    }

    [Fact]
    public void Rejects_null_evidence()
    {
        Assert.Throws<ArgumentNullException>(() => new AppliedLabel(Promo, "promo-title", null!));
    }

    [Theory]
    [InlineData("Promo-Title")]
    [InlineData("promo title")]
    [InlineData("")]
    public void Rejects_invalid_rule_id(string ruleId)
    {
        Assert.Throws<ArgumentException>(() => new AppliedLabel(Promo, ruleId, "evidence"));
    }

    [Fact]
    public void Rejects_null_rule_id()
    {
        Assert.Throws<ArgumentNullException>(() => new AppliedLabel(Promo, null!, "evidence"));
    }

    [Fact]
    public void Rejects_default_label()
    {
        Assert.Throws<ArgumentException>(() => new AppliedLabel(default, "promo-title", "evidence"));
    }
}
