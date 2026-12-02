namespace PullList.Data.Tests;

public sealed class SqliteSetupTests
{
    [Fact]
    public void Uses_the_bundled_sqlite_version()
    {
        using var db = new TempDatabase();
        using var command = db.Connection.CreateCommand();
        command.CommandText = "SELECT sqlite_version()";

        // The version of the native "SQLite" package that SQLitePCLRaw.bundle_e_sqlite3
        // brings in. A SQLite bump must update this on purpose.
        Assert.Equal("3.53.4", command.ExecuteScalar());
    }

    [Fact]
    public void Open_creates_the_file()
    {
        using var db = new TempDatabase();

        Assert.True(File.Exists(db.FilePath));
    }

    [Fact]
    public void Open_rejects_a_missing_path()
    {
        Assert.Throws<ArgumentNullException>(() => SqliteSetup.Open(null!));
        Assert.Throws<ArgumentException>(() => SqliteSetup.Open(" "));
    }

    [Fact]
    public void Initializing_twice_is_harmless()
    {
        SqliteSetup.EnsureInitialized();
        SqliteSetup.EnsureInitialized();
    }
}
