using System.Globalization;
using Microsoft.Data.Sqlite;

namespace PullList.Data;

/// <summary>
/// A quick end-to-end check of the data layer, run inside the published app.
/// </summary>
/// <remarks>
/// CI runs the published Native AOT app with <c>--self-check</c>, which calls
/// <see cref="Run"/>. The build's trim and AOT warnings can't catch runtime or
/// packaging failures, such as a missing native SQLite library; this can.
/// </remarks>
public static class SelfCheck
{
    /// <summary>The SQLite version the bundled native library must report.</summary>
    /// <remarks>
    /// The version of the native "SQLite" package that
    /// SQLitePCLRaw.bundle_e_sqlite3 brings in. A SQLite bump must update this
    /// on purpose.
    /// </remarks>
    public const string ExpectedSqliteVersion = "3.53.4";

    private const int BulkRowCount = 10_000;
    private const int SeriesCount = 10;
    private const int JoinedRowCount = BulkRowCount / SeriesCount;

    // Self-check only, not the app's schema.
    private static readonly Migration[] CheckMigrations =
    [
        new(1, "add check_parent", Sql.Of($"CREATE TABLE check_parent (id INTEGER PRIMARY KEY)")),
        new(2, "add check_child", Sql.Of($"CREATE TABLE check_child (id INTEGER PRIMARY KEY, parent_id INTEGER NOT NULL REFERENCES check_parent(id)); INSERT INTO check_parent (id) VALUES (1); INSERT INTO check_child (id, parent_id) VALUES (1, 1)")),
    ];

    /// <summary>
    /// Runs the checks, writing one line per step. Returns false, with a
    /// "self-check failed" line, instead of throwing.
    /// </summary>
    public static bool Run(TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(output);
        string step = "SQLite version";
        DirectoryInfo? folder = null;
        try
        {
            SqliteSetup.EnsureInitialized();
            using (var memory = new SqliteConnection("Data Source=:memory:"))
            {
                memory.Open();
                string? version = memory.ScalarString(Sql.Of($"SELECT sqlite_version()"));
                if (version != ExpectedSqliteVersion)
                {
                    throw new InvalidOperationException($"SQLite is {version}, expected {ExpectedSqliteVersion}.");
                }
            }

            output.WriteLine($"ok: SQLite {ExpectedSqliteVersion}");

            step = "prepared bulk insert";
            folder = Directory.CreateTempSubdirectory("pulllist-selfcheck-");
            using (var main = SqliteSetup.Open(Path.Combine(folder.FullName, "main.db")))
            {
                BulkInsert(main);
                output.WriteLine($"ok: prepared insert of {BulkRowCount} rows");

                step = "ATTACH join";
                AttachJoin(main, Path.Combine(folder.FullName, "other.db"));
                output.WriteLine("ok: ATTACH join across two files");
            }

            step = "migrations";
            RunMigrations(folder.FullName);
            output.WriteLine("ok: migrations (new database to v2, rerun, v1 to v2 upgrade with a backup)");

            step = "cleanup";
            SqliteConnection.ClearAllPools();
            folder.Delete(recursive: true);
            folder.Refresh();
            if (folder.Exists)
            {
                throw new IOException("The temp folder is still there.");
            }

            output.WriteLine("ok: temp folder removed");
            output.WriteLine($"self-check passed (SQLite {ExpectedSqliteVersion})");
            return true;
        }
        catch (Exception ex)
        {
            TryWrite(output, $"self-check failed: {step}: {ex.Message}");
            return false;
        }
        finally
        {
            TryDelete(folder);
        }
    }

    private static void BulkInsert(SqliteConnection main)
    {
        main.Execute(Sql.Of($"CREATE TABLE issue (id INTEGER PRIMARY KEY, series_id INTEGER NOT NULL, name TEXT NOT NULL)"));
        using (var transaction = main.BeginTransaction())
        using (var insert = main.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText = "INSERT INTO issue (id, series_id, name) VALUES ($id, $series, $name)";
            var id = insert.Parameters.Add("$id", SqliteType.Integer);
            var series = insert.Parameters.Add("$series", SqliteType.Integer);
            var name = insert.Parameters.Add("$name", SqliteType.Text);
            insert.Prepare();
            for (int i = 0; i < BulkRowCount; i++)
            {
                id.Value = i;
                series.Value = i % SeriesCount;
                name.Value = "Issue " + i.ToString(CultureInfo.InvariantCulture);
                insert.ExecuteNonQuery();
            }

            transaction.Commit();
        }

        long? count = main.ScalarInt64(Sql.Of($"SELECT count(*) FROM issue"));
        if (count != BulkRowCount)
        {
            throw new InvalidOperationException($"Found {count} rows, expected {BulkRowCount}.");
        }
    }

