using System.Diagnostics;
using System.Text;
using PullList.Core;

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

    private const string Full = """
        {
          "format": 1,
          "labels": [
            { "id": "promo", "name": " Promo or giveaway ", "kind": "content" },
            { "id": "vertigo", "name": "Vertigo", "kind": "imprint" },
            { "id": "catalog", "name": "Catalog", "kind": "content" }
          ],
          "rules": [
            {
              "id": "promo-fcbd",
              "label": "promo",
              "description": "Free Comic Book Day edition",
              "when": { "field": "series.name", "contains": [ "Free Comic Book Day" ] },
              "unless": { "fact": "has-comic-story" }
            },
            { "id": "vertigo-brand", "label": "vertigo", "description": "Vertigo brand", "when": { "field": "brand.id", "in": [ 7 ] } },
            { "id": "promo-magazine", "label": "promo", "description": "Promotional magazine", "when": { "format": [ "magazine" ] } }
          ]
        }
        """;

    [Fact]
    public void A_full_file_loads_labels_and_rules()
    {
        var (file, errors) = LabelRules.Load(Origin, Stream(Full));

        Assert.Empty(errors);
        Assert.NotNull(file);
        Assert.Equal(
            [
                new LabelDefinition(new LabelId("promo"), "Promo or giveaway", LabelKind.Content),
                new LabelDefinition(new LabelId("vertigo"), "Vertigo", LabelKind.Imprint),
                new LabelDefinition(new LabelId("catalog"), "Catalog", LabelKind.Content),
            ],
            file.Labels);
        Assert.Equal(3, file.Rules.Count);
        var (fcbd, brand, magazine) = (file.Rules[0], file.Rules[1], file.Rules[2]);
        Assert.Equal(("promo-fcbd", new LabelId("promo"), "Free Comic Book Day edition"), (fcbd.Id, fcbd.Label, fcbd.Description));
        Assert.Equal("SeriesName Contains(\"free comic book day\")", ConditionTree.Show(fcbd.When));
        Assert.Equal("fact(HasComicStory)", ConditionTree.Show(fcbd.Unless!));
        Assert.Equal(("vertigo-brand", new LabelId("vertigo"), "Vertigo brand"), (brand.Id, brand.Label, brand.Description));
        Assert.Equal("BrandId in(7)", ConditionTree.Show(brand.When));
        Assert.Null(brand.Unless);
        Assert.Equal(("promo-magazine", new LabelId("promo"), "Promotional magazine"), (magazine.Id, magazine.Label, magazine.Description));
        Assert.Equal("format(Magazine)", ConditionTree.Show(magazine.When));
        Assert.Empty(file.Disabled);
    }

    [Fact]
    public void A_rule_can_use_a_label_listed_after_the_rules()
    {
        string json = """{ "format": 1, "rules": [ { "id": "r", "label": "promo", "description": "R", "when": { "fact": "indexed" } } ], "labels": [ { "id": "promo", "name": "Promo", "kind": "content" } ] }""";

        var (file, errors) = LabelRules.Load(Origin, Stream(json));

        Assert.Empty(errors);
        Assert.Equal(new LabelId("promo"), Assert.Single(file!.Rules).Label);
    }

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
    [InlineData("\"kind\": \"imprint\" }", "\"kind\": \"imprint\", \"color\": \"red\" }", "labels[1].color", "unknown property \"color\"")]
    [InlineData("\"name\": \"Vertigo\",", "\"name\": \"Vertigo\", \"name\": \"Vertigo\",", "labels[1].name", "property \"name\" appears more than once")]
    [InlineData("{ \"id\": \"catalog\", \"name\": \"Catalog\", \"kind\": \"content\" }", "\"catalog\"", "labels[2]", "a label must be an object")]
    [InlineData("\"id\": \"catalog\",", "\"id\": \"-catalog\",", "labels[2].id", "id \"-catalog\" isn't valid: " + SlugRule)]
    [InlineData("\"id\": \"catalog\",", "\"id\": 3,", "labels[2].id", "id 3 isn't valid: " + SlugRule)]
    [InlineData("\"id\": \"catalog\", ", "", "labels[2]", "id is missing")]
    [InlineData("\"name\": \"Catalog\", ", "", "labels[2]", "name is missing")]
    [InlineData("\"Catalog\", \"kind\": \"content\" }", "\"Catalog\" }", "labels[2]", "kind is missing")]
    [InlineData("\"id\": \"catalog\",", "\"id\": \"promo\",", "labels[2].id", "label id \"promo\" is already defined at labels[0]")]
    [InlineData("\"name\": \"Catalog\",", "\"name\": \"  \",", "labels[2].name", "name must be text of 1 to 100 characters, not counting spaces at the ends")]
    [InlineData("\"Catalog\", \"kind\": \"content\" }", "\"Catalog\", \"kind\": \"genre\" }", "labels[2].kind", "kind \"genre\" isn't one of: content, imprint")]
    [InlineData("{ \"id\": \"promo-magazine\", \"label\": \"promo\", \"description\": \"Promotional magazine\", \"when\": { \"format\": [ \"magazine\" ] } }", "[ ]", "rules[2]", "a rule must be an object")]
    [InlineData("\"description\": \"Vertigo brand\",", "\"description\": \"Vertigo brand\", \"priority\": 1,", "rules[1].priority", "unknown property \"priority\"")]
    [InlineData("\"description\": \"Vertigo brand\",", "\"description\": \"Vertigo brand\", \"description\": \"Again\",", "rules[1].description", "property \"description\" appears more than once")]
    [InlineData("\"id\": \"vertigo-brand\", ", "", "rules[1]", "id is missing")]
    [InlineData("\"id\": \"vertigo-brand\",", "\"id\": \"vertigo_brand\",", "rules[1].id", "id \"vertigo_brand\" isn't valid: " + SlugRule)]
    [InlineData("\"id\": \"vertigo-brand\",", "\"id\": \"promo-fcbd\",", "rules[1].id", "rule id \"promo-fcbd\" is already defined at rules[0]")]
    [InlineData("\"label\": \"vertigo\",", "\"label\": \"wildstorm\",", "rules[1].label", "rule uses label \"wildstorm\", which this file doesn't define")]
    [InlineData("\"label\": \"vertigo\", ", "", "rules[1]", "label is missing")]
    [InlineData("\"description\": \"Vertigo brand\", ", "", "rules[1]", "description is missing")]
    [InlineData("\"description\": \"Vertigo brand\",", "\"description\": \" \",", "rules[1].description", "description must be text of 1 to 200 characters, not counting spaces at the ends")]
    [InlineData(", \"when\": { \"field\": \"brand.id\", \"in\": [ 7 ] }", "", "rules[1]", "when is missing")]
    [InlineData("\"in\": [ 7 ]", "\"in\": [ 0 ]", "rules[1].when.in[0]", "0 isn't an id: use a whole number from 1 to 9223372036854775807")]
    [InlineData("\"unless\": { \"fact\": \"has-comic-story\" }", "\"unless\": { \"not\": { \"fact\": \"has-story\" } }", "rules[0].unless.not.fact", "unknown fact \"has-story\"; use one of: all-comic-stories-reprinted, has-comic-story, indexed, only-non-story-content, price-is-empty, price-is-free")]
    public void A_label_or_rule_mistake_is_reported_with_its_path(string old, string replacement, string path, string message)
    {
        var (file, errors) = LabelRules.Load(Origin, Stream(Change(Full, old, replacement)));

        Assert.Null(file);
        Assert.Equal([new LabelRulesError(Origin, path, message)], errors);
    }

    [Theory]
    [InlineData(100, "\"name\": \"Catalog\",", "")]
    [InlineData(101, "\"name\": \"Catalog\",", "labels[2].name")]
    [InlineData(200, "\"description\": \"Vertigo brand\",", "")]
    [InlineData(201, "\"description\": \"Vertigo brand\",", "rules[1].description")]
    public void Names_and_descriptions_have_a_length_limit(int length, string old, string path)
    {
        string property = old[1..old.IndexOf('"', 1)];
        var (file, errors) = LabelRules.Load(Origin, Stream(Change(Full, old, $"\"{property}\": \"  {new string('x', length)}  \",")));

        Assert.Equal(path.Length == 0 ? [] : [path], errors.Select(e => e.Path));
        Assert.Equal(path.Length == 0, file is not null);
    }

    [Theory]
    [InlineData(500, true)]
    [InlineData(501, false)]
    public void A_file_may_define_at_most_500_labels(int count, bool allowed)
    {
        string labels = string.Join(", ", Enumerable.Range(0, count).Select(i => $$"""{ "id": "l{{i}}", "name": "L", "kind": "content" }"""));

        var (file, errors) = LabelRules.Load(Origin, Stream($$"""{ "format": 1, "labels": [ {{labels}} ] }"""));

        Assert.Equal(allowed ? [] : [new LabelRulesError(Origin, "labels", $"must list at most 500 labels, not {count}")], errors);
        Assert.Equal(allowed ? count : 0, file?.Labels.Count ?? 0);
    }

    [Theory]
    [InlineData(10_000, true)]
    [InlineData(10_001, false)]
    public void A_file_may_hold_at_most_10000_rules(int count, bool allowed)
    {
        string rules = string.Join(", ", Enumerable.Range(0, count).Select(i => $$"""{ "id": "r{{i}}", "label": "x", "description": "R", "when": { "fact": "indexed" } }"""));
        string json = $$"""{ "format": 1, "labels": [ { "id": "x", "name": "X", "kind": "content" } ], "rules": [ {{rules}} ] }""";
        var clock = Stopwatch.StartNew();

        var (file, errors) = LabelRules.Load(Origin, Stream(json));

        Assert.Equal(allowed ? [] : [new LabelRulesError(Origin, "rules", $"must list at most 10000 rules, not {count}")], errors);
        Assert.Equal(allowed ? count : 0, file?.Rules.Count ?? 0);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(1), $"Took {clock.Elapsed}.");
    }

    [Fact]
    public void Several_mistakes_across_labels_rules_and_conditions_are_all_reported_in_order()
    {
        string json = Change(Full, "\"id\": \"catalog\",", "\"id\": \"promo\",");
        json = Change(json, "\"kind\": \"imprint\" }", "\"kind\": \"tag\" }");
        json = Change(json, "\"label\": \"vertigo\",", "\"label\": \"zuda\",");
        json = Change(json, "\"contains\": [ \"Free Comic Book Day\" ]", "\"contains\": [ \" \" ]");
        json = Change(json, "\"has-comic-story\"", "\"has-story\"");
        json = Change(json, "\"in\": [ 7 ]", "\"in\": [ 7, true ]");
        json = Change(json, "\"id\": \"promo-magazine\",", "\"id\": \"promo-fcbd\",");

        var (file, errors) = LabelRules.Load(Origin, Stream(json));

        Assert.Null(file);
        Assert.Equal(
            ["labels[1].kind", "labels[2].id", "rules[0].when.contains[0]", "rules[0].unless.fact", "rules[1].label", "rules[1].when.in[1]", "rules[2].id"],
            errors.Select(e => e.Path));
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
        Assert.Equal(["extra", "format", "labels[0]", "labels[0]", "labels[0]", "rules", "disable[2]", "disable[3]"], errors.Select(e => e.Path));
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
