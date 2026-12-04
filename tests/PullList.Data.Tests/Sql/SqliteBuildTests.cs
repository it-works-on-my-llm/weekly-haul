namespace PullList.Data.Tests;

/// <summary>Pins the build options of the SQLite library the app bundles.</summary>
public sealed class SqliteBuildTests : IDisposable
{
    private readonly TempDatabase _db = new();

    public void Dispose()
    {
        _db.Dispose();
    }

    [Fact]
    public void Full_text_search_5_is_built_in()
    {
        Assert.Contains("ENABLE_FTS5", CompileOptions());
    }

    [Fact]
    public void Foreign_keys_are_on_by_default()
    {
        // True for the bundled build today. A package bump must not change it
        // silently: code that relies on the default would change behavior.
        Assert.Contains("DEFAULT_FOREIGN_KEYS", CompileOptions());
    }

    [Fact]
    public void A_fresh_connection_reports_foreign_keys_as_the_build_option_says()
    {
        long expected = CompileOptions().Contains("DEFAULT_FOREIGN_KEYS") ? 1 : 0;

        using var fresh = SqliteSetup.Open(_db.FilePath, pooling: false);

        Assert.Equal(expected, fresh.ScalarInt64(Sql.Of($"PRAGMA foreign_keys")));
    }

    private List<string> CompileOptions()
    {
        return _db.Connection.Query(Sql.Of($"PRAGMA compile_options"), r => r.GetString(0));
    }
}
