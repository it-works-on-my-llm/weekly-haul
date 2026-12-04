using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;

namespace PullList.Data;

/// <summary>
/// The one place that opens user.db connections, so every connection gets the
/// same safety settings.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>WAL, so the UI's reads never block writes, or the other way round.</item>
/// <item>synchronous = FULL, because this data can't be rebuilt from anywhere else.</item>
/// <item>busy_timeout, so a wait for a lock happens inside SQLite instead of failing at once.</item>
/// <item>trusted_schema off, as defense in depth against SQL hidden in a schema.</item>
/// <item>The identity check, so the app never alters a file that isn't its own.</item>
/// </list>
/// </remarks>
public static class UserDatabase
{
    /// <summary>The application_id that marks a file as a Weekly Haul user database.</summary>
    public const int ApplicationId = 0x57485531; // "WHU1"

    // 1464358193 == 0x57485531 == ApplicationId; a test checks that they match.
    internal static readonly SqlStatement SetApplicationId = Sql.Of($"PRAGMA application_id = 1464358193");

    // The name a releases database is attached under.
    private const string ReleasesSchema = "rel";

    private const string NotAUserDatabase = "This file isn't a Weekly Haul user database, so it wasn't opened or changed.";

    /// <summary>
    /// Opens the user database at <paramref name="path"/>, creating it if needed,
    /// and attaches the releases database at <paramref name="releasesPath"/>
    /// read-only as "rel" when one is given.
    /// </summary>
    /// <exception cref="InvalidDataException">The file belongs to something else; it wasn't changed.</exception>
    /// <exception cref="InvalidOperationException">A setting didn't take effect.</exception>
    public static SqliteConnection Open(string path, string? releasesPath = null)
    {
        var connection = SqliteSetup.Open(ConnectionString(path));
        try
        {
            // Pooled connections keep PRAGMA state, so these are set on every open (found in #142).
            connection.Execute(Sql.Of($"PRAGMA busy_timeout = 5000"));
            connection.Execute(Sql.Of($"PRAGMA trusted_schema = OFF"));
            connection.Execute(Sql.Of($"PRAGMA foreign_keys = ON"));
            if (connection.ScalarInt64(Sql.Of($"PRAGMA foreign_keys")) != 1)
            {
                throw new InvalidOperationException("SQLite didn't turn foreign keys on.");
            }

            // Before anything writes to the file.
            CheckIdentity(connection);

            string? mode = connection.ScalarString(Sql.Of($"PRAGMA journal_mode = WAL"));
            if (!string.Equals(mode, "wal", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"SQLite kept journal mode \"{mode}\" instead of switching to WAL.");
            }

            connection.Execute(Sql.Of($"PRAGMA synchronous = FULL"));

            if (releasesPath is not null)
            {
                AttachReleases(connection, releasesPath);
            }

            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Brings the user database at <paramref name="path"/> to the newest schema.
    /// The app calls this once at startup, before any other user.db work.
    /// </summary>
    /// <remarks>
    /// It opens the file through <see cref="Open"/> first, which runs the
    /// identity check, stamps a new file and switches it to WAL, then runs
    /// <see cref="UserSchema.Migrations"/>.
    /// </remarks>
    public static MigrationResult Upgrade(string path)
    {
        Open(path).Dispose();
        return MigrationRunner.Migrate(path, UserSchema.Migrations);
    }

    /// <summary>Runs PRAGMA optimize, which refreshes the query planner's statistics where needed.</summary>
    /// <remarks>
    /// The app calls this once before it exits (wired in #71). Pooled connections
    /// don't really close, so running it "on close" wouldn't be reliable.
    /// </remarks>
    public static void Optimize(SqliteConnection connection)
    {
        connection.Execute(Sql.Of($"PRAGMA optimize"));
    }

    /// <summary>The pooled connection string for the user database at <paramref name="path"/>: a file: URI data source.</summary>
    internal static SqliteConnectionStringBuilder ConnectionString(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return new SqliteConnectionStringBuilder
        {
            DataSource = ToFileUri(Path.GetFullPath(path), Path.DirectorySeparatorChar),
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = true,
        };
    }

    /// <summary>
    /// Builds a SQLite file: URI for <paramref name="fullPath"/>, percent-encoding
    /// everything but letters, digits, "-._~", ":" and the path separators.
    /// </summary>
    /// <remarks>
    /// Used for both the user database and the attached releases database.
    /// SQLite only reads URI parameters such as mode=ro and immutable=1 in
    /// ATTACH when the main connection was itself opened from a URI. The
    /// bundled build has no USE_URI, so Microsoft.Data.Sqlite turns URI
    /// support on only when the data source is a file: URI. Plain-path and URI
    /// connections to the same file use separate pools.
    /// </remarks>
    internal static string ToFileUri(string fullPath, char separator)
    {
        string path = separator == '\\' ? fullPath.Replace('\\', '/') : fullPath;
        if (!path.StartsWith('/'))
        {
            path = "/" + path; // C:/x becomes /C:/x
        }

        var uri = new StringBuilder("file://");
        foreach (byte b in Encoding.UTF8.GetBytes(path))
        {
            if (char.IsAsciiLetterOrDigit((char)b) || b is (byte)'-' or (byte)'.' or (byte)'_' or (byte)'~' or (byte)'/' or (byte)':')
            {
                uri.Append((char)b);
            }
            else
            {
                uri.Append('%').Append(b.ToString("X2", CultureInfo.InvariantCulture));
            }
        }

        return uri.ToString();
    }

    private static void CheckIdentity(SqliteConnection connection)
    {
        long id = connection.ScalarInt64(Sql.Of($"PRAGMA application_id")) ?? 0;
        if (id == ApplicationId)
        {
            return;
        }

        if (id == 0 && connection.ScalarInt64(Sql.Of($"SELECT count(*) FROM sqlite_schema")) == 0)
        {
            connection.Execute(SetApplicationId);
            return;
        }

        throw new InvalidDataException(NotAUserDatabase);
    }

    private static void AttachReleases(SqliteConnection connection, string releasesPath)
    {
        // Pooled connections keep attachments too.
        if (connection.ScalarInt64(Sql.Of($"SELECT count(*) FROM pragma_database_list WHERE name = {ReleasesSchema}")) > 0)
        {
            connection.Execute(Sql.Of($"DETACH DATABASE rel"));
        }

        string uri = ToFileUri(Path.GetFullPath(releasesPath), Path.DirectorySeparatorChar) + "?mode=ro&immutable=1";
        connection.Execute(Sql.Of($"ATTACH DATABASE {uri} AS rel"));
    }
}
