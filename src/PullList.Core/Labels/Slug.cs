using System.Diagnostics.CodeAnalysis;

namespace PullList.Core;

/// <summary>
/// Checks the short IDs used in the rules file, such as label, imprint and rule IDs.
/// </summary>
internal static class Slug
{
    public const int MaxLength = 64;

    private const string Rule =
        "It must be 1 to 64 characters of lowercase letters a-z, digits and single hyphens, "
        + "start with a letter and not end with a hyphen.";

    /// <summary>Whether <paramref name="value"/> is a valid ID, exactly as given.</summary>
    public static bool IsValid([NotNullWhen(true)] string? value)
    {
        if (value is null || value.Length is 0 or > MaxLength || value[0] is < 'a' or > 'z')
        {
            return false;
        }

        for (int i = 1; i < value.Length; i++)
        {
            char c = value[i];
            bool letterOrDigit = c is (>= 'a' and <= 'z') or (>= '0' and <= '9');
            if (!letterOrDigit && (c != '-' || value[i - 1] == '-'))
            {
                return false;
            }
        }

        return value[^1] != '-';
    }

    /// <summary>Throws unless <paramref name="value"/> is a valid ID; invalid input is never fixed up.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="value"/> is not a valid ID.</exception>
    public static void Require([NotNull] string? value, string paramName)
    {
        ArgumentNullException.ThrowIfNull(value, paramName);
        if (!IsValid(value))
        {
            throw new ArgumentException($"\"{value}\" is not a valid ID. {Rule}", paramName);
        }
    }
}
