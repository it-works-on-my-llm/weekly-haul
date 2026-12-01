namespace PullList.Core;

/// <summary>
/// A language code as GCD records it, such as "en" or "fr".
/// </summary>
/// <remarks>
/// Any language is allowed; shelf profiles decide which languages are shown.
/// </remarks>
public readonly record struct LanguageCode
{
    public LanguageCode(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        string code = value.Trim().ToLowerInvariant();
        if (code.Length is < 2 or > 3 || !code.All(c => c is >= 'a' and <= 'z'))
        {
            throw new ArgumentException(
                $"\"{value}\" is not a valid language code. It must be 2 or 3 letters a-z.",
                nameof(value));
        }

        Value = code;
    }

    /// <summary>The code in lowercase; null only for <c>default(LanguageCode)</c>.</summary>
    public string Value { get; }

    public override string ToString()
    {
        return Value ?? string.Empty;
    }
}
