using Microsoft.Data.Sqlite;

namespace PullList.Data.Tests;

public sealed class MigrationRunnerTests : IDisposable
{
    // Test data only: small schema steps, not the app's real schema.
    private static readonly Migration V1 = new(1, "add series", Sql.Of($"CREATE TABLE series (id INTEGER PRIMARY KEY, title TEXT NOT NULL)"));
    private static readonly Migration V2 = new(2, "add issue", Sql.Of($"CREATE TABLE issue (id INTEGER PRIMARY KEY, series_id INTEGER NOT NULL REFERENCES series(id))"));
    private static readonly Migration V3 = new(3, "add issue number", Sql.Of($"ALTER TABLE issue ADD COLUMN number TEXT"));
    private static readonly Migration[] All = [V1, V2, V3];

    private readonly TempDatabase _db = new();

    private SqliteConnection Db => _db.Connection;

    private string BackupV1 => _db.FilePath + ".bak-v1";

    public void Dispose()
    {
        _db.Dispose();
    }

    [Fact]
    public void A_new_database_gets_every_step_and_no_backup()
    {
        var result = MigrationRunner.Migrate(_db.FilePath, All);

        Assert.Equal(new MigrationResult(0, 3, null), result);
        Assert.Equal(3, Db.GetUserVersion());
        Assert.True(HasColumn("issue", "number"));
        Assert.Empty(BackupFiles());
    }

    [Fact]
    public void An_older_database_is_backed_up_then_upgraded()
    {
        StartAtV1WithOneSeries();

        var result = MigrationRunner.Migrate(_db.FilePath, All);

        Assert.Equal(new MigrationResult(1, 3, BackupV1), result);
        Assert.Equal(3, Db.GetUserVersion());
        Assert.Equal(1, SeriesCount(Db));
        AssertBackupIsV1WithOneSeries();
    }

    [Fact]
    public void An_up_to_date_database_is_left_alone()
    {
        MigrationRunner.Migrate(_db.FilePath, All);
        byte[] before = FileBytes(_db.FilePath);

        var result = MigrationRunner.Migrate(_db.FilePath, All);

        Assert.Equal(new MigrationResult(3, 3, null), result);
        Assert.Equal(before, FileBytes(_db.FilePath));
        Assert.Empty(BackupFiles());
    }

    [Fact]
    public void A_newer_database_is_refused_and_left_alone()
    {
        SetVersion(5);
        byte[] before = FileBytes(_db.FilePath);

        var ex = Assert.Throws<DatabaseTooNewException>(() => MigrationRunner.Migrate(_db.FilePath, All));

        Assert.Equal(5, ex.DatabaseVersion);
        Assert.Equal(3, ex.NewestKnownVersion);
        Assert.Contains("(version 5)", ex.Message, StringComparison.Ordinal);
        Assert.Contains("up to 3", ex.Message, StringComparison.Ordinal);
        Assert.Equal(5, Db.GetUserVersion());
        Assert.Equal(before, FileBytes(_db.FilePath));
        Assert.Empty(BackupFiles());
    }

    [Fact]
    public void A_failing_step_rolls_back_every_step()
    {
        StartAtV1WithOneSeries();
        var broken = new Migration(3, "broken step", Sql.Of($"ALTER TABLE missing ADD COLUMN x TEXT"));

        var ex = Assert.Throws<MigrationFailedException>(() => MigrationRunner.Migrate(_db.FilePath, [V1, V2, broken]));

        Assert.Equal(3, ex.Version);
        Assert.Equal("broken step", ex.StepName);
        Assert.Equal(BackupV1, ex.BackupPath);
        Assert.IsType<SqliteException>(ex.InnerException);
        Assert.Contains("left unchanged", ex.Message, StringComparison.Ordinal);
        Assert.Equal(1, Db.GetUserVersion());
        Assert.False(TableExists("issue"));
        Assert.Equal(1, SeriesCount(Db));
        AssertBackupIsV1WithOneSeries();
    }

