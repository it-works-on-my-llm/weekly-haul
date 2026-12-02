using Microsoft.Data.Sqlite;

namespace PullList.Data.Tests;

/// <summary>A real SQLite file in its own temp folder, deleted on dispose.</summary>
internal sealed class TempDatabase : IDisposable
{
    private readonly string _folder;

    public TempDatabase()
    {
        _folder = Path.Combine(Path.GetTempPath(), "pulllist-data-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
        FilePath = Path.Combine(_folder, "test.db");
        Connection = SqliteSetup.Open(FilePath);
    }

    public string FilePath { get; }

    public SqliteConnection Connection { get; }

    /// <summary>Closes the connection and releases the pooled file handle.</summary>
    public void Close()
    {
        Connection.Close();
        SqliteConnection.ClearPool(Connection);
    }

    public void Dispose()
    {
        Close();
        Connection.Dispose();
        Directory.Delete(_folder, recursive: true);
    }
}
