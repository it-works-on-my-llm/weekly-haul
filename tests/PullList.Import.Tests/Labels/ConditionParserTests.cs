using System.Text.Json;
using System.Text.RegularExpressions;
using PullList.Core;

namespace PullList.Import.Tests;

public sealed class ConditionParserTests
{
    private const string Facts = "all-comic-stories-reprinted, has-comic-story, indexed, only-non-story-content, price-is-empty, price-is-free";
    private const string Fact = """{ "fact": "indexed" }""";

    [Fact]
    public void Every_node_shape_parses_into_the_right_tree()
    {
        var (condition, errors) = Try("""
            {
              // Comments are skipped by the reader, not the parser.
              "all": [
                { "any": [ { "fact": "price-is-free" }, { "fact": "has-comic-story" } ] },
                { "not": { "format": [ "magazine", "single-issue" ] } },
                { "language": [ "en", "fra" ] },
                { "format": [ "collected-edition" ] }
              ]
            }
            """);

        Assert.Empty(errors);
        ConditionTree.AssertSame(
            new AllOf([
                new AnyOf([new FactCondition(Import.Fact.PriceIsFree), new FactCondition(Import.Fact.HasComicStory)]),
                new Not(new FormatCondition([Format.Magazine, Format.SingleIssue])),
                new LanguageCondition([new LanguageCode("en"), new LanguageCode("fra")]),
                new FormatCondition([Format.CollectedEdition]),
            ]),
            condition);
    }

    [Theory]
    [InlineData(Fact, "fact(Indexed)")]
    [InlineData("""{ "not": { "not": { "fact": "indexed" } } }""", "not(not(fact(Indexed)))")]
    [InlineData("""{ "any": [ { "fact": "indexed" } ] }""", "any(fact(Indexed))")]
    [InlineData("""{ "format": [ "magazine", "magazine" ] }""", "format(Magazine, Magazine)")]
    public void Small_trees_parse(string json, string expected)
    {
        var (condition, errors) = Try(json);

        Assert.Empty(errors);
        Assert.Equal(expected, ConditionTree.Show(condition!));
    }

    [Fact]
    public void The_tree_helper_tells_trees_apart_by_content()
    {
        Condition Text(string value) => new TextCondition(TextField.SeriesName, TextOperator.Contains, [value], null);
        Condition Pattern(RegexOptions options) => new TextCondition(TextField.IssueTitle, TextOperator.Matches, [], new Regex("ash", options));

        Assert.Equal(ConditionTree.Show(new AllOf([Text("a")])), ConditionTree.Show(new AllOf([Text("a")])));
        Assert.NotEqual(ConditionTree.Show(new AllOf([Text("a")])), ConditionTree.Show(new AnyOf([Text("a")])));
        Assert.NotEqual(ConditionTree.Show(Text("a")), ConditionTree.Show(Text("b")));
        Assert.NotEqual(ConditionTree.Show(Pattern(RegexOptions.None)), ConditionTree.Show(Pattern(RegexOptions.IgnoreCase)));
        Assert.NotEqual(ConditionTree.Show(new IdCondition(IdField.SeriesId, [1])), ConditionTree.Show(new IdCondition(IdField.BrandId, [1])));
    }

    [Theory]
    [InlineData("""{ "all": [ { "fact": "indexed" } ], "fact": "indexed" }""", "when", "a condition has exactly one shape, but this one has all and fact")]
    [InlineData("""{ "not": { "fact": "indexed" }, "format": [ "magazine" ], "language": [ "en" ] }""", "when", "a condition has exactly one shape, but this one has not and format and language")]
    [InlineData("{ }", "when", "a condition needs exactly one of: all, any, not, field, format, language, fact")]
    [InlineData("\"indexed\"", "when", "a condition must be an object")]
    [InlineData("""{ "not": [ { "fact": "indexed" } ] }""", "when.not", "a condition must be an object")]
    [InlineData("""{ "all": [ ] }""", "when.all", "must list 1 to 100 conditions, not 0")]
    [InlineData("""{ "any": [ ] }""", "when.any", "must list 1 to 100 conditions, not 0")]
    [InlineData("""{ "any": { "fact": "indexed" } }""", "when.any", "must be a list of conditions")]
    [InlineData("""{ "fact": "comic" }""", "when.fact", "unknown fact \"comic\"; use one of: " + Facts)]
    [InlineData("""{ "fact": [ "indexed" ] }""", "when.fact", "unknown fact [ \"indexed\" ]; use one of: " + Facts)]
    [InlineData("""{ "fact": "Indexed" }""", "when.fact", "unknown fact \"Indexed\"; use one of: " + Facts)]
    [InlineData("""{ "format": [ "graphic-novel" ] }""", "when.format[0]", "unknown format \"graphic-novel\"; use one of: collected-edition, magazine, single-issue")]
    [InlineData("""{ "format": [ ] }""", "when.format", "must list 1 to 500 names, not 0")]
    [InlineData("""{ "format": "magazine" }""", "when.format", "must be a list of names")]
    [InlineData("""{ "language": [ "EN" ] }""", "when.language[0]", "\"EN\" isn't a language code: use 2 or 3 lowercase letters, such as \"en\"")]
    [InlineData("""{ "language": [ "en", "engl" ] }""", "when.language[1]", "\"engl\" isn't a language code: use 2 or 3 lowercase letters, such as \"en\"")]
    [InlineData("""{ "language": [ " en" ] }""", "when.language[0]", "\" en\" isn't a language code: use 2 or 3 lowercase letters, such as \"en\"")]
    [InlineData("""{ "language": [ 12 ] }""", "when.language[0]", "12 isn't a language code: use 2 or 3 lowercase letters, such as \"en\"")]
    [InlineData("""{ "language": [ ] }""", "when.language", "must list 1 to 500 codes, not 0")]
    [InlineData("""{ "fact": "indexed", "because": "x" }""", "when.because", "unknown property \"because\"")]
    [InlineData("""{ "fact": "indexed", "Fact": "indexed" }""", "when.Fact", "unknown property \"Fact\"")]
    [InlineData("""{ "fact": "indexed", "fact": "price-is-free" }""", "when.fact", "property \"fact\" appears more than once")]
    [InlineData("""{ "contains": [ "x" ] }""", "when", "\"contains\" needs a \"field\"")]
    [InlineData("""{ "field": "series.name", "contains": [ "x" ] }""", "when", "field conditions come in the next change")]
    public void A_mistake_is_reported_with_its_path(string json, string path, string message)
    {
        var (condition, errors) = Try(json);

        Assert.Null(condition);
        Assert.Equal([(path, message)], errors);
    }