    [Fact]
    public void A_negative_version_is_refused_and_left_alone()
    {
        StartAtV1WithOneSeries();
        Db.Execute(Sql.Of($"PRAGMA user_version = -1")); // SetUserVersion refuses negative values
        byte[] before = FileBytes(_db.FilePath);

        var ex = Assert.Throws<InvalidDataException>(() => MigrationRunner.Migrate(_db.FilePath, All));

        Assert.Contains("(-1)", ex.Message, StringComparison.Ordinal);
        Assert.Equal(before, FileBytes(_db.FilePath));
        Assert.Empty(BackupFiles());
    }

    [Fact]
    public void A_step_that_makes_sqlite_roll_back_by_itself_keeps_the_original_error()
    {
        StartAtV1WithOneSeries();
        var selfRollback = new Migration(2, "self rollback", Sql.Of($"CREATE TABLE t (id INTEGER PRIMARY KEY ON CONFLICT ROLLBACK); INSERT INTO t VALUES (1); INSERT INTO t VALUES (1)"));

        var ex = Assert.Throws<MigrationFailedException>(() => MigrationRunner.Migrate(_db.FilePath, [V1, selfRollback]));

        Assert.Equal("self rollback", ex.StepName);
        Assert.Equal(19, Assert.IsType<SqliteException>(ex.InnerException).SqliteErrorCode); // SQLITE_CONSTRAINT
        Assert.Equal(1, Db.GetUserVersion());
        Assert.False(TableExists("t"));
        Assert.Equal(1, SeriesCount(Db));
        AssertBackupIsV1WithOneSeries();
    }

    [Fact]
    public void A_broken_foreign_key_fails_the_integrity_check_and_rolls_back()
    {
        var orphan = new Migration(2, "orphan issue", Sql.Of($"CREATE TABLE issue (id INTEGER PRIMARY KEY, series_id INTEGER NOT NULL REFERENCES series(id)); INSERT INTO issue (id, series_id) VALUES (1, 99)"));

        var ex = Assert.Throws<MigrationFailedException>(() => MigrationRunner.Migrate(_db.FilePath, [V1, orphan]));

        Assert.Equal("integrity check", ex.StepName);
        Assert.Null(ex.BackupPath);
        Assert.IsType<InvalidOperationException>(ex.InnerException);
        Assert.Equal(0, Db.GetUserVersion());
        Assert.False(TableExists("series"));
        Assert.False(TableExists("issue"));
    }

    [Fact]
    public void An_upgrade_is_written_in_one_transaction()
    {
        StartAtV1WithOneSeries();
        uint before = FileChangeCounter();

        MigrationRunner.Migrate(_db.FilePath, All);

        // The header's file change counter goes up once per write transaction (rollback-journal mode).
        Assert.Equal(before + 1, FileChangeCounter());
    }

    [Fact]
    public void Every_statement_in_a_step_runs()
    {
        var several = new Migration(1, "several statements", Sql.Of($"CREATE TABLE a (id INTEGER PRIMARY KEY); CREATE TABLE b (id INTEGER PRIMARY KEY); INSERT INTO b (id) VALUES (7)"));

        MigrationRunner.Migrate(_db.FilePath, [several]);

        Assert.True(TableExists("a"));
        Assert.Equal(7, Db.ScalarInt64(Sql.Of($"SELECT id FROM b")));
    }

    [Fact]
    public void An_existing_backup_with_the_same_name_is_replaced()
    {
        StartAtV1WithOneSeries();
        File.WriteAllText(BackupV1, "not a database");

        MigrationRunner.Migrate(_db.FilePath, All);

        AssertBackupIsV1WithOneSeries();
    }

