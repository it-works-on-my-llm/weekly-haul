namespace PullList.Data.Tests;

public sealed class SelfCheckTests
{
    private static HashSet<string> SelfCheckFolders()
    {
        return [.. Directory.GetDirectories(Path.GetTempPath(), "pulllist-selfcheck-*")];
    }

    // The step's databases and backups belong in its folder, never loose in the temp root.
    private static HashSet<string> MigrationFilesInTempRoot()
    {
        string temp = Path.GetTempPath();
        return [.. Directory.GetFiles(temp, "*.bak-v*"), .. Directory.GetFiles(temp, "migrations.db*"), .. Directory.GetFiles(temp, "upgrade.db*")];
    }

    [Fact]
    public void Passes_and_removes_its_temp_folder()
    {
        var before = SelfCheckFolders();
        using var output = new StringWriter();

        bool passed = SelfCheck.Run(output);

        Assert.True(passed, output.ToString());
        Assert.EndsWith($"self-check passed (SQLite {SelfCheck.ExpectedSqliteVersion}){Environment.NewLine}", output.ToString(), StringComparison.Ordinal);
        Assert.Equal(6, output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.Equal(before, SelfCheckFolders());
    }

    [Fact]
    public void Checks_migrations_and_leaves_no_database_or_backup_behind()
    {
        var before = SelfCheckFolders();
        var filesBefore = MigrationFilesInTempRoot();
        using var output = new StringWriter();

        bool passed = SelfCheck.Run(output);

        Assert.True(passed, output.ToString());
        Assert.Contains($"ok: migrations (new database to v2, rerun, v1 to v2 upgrade with a backup){Environment.NewLine}", output.ToString(), StringComparison.Ordinal);
        Assert.Equal(before, SelfCheckFolders());
        Assert.Equal(filesBefore, MigrationFilesInTempRoot());
    }

    [Fact]
    public void Rejects_a_null_writer()
    {
        Assert.Throws<ArgumentNullException>(() => SelfCheck.Run(null!));
    }
}
