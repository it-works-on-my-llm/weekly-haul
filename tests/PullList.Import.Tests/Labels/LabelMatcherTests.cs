using System.Text;
using PullList.Core;

namespace PullList.Import.Tests;

public sealed class LabelMatcherTests
{
    // Made-up item.
    private static readonly LabelSubject Item = new LabelSubject(Format.SingleIssue) { Language = new LanguageCode("en") }
        .WithText(TextField.SeriesName, "Zorbo  Quarterly")
        .WithText(TextField.IssueTitle, "Kip\u2019s Big Day")
        .WithId(IdField.BrandId, 7)
        .WithId(IdField.BrandGroupId, 12)
        .WithFact(Fact.Indexed);

    [Theory]
    [InlineData("""{ "field": "series.name", "equals": [ "blip", "Zorbo Quarterly" ] }""", "series.name is \"zorbo quarterly\"")]
    [InlineData("""{ "field": "series.name", "contains": [ "monthly", "zorbo", "quarterly" ] }""", "series.name contains \"zorbo\"")]
    [InlineData("""{ "field": "issue.title", "startsWith": [ "kip's big night", "kip's" ] }""", "issue.title starts with \"kip's\"")]
    [InlineData("""{ "field": "series.name", "matches": "^zor" }""", "series.name matches /^zor/")]
    [InlineData("""{ "field": "brand-group.id", "in": [ 3, 12 ] }""", "brand-group.id is 12")]
    [InlineData("""{ "format": [ "magazine", "single-issue" ] }""", "format is single-issue")]
    [InlineData("""{ "language": [ "fr", "en" ] }""", "language is en")]
    [InlineData("""{ "fact": "indexed" }""", "fact indexed")]
    [InlineData("""{ "all": [ { "fact": "indexed" }, { "format": [ "single-issue" ] } ] }""", "fact indexed; format is single-issue")]
    [InlineData("""{ "any": [ { "fact": "price-is-free" }, { "field": "brand.id", "in": [ 7 ] }, { "fact": "indexed" } ] }""", "brand.id is 7")]
    [InlineData("""{ "not": { "fact": "has-comic-story" } }""", "not (fact has-comic-story)")]
    [InlineData("""{ "not": { "field": "series.name", "contains": [ "monthly", "Weekly" ] } }""", "not (series.name contains \"monthly\", \"weekly\")")]
    [InlineData("""{ "not": { "any": [ { "field": "brand.id", "in": [ 3, 4 ] }, { "all": [ { "language": [ "fr", "de" ] }, { "not": { "format": [ "magazine" ] } } ] } ] } }""", "not (any (brand.id is 3, 4; all (language is fr, de; not (format is magazine))))")]
    [InlineData("""{ "all": [ { "not": { "field": "series.name", "matches": "^blip" } }, { "any": [ { "language": [ "fr" ] }, { "fact": "indexed" } ] } ] }""", "not (series.name matches /^blip/); fact indexed")]
    public void Evidence_says_what_matched(string when, string expected)
    {
        var applied = Assert.Single(Matcher(Rule("r1", "a", when)).Apply(Item));

        Assert.Equal(new AppliedLabel(new LabelId("a"), "r1", expected), applied);
    }

    [Fact]
    public void Id_evidence_names_the_items_first_listed_id()
    {
        var subject = Item.WithIds(IdField.BrandId, [7, 9]);

        var applied = Assert.Single(Matcher(Rule("r1", "a", """{ "field": "brand.id", "in": [ 3, 9, 7 ] }""")).Apply(subject));

        Assert.Equal("brand.id is 7", applied.Evidence);
    }

    [Fact]
    public void Unless_blocks_a_rule_and_the_next_rule_for_the_label_can_still_apply()
    {
        var matcher = Matcher(
            Rule("blocked", "a", """{ "fact": "indexed" }""", unless: """{ "format": [ "single-issue" ] }"""),
            Rule("not-blocked", "b", """{ "fact": "indexed" }""", unless: """{ "format": [ "magazine" ] }"""),
            Rule("next", "a", """{ "field": "brand.id", "in": [ 7 ] }"""));

        Assert.Equal(
            [new AppliedLabel(new LabelId("b"), "not-blocked", "fact indexed"), new AppliedLabel(new LabelId("a"), "next", "brand.id is 7")],
            matcher.Apply(Item));
    }

