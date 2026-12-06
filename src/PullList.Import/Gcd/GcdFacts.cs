using System.Text.RegularExpressions;

namespace PullList.Import;

/// <summary>The label facts that come from an issue's own fields in a GCD dump.</summary>
internal static partial class GcdFacts
{
    /// <summary>
    /// The facts true for an issue with these values, in <see cref="Fact"/> order;
    /// empty when none.
    /// </summary>
    public static IReadOnlyList<Fact> ForIssue(long? isIndexed, string? price)
    {
        bool indexed = Indexed(isIndexed);
        bool free = PriceIsFree(price);
        bool empty = PriceIsEmpty(price);
        if (!indexed && !free && !empty)
        {
            return [];
        }

        var facts = new List<Fact>(3);
        if (indexed)
        {
            facts.Add(Fact.Indexed);
        }

        if (free)
        {
            facts.Add(Fact.PriceIsFree);
        }

        if (empty)
        {
            facts.Add(Fact.PriceIsEmpty);
        }

        return facts.AsReadOnly();
    }

    /// <summary>True only when GCD marks the issue fully indexed.</summary>
    public static bool Indexed(long? isIndexed)
    {
        // GCD's is_indexed values: 0 skeleton, 1 some data, 2 partial,
        // 3 ten percent, 10 full. Only "full" counts as indexed.
        return isIndexed == 10;
    }

    /// <summary>No price recorded: null, or blank after trimming. "[none]" is a recorded price.</summary>
    public static bool PriceIsEmpty(string? price)
    {
        return string.IsNullOrWhiteSpace(price);
    }

    /// <summary>
    /// The price says the issue is free: it contains "0.00 free" (in any case or
    /// spacing), or one of its ";"-separated parts, with brackets, parentheses and
    /// spaces trimmed from its ends, is just "free", or it holds at least one amount
    /// and every amount is zero.
    /// </summary>
    public static bool PriceIsFree(string? price)
    {
        if (price is null)
        {
            return false;
        }

        string text = LabelText.Normalize(price);
        if (text.Contains("0.00 free", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (string part in text.Split(';'))
        {
            if (part.Trim(PartEnds) == "free")
            {
                return true;
            }
        }

        bool any = false;
        foreach (ValueMatch amount in Amount().EnumerateMatches(text))
        {
            any = true;
            foreach (char c in text.AsSpan(amount.Index, amount.Length))
            {
                if (c is >= '1' and <= '9')
                {
                    return false;
                }
            }
        }

        return any;
    }

    private static readonly char[] PartEnds = ['[', ']', '(', ')', ' '];

    // An amount such as 0.00, 0.12, 19.95 or 2, not part of a longer number.
    // The text is a stored value already cut to GcdValues.MaxText characters.
    [GeneratedRegex(@"(?<![0-9.])[0-9]+(?:\.[0-9]+)?(?![0-9.])", RegexOptions.CultureInvariant)]
    private static partial Regex Amount();
}
