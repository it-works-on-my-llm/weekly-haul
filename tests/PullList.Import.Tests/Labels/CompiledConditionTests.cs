using System.Text.Json;
using PullList.Core;

namespace PullList.Import.Tests;

public sealed class CompiledConditionTests
{
    // Made-up item: curly quotes, doubled spaces and capitals in the raw text, so tests show normalization.
    private static readonly LabelSubject Item = new LabelSubject(Format.SingleIssue) { Language = new LanguageCode("en") }
        .WithText(TextField.SeriesName, "The  \u201CZorbo\u201D  QUARTERLY")
        .WithText(TextField.IssueTitle, "Kip\u2019s Big Day")
        .WithId(IdField.BrandId, 7)
        .WithId(IdField.SeriesId, 110_000)
        .WithFact(Fact.Indexed);

    [Theory]
    [InlineData("""{ "field": "series.name", "equals": [ "the \"zorbo\" quarterly" ] }""", true)]
    [InlineData("""{ "field": "series.name", "equals": [ "zorbo", "THE \u201CZORBO\u201D  QUARTERLY" ] }""", true)]
    [InlineData("""{ "field": "series.name", "equals": [ "the \"zorbo\"" ] }""", false)]
    [InlineData("""{ "field": "series.name", "contains": [ "\"zorbo\" quarterly" ] }""", true)]
    [InlineData("""{ "field": "series.name", "contains": [ "monthly", "Quarterly" ] }""", true)]
    [InlineData("""{ "field": "series.name", "contains": [ "monthly" ] }""", false)]
    [InlineData("""{ "field": "issue.title", "contains": [ "kip's" ] }""", true)]
    [InlineData("""{ "field": "series.name", "startsWith": [ "the \"zorbo\" q" ] }""", true)]
    [InlineData("""{ "field": "series.name", "startsWith": [ "zorbo" ] }""", false)]
    [InlineData("""{ "field": "issue.title", "startsWith": [ "kip's big" ] }""", true)]
    public void Equals_contains_and_starts_with_compare_normalized_text(string json, bool expected)
    {
        Assert.Equal(expected, Matches(json, Item));
    }

    [Theory]
    [InlineData("""{ "field": "series.name", "matches": "^the \"zorbo\" quarterly$" }""", true)]
    [InlineData("""{ "field": "issue.title", "matches": "^kip's b" }""", true)]
    [InlineData("""{ "field": "series.name", "matches": "\\s{2}" }""", false)]
    [InlineData("""{ "field": "series.name", "matches": "^zorbo" }""", false)]
    public void Matches_runs_on_normalized_text(string json, bool expected)
    {
        Assert.Equal(expected, Matches(json, Item));
    }

    [Theory]
    [InlineData("""{ "field": "issue.notes", "equals": [ "x" ] }""")]
    [InlineData("""{ "field": "issue.notes", "contains": [ "x" ] }""")]
    [InlineData("""{ "field": "issue.notes", "startsWith": [ "x" ] }""")]
    [InlineData("""{ "field": "issue.notes", "matches": "x*" }""")]
    [InlineData("""{ "field": "issue.notes", "matches": "^$" }""")]
    public void An_unknown_text_field_never_matches(string json)
    {
        Assert.False(Matches(json, Item));
        Assert.True(Matches($$"""{ "not": {{json}} }""", Item));
    }

    [Theory]
    [InlineData(110_000, true)]
    [InlineData(100_001, true)]
    [InlineData(105_000, true)]
    [InlineData(100_000, false)]
    [InlineData(110_001, false)]
    public void In_checks_a_large_id_list(long seriesId, bool expected)
    {
        string ids = string.Join(", ", Enumerable.Range(100_001, 10_000));
        var subject = Item.WithIds(IdField.SeriesId, [seriesId]);

        Assert.Equal(expected, Matches($$"""{ "field": "series.id", "in": [ {{ids}} ] }""", subject));
    }

    [Theory]
    [InlineData("""{ "field": "brand.id", "in": [ 3, 7 ] }""", true)]
    [InlineData("""{ "field": "brand.id", "in": [ 3 ] }""", false)]
    [InlineData("""{ "field": "publisher.id", "in": [ 1, 7 ] }""", false)]
    public void In_needs_a_known_id_in_the_list(string json, bool expected)
    {
        Assert.Equal(expected, Matches(json, Item));
    }

