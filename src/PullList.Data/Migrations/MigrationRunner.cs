using System.Globalization;
using Microsoft.Data.Sqlite;

namespace PullList.Data;

/// <summary>What <see cref="MigrationRunner.Migrate"/> did: the versions before and after, and the backup it made, if any.</summary>
public sealed record MigrationResult(int FromVersion, int ToVersion, string? BackupPath);

/// <summary>
/// Upgrades a SQLite database to the newest schema, one numbered step at a
/// time, using PRAGMA user_version to know where it is.
/// </summary>
/// <remarks>
/// Every pending step, the integrity checks and the new version are written in
/// one transaction, so a failure anywhere leaves the database exactly as it
/// was, never half upgraded. A database that already has data is backed up
/// first, so even a bug in a step that passes the checks can be undone by
/// hand. A database made by a newer app is refused, because this version
/// can't know what the newer steps changed. Foreign keys are off on this
/// connection while the steps run, as SQLite recommends for schema changes;
/// foreign_key_check then confirms nothing was broken. The caller (the
/// user.db layer) sets WAL and foreign keys on its own connections.
/// </remarks>
public static class MigrationRunner
{
    private const string IntegrityCheckStage = "integrity check";
    private const string CommitStage = "commit";

    /// <summary>
    /// Brings the database at <paramref name="databasePath"/> up to the last
    /// step in <paramref name="migrations"/>, which must be numbered 1, 2, 3, ...
    /// </summary>
    /// <exception cref="ArgumentException">The steps aren't numbered 1, 2, 3, ... in order.</exception>
    /// <exception cref="InvalidDataException">The database's version is negative; nothing was changed.</exception>
    /// <exception cref="DatabaseTooNewException">The database is newer than the last step; nothing was changed.</exception>
    /// <exception cref="MigrationFailedException">A step, the integrity check or the commit failed; the database is unchanged.</exception>
    public static MigrationResult Migrate(string databasePath, IReadOnlyList<Migration> migrations)
    {
        Validate(migrations);
        int newest = migrations[^1].Version;

        // Unpooled: this connection turns foreign keys off, and a pooled one would
        // carry that into the next connection opened on the same file.
        using var connection = SqliteSetup.Open(databasePath, pooling: false);
        connection.Execute(Sql.Of($"PRAGMA foreign_keys = OFF"));

        long current = connection.GetUserVersion();
        if (current < 0)
        {
            throw new InvalidDataException(
                string.Format(CultureInfo.InvariantCulture, "This database has an unexpected version number ({0}), so Weekly Haul won't change it.", current));
        }

        if (current > newest)
        {
            throw new DatabaseTooNewException(current, newest);
        }

        int from = (int)current;
        if (from == newest)
        {
            return new MigrationResult(from, from, null);
        }

        string? backupPath = from > 0 ? Backup(connection, databasePath, from) : null;

        using var transaction = connection.BeginTransaction(deferred: false);
        int version = newest;
        string stage = IntegrityCheckStage;
        try
        {
            foreach (var migration in migrations.Skip(from))
            {
                (version, stage) = (migration.Version, migration.Name);
                connection.Execute(migration.Sql, transaction);
            }

            (version, stage) = (newest, IntegrityCheckStage);
            CheckIntegrity(connection, transaction);
            connection.SetUserVersion(newest, transaction);
            stage = CommitStage;
            transaction.Commit();
        }
        catch (Exception ex)
        {
            throw new MigrationFailedException(version, stage, backupPath, RollBack(transaction, ex));
        }

        return new MigrationResult(from, newest, backupPath);
    }

    /// <summary>Rolls back and returns the error to report: the original one, or both if the rollback failed too.</summary>
    /// <remarks>
    /// SQLite may already have rolled back by itself (for example on a full
    /// disk or an ON CONFLICT ROLLBACK clause); then Rollback() can throw, and
    /// that error must not hide the one that explains what went wrong.
    /// </remarks>
    private static Exception RollBack(SqliteTransaction transaction, Exception original)
    {
        try
        {
            transaction.Rollback();
            return original;
        }
        catch (Exception rollbackError)
        {
            return new AggregateException(original, rollbackError);
        }
    }

    private static void Validate(IReadOnlyList<Migration> migrations)
    {
        ArgumentNullException.ThrowIfNull(migrations);
        if (migrations.Count == 0)
        {
            throw new ArgumentException("There must be at least one migration.", nameof(migrations));
        }

        for (int i = 0; i < migrations.Count; i++)
        {
            ArgumentNullException.ThrowIfNull(migrations[i], nameof(migrations));
            if (migrations[i].Version != i + 1)
            {
                throw new ArgumentException(
                    string.Format(CultureInfo.InvariantCulture, "Migration {0} in the list has version {1}; versions must be 1, 2, 3, ... in order, with no gaps or duplicates.", i + 1, migrations[i].Version),
                    nameof(migrations));
            }
        }
    }

    /// <summary>Copies the database to "&lt;path&gt;.bak-v&lt;version&gt;", replacing an older copy of the same name.</summary>
    /// <remarks>The backup connection is unpooled, so the file isn't held open afterwards.</remarks>
    private static string Backup(SqliteConnection connection, string databasePath, int version)
    {
        string backupPath = databasePath + ".bak-v" + version.ToString(CultureInfo.InvariantCulture);
        File.Delete(backupPath);
        using (var backup = SqliteSetup.Open(backupPath, pooling: false))
        {
            connection.BackupDatabase(backup);
        }

        return backupPath;
    }

    private static void CheckIntegrity(SqliteConnection connection, SqliteTransaction transaction)
    {
        int violations = connection.Query(Sql.Of($"PRAGMA foreign_key_check"), r => r.GetString(0), transaction).Count;
        if (violations > 0)
        {
            throw new InvalidOperationException(
                string.Format(CultureInfo.InvariantCulture, "foreign_key_check found {0} row(s) that break a foreign key.", violations));
        }

        var quickCheck = connection.Query(Sql.Of($"PRAGMA quick_check"), r => r.GetString(0), transaction);
        if (quickCheck is not ["ok"])
        {
            throw new InvalidOperationException("quick_check reported: " + string.Join("; ", quickCheck));
        }
    }
}
