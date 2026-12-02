using System.Collections.ObjectModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace PullList.Data;

/// <summary>
/// Builds SQL from an interpolated string: <c>Sql.Of($"SELECT name FROM issue WHERE id = {id}")</c>.
/// </summary>
/// <remarks>
/// This exists so SQL can't be built from data by mistake: literal text is
/// kept as is, and every value in a hole becomes a parameter. Only the types
/// below are accepted; any other type, or a format string such as
/// <c>{x:N2}</c>, doesn't compile. Identifiers, such as a sort column, can't
/// be parameters: pick them from a fixed allow-list in code, never from a
/// hole or from user input.
/// </remarks>
public static class Sql
{
    /// <summary>Turns an interpolated string into SQL text and parameters.</summary>
    public static SqlStatement Of(SqlBuilder sql)
    {
        return sql.ToStatement();
    }
}

/// <summary>
/// The interpolated-string handler behind <see cref="Sql.Of"/>. Each hole adds
/// a parameter named $p0, $p1, ... and puts its name in the text.
/// </summary>
/// <remarks>
/// Values: null becomes <see cref="DBNull"/>, bool becomes 0 or 1, and
/// <see cref="DateOnly"/> becomes "yyyy-MM-dd" text in the invariant culture.
/// </remarks>
[InterpolatedStringHandler]
public ref struct SqlBuilder
{
    private const int ParameterNameLength = 4;
    private const string DateFormat = "yyyy-MM-dd";

    private readonly StringBuilder? _text;
    private readonly List<KeyValuePair<string, object>>? _parameters;

    /// <summary>Called by the compiler for each interpolated string.</summary>
    public SqlBuilder(int literalLength, int formattedCount)
    {
        _text = new StringBuilder(literalLength + (formattedCount * ParameterNameLength));
        _parameters = new List<KeyValuePair<string, object>>(formattedCount);
    }

    /// <summary>Appends literal SQL text as is.</summary>
    public readonly void AppendLiteral(string value)
    {
        Text.Append(value);
    }

    /// <summary>Adds a text parameter.</summary>
    public readonly void AppendFormatted(string? value)
    {
        Add(value);
    }

    /// <summary>Adds an integer parameter.</summary>
    public readonly void AppendFormatted(int value)
    {
        Add(value);
    }

    /// <summary>Adds an integer parameter.</summary>
    public readonly void AppendFormatted(int? value)
    {
        Add(value);
    }

    /// <summary>Adds an integer parameter.</summary>
    public readonly void AppendFormatted(long value)
    {
        Add(value);
    }

    /// <summary>Adds an integer parameter.</summary>
    public readonly void AppendFormatted(long? value)
    {
        Add(value);
    }

    /// <summary>Adds a floating-point parameter.</summary>
    public readonly void AppendFormatted(double value)
    {
        Add(value);
    }

    /// <summary>Adds a floating-point parameter.</summary>
    public readonly void AppendFormatted(double? value)
    {
        Add(value);
    }

    /// <summary>Adds a 0 or 1 parameter.</summary>
    public readonly void AppendFormatted(bool value)
    {
        Add(value ? 1 : 0);
    }

    /// <summary>Adds a 0 or 1 parameter.</summary>
    public readonly void AppendFormatted(bool? value)
    {
        Add(value.HasValue ? (value.Value ? 1 : 0) : null);
    }

    /// <summary>Adds a "yyyy-MM-dd" text parameter.</summary>
    public readonly void AppendFormatted(DateOnly value)
    {
        Add(value.ToString(DateFormat, CultureInfo.InvariantCulture));
    }

    /// <summary>Adds a "yyyy-MM-dd" text parameter.</summary>
    public readonly void AppendFormatted(DateOnly? value)
    {
        Add(value?.ToString(DateFormat, CultureInfo.InvariantCulture));
    }

    internal readonly SqlStatement ToStatement()
    {
        return new SqlStatement(Text.ToString(), new ReadOnlyCollection<KeyValuePair<string, object>>([.. Parameters]));
    }

    private readonly StringBuilder Text =>
        _text ?? throw new InvalidOperationException("Use an interpolated string, such as Sql.Of($\"...\").");

    private readonly List<KeyValuePair<string, object>> Parameters =>
        _parameters ?? throw new InvalidOperationException("Use an interpolated string, such as Sql.Of($\"...\").");

    private readonly void Add(object? value)
    {
        string name = "$p" + Parameters.Count.ToString(CultureInfo.InvariantCulture);
        Text.Append(name);
        Parameters.Add(new KeyValuePair<string, object>(name, value ?? DBNull.Value));
    }
}
