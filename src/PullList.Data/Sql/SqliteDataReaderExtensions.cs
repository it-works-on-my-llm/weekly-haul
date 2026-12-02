using System.Globalization;
using Microsoft.Data.Sqlite;

namespace PullList.Data;

/// <summary>
/// Typed column reads for hand-written row mappers.
/// </summary>
/// <remarks>
/// Dates are stored as "yyyy-MM-dd" text (see <see cref="SqlBuilder"/>), and
/// are read back in exactly that form, whatever the user's culture.
/// </remarks>
public static class SqliteDataReaderExtensions
{
    private const string DateFormat = "yyyy-MM-dd";

    /// <summary>Reads a "yyyy-MM-dd" date.</summary>
    /// <exception cref="FormatException">The text isn't exactly "yyyy-MM-dd".</exception>
    public static DateOnly GetDateOnly(this SqliteDataReader reader, int ordinal)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return DateOnly.ParseExact(reader.GetString(ordinal), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None);
    }

    /// <summary>Reads a "yyyy-MM-dd" date, or null.</summary>
    /// <exception cref="FormatException">The text isn't exactly "yyyy-MM-dd".</exception>
    public static DateOnly? GetNullableDateOnly(this SqliteDataReader reader, int ordinal)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return reader.IsDBNull(ordinal) ? null : reader.GetDateOnly(ordinal);
    }

    /// <summary>Reads text, or null.</summary>
    public static string? GetNullableString(this SqliteDataReader reader, int ordinal)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
    }

    /// <summary>Reads an integer, or null.</summary>
    public static long? GetNullableInt64(this SqliteDataReader reader, int ordinal)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return reader.IsDBNull(ordinal) ? null : reader.GetInt64(ordinal);
    }
}
