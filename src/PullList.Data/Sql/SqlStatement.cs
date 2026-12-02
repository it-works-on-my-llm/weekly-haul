namespace PullList.Data;

/// <summary>
/// SQL text plus the values for its parameters, made by <see cref="Sql.Of"/>.
/// </summary>
/// <remarks>
/// The text holds only literal SQL and parameter names; every value is in
/// <see cref="Parameters"/>.
/// </remarks>
public sealed class SqlStatement
{
    internal SqlStatement(string text, IReadOnlyList<KeyValuePair<string, object>> parameters)
    {
        Text = text;
        Parameters = parameters;
    }

    /// <summary>The SQL text, with parameter names ($p0, $p1, ...) where the values were.</summary>
    public string Text { get; }

    /// <summary>Each parameter's name and value, in order.</summary>
    public IReadOnlyList<KeyValuePair<string, object>> Parameters { get; }
}
