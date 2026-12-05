using PullList.Core;

namespace PullList.Import;

/// <summary>What a label is about: the content of an item, or the imprint it came out under.</summary>
public enum LabelKind
{
    Content,
    Imprint,
}

/// <summary>A label a rules file defines, such as "promo" or "vertigo".</summary>
public sealed record LabelDefinition(LabelId Id, string Name, LabelKind Kind);

/// <summary>A rule that applies <paramref name="Label"/> to items that match <paramref name="When"/> and not <paramref name="Unless"/>.</summary>
public sealed record LabelRule(string Id, LabelId Label, string Description, Condition When, Condition? Unless);

/// <summary>A label rules file that loaded without mistakes.</summary>
/// <param name="Labels">The labels it defines.</param>
/// <param name="Rules">Its rules.</param>
/// <param name="Disabled">Rule ids it turns off; stored only, until user files arrive (#126).</param>
public sealed record LabelRulesFile(IReadOnlyList<LabelDefinition> Labels, IReadOnlyList<LabelRule> Rules, IReadOnlyList<string> Disabled)
{
    public IReadOnlyList<LabelDefinition> Labels { get; } = [.. Labels];

    public IReadOnlyList<LabelRule> Rules { get; } = [.. Rules];

    public IReadOnlyList<string> Disabled { get; } = [.. Disabled];
}

/// <summary>One mistake in a label rules file: where it came from, its JSON path and what's wrong.</summary>
public sealed record LabelRulesError(string Origin, string Path, string Message);
