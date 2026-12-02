namespace PullList.Data.Tests;

public sealed class SelfCheckTests
{
    private static HashSet<string> SelfCheckFolders()
    {
        return [.. Directory.GetDirectories(Path.GetTempPath(), "pulllist-selfcheck-*")];
    }

    [Fact]
    public void Passes_and_removes_its_temp_folder()
    {
        var before = SelfCheckFolders();
        using var output = new StringWriter();

        bool passed = SelfCheck.Run(output);

        Assert.True(passed, output.ToString());
        Assert.EndsWith($"self-check passed (SQLite {SelfCheck.ExpectedSqliteVersion}){Environment.NewLine}", output.ToString(), StringComparison.Ordinal);
        Assert.Equal(5, output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.Equal(before, SelfCheckFolders());
    }

    [Fact]
    public void Rejects_a_null_writer()
    {
        Assert.Throws<ArgumentNullException>(() => SelfCheck.Run(null!));
    }
}
