using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace PullList.Data;

/// <summary>
/// Opens a SQLite file that comes from outside the app, such as the user's GCD
/// dump, read-only and with SQLite's defenses on, and refuses it unless every
/// required name is a real table with plain columns.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>immutable=1, read-only, unpooled: SQLite never reads or writes a journal
/// or WAL file beside the dump and takes no locks. We never write, and a hostile
/// -journal must not be replayed into the data we read.</item>
/// <item>Defensive mode: SQL can't corrupt the file, for example through writable_schema.</item>
/// <item>Triggers and views off: code stored in the file never runs.</item>
/// <item>trusted_schema off: functions with side effects can't be called from schema code.</item>
/// <item>No ATTACH, query_only on: the connection can't reach or change any other file.</item>
/// <item>cell_size_check on, mmap off: damaged pages are caught early and never mapped into memory.</item>
/// <item>quick_check, cancellable: damage is found before any data is read.</item>
/// <item>Required names must be real tables (not views or virtual tables) with
/// plain columns (not generated or hidden), so reading them runs no stored code.</item>
/// </list>
/// The connection has no custom functions. Callers must read explicit columns, never SELECT *.
/// </remarks>
public static class UntrustedSqlite
{
    private const int MaxReasonLength = 200;

    /// <summary>
    /// Opens the file at <paramref name="path"/> and checks it, returning a
    /// read-only connection, or throws <see cref="UntrustedDatabaseException"/>.
    /// </summary>
    /// <param name="path">The database file.</param>
    /// <param name="requiredColumns">Each required table, with the columns that must exist in it.</param>
    /// <param name="cancellationToken">Cancels the integrity check, which can take a while on a big file.</param>
    /// <exception cref="FileNotFoundException">There's no file at <paramref name="path"/>.</exception>
    /// <exception cref="UntrustedDatabaseException">The file can't be used; nothing was changed.</exception>
    public static SqliteConnection Open(
        string path,
        IReadOnlyDictionary<string, IReadOnlyList<string>> requiredColumns,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(requiredColumns);
        cancellationToken.ThrowIfCancellationRequested();
        string fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException("The database file doesn't exist.", fullPath);
        }

        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = SqliteSetup.ToFileUri(fullPath, Path.DirectorySeparatorChar) + "?mode=ro&immutable=1",
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
        };
        SqliteConnection? connection = null;
        try
        {
            connection = SqliteSetup.Open(builder);
            // Open() succeeded, so SQLite has a handle; Handle is only null before opening.
            Harden(connection.Handle!);
            connection.Execute(Sql.Of($"PRAGMA query_only = ON"));
            connection.Execute(Sql.Of($"PRAGMA cell_size_check = ON"));
            connection.Execute(Sql.Of($"PRAGMA mmap_size = 0"));
            connection.Execute(Sql.Of($"PRAGMA trusted_schema = OFF"));
            QuickCheck(connection, cancellationToken);
            foreach (var (table, columns) in requiredColumns)
            {
                CheckTable(connection, table, columns);
            }

            return connection;
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == raw.SQLITE_NOTADB)
        {
            connection?.Dispose();
            throw Refuse("not a database", "it isn't a SQLite database", ex);
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == raw.SQLITE_CORRUPT)
        {
            connection?.Dispose();
            throw Refuse("integrity: " + Cut(ex.Message), "it failed SQLite's integrity check", ex);
        }
        catch
        {
            connection?.Dispose();
            throw;
        }
    }

    private static void Harden(sqlite3 db)
    {
        Config(db, raw.SQLITE_DBCONFIG_DEFENSIVE, 1);
        Config(db, raw.SQLITE_DBCONFIG_ENABLE_TRIGGER, 0);
        Config(db, raw.SQLITE_DBCONFIG_ENABLE_VIEW, 0);
        Config(db, raw.SQLITE_DBCONFIG_TRUSTED_SCHEMA, 0);
        raw.sqlite3_limit(db, raw.SQLITE_LIMIT_ATTACHED, 0);
        if (raw.sqlite3_limit(db, raw.SQLITE_LIMIT_ATTACHED, -1) != 0)
        {
            throw new InvalidOperationException("SQLite didn't set the ATTACH limit to 0.");
        }
    }

    private static void Config(sqlite3 db, int option, int value)
    {
        int rc = raw.sqlite3_db_config(db, option, value, out int result);
        if (rc != raw.SQLITE_OK || result != value)
        {
            throw new InvalidOperationException($"SQLite refused db_config option {option} = {value} (rc {rc}, now {result}).");
        }
    }

    private static void QuickCheck(SqliteConnection connection, CancellationToken cancellationToken)
    {
        // The connection is open, so SQLite has a handle; Handle is only null before opening.
        sqlite3 db = connection.Handle!;
        List<string> result;
        try
        {
            using (cancellationToken.Register(() => raw.sqlite3_interrupt(db)))
            {
                result = connection.Query(Sql.Of($"PRAGMA quick_check"), r => r.GetString(0));
            }
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == raw.SQLITE_INTERRUPT && cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException("The integrity check was cancelled.", ex, cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (result is not ["ok"])
        {
            throw Refuse("integrity: " + Cut(string.Join("; ", result.Take(5))), "it failed SQLite's integrity check");
        }
    }

    private static void CheckTable(SqliteConnection connection, string table, IReadOnlyList<string> columns)
    {
        var entry = connection.QuerySingleOrDefault(
            Sql.Of($"SELECT type, sql FROM sqlite_schema WHERE name = {table} COLLATE NOCASE AND type IN ('table', 'view')"),
            r => (Type: r.GetString(0), Sql: r.IsDBNull(1) ? "" : r.GetString(1)));
        if (entry == default)
        {
            throw Refuse("missing table " + table);
        }

        if (entry.Type != "table")
        {
            throw Refuse($"{table} is a {entry.Type}, not a table");
        }

        if (entry.Sql.TrimStart().StartsWith("CREATE VIRTUAL TABLE", StringComparison.OrdinalIgnoreCase))
        {
            throw Refuse($"{table} is a virtual table");
        }

        foreach (string column in columns)
        {
            long? hidden = connection.ScalarInt64(Sql.Of($"SELECT hidden FROM pragma_table_xinfo({table}) WHERE name = {column} COLLATE NOCASE"));
            if (hidden is null)
            {
                throw Refuse($"table {table} has no column {column}");
            }

            if (hidden != 0)
            {
                throw Refuse($"{table}.{column} is a generated column");
            }
        }
    }

    private static UntrustedDatabaseException Refuse(string reason, string? plainReason = null, Exception? inner = null)
    {
        return new UntrustedDatabaseException(
            $"This file can't be used as a GCD dump: {plainReason ?? reason}. It may be damaged, or newer or older than this version of Weekly Haul supports.",
            reason,
            inner);
    }

    private static string Cut(string text)
    {
        return text.Length <= MaxReasonLength ? text : text[..MaxReasonLength];
    }
}