    [Theory]
    [InlineData("all", 100, true)]
    [InlineData("all", 101, false)]
    [InlineData("any", 100, true)]
    [InlineData("any", 101, false)]
    public void All_and_any_take_at_most_100_items(string shape, int count, bool allowed)
    {
        var (condition, errors) = Try($$"""{ "{{shape}}": [ {{string.Join(", ", Enumerable.Repeat(Fact, count))}} ] }""");

        Assert.Equal(allowed, condition is not null);
        Assert.Equal(allowed ? [] : [($"when.{shape}", $"must list 1 to 100 conditions, not {count}")], errors);
    }

    [Fact]
    public void Depth_16_is_allowed_and_17_is_not()
    {
        static string Nested(int depth) => string.Concat(Enumerable.Repeat("""{ "not": """, depth - 1)) + Fact + new string('}', depth - 1);

        Assert.Empty(Try(Nested(16)).Errors);
        Assert.Equal([("when" + string.Concat(Enumerable.Repeat(".not", 16)), "conditions can be nested at most 16 deep")], Try(Nested(17)).Errors);
    }

    [Fact]
    public void Depth_counts_through_all_and_any()
    {
        static string Nested(int lists) => string.Concat(Enumerable.Range(0, lists).Select(i => i % 2 == 0 ? """{ "all": [ """ : """{ "any": [ """)) + Fact + string.Concat(Enumerable.Repeat(" ] }", lists));

        Assert.Empty(Try(Nested(15)).Errors);
        var (path, message) = Assert.Single(Try(Nested(16)).Errors);
        Assert.Equal("when" + string.Concat(Enumerable.Range(0, 16).Select(i => i % 2 == 0 ? ".all[0]" : ".any[0]")), path);
        Assert.Equal("conditions can be nested at most 16 deep", message);
    }

    [Fact]
    public void Several_mistakes_in_one_tree_are_all_reported()
    {
        var (condition, errors) = Try("""
            { "all": [
                { "fact": "nope" },
                { "all": [ ] },
                { "fact": "indexed", "why": 1 },
                { "any": [ { "format": [ "single-issue", "comic" ] }, { "not": { "language": [ "EN", "fr", "x" ] } } ] },
                { "not": { } }
            ] }
            """);

        Assert.Null(condition);
        Assert.Equal(
            [
                "when.all[0].fact",
                "when.all[1].all",
                "when.all[2].why",
                "when.all[3].any[0].format[1]",
                "when.all[3].any[1].not.language[0]",
                "when.all[3].any[1].not.language[2]",
                "when.all[4].not",
            ],
            errors.Select(e => e.Path));
    }

    [Fact]
    public void Long_values_in_messages_and_paths_are_cut_to_80_characters()
    {
        string name = new('p', 100);
        string cut = new string('p', 80) + "\u2026";

        var (condition, errors) = Try($$"""{ "fact": "indexed", "{{name}}": 1 }""");

        Assert.Null(condition);
        Assert.Equal([($"when.{cut}", $"unknown property \"{cut}\"")], errors);
    }

    private static (Condition? Condition, List<(string Path, string Message)> Errors) Try(string json)
    {
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
        var errors = new List<(string Path, string Message)>();
        return (ConditionParser.Parse(document.RootElement, "when", errors), errors);
    }
}
