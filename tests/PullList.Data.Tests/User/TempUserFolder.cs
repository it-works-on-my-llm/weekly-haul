using Microsoft.Data.Sqlite;

namespace PullList.Data.Tests;

/// <summary>A temp folder for user.db files; clears their pools so Windows can delete them, WAL files included.</summary>
internal sealed class TempUserFolder : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("pulllist-userschema-tests-");
    private readonly List<string> _paths = [];

    public string NewPath(string name)
    {
        string path = Path.Combine(_folder.FullName, name);
        _paths.Add(path);
        return path;
    }

    public void Dispose()
    {
        foreach (string path in _paths)
        {
            using var pool = new SqliteConnection(UserDatabase.ConnectionString(path).ConnectionString);
            SqliteConnection.ClearPool(pool);
        }

        _folder.Delete(recursive: true);
    }
}
