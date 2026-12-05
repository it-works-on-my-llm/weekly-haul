using System.Text;

namespace PullList.Import.Tests;

public sealed class LabelRulesTests
{
    private const string Origin = "test.json";
    private const string SlugRule = "use 1 to 64 lowercase letters, digits and single hyphens, starting with a letter and not ending with a hyphen";

    private const string Valid = """
        {
          // Comments are allowed.
          "format": 1,
          "labels": [ ],
          "rules": [ ],
          /* stored only for now */
          "disable": [ "old-rule", "older-rule" ]
        }
        """;

    [Fact]
    public void A_file_with_only_the_format_loads_empty()
    {
        var (file, errors) = LabelRules.Load(Origin, Stream("""{ "format": 1 }"""));

        Assert.Empty(errors);
        Assert.NotNull(file);
        Assert.Empty(file.Labels);
        Assert.Empty(file.Rules);
        Assert.Empty(file.Disabled);
    }

    [Fact]
    public void A_file_with_comments_empty_lists_and_disabled_ids_loads()
    {
        var (file, errors) = LabelRules.Load(Origin, Stream(Valid));

        Assert.Empty(errors);
        Assert.NotNull(file);
        Assert.Empty(file.Labels);
        Assert.Empty(file.Rules);
        Assert.Equal(["old-rule", "older-rule"], file.Disabled);
    }

    [Theory]
    [InlineData("\"format\": 1,", "\"format\": 2,", "format", "format 2 isn't supported; this version of Weekly Haul reads format 1")]
    [InlineData("\"format\": 1,", "\"format\": \"1\",", "format", "format \"1\" isn't supported; this version of Weekly Haul reads format 1")]
    [InlineData("\"format\": 1,", "\"format\": 1.0,", "format", "format 1.0 isn't supported; this version of Weekly Haul reads format 1")]
    [InlineData("\"format\": 1,", "", "$", "format is missing")]
    [InlineData("\"format\": 1,", "\"format\": 1, \"version\": 1,", "version", "unknown property \"version\"")]
    [InlineData("\"format\": 1,", "\"format\": 1, \"Labels\": [ ],", "Labels", "unknown property \"Labels\"")]
    [InlineData("\"format\": 1,", "\"format\": 1, \"format\": 1,", "format", "property \"format\" appears more than once")]
    [InlineData("\"labels\": [ ],", "\"labels\": { },", "labels", "must be a list of labels")]
    [InlineData("\"rules\": [ ],", "\"rules\": \"none\",", "rules", "must be a list of rules")]
    [InlineData("\"labels\": [ ],", "\"labels\": [ { \"id\": \"promo\" } ],", "labels", "labels come in the next change")]
    [InlineData("\"rules\": [ ],", "\"rules\": [ 1 ],", "rules", "rules come in the next change")]
    [InlineData("[ \"old-rule\", \"older-rule\" ]", "\"old-rule\"", "disable", "must be a list of rule ids")]
    [InlineData("[ \"old-rule\", \"older-rule\" ]", "[ \"old-rule\", \"Older Rule\" ]", "disable[1]", "\"Older Rule\" isn't a valid rule id: " + SlugRule)]
    [InlineData("[ \"old-rule\", \"older-rule\" ]", "[ \"old-rule\", 7 ]", "disable[1]", "7 isn't a valid rule id: " + SlugRule)]
    [InlineData("[ \"old-rule\", \"older-rule\" ]", "[ \"old-rule\", \"old-rule\" ]", "disable[1]", "rule id \"old-rule\" is already listed at disable[0]")]
    public void A_mistake_is_reported_with_its_path(string old, string replacement, string path, string message)
    {
        var (file, errors) = LabelRules.Load(Origin, Stream(Change(Valid, old, replacement)));

        Assert.Null(file);
        Assert.Equal([new LabelRulesError(Origin, path, message)], errors);
    }

    [Theory]
    [InlineData("[ ]")]
    [InlineData("null")]
    [InlineData("\"rules\"")]
    public void A_file_that_isnt_an_object_is_refused(string json)
    {
        var (file, errors) = LabelRules.Load(Origin, Stream(json));

        Assert.Null(file);
        Assert.Equal([new LabelRulesError(Origin, "$", "the file doesn't hold a rules object")], errors);
    }

