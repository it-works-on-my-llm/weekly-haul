using Microsoft.Data.Sqlite;
using PullList.Core;

namespace PullList.Import;

/// <summary>
/// Reads one value from a GCD dump row by its SQLite storage class, since the
/// dump is hostile input. NULL is unknown and not counted. A value of the wrong
/// class (text in an id, a blob anywhere, a real where a whole number belongs)
/// is read as unknown and counted in the <see cref="GcdReadReport"/> under its
/// column, such as <c>gcd_issue.page_count</c>. Long text is cut and counted.
/// </summary>
internal static class GcdValues
{
    /// <summary>The longest notes kept, in characters; longer notes are cut.</summary>
    public const int MaxNotes = 4_000;

    /// <summary>The longest other text kept, in characters; longer text is cut.</summary>
    public const int MaxText = 500;

    // Null is unknown, not bad; any other storage class than the expected one is counted.
    private static bool Is(SqliteDataReader r, int ordinal, Type expected, string column, GcdReadReport report)
    {
        if (r.IsDBNull(ordinal))
        {
            return false;
        }

        if (r.GetFieldType(ordinal) == expected)
        {
            return true;
        }

        report.AddBadValue(column);
        return false;
    }

    internal static long? Integer(SqliteDataReader r, int ordinal, string column, GcdReadReport report)
    {
        return Is(r, ordinal, typeof(long), column, report) ? r.GetInt64(ordinal) : null;
    }

    internal static string? Text(SqliteDataReader r, int ordinal, string column, int max, GcdReadReport report)
    {
        if (!Is(r, ordinal, typeof(string), column, report))
        {
            return null;
        }

        string text = r.GetString(ordinal);
        if (text.Length <= max)
        {
            return text;
        }

        report.AddCut(column);

        // Shorten adds an ellipsis, so cut one character earlier to stay within max.
        return LabelText.Shorten(text, max - 1);
    }

    // A decimal column holds whole numbers as integers and the rest as reals.
    internal static decimal? Number(SqliteDataReader r, int ordinal, string column, GcdReadReport report)
    {
        if (r.IsDBNull(ordinal))
        {
            return null;
        }

        Type type = r.GetFieldType(ordinal);
        if (type == typeof(long))
        {
            return r.GetInt64(ordinal);
        }

        if (type == typeof(double) && r.GetDouble(ordinal) is var real && double.IsFinite(real) && Math.Abs(real) < 1e15)
        {
            return (decimal)real;
        }

        report.AddBadValue(column);
        return null;
    }

    internal static LanguageCode? Language(SqliteDataReader r, int ordinal, string column, GcdReadReport report)
    {
        if (!Is(r, ordinal, typeof(string), column, report))
        {
            return null;
        }

        try
        {
            return new LanguageCode(r.GetString(ordinal));
        }
        catch (ArgumentException)
        {
            report.AddBadValue(column);
            return null;
        }
    }
}
