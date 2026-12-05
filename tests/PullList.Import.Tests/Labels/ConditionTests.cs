using System.Text.RegularExpressions;
using PullList.Core;

namespace PullList.Import.Tests;

public sealed class ConditionTests
{
    [Theory]
    [InlineData("series.name", TextField.SeriesName)]
    [InlineData("series.notes", TextField.SeriesNotes)]
    [InlineData("series.format", TextField.SeriesFormat)]
    [InlineData("series.publishing-format", TextField.SeriesPublishingFormat)]
    [InlineData("issue.number", TextField.IssueNumber)]
    [InlineData("issue.title", TextField.IssueTitle)]
    [InlineData("issue.variant-name", TextField.IssueVariantName)]
    [InlineData("issue.notes", TextField.IssueNotes)]
    [InlineData("issue.price", TextField.IssuePrice)]
    [InlineData("brand.name", TextField.BrandName)]
    public void Text_field_names_map(string name, TextField expected)
    {
        Assert.Equal(expected, ConditionNames.TextFields[name]);
    }

    [Theory]
    [InlineData("equals", TextOperator.Equal)]
    [InlineData("contains", TextOperator.Contains)]
    [InlineData("startsWith", TextOperator.StartsWith)]
    public void List_operator_names_map(string name, TextOperator expected)
    {
        Assert.Equal(expected, ConditionNames.ListOperators[name]);
    }

    [Theory]
    [InlineData("issue.id", IdField.IssueId)]
    [InlineData("series.id", IdField.SeriesId)]
    [InlineData("publisher.id", IdField.PublisherId)]
    [InlineData("brand.id", IdField.BrandId)]
    [InlineData("brand-group.id", IdField.BrandGroupId)]
    [InlineData("indicia-publisher.id", IdField.IndiciaPublisherId)]
    public void Id_field_names_map(string name, IdField expected)
    {
        Assert.Equal(expected, ConditionNames.IdFields[name]);
    }

    [Theory]
    [InlineData("indexed", Fact.Indexed)]
    [InlineData("has-comic-story", Fact.HasComicStory)]
    [InlineData("only-non-story-content", Fact.OnlyNonStoryContent)]
    [InlineData("all-comic-stories-reprinted", Fact.AllComicStoriesReprinted)]
    [InlineData("price-is-free", Fact.PriceIsFree)]
    [InlineData("price-is-empty", Fact.PriceIsEmpty)]
    public void Fact_names_map(string name, Fact expected)
    {
        Assert.Equal(expected, ConditionNames.Facts[name]);
    }

    [Theory]
    [InlineData("single-issue", Format.SingleIssue)]
    [InlineData("collected-edition", Format.CollectedEdition)]
    [InlineData("magazine", Format.Magazine)]
    [InlineData("graphic-novel", Format.GraphicNovel)]
    public void Format_names_map(string name, Format expected)
    {
        Assert.Equal(expected, ConditionNames.Formats[name]);
    }

    [Fact]
    public void Every_value_has_exactly_one_name()
    {
        Assert.Equal(Enum.GetValues<TextField>(), ConditionNames.TextFields.Values.Order());
        Assert.Equal(Enum.GetValues<IdField>(), ConditionNames.IdFields.Values.Order());
        Assert.Equal(Enum.GetValues<Fact>(), ConditionNames.Facts.Values.Order());
        Assert.Equal(Enum.GetValues<Format>(), ConditionNames.Formats.Values.Order());
        Assert.Equal(Enum.GetValues<TextOperator>().Where(o => o != TextOperator.Matches), ConditionNames.ListOperators.Values.Order());
    }

    [Theory]
    [InlineData("Series.Name")]
    [InlineData("series.name ")]
    [InlineData("seriesName")]
    public void Names_are_exact(string name)
    {
        Assert.False(ConditionNames.TextFields.ContainsKey(name));
    }

    [Fact]
    public void A_text_condition_holds_its_values_normalized()
    {
        var text = new TextCondition(TextField.SeriesName, TextOperator.Contains, ["  Free \u201CComic\u201D   Book Day\u2019s ", "X-MEN"], null);

        Assert.Equal(["free \"comic\" book day's", "x-men"], text.Values);
    }

    [Theory]
    [InlineData(TextOperator.Contains, new string[0], false)]
    [InlineData(TextOperator.Contains, new[] { "x", " \t " }, false)]
    [InlineData(TextOperator.Contains, new[] { "x" }, true)]
    [InlineData(TextOperator.Matches, new[] { "x" }, true)]
    [InlineData(TextOperator.Matches, new string[0], false)]
    public void A_text_condition_refuses_values_or_patterns_that_dont_fit_its_operator(TextOperator op, string[] values, bool withPattern)
    {
        Assert.Throws<ArgumentException>(() => new TextCondition(TextField.SeriesName, op, values, withPattern ? new Regex("x") : null));
    }

    [Fact]
    public void A_matches_condition_holds_its_pattern()
    {
        var regex = new Regex("ash ?can", RegexOptions.NonBacktracking | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        var text = new TextCondition(TextField.IssueTitle, TextOperator.Matches, [], regex);

        Assert.Same(regex, text.Pattern);
        Assert.Empty(text.Values);
    }

    [Fact]
    public void Conditions_keep_their_own_copies_of_lists()
    {
        List<Condition> items = [new FactCondition(Fact.Indexed)];
        List<long> ids = [54];
        List<string> values = ["x"];
        var all = new AllOf(items);
        var any = new AnyOf(items);
        var id = new IdCondition(IdField.PublisherId, ids);
        var text = new TextCondition(TextField.BrandName, TextOperator.Equal, values, null);

        items.Add(new FactCondition(Fact.PriceIsFree));
        ids.Add(78);
        values.Add("y");

        Assert.Single(all.Items);
        Assert.Single(any.Items);
        Assert.Equal([54L], id.Ids);
        Assert.Equal(["x"], text.Values);
        Assert.IsNotType<string[]>(text.Values);
        Assert.IsNotType<long[]>(id.Ids);
    }
}
