using System.Globalization;

namespace PullList.Data;

/// <summary>
/// The database was made by a newer version of the app, so this version
/// refuses to open it rather than risk damaging data it doesn't understand.
/// </summary>
public sealed class DatabaseTooNewException : Exception
{
    /// <summary>Creates the exception for a database at <paramref name="databaseVersion"/>.</summary>
    public DatabaseTooNewException(long databaseVersion, int newestKnownVersion)
        : base(string.Format(
            CultureInfo.InvariantCulture,
            "This database was made by a newer version of Weekly Haul (version {0}); this version understands up to {1}.",
            databaseVersion,
            newestKnownVersion))
    {
        DatabaseVersion = databaseVersion;
        NewestKnownVersion = newestKnownVersion;
    }

    /// <summary>The database's version (its user_version).</summary>
    public long DatabaseVersion { get; }

    /// <summary>The newest version this app knows how to use.</summary>
    public int NewestKnownVersion { get; }
}
