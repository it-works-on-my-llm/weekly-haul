using System.Text;

namespace PullList.Import;

/// <summary>Text helpers shared by the label rules loader and the matcher.</summary>
public static class LabelText
{
    /// <summary>The longest value quoted in an error message before it is cut.</summary>
    public const int MaxQuoted = 80;

    /// <summary>
    /// The form text is compared in: curly quotes and apostrophes made straight,
    /// runs of whitespace made one space, trimmed and lowercase (invariant).
    /// </summary>
    public static string Normalize(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var result = new StringBuilder(text.Length);
        bool space = false;
        foreach (char c in text)
        {
            if (char.IsWhiteSpace(c))
            {
                space = result.Length > 0;
                continue;
            }

            if (space)
            {
                result.Append(' ');
                space = false;
            }

            result.Append(c switch
            {
                '\u2018' or '\u2019' or '\u201A' or '\u201B' => '\'',
                '\u201C' or '\u201D' or '\u201E' or '\u201F' => '"',
                _ => char.ToLowerInvariant(c),
            });
        }

        return result.ToString();
    }

    /// <summary>
    /// <paramref name="value"/> cut to its first <paramref name="length"/> characters
    /// (80 unless given) and an ellipsis (U+2026) when it is longer. A cut never
    /// splits a surrogate pair: it moves one character earlier instead.
    /// </summary>
    public static string Shorten(string value, int length = MaxQuoted)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentOutOfRangeException.ThrowIfLessThan(length, 1);
        if (value.Length <= length)
        {
            return value;
        }

        int cut = char.IsHighSurrogate(value[length - 1]) ? length - 1 : length;
        return string.Concat(value.AsSpan(0, cut), "\u2026");
    }
}