    [Theory]
    [InlineData(10_000, true)]
    [InlineData(10_001, false)]
    public void A_file_may_disable_at_most_10000_rules(int count, bool allowed)
    {
        string ids = string.Join(", ", Enumerable.Range(0, count).Select(i => $"\"r{i}\""));

        var (file, errors) = LabelRules.Load(Origin, Stream($$"""{ "format": 1, "disable": [ {{ids}} ] }"""));

        Assert.Equal(allowed ? [] : [new LabelRulesError(Origin, "disable", $"must list at most 10000 rule ids, not {count}")], errors);
        Assert.Equal(allowed ? count : 0, file?.Disabled.Count ?? 0);
    }

    [Fact]
    public void A_syntax_error_gives_its_line()
    {
        string json = Change(Valid, "\"older-rule\" ]", "\"older-rule\", ]");

        var (file, errors) = LabelRules.Load(Origin, Stream(json));

        Assert.Null(file);
        Assert.Equal([new LabelRulesError(Origin, "$", "JSON syntax error on line 7")], errors); // the "disable" line of Valid
    }

    [Fact]
    public void Nesting_past_the_readers_depth_limit_is_a_syntax_error()
    {
        string json = $"{{ \"format\": 1,\n  \"disable\": {new string('[', 70)}{new string(']', 70)} }}";

        Assert.Equal([new LabelRulesError(Origin, "$", "JSON syntax error on line 2")], LabelRules.Load(Origin, Stream(json)).Errors);
    }

    [Fact]
    public void A_file_over_4_MiB_is_refused_before_parsing()
    {
        // Not JSON at all, so only the size check can explain the message.
        var (file, errors) = LabelRules.Load(Origin, new MemoryStream(new byte[LabelRules.MaxBytes + 1]));

        Assert.Null(file);
        Assert.Equal([new LabelRulesError(Origin, "$", "the file is over 4 MiB, so it wasn't read")], errors);
    }

    [Fact]
    public void A_file_of_exactly_4_MiB_is_read()
    {
        string json = """{ "format": 1 }""";
        string padded = json + new string(' ', LabelRules.MaxBytes - json.Length);

        var (file, errors) = LabelRules.Load(Origin, Stream(padded));

        Assert.Empty(errors);
        Assert.NotNull(file);
    }

    [Fact]
    public void Several_top_level_mistakes_are_all_reported_in_order()
    {
        string json = Change(Valid, "\"format\": 1,", "\"format\": 3, \"extra\": true,");
        json = Change(json, "\"labels\": [ ],", "\"labels\": [ { } ],");
        json = Change(json, "\"rules\": [ ],", "\"rules\": { },");
        json = Change(json, "\"older-rule\" ]", "\"older-rule\", \"old-rule\", \"x_y\" ]");

        var (file, errors) = LabelRules.Load(Origin, Stream(json));

        Assert.Null(file);
        Assert.All(errors, e => Assert.Equal(Origin, e.Origin));
        Assert.Equal(["extra", "format", "labels", "rules", "disable[2]", "disable[3]"], errors.Select(e => e.Path));
    }

    [Fact]
    public void Long_values_are_cut_to_80_characters()
    {
        string name = new('z', 100);
        string cut = new string('z', 80) + "\u2026";

        var (_, errors) = LabelRules.Load(Origin, Stream(Change(Valid, "\"format\": 1,", $"\"format\": 1, \"{name}\": 0,")));

        Assert.Equal([new LabelRulesError(Origin, cut, $"unknown property \"{cut}\"")], errors);
    }

    private static string Change(string json, string old, string replacement)
    {
        int at = json.IndexOf(old, StringComparison.Ordinal);
        Assert.True(at >= 0 && json.IndexOf(old, at + 1, StringComparison.Ordinal) < 0, $"\"{old}\" must appear exactly once.");
        return string.Concat(json.AsSpan(0, at), replacement, json.AsSpan(at + old.Length));
    }

    private static MemoryStream Stream(string json)
    {
        return new MemoryStream(Encoding.UTF8.GetBytes(json));
    }
}
