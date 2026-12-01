namespace PullList.Core;

/// <summary>
/// Identifies an imprint tag defined in the rules file, for example "vertigo".
/// </summary>
public readonly record struct ImprintId
{
    public ImprintId(string value)
    {
        Slug.Require(value, nameof(value));
        Value = value;
    }

    /// <summary>The imprint ID; null only for <c>default(ImprintId)</c>.</summary>
    public string Value { get; }

    public override string ToString()
    {
        return Value ?? string.Empty;
    }
}
