namespace PullList.Data;

/// <summary>
/// One schema step: the version it upgrades the database to, a short name for
/// messages, and the SQL that does it.
/// </summary>
/// <remarks>
/// Write the SQL in code with <see cref="Sql.Of"/> and no holes. It may hold
/// several statements; they all run in one command.
/// </remarks>
public sealed record Migration
{
    /// <summary>Creates a step; <paramref name="version"/> starts at 1.</summary>
    public Migration(int version, string name, SqlStatement sql)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(version, 1);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(sql);
        Version = version;
        Name = name;
        Sql = sql;
    }

    /// <summary>The version the database is at after this step.</summary>
    public int Version { get; }

    /// <summary>A short name for messages, such as "add series".</summary>
    public string Name { get; }

    /// <summary>The SQL that makes the change.</summary>
    public SqlStatement Sql { get; }
}
