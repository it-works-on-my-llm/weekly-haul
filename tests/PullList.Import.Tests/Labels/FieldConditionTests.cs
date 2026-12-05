using System.Text.Json;
using System.Text.RegularExpressions;

namespace PullList.Import.Tests;

public sealed class FieldConditionTests
{
    private const string TextFields = "brand.name, issue.notes, issue.number, issue.price, issue.title, issue.variant-name, series.format, series.name, series.notes, series.publishing-format";
    private const string IdFields = "brand-group.id, brand.id, indicia-publisher.id, issue.id, publisher.id, series.id";
    private const string IdRule = " isn't an id: use a whole number from 1 to 9223372036854775807";
    private const string NeedsBacktracking = "pattern can't be used: it needs backtracking (backreferences, lookarounds, atomic groups and similar)";

    [Theory]
    [InlineData("""{ "field": "series.name", "equals": [ "  The   FLASH ", "Flash" ] }""", "SeriesName Equal(\"the flash\", \"flash\")")]
    [InlineData("""{ "field": "issue.title", "contains": [ "Don\u2019t Panic" ] }""", "IssueTitle Contains(\"don't panic\")")]
    [InlineData("""{ "field": "issue.number", "startsWith": [ "Ashcan" ] }""", "IssueNumber StartsWith(\"ashcan\")")]
    [InlineData("""{ "field": "publisher.id", "in": [ 78, 54, 3, 54 ] }""", "PublisherId in(78, 54, 3, 54)")]
    [InlineData("""{ "field": "brand.name", "matches": "^ash ?can$" }""", "BrandName matches /^ash ?can$/ IgnoreCase, CultureInvariant, NonBacktracking")]
    public void Each_operator_parses(string json, string expected)
    {
        Assert.Equal(expected, ConditionTree.Show(Parse(json)));
    }

    [Fact]
    public void A_pattern_is_compiled_with_exactly_the_linear_options()
    {
        var text = Assert.IsType<TextCondition>(Parse("""{ "field": "issue.title", "matches": "ash ?can" }"""));

        Assert.Equal(RegexOptions.NonBacktracking | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, text.Pattern!.Options);
        Assert.Matches(text.Pattern, "SPECIAL ASHCAN EDITION");
    }

    [Theory]
    [InlineData(@"(a)\\1", NeedsBacktracking)]
    [InlineData("(?=a)b", NeedsBacktracking)]
    [InlineData("(?<=a)b", NeedsBacktracking)]
    [InlineData("(?>a+)b", NeedsBacktracking)]
    [InlineData("(abc", "pattern can't be used: InsufficientClosingParentheses at character 4")]
    [InlineData("[z-a]", "pattern can't be used: ReversedCharacterRange at character 4")]
    public void A_pattern_that_cant_be_used_is_reported_without_throwing(string pattern, string message)
    {
        var (condition, errors) = Try($$"""{ "not": { "field": "issue.notes", "matches": "{{pattern}}" } }""");

        Assert.Null(condition);
        Assert.Equal([("when.not.matches", message)], errors);
    }

    [Theory]
    [InlineData("""{ "field": "series.title", "contains": [ "x" ] }""", "when.field", "unknown field \"series.title\"; text fields are: " + TextFields)]
    [InlineData("""{ "field": "imprint.id", "in": [ 1 ] }""", "when.field", "unknown field \"imprint.id\"; id fields are: " + IdFields)]
    [InlineData("""{ "field": "Series.Name", "equals": [ "x" ] }""", "when.field", "unknown field \"Series.Name\"; text fields are: " + TextFields)]
    [InlineData("""{ "field": "series.name", "in": [ 1 ] }""", "when.field", "\"in\" needs an id field such as series.id, not the text field \"series.name\"")]
    [InlineData("""{ "field": "series.id", "contains": [ "x" ] }""", "when.field", "\"contains\" needs a text field such as series.name, not the id field \"series.id\"")]
    [InlineData("""{ "field": "series.id", "matches": "x" }""", "when.field", "\"matches\" needs a text field such as series.name, not the id field \"series.id\"")]
    [InlineData("""{ "field": "series.name" }""", "when", "\"field\" needs one operator: equals, contains, startsWith, matches or in")]
    [InlineData("""{ "field": "series.name", "equals": [ "x" ], "matches": "y" }""", "when", "use one operator per condition, but this one has equals and matches")]
    [InlineData("""{ "field": [ "series.name" ], "equals": [ "x" ] }""", "when.field", "field must be a string that names a field")]
    [InlineData("""{ "field": "series.name", "contains": "x" }""", "when.contains", "must be a list of strings")]
    [InlineData("""{ "field": "series.name", "contains": [ ] }""", "when.contains", "must list 1 to 500 strings, not 0")]
    [InlineData("""{ "field": "series.name", "contains": [ "" ] }""", "when.contains[0]", "must be 1 to 500 characters, not 0")]
    [InlineData("""{ "field": "series.name", "contains": [ "x", " \t\u00A0" ] }""", "when.contains[1]", "must not be blank")]
    [InlineData("""{ "field": "series.name", "contains": [ 3 ] }""", "when.contains[0]", "must be a string")]
    [InlineData("""{ "field": "series.name", "matches": [ "x" ] }""", "when.matches", "must be one pattern in a string")]
    [InlineData("""{ "field": "series.name", "matches": "" }""", "when.matches", "the pattern must be 1 to 500 characters, not 0")]
    [InlineData("""{ "field": "series.id", "in": [ ] }""", "when.in", "must list 1 to 10000 ids, not 0")]
    [InlineData("""{ "field": "series.id", "in": 54 }""", "when.in", "must be a list of ids")]
    [InlineData("""{ "field": "series.id", "in": [ 0 ] }""", "when.in[0]", "0" + IdRule)]
    [InlineData("""{ "field": "series.id", "in": [ 5, -1 ] }""", "when.in[1]", "-1" + IdRule)]
    [InlineData("""{ "field": "series.id", "in": [ 1.5 ] }""", "when.in[0]", "1.5" + IdRule)]
    [InlineData("""{ "field": "series.id", "in": [ 1e2 ] }""", "when.in[0]", "1e2" + IdRule)]
    [InlineData("""{ "field": "series.id", "in": [ "54" ] }""", "when.in[0]", "\"54\"" + IdRule)]
    [InlineData("""{ "field": "series.id", "in": [ true ] }""", "when.in[0]", "true" + IdRule)]
    [InlineData("""{ "field": "series.id", "in": [ 9223372036854775808 ] }""", "when.in[0]", "9223372036854775808" + IdRule)]
    public void A_field_mistake_is_reported_with_its_path(string json, string path, string message)
    {
        var (condition, errors) = Try(json);

        Assert.Null(condition);
        Assert.Equal([(path, message)], errors);
    }

