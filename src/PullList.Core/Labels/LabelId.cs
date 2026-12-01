namespace PullList.Core;

/// <summary>
/// Identifies a content label defined in the label rules file, for example "store-exclusive".
/// </summary>
public readonly record struct LabelId
{
    public LabelId(string value)
    {
        Slug.Require(value, nameof(value));
        Value = value;
    }

    /// <summary>The label ID; null only for <c>default(LabelId)</c>.</summary>
    public string Value { get; }

    public override string ToString()
    {
        return Value ?? string.Empty;
    }
}
