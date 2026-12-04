using System.Security.Cryptography;

namespace PullList.Data.Tests;

public sealed class UserSchemaUpgradeTests : IDisposable
{
    // Sample-row counts per fixture, in the order of RowCounts' query.
    private static readonly Dictionary<string, string> ExpectedRows = new()
    {
        ["user-v1.db"] = "item_ref 2, shelf_profile 1, shelf_profile_default 2, shelf_profile_choice 2, bookmarked_week 1, setting 1",
    };

    private readonly TempUserFolder _temp = new();

    public void Dispose()
    {
        _temp.Dispose();
    }

    [Fact]
    public void Every_fixture_upgrades_to_the_newest_schema_with_its_data()
    {
        string[] fixtures = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Fixtures", "user-db"), "user-v*.db");
        Assert.NotEmpty(fixtures);

        foreach (string fixture in fixtures)
        {
            string name = Path.GetFileName(fixture);
            Assert.True(ExpectedRows.ContainsKey(name), $"Add the expected row counts for {name}.");
            byte[] original = SHA256.HashData(File.ReadAllBytes(fixture));
            string copy = _temp.NewPath(name);
            File.Copy(fixture, copy); // never open a fixture in place

            UserDatabase.Upgrade(copy);

            using var db = UserDatabase.Open(copy);
            Assert.Equal(UserSchema.Migrations.Count, db.ScalarInt64(Sql.Of($"PRAGMA user_version")));
            Assert.Empty(db.Query(Sql.Of($"PRAGMA foreign_key_check"), r => r.GetString(0)));
            Assert.Equal("ok", db.ScalarString(Sql.Of($"PRAGMA integrity_check")));
            Assert.Equal(UserDatabase.ApplicationId, db.ScalarInt64(Sql.Of($"PRAGMA application_id")));
            Assert.Equal(ExpectedRows[name], RowCounts(db));
            Assert.Equal(original, SHA256.HashData(File.ReadAllBytes(fixture)));
        }
    }

    private static string RowCounts(Microsoft.Data.Sqlite.SqliteConnection db)
    {
        return db.Query(
            Sql.Of($"SELECT 'item_ref ' || (SELECT count(*) FROM item_ref) || ', shelf_profile ' || (SELECT count(*) FROM shelf_profile) || ', shelf_profile_default ' || (SELECT count(*) FROM shelf_profile_default) || ', shelf_profile_choice ' || (SELECT count(*) FROM shelf_profile_choice) || ', bookmarked_week ' || (SELECT count(*) FROM bookmarked_week) || ', setting ' || (SELECT count(*) FROM setting)"),
            r => r.GetString(0)).Single();
    }
}