    [Theory]
    [InlineData("contains", 501, "must list 1 to 500 strings, not 501")]
    [InlineData("in", 10_001, "must list 1 to 10000 ids, not 10001")]
    public void An_over_long_list_is_reported(string op, int count, string message)
    {
        string json = op == "in"
            ? $$"""{ "field": "series.id", "in": [ {{string.Join(", ", Enumerable.Range(1, count))}} ] }"""
            : $$"""{ "field": "series.name", "contains": [ {{string.Join(", ", Enumerable.Repeat("\"x\"", count))}} ] }""";

        Assert.Equal([($"when.{op}", message)], Try(json).Errors);
    }

    [Theory]
    [InlineData("contains", "[ \"{0}\" ]", "when.contains[0]", "must be 1 to 500 characters, not 501")]
    [InlineData("matches", "\"{0}\"", "when.matches", "the pattern must be 1 to 500 characters, not 501")]
    public void An_over_long_string_or_pattern_is_reported(string op, string shape, string path, string message)
    {
        string value = string.Format(System.Globalization.CultureInfo.InvariantCulture, shape, new string('x', 501));

        Assert.Equal([(path, message)], Try($$"""{ "field": "series.name", "{{op}}": {{value}} }""").Errors);
    }

    [Fact]
    public void The_limits_themselves_are_allowed()
    {
        string strings = string.Join(", ", Enumerable.Repeat($"\"{new string('x', 500)}\"", 500));

        var condition = Parse($$"""
            { "all": [
                { "field": "series.name", "contains": [ {{strings}} ] },
                { "field": "series.name", "matches": "{{new string('x', 500)}}" },
                { "field": "series.id", "in": [ {{string.Join(", ", Enumerable.Range(1, 10_000))}} ] },
                { "field": "series.id", "in": [ 9223372036854775807 ] }
            ] }
            """);

        var all = Assert.IsType<AllOf>(condition);
        Assert.Equal(10_000, Assert.IsType<IdCondition>(all.Items[2]).Ids.Count);
        Assert.Equal([long.MaxValue], Assert.IsType<IdCondition>(all.Items[3]).Ids);
    }

    [Fact]
    public void Field_nodes_parse_inside_all_any_and_not()
    {
        var condition = Parse("""
            { "all": [
                { "any": [ { "field": "series.name", "contains": [ "Free Comic Book Day" ] }, { "field": "brand.id", "in": [ 7 ] } ] },
                { "not": { "field": "issue.title", "matches": "preview" } }
            ] }
            """);

        Assert.Equal(
            "all(any(SeriesName Contains(\"free comic book day\"), BrandId in(7)), not(IssueTitle matches /preview/ IgnoreCase, CultureInvariant, NonBacktracking))",
            ConditionTree.Show(condition));
    }

    [Fact]
    public void Several_field_mistakes_in_one_tree_are_all_reported()
    {
        var (condition, errors) = Try("""
            { "any": [
                { "field": "series.name", "contains": [ "ok", "", 7 ] },
                { "field": "series.name", "in": [ 1 ] },
                { "field": "issue.id", "in": [ 1, 0, "2" ] },
                { "not": { "field": "issue.title", "matches": "(a)\\1" } },
                { "field": "nope", "equals": [ "x" ], "contains": [ "y" ] }
            ] }
            """);

        Assert.Null(condition);
        Assert.Equal(
            [
                "when.any[0].contains[1]",
                "when.any[0].contains[2]",
                "when.any[1].field",
                "when.any[2].in[1]",
                "when.any[2].in[2]",
                "when.any[3].not.matches",
                "when.any[4]",
            ],
            errors.Select(e => e.Path));
    }

    private static Condition Parse(string json)
    {
        var (condition, errors) = Try(json);
        Assert.Empty(errors);
        return Assert.IsAssignableFrom<Condition>(condition);
    }

    private static (Condition? Condition, List<(string Path, string Message)> Errors) Try(string json)
    {
        using var document = JsonDocument.Parse(json);
        var errors = new List<(string Path, string Message)>();
        return (ConditionParser.Parse(document.RootElement, "when", errors), errors);
    }
}