    [Theory]
    [InlineData("""{ "field": "brand.id", "in": [ 9 ] }""", true)]
    [InlineData("""{ "field": "brand.id", "in": [ 7 ] }""", true)]
    [InlineData("""{ "field": "brand.id", "in": [ 3, 8 ] }""", false)]
    public void In_matches_any_of_the_items_ids(string json, bool expected)
    {
        var subject = Item.WithId(IdField.BrandId, 9);

        Assert.Equal([7, 9], subject.Ids(IdField.BrandId));
        Assert.Equal(expected, Matches(json, subject));
        Assert.False(Matches(json, Item.WithIds(IdField.BrandId, [])));
    }

    [Theory]
    [InlineData("""{ "format": [ "single-issue" ] }""", true)]
    [InlineData("""{ "format": [ "magazine", "graphic-novel" ] }""", false)]
    [InlineData("""{ "language": [ "fr", "en" ] }""", true)]
    [InlineData("""{ "language": [ "fr" ] }""", false)]
    [InlineData("""{ "fact": "indexed" }""", true)]
    [InlineData("""{ "fact": "price-is-free" }""", false)]
    public void Format_language_and_fact(string json, bool expected)
    {
        Assert.Equal(expected, Matches(json, Item));
    }

    [Fact]
    public void An_unknown_language_never_matches()
    {
        var subject = new LabelSubject(Format.SingleIssue);

        Assert.False(Matches("""{ "language": [ "en", "fr" ] }""", subject));
        Assert.True(Matches("""{ "not": { "language": [ "en" ] } }""", subject));
    }

    [Theory]
    [InlineData("""{ "all": [ { "fact": "indexed" }, { "format": [ "single-issue" ] } ] }""", true)]
    [InlineData("""{ "all": [ { "fact": "indexed" }, { "fact": "price-is-free" } ] }""", false)]
    [InlineData("""{ "any": [ { "fact": "price-is-free" }, { "format": [ "single-issue" ] } ] }""", true)]
    [InlineData("""{ "any": [ { "fact": "price-is-free" }, { "language": [ "fr" ] } ] }""", false)]
    [InlineData("""{ "not": { "fact": "price-is-free" } }""", true)]
    [InlineData("""{ "not": { "not": { "fact": "price-is-free" } } }""", false)]
    [InlineData("""{ "all": [ { "any": [ { "fact": "price-is-free" }, { "field": "brand.id", "in": [ 7 ] } ] }, { "not": { "field": "series.name", "contains": [ "monthly" ] } } ] }""", true)]
    [InlineData("""{ "any": [ { "all": [ { "fact": "indexed" }, { "fact": "price-is-empty" } ] }, { "not": { "format": [ "single-issue" ] } } ] }""", false)]
    public void All_any_and_not_combine(string json, bool expected)
    {
        Assert.Equal(expected, Matches(json, Item));
    }

    [Fact]
    public void All_stops_at_the_first_false()
    {
        var (first, second, third) = (new Counting(true), new Counting(false), new Counting(true));

        Assert.False(new CompiledCondition.All([first, second, third]).Matches(Item));
        Assert.Equal((1, 1, 0), (first.Calls, second.Calls, third.Calls));
    }

    [Fact]
    public void Any_stops_at_the_first_true()
    {
        var (first, second, third) = (new Counting(false), new Counting(true), new Counting(false));

        Assert.True(new CompiledCondition.Any([first, second, third]).Matches(Item));
        Assert.Equal((1, 1, 0), (first.Calls, second.Calls, third.Calls));
    }

    [Fact]
    public void One_compiled_condition_gives_the_same_answers_on_many_threads()
    {
        var compiled = Compile("""{ "all": [ { "field": "series.name", "matches": "zorbo" }, { "field": "series.id", "in": [ 110000 ] } ] }""");
        var other = Item.WithText(TextField.SeriesName, "Blip");

        var answers = Enumerable.Range(0, 2_000).AsParallel().Select(i => compiled.Matches(i % 2 == 0 ? Item : other)).ToList();

        Assert.Equal(Enumerable.Range(0, 2_000).Select(i => i % 2 == 0), answers);
    }

    private static bool Matches(string json, LabelSubject subject)
    {
        return Compile(json).Matches(subject);
    }

    // Parse, then compile: the same path a rules file takes.
    private static CompiledCondition Compile(string json)
    {
        using var document = JsonDocument.Parse(json);
        var errors = new List<(string Path, string Message)>();
        var condition = ConditionParser.Parse(document.RootElement, "when", errors);
        Assert.Empty(errors);
        return CompiledCondition.Compile(condition!);
    }

    private sealed class Counting(bool result) : CompiledCondition
    {
        public int Calls { get; private set; }

        public override bool Matches(LabelSubject subject)
        {
            Calls++;
            return result;
        }
    }
}
