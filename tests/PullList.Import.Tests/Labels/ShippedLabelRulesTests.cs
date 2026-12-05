using System.Globalization;
using PullList.Core;

namespace PullList.Import.Tests;

public sealed class ShippedLabelRulesTests
{
    private static readonly string[] ContentIds =
    [
        "promo", "catalog", "store-exclusive", "tie-in", "custom-comic", "reference", "reprint-edition", "duplicate-edition", "kids-magazine", "foreign-arm",
    ];

    private static readonly string[] ImprintIds =
    [
        "vertigo", "wildstorm", "cmx", "johnny-dc", "americas-best-comics", "elseworlds", "cliffhanger", "homage", "focus", "paradox", "tangent", "minx",
        "milestone", "zuda", "helix", "marvel-knights", "max", "icon", "ultimate", "tsunami", "m-tech", "epic", "malibu-ultraverse",
    ];

    [Fact]
    public void The_shipped_file_loads_its_33_labels_in_order_with_no_rules()
    {
        var file = LabelRules.LoadShipped();

        Assert.Equal([.. ContentIds, .. ImprintIds], file.Labels.Select(l => l.Id.Value));
        Assert.Equal([.. ContentIds.Select(_ => LabelKind.Content), .. ImprintIds.Select(_ => LabelKind.Imprint)], file.Labels.Select(l => l.Kind));
        Assert.Equal(new LabelDefinition(new LabelId("kids-magazine"), "Kids' magazine", LabelKind.Content), file.Labels[8]);
        Assert.Equal(new LabelDefinition(new LabelId("malibu-ultraverse"), "Malibu/Ultraverse", LabelKind.Imprint), file.Labels[32]);
        Assert.Empty(file.Rules);
        Assert.Empty(file.Disabled);
    }

    [Fact]
    public void The_self_check_step_reports_the_label_and_rule_counts()
    {
        using var output = new StringWriter();

        Assert.True(LabelRules.CheckShipped(output));
        Assert.Equal("ok: label rules (33 labels, 0 rules)" + Environment.NewLine, output.ToString());
    }

    [Fact]
    public void The_docs_name_every_field_operator_fact_and_format()
    {
        string doc = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "docs", "label-rules.md"));
        string[] names =
        [
            .. ConditionNames.TextFields.Keys,
            .. ConditionNames.ListOperators.Keys,
            .. ConditionNames.IdFields.Keys,
            .. ConditionNames.Facts.Keys,
            .. ConditionNames.Formats.Keys,
        ];

        Assert.All(names, name => Assert.Contains($"`{name}`", doc, StringComparison.Ordinal));
    }

    [Fact]
    public void The_docs_give_the_loader_limits()
    {
        string doc = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "docs", "label-rules.md"));
        FormattableString[] phrases =
        [
            $"at most {LabelRules.MaxBytes / (1024 * 1024)} MiB",
            $"At most {LabelRules.MaxLabels} labels, {LabelRules.MaxRules:N0} rules and {LabelRules.MaxDisabled:N0} `disable` entries",
            $"lists 1 to {ConditionParser.MaxItems} conditions",
            $"has 1 to {ConditionParser.MaxStrings} entries; a list of ids has 1 to {ConditionParser.MaxIds:N0}",
            $"is 1 to {ConditionParser.MaxStringLength} characters",
            $"nest at most {ConditionParser.MaxDepth} deep",
            $"cut to {LabelText.MaxQuoted} characters",
        ];

        Assert.All(phrases, phrase => Assert.Contains(phrase.ToString(CultureInfo.InvariantCulture), doc, StringComparison.Ordinal));
    }
}
