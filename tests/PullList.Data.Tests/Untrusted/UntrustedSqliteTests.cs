using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace PullList.Data.Tests;

public sealed class UntrustedSqliteTests : IDisposable
{
    private static readonly Dictionary<string, IReadOnlyList<string>> Required = new()
    {
        ["gcd_issue"] = ["id", "number"],
        ["gcd_series"] = ["id", "name"],
    };

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("pulllist-untrusted-tests-");

    private string DumpPath => Path.Combine(_folder.FullName, "dump.db");

    public void Dispose()
    {
        // Every connection here is unpooled, so nothing holds the files after use.
        _folder.Delete(recursive: true);
    }

    [Fact]
    public void A_good_dump_opens_read_only_and_is_left_alone()
    {
        Craft(Sql.Of($"CREATE TABLE gcd_issue (id INTEGER PRIMARY KEY, number TEXT); CREATE TABLE gcd_series (id INTEGER PRIMARY KEY, name TEXT); INSERT INTO gcd_issue VALUES (1, '1'); INSERT INTO gcd_series VALUES (1, 'Daredevil')"));
        byte[] before = Hash(DumpPath);

        using (var db = UntrustedSqlite.Open(DumpPath, Required, TestContext.Current.CancellationToken))
        {
            Assert.Equal("Daredevil", db.ScalarString(Sql.Of($"SELECT name FROM gcd_series WHERE id = 1")));
            AssertReadOnly(db);
        }

        Assert.Equal(before, Hash(DumpPath));
        Assert.False(File.Exists(DumpPath + "-journal"));
        Assert.False(File.Exists(DumpPath + "-wal"));
    }

    [Fact]
    public void A_view_in_place_of_a_table_is_refused()
    {
        Craft(Sql.Of($"CREATE TABLE real_issue (id INTEGER PRIMARY KEY, number TEXT); CREATE VIEW gcd_issue AS SELECT id, number FROM real_issue; CREATE TABLE gcd_series (id INTEGER PRIMARY KEY, name TEXT)"));

        AssertRefused("gcd_issue is a view, not a table");
    }

    [Fact]
    public void A_missing_column_is_refused()
    {
        Craft(Sql.Of($"CREATE TABLE gcd_issue (id INTEGER PRIMARY KEY); CREATE TABLE gcd_series (id INTEGER PRIMARY KEY, name TEXT)"));

        AssertRefused("table gcd_issue has no column number");
    }

    [Fact]
    public void A_missing_table_is_refused()
    {
        Craft(Sql.Of($"CREATE TABLE gcd_issue (id INTEGER PRIMARY KEY, number TEXT)"));

        AssertRefused("missing table gcd_series");
    }

    [Fact]
    public void A_virtual_table_is_refused()
    {
        Craft(Sql.Of($"CREATE VIRTUAL TABLE gcd_issue USING fts5(id, number); CREATE TABLE gcd_series (id INTEGER PRIMARY KEY, name TEXT)"));

        AssertRefused("gcd_issue is a virtual table");
    }

    [Fact]
    public void A_generated_column_is_refused()
    {
        Craft(Sql.Of($"CREATE TABLE gcd_issue (id INTEGER PRIMARY KEY, raw TEXT, number TEXT GENERATED ALWAYS AS (upper(raw))); CREATE TABLE gcd_series (id INTEGER PRIMARY KEY, name TEXT)"));

        AssertRefused("gcd_issue.number is a generated column");
    }

    [Fact]
    public void A_trigger_is_harmless_because_nothing_can_write()
    {
        Craft(Sql.Of($"CREATE TABLE gcd_issue (id INTEGER PRIMARY KEY, number TEXT); CREATE TABLE gcd_series (id INTEGER PRIMARY KEY, name TEXT); CREATE TRIGGER t AFTER INSERT ON gcd_issue BEGIN DELETE FROM gcd_series; END"));

        using var db = UntrustedSqlite.Open(DumpPath, Required, TestContext.Current.CancellationToken);

        AssertReadOnly(db);
    }

