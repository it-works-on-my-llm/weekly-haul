using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;

namespace PullList.Data;

/// <summary>
/// One-time setup of the native SQLite library, and the way to open
/// connections.
/// </summary>
/// <remarks>
/// Microsoft.Data.Sqlite.Core doesn't load a native SQLite library by itself:
/// the chosen bundle has to be initialized first. Open connections through
/// <see cref="Open(string, bool)"/>, which does that; the SQL helpers also do it before
/// they run a command.
/// </remarks>
public static class SqliteSetup
{
    private static readonly Lock InitLock = new();
    private static bool _initialized;

    /// <summary>Initializes the bundled SQLite library once; safe to call from any thread.</summary>
    public static void EnsureInitialized()
    {
        if (Volatile.Read(ref _initialized))
        {
            return;
        }

        lock (InitLock)
        {
            if (!_initialized)
            {
                SQLitePCL.Batteries_V2.Init();
                Volatile.Write(ref _initialized, true);
            }
        }
    }

    /// <summary>Opens a connection to the SQLite file at <paramref name="path"/>, creating it if needed.</summary>
    /// <param name="path">The database file.</param>
    /// <param name="pooling">
    /// Whether the connection may come from, and go back to, the connection pool.
    /// An unpooled connection releases the file as soon as it's disposed, and no
    /// setting changed on it (such as a PRAGMA) can reach another connection.
    /// </param>
    public static SqliteConnection Open(string path, bool pooling = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return Open(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadWriteCreate, Pooling = pooling });
    }

    /// <summary>Opens a connection from a connection string the caller prepared, such as one whose data source is a file: URI.</summary>
    public static SqliteConnection Open(SqliteConnectionStringBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        EnsureInitialized();
        var connection = new SqliteConnection(builder.ConnectionString);
        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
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
}