    private static void AttachJoin(SqliteConnection main, string otherPath)
    {
        using (var other = SqliteSetup.Open(otherPath))
        {
            other.Execute(Sql.Of($"CREATE TABLE series (id INTEGER PRIMARY KEY, title TEXT NOT NULL)"));
            other.Execute(Sql.Of($"INSERT INTO series (id, title) VALUES (3, 'Daredevil'), (7, 'X-Men')"));
        }

        main.Execute(Sql.Of($"ATTACH DATABASE {otherPath} AS other"));
        long? joined = main.ScalarInt64(Sql.Of($"SELECT count(*) FROM issue JOIN other.series s ON s.id = issue.series_id WHERE s.title = {"X-Men"}"));
        main.Execute(Sql.Of($"DETACH DATABASE other"));

        if (joined != JoinedRowCount)
        {
            throw new InvalidOperationException($"The join found {joined} rows, expected {JoinedRowCount}.");
        }
    }

    /// <summary>
    /// Runs <see cref="MigrationRunner"/> on two files in <paramref name="folder"/>:
    /// a new database taken to v2 and run again, then a v1 database upgraded,
    /// which makes a backup through SQLite's backup API.
    /// </summary>
    private static void RunMigrations(string folder)
    {
        try
        {
            string path = Path.Combine(folder, "migrations.db");
            ExpectResult("first run", MigrationRunner.Migrate(path, CheckMigrations), new MigrationResult(0, 2, null));
            ExpectResult("second run", MigrationRunner.Migrate(path, CheckMigrations), new MigrationResult(2, 2, null));
            using (var db = SqliteSetup.Open(path))
            {
                long version = db.GetUserVersion();
                if (version != 2)
                {
                    throw new InvalidOperationException($"user_version is {version}, expected 2.");
                }

                long? children = db.ScalarInt64(Sql.Of($"SELECT count(*) FROM check_child"));
                if (children != 1)
                {
                    throw new InvalidOperationException($"check_child has {children} rows, expected 1.");
                }
            }

            string upgradePath = Path.Combine(folder, "upgrade.db");
            string backupPath = upgradePath + ".bak-v1";
            ExpectResult("v1 run", MigrationRunner.Migrate(upgradePath, [CheckMigrations[0]]), new MigrationResult(0, 1, null));
            ExpectResult("upgrade", MigrationRunner.Migrate(upgradePath, CheckMigrations), new MigrationResult(1, 2, backupPath));
            if (!File.Exists(backupPath))
            {
                throw new InvalidOperationException($"The backup {backupPath} is missing.");
            }
        }
        catch (MigrationFailedException ex)
        {
            // Include the cause (for example the integrity check's finding), not only the step.
            throw new InvalidOperationException($"{ex.Message} {ex.InnerException?.Message}", ex);
        }
    }

    private static void ExpectResult(string run, MigrationResult actual, MigrationResult expected)
    {
        if (actual != expected)
        {
            throw new InvalidOperationException($"The {run} returned {actual}, expected {expected}.");
        }
    }

    private static void TryWrite(TextWriter output, string line)
    {
        try
        {
            output.WriteLine(line);
        }
        catch (IOException)
        {
            // Best-effort output in a self-check that must never throw; nothing more to do.
        }
        catch (ObjectDisposedException)
        {
            // Best-effort output in a self-check that must never throw; nothing more to do.
        }
    }

    private static void TryDelete(DirectoryInfo? folder)
    {
        if (folder is null || !Directory.Exists(folder.FullName))
        {
            return;
        }

        try
        {
            SqliteConnection.ClearAllPools();
            folder.Delete(recursive: true);
        }
        catch (IOException)
        {
            // Best-effort cleanup in a self-check that must never throw; nothing more to do.
        }
        catch (UnauthorizedAccessException)
        {
            // Best-effort cleanup in a self-check that must never throw; nothing more to do.
        }
    }
}