    [Fact]
    public void A_damaged_page_inside_a_required_table_is_refused()
    {
        // gcd_series takes root page 2 and gcd_issue root page 3. There are no
        // indexes and no deletes (so no free pages), so every page after 3 belongs
        // to gcd_issue, a table the opener checks.
        Craft(Sql.Of($"CREATE TABLE gcd_series (id INTEGER PRIMARY KEY, name TEXT); CREATE TABLE gcd_issue (id INTEGER PRIMARY KEY, number TEXT); WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < 2000) INSERT INTO gcd_issue SELECT i, printf('%0100d', i) FROM n"));
        long pageSize;
        long pages;
        using (var check = SqliteSetup.Open(DumpPath, pooling: false))
        {
            pageSize = check.ScalarInt64(Sql.Of($"PRAGMA page_size")) ?? 0;
            pages = check.ScalarInt64(Sql.Of($"PRAGMA page_count")) ?? 0;
        }

        long damaged = pages / 2;
        Assert.True(damaged > 3, $"Only {pages} pages.");
        using (var file = new FileStream(DumpPath, FileMode.Open, FileAccess.Write))
        {
            file.Position = ((damaged - 1) * pageSize) + 8;
            file.Write(Enumerable.Repeat((byte)0xA5, 64).ToArray());
        }

        var ex = Assert.Throws<UntrustedDatabaseException>(() => UntrustedSqlite.Open(DumpPath, Required, TestContext.Current.CancellationToken));

        Assert.StartsWith("integrity", ex.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Random_bytes_are_refused_as_not_a_database()
    {
        File.WriteAllBytes(DumpPath, RandomNumberGenerator.GetBytes(8192));

        var ex = Assert.Throws<UntrustedDatabaseException>(() => UntrustedSqlite.Open(DumpPath, Required, TestContext.Current.CancellationToken));

        Assert.Equal("not a database", ex.Reason);
        Assert.Contains("it isn't a SQLite database", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_empty_file_is_refused_for_missing_tables()
    {
        File.WriteAllBytes(DumpPath, []);

        var ex = Assert.Throws<UntrustedDatabaseException>(() => UntrustedSqlite.Open(DumpPath, Required, TestContext.Current.CancellationToken));

        Assert.StartsWith("missing table", ex.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void A_stray_journal_beside_the_dump_is_ignored()
    {
        Craft(Sql.Of($"CREATE TABLE gcd_issue (id INTEGER PRIMARY KEY, number TEXT); CREATE TABLE gcd_series (id INTEGER PRIMARY KEY, name TEXT)"));
        string journal = DumpPath + "-journal";
        // A rollback-journal header (magic number, then a record count and nonce) followed by junk.
        byte[] header = [0xd9, 0xd5, 0x05, 0xf9, 0x20, 0xa1, 0x63, 0xd7, 0, 0, 0, 1, 0, 0, 0, 7, 0, 0, 0, 0, 0, 0, 2, 0, 0, 0, 16, 0];
        File.WriteAllBytes(journal, [.. header, .. RandomNumberGenerator.GetBytes(4096)]);
        byte[] dumpBefore = Hash(DumpPath);
        byte[] journalBefore = Hash(journal);

        using (var db = UntrustedSqlite.Open(DumpPath, Required, TestContext.Current.CancellationToken))
        {
            Assert.Equal(0, db.ScalarInt64(Sql.Of($"SELECT count(*) FROM gcd_issue")));
        }

        Assert.Equal(dumpBefore, Hash(DumpPath));
        Assert.Equal(journalBefore, Hash(journal));
    }

    [Fact]
    public void A_cancelled_token_stops_before_anything_opens()
    {
        Craft(Sql.Of($"CREATE TABLE gcd_issue (id INTEGER PRIMARY KEY, number TEXT); CREATE TABLE gcd_series (id INTEGER PRIMARY KEY, name TEXT)"));

        Assert.Throws<OperationCanceledException>(() => UntrustedSqlite.Open(DumpPath, Required, new CancellationToken(canceled: true)));

        File.Delete(DumpPath); // nothing holds the file
        Assert.False(File.Exists(DumpPath));
    }

    [Fact]
    public void The_defenses_are_switched_on()
    {
        Craft(Sql.Of($"CREATE TABLE gcd_issue (id INTEGER PRIMARY KEY, number TEXT); CREATE TABLE gcd_series (id INTEGER PRIMARY KEY, name TEXT)"));

        using var db = UntrustedSqlite.Open(DumpPath, Required, TestContext.Current.CancellationToken);
        sqlite3 handle = db.Handle!;

        Assert.Equal(1, ReadConfig(handle, raw.SQLITE_DBCONFIG_DEFENSIVE));
        Assert.Equal(0, ReadConfig(handle, raw.SQLITE_DBCONFIG_ENABLE_TRIGGER));
        Assert.Equal(0, ReadConfig(handle, raw.SQLITE_DBCONFIG_ENABLE_VIEW));
        Assert.Equal(0, ReadConfig(handle, raw.SQLITE_DBCONFIG_TRUSTED_SCHEMA));
        Assert.Equal(0, raw.sqlite3_limit(handle, raw.SQLITE_LIMIT_ATTACHED, -1));
        Assert.Equal(1, db.ScalarInt64(Sql.Of($"PRAGMA query_only")));
    }

    private static int ReadConfig(sqlite3 handle, int option)
    {
        Assert.Equal(raw.SQLITE_OK, raw.sqlite3_db_config(handle, option, -1, out int value));
        return value;
    }

    private static void AssertReadOnly(SqliteConnection db)
    {
        var ex = Assert.Throws<SqliteException>(() => db.Execute(Sql.Of($"INSERT INTO gcd_issue (id, number) VALUES (99, '99')")));
        Assert.Equal(raw.SQLITE_READONLY, ex.SqliteErrorCode);
    }

    private static byte[] Hash(string path)
    {
        return SHA256.HashData(File.ReadAllBytes(path));
    }

    private void Craft(SqlStatement sql)
    {
        using var db = SqliteSetup.Open(DumpPath, pooling: false);
        db.Execute(sql);
    }

    private void AssertRefused(string reason)
    {
        var ex = Assert.Throws<UntrustedDatabaseException>(() => UntrustedSqlite.Open(DumpPath, Required, TestContext.Current.CancellationToken));

        Assert.Equal(reason, ex.Reason);
        Assert.Equal($"This file can't be used as a GCD dump: {reason}. It may be damaged, or newer or older than this version of Weekly Haul supports.", ex.Message);
    }
}
