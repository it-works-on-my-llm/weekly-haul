using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.Data.Sqlite;

namespace PullList.Data;

/// <summary>
/// Runs <see cref="SqlStatement"/>s on a connection.
/// </summary>
/// <remarks>
/// Rows are turned into objects by a mapping function the caller writes, so
/// no reflection is involved and the code stays safe under Native AOT. Every
/// command and reader is disposed before the method returns.
/// </remarks>
public static class SqliteConnectionExtensions
{
    /// <summary>How long a command may run before it fails, in seconds.</summary>
    public const int CommandTimeoutSeconds = 30;

    /// <summary>Runs a statement and returns the number of rows it changed.</summary>
    public static int Execute(this SqliteConnection connection, SqlStatement statement, SqliteTransaction? transaction = null)
    {
        using var command = CreateCommand(connection, statement, transaction);
        return command.ExecuteNonQuery();
    }

    /// <summary>Runs a query and maps every row, in the order the query returns them.</summary>
    public static List<T> Query<T>(this SqliteConnection connection, SqlStatement statement, Func<SqliteDataReader, T> map, SqliteTransaction? transaction = null)
    {
        ArgumentNullException.ThrowIfNull(map);
        using var command = CreateCommand(connection, statement, transaction);
        using var reader = command.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read())
        {
            rows.Add(map(reader));
        }

        return rows;
    }

    /// <summary>Runs a query that returns at most one row: the mapped row, or default when there is none.</summary>
    /// <exception cref="InvalidOperationException">The query returned more than one row.</exception>
    public static T? QuerySingleOrDefault<T>(this SqliteConnection connection, SqlStatement statement, Func<SqliteDataReader, T> map, SqliteTransaction? transaction = null)
    {
        ArgumentNullException.ThrowIfNull(map);
        using var command = CreateCommand(connection, statement, transaction);
        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return default;
        }

        T row = map(reader);
        if (reader.Read())
        {
            throw new InvalidOperationException("The query returned more than one row.");
        }

        return row;
    }

    /// <summary>Runs a query and returns the first column of the first row as an integer, or null.</summary>
    public static long? ScalarInt64(this SqliteConnection connection, SqlStatement statement, SqliteTransaction? transaction = null)
    {
        using var command = CreateCommand(connection, statement, transaction);
        object? value = command.ExecuteScalar();
        return value is null or DBNull ? null : (long)value;
    }

    /// <summary>Runs a query and returns the first column of the first row as text, or null.</summary>
    public static string? ScalarString(this SqliteConnection connection, SqlStatement statement, SqliteTransaction? transaction = null)
    {
        using var command = CreateCommand(connection, statement, transaction);
        object? value = command.ExecuteScalar();
        return value is null or DBNull ? null : (string)value;
    }

    /// <summary>Reads the database's schema version (PRAGMA user_version).</summary>
    internal static long GetUserVersion(this SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        return connection.ScalarInt64(Sql.Of($"PRAGMA user_version"), transaction) ?? 0;
    }

    /// <summary>Sets the database's schema version (PRAGMA user_version) inside <paramref name="transaction"/>.</summary>
    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "SQLite doesn't accept a parameter here; the value is an int, so nothing can be injected.")]
    internal static void SetUserVersion(this SqliteConnection connection, int version, SqliteTransaction transaction)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentOutOfRangeException.ThrowIfNegative(version);
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version = " + version.ToString(CultureInfo.InvariantCulture);
        command.CommandTimeout = CommandTimeoutSeconds;
        command.Transaction = transaction;
        command.ExecuteNonQuery();
    }

    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "The text comes only from SqlBuilder literals; every value is a parameter.")]
    private static SqliteCommand CreateCommand(SqliteConnection connection, SqlStatement statement, SqliteTransaction? transaction)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(statement);
        SqliteSetup.EnsureInitialized();
        var command = connection.CreateCommand();
        try
        {
            command.CommandText = statement.Text;
            command.CommandTimeout = CommandTimeoutSeconds;
            command.Transaction = transaction;
            foreach (var (name, value) in statement.Parameters)
            {
                command.Parameters.AddWithValue(name, value);
            }

            return command;
        }
        catch
        {
            command.Dispose();
            throw;
        }
    }
}
