using System.Globalization;
using Microsoft.Data.Sqlite;

namespace PullList.Data.Tests;

public sealed class UserDatabaseTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("pulllist-userdb-tests-");
    private readonly List<SqliteConnection> _opened = [];

    private string UserPath => Path.Combine(_folder.FullName, "user.db");

    public void Dispose()
    {
        // Clear the pools so Windows can delete the files, -wal and -shm included.
        foreach (var connection in _opened)
        {
            connection.Close();
            SqliteConnection.ClearPool(connection);
            connection.Dispose();
        }

        // Also the user.db pool, which holds connections the tests didn't keep (a refused open, say).
        using (var userPool = new SqliteConnection(UserDatabase.ConnectionString(UserPath).ConnectionString))
        {
            SqliteConnection.ClearPool(userPool);
        }

        _folder.Delete(recursive: true);
    }

    [Fact]
    public void A_new_file_gets_the_id_and_every_setting()
    {
        var db = Track(UserDatabase.Open(UserPath));

        Assert.Equal(UserDatabase.ApplicationId, db.ScalarInt64(Sql.Of($"PRAGMA application_id")));
        Assert.Equal("wal", db.ScalarString(Sql.Of($"PRAGMA journal_mode")));
        Assert.Equal(2, db.ScalarInt64(Sql.Of($"PRAGMA synchronous")));
        Assert.Equal(1, db.ScalarInt64(Sql.Of($"PRAGMA foreign_keys")));
        Assert.Equal(5000, db.ScalarInt64(Sql.Of($"PRAGMA busy_timeout")));
        Assert.Equal(0, db.ScalarInt64(Sql.Of($"PRAGMA trusted_schema")));

        using var plain = Track(SqliteSetup.Open(UserPath, pooling: false));
        Assert.Equal("wal", plain.ScalarString(Sql.Of($"PRAGMA journal_mode")));
    }

    [Fact]
    public void The_id_in_the_sql_text_matches_ApplicationId()
    {
        string digits = UserDatabase.SetApplicationId.Text.Split('=')[1].Trim();

        Assert.Equal(UserDatabase.ApplicationId, int.Parse(digits, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Foreign_keys_come_back_on_after_a_pooled_connection_turned_them_off()
    {
        // The user.db pool (URI connections) is separate from the plain-path pool,
        // so turn foreign keys off on a connection from that pool.
        using (var pooled = UserDatabase.Open(UserPath))
        {
            pooled.Execute(Sql.Of($"PRAGMA foreign_keys = OFF"));
        }

        var db = Track(UserDatabase.Open(UserPath));

        Assert.Equal(1, db.ScalarInt64(Sql.Of($"PRAGMA foreign_keys")));
    }

    [Fact]
    public void A_user_db_in_a_folder_with_a_space_and_a_hash_opens_with_every_setting()
    {
        string path = Path.Combine(Directory.CreateDirectory(Path.Combine(_folder.FullName, "my #1 data")).FullName, "user.db");

        var db = Track(UserDatabase.Open(path));

        Assert.True(File.Exists(path));
        Assert.Equal(UserDatabase.ApplicationId, db.ScalarInt64(Sql.Of($"PRAGMA application_id")));
        Assert.Equal("wal", db.ScalarString(Sql.Of($"PRAGMA journal_mode")));
        Assert.Equal(2, db.ScalarInt64(Sql.Of($"PRAGMA synchronous")));
        Assert.Equal(1, db.ScalarInt64(Sql.Of($"PRAGMA foreign_keys")));
        Assert.Equal(5000, db.ScalarInt64(Sql.Of($"PRAGMA busy_timeout")));
        Assert.Equal(0, db.ScalarInt64(Sql.Of($"PRAGMA trusted_schema")));
    }

    [Fact]
    public void An_existing_weekly_haul_file_reopens()
    {
        var first = Track(UserDatabase.Open(UserPath));
        first.Execute(Sql.Of($"CREATE TABLE note (id INTEGER PRIMARY KEY)"));
        first.Close();
        SqliteConnection.ClearPool(first);

        var again = Track(UserDatabase.Open(UserPath));

        Assert.Equal(0, again.ScalarInt64(Sql.Of($"SELECT count(*) FROM note")));
    }

    [Fact]
    public void A_file_with_another_application_id_is_refused_and_left_alone()
    {
        MakeForeignFile(Sql.Of($"PRAGMA application_id = 42"));

        AssertRefusedAndUnchanged();
    }

    [Fact]
    public void A_file_with_no_id_but_tables_is_refused_and_left_alone()
    {
        MakeForeignFile(Sql.Of($"SELECT 1"));

        AssertRefusedAndUnchanged();
    }

    [Fact]
    public void A_releases_file_is_attached_read_only()
    {
        string releases = MakeReleasesFile(_folder.FullName);

        var db = Track(UserDatabase.Open(UserPath, releases));

        Assert.Equal("Daredevil", db.ScalarString(Sql.Of($"SELECT title FROM rel.series")));
        var ex = Assert.Throws<SqliteException>(() => db.Execute(Sql.Of($"INSERT INTO rel.series (id, title) VALUES (2, 'X-Men')")));
        Assert.Equal(8, ex.SqliteErrorCode); // SQLITE_READONLY
    }

    [Fact]
    public void Opening_twice_replaces_the_attachment_left_on_the_pooled_connection()
    {
        string releases = MakeReleasesFile(_folder.FullName);
        UserDatabase.Open(UserPath, releases).Dispose(); // back to the pool, still attached

        var db = Track(UserDatabase.Open(UserPath, releases));

        Assert.Equal("Daredevil", db.ScalarString(Sql.Of($"SELECT title FROM rel.series")));
    }

    [Fact]
    public void A_releases_path_with_a_space_and_a_hash_works()
    {
        string releases = MakeReleasesFile(Directory.CreateDirectory(Path.Combine(_folder.FullName, "my #1 folder")).FullName);

        var db = Track(UserDatabase.Open(UserPath, releases));

        Assert.Equal("Daredevil", db.ScalarString(Sql.Of($"SELECT title FROM rel.series")));
    }

    [Theory]
    [InlineData("/home/a b/r#1?x%.db", '/', "file:///home/a%20b/r%231%3Fx%25.db")]
    [InlineData(@"C:\Users\a b\r#1.db", '\\', "file:///C:/Users/a%20b/r%231.db")]
    [InlineData("/tmp/é.db", '/', "file:///tmp/%C3%A9.db")]
    public void File_uris_are_escaped(string path, char separator, string expected)
    {
        Assert.Equal(expected, UserDatabase.ToFileUri(path, separator));
    }

    [Fact]
    public void Optimize_runs()
    {
        var db = Track(UserDatabase.Open(UserPath));

        UserDatabase.Optimize(db);
    }

    private static byte[] FileBytes(string path)
    {
        // Windows: a pooled connection may still have the file open, so share read and write.
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    private string MakeReleasesFile(string folder)
    {
        string path = Path.Combine(folder, "releases.db");
        var releases = Track(SqliteSetup.Open(path));
        releases.Execute(Sql.Of($"CREATE TABLE series (id INTEGER PRIMARY KEY, title TEXT NOT NULL)"));
        releases.Execute(Sql.Of($"INSERT INTO series (id, title) VALUES (1, 'Daredevil')"));
        releases.Close();
        SqliteConnection.ClearPool(releases);
        return path;
    }

    private void MakeForeignFile(SqlStatement extra)
    {
        var other = Track(SqliteSetup.Open(UserPath));
        other.Execute(Sql.Of($"CREATE TABLE stuff (id INTEGER PRIMARY KEY)"));
        other.Execute(extra);
        other.Close();
        SqliteConnection.ClearPool(other);
    }

    private void AssertRefusedAndUnchanged()
    {
        byte[] before = FileBytes(UserPath);

        var ex = Assert.Throws<InvalidDataException>(() => UserDatabase.Open(UserPath));

        Assert.Equal("This file isn't a Weekly Haul user database, so it wasn't opened or changed.", ex.Message);
        Assert.Equal(before, FileBytes(UserPath));
        Assert.False(File.Exists(UserPath + "-wal"));
    }

    private SqliteConnection Track(SqliteConnection connection)
    {
        _opened.Add(connection);
        return connection;
    }
}