    [Fact]
    public void The_first_matching_rule_wins_for_each_label_in_rule_order()
    {
        var matcher = Matcher(
            Rule("b-misses", "b", """{ "fact": "price-is-free" }"""),
            Rule("b-first", "b", """{ "language": [ "en" ] }"""),
            Rule("a-only", "a", """{ "fact": "indexed" }"""),
            Rule("b-later", "b", """{ "field": "brand.id", "in": [ 7 ] }"""));

        Assert.Equal(
            [new AppliedLabel(new LabelId("b"), "b-first", "language is en"), new AppliedLabel(new LabelId("a"), "a-only", "fact indexed")],
            matcher.Apply(Item));
    }

    [Fact]
    public void No_match_gives_the_same_empty_list_each_time()
    {
        var matcher = Matcher(Rule("r1", "a", """{ "fact": "price-is-free" }"""));

        var first = matcher.Apply(Item);

        Assert.Empty(first);
        Assert.Same(first, matcher.Apply(Item.WithFact(Fact.HasComicStory)));
        Assert.Same(first, new LabelMatcher([]).Apply(Item));
    }

    [Fact]
    public void Evidence_over_300_characters_is_cut()
    {
        string ids = string.Join(", ", Enumerable.Range(1_000, 100));
        var applied = Assert.Single(Matcher(Rule("r1", "a", $$"""{ "not": { "field": "brand.id", "in": [ {{ids}} ] } }""")).Apply(Item));

        Assert.Equal(("not (brand.id is " + ids)[..LabelMatcher.MaxEvidence] + "\u2026", applied.Evidence);
    }

    [Fact]
    public void One_matcher_gives_the_same_answers_on_many_threads()
    {
        var matcher = Matcher(
            Rule("r1", "a", """{ "field": "brand.id", "in": [ 2, 4 ] }""", unless: """{ "fact": "indexed" }"""),
            Rule("r2", "b", """{ "any": [ { "field": "series.name", "contains": [ "3" ] }, { "fact": "indexed" } ] }"""));
        var subjects = Enumerable.Range(0, 2_000)
            .Select(i => new LabelSubject(Format.SingleIssue).WithId(IdField.BrandId, (i % 5) + 1).WithText(TextField.SeriesName, $"Blip {i}"))
            .Select((subject, i) => i % 7 == 0 ? subject.WithFact(Fact.Indexed) : subject)
            .ToArray();
        var expected = subjects.Select(matcher.Apply).ToArray();
        var actual = new IReadOnlyList<AppliedLabel>[subjects.Length];

        Parallel.For(0, subjects.Length, i => actual[i] = matcher.Apply(subjects[i]));

        Assert.Equal(expected, actual);
        Assert.Contains(actual, labels => labels.Count == 2);
    }

    private static string Rule(string id, string label, string when, string? unless = null)
    {
        string unlessPart = unless is null ? "" : $", \"unless\": {unless}";
        return $$"""{ "id": "{{id}}", "label": "{{label}}", "description": "test rule", "when": {{when}}{{unlessPart}} }""";
    }

    // Load, then build: the same path a rules file takes.
    private static LabelMatcher Matcher(params string[] rules)
    {
        string json = $$"""
            {
              "format": 1,
              "labels": [ { "id": "a", "name": "A", "kind": "content" }, { "id": "b", "name": "B", "kind": "content" } ],
              "rules": [ {{string.Join(", ", rules)}} ]
            }
            """;
        var (file, errors) = LabelRules.Load("test.json", new MemoryStream(Encoding.UTF8.GetBytes(json)));
        Assert.Empty(errors);
        return new LabelMatcher(file!.Rules);
    }
}