    [Fact]
    public void Migrating_doesnt_change_foreign_keys_for_later_connections()
    {
        long? buildDefault;
        using (var fresh = SqliteSetup.Open(_db.FilePath, pooling: false))
        {
            buildDefault = ForeignKeys(fresh);
        }

        using (SqliteSetup.Open(_db.FilePath))
        {
            // Opened and closed so a pooled connection to this file is waiting in the pool.
        }

        MigrationRunner.Migrate(_db.FilePath, All);

        // This can only catch a leak if the default is ON, since Migrate turns foreign keys off.
        using var after = SqliteSetup.Open(_db.FilePath);
        Assert.Equal(buildDefault, ForeignKeys(after));
    }

    [Theory]
    [InlineData(new int[0])]
    [InlineData(new[] { 1, 3 })]
    [InlineData(new[] { 1, 1 })]
    [InlineData(new[] { 2 })]
    [InlineData(new[] { 2, 1 })]
    public void Steps_not_numbered_1_2_3_are_rejected(int[] versions)
    {
        Migration[] steps = [.. versions.Select(v => new Migration(v, "step " + v, Sql.Of($"SELECT 1")))];

        Assert.Throws<ArgumentException>(() => MigrationRunner.Migrate(_db.FilePath, steps));
        Assert.Equal(0, Db.GetUserVersion());
    }

    [Fact]
    public void A_step_needs_a_version_from_1_a_name_and_sql()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Migration(0, "zero", Sql.Of($"SELECT 1")));
        Assert.Throws<ArgumentException>(() => new Migration(1, "", Sql.Of($"SELECT 1")));
        Assert.Throws<ArgumentNullException>(() => new Migration(1, "no sql", null!));
    }

    [Fact]
    public void User_version_round_trips_and_rejects_negative_values()
    {
        SetVersion(42);
        Assert.Equal(42, Db.GetUserVersion());

        using var transaction = Db.BeginTransaction();
        Assert.Throws<ArgumentOutOfRangeException>(() => Db.SetUserVersion(-1, transaction));
    }

    private static long SeriesCount(SqliteConnection connection)
    {
        return connection.ScalarInt64(Sql.Of($"SELECT count(*) FROM series")) ?? 0;
    }

    private static long? ForeignKeys(SqliteConnection connection)
    {
        return connection.ScalarInt64(Sql.Of($"PRAGMA foreign_keys"));
    }

    private static byte[] FileBytes(string path)
    {
        // Windows: SQLite still has the file open, so share read and write.
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    private uint FileChangeCounter()
    {
        byte[] header = FileBytes(_db.FilePath);
        return (uint)((header[24] << 24) | (header[25] << 16) | (header[26] << 8) | header[27]);
    }

    private void StartAtV1WithOneSeries()
    {
        MigrationRunner.Migrate(_db.FilePath, [V1]);
        Db.Execute(Sql.Of($"INSERT INTO series (id, title) VALUES (1, 'Daredevil')"));
    }

    private void AssertBackupIsV1WithOneSeries()
    {
        using var backup = SqliteSetup.Open(BackupV1);
        Assert.Equal(1, backup.GetUserVersion());
        Assert.Equal(1, SeriesCount(backup));
        backup.Close();
        SqliteConnection.ClearPool(backup);
    }

    private void SetVersion(int version)
    {
        using var transaction = Db.BeginTransaction();
        Db.SetUserVersion(version, transaction);
        transaction.Commit();
    }

    private bool TableExists(string name)
    {
        return Db.ScalarInt64(Sql.Of($"SELECT count(*) FROM sqlite_master WHERE type = 'table' AND name = {name}")) == 1;
    }

    private bool HasColumn(string table, string column)
    {
        return Db.ScalarInt64(Sql.Of($"SELECT count(*) FROM pragma_table_info({table}) WHERE name = {column}")) == 1;
    }

    private string[] BackupFiles()
    {
        return Directory.GetFiles(Path.GetDirectoryName(_db.FilePath)!, "*.bak-*");
    }
}
