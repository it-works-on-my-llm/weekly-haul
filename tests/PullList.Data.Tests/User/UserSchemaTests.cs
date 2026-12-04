using Microsoft.Data.Sqlite;

namespace PullList.Data.Tests;

public sealed class UserSchemaTests : IDisposable
{
    private readonly TempUserFolder _temp = new();
    private readonly string _path;

    public UserSchemaTests()
    {
        _path = _temp.NewPath("user.db");
        UserDatabase.Upgrade(_path);
    }

    public void Dispose()
    {
        _temp.Dispose();
    }

    [Fact]
    public void Upgrade_builds_v1_on_a_new_file()
    {
        string path = _temp.NewPath("new.db");

        var result = UserDatabase.Upgrade(path);

        Assert.Equal(new MigrationResult(0, 1, null), result);
        using var db = UserDatabase.Open(path);
        Assert.Equal(1, db.ScalarInt64(Sql.Of($"PRAGMA user_version")));
        Assert.Equal(UserDatabase.ApplicationId, db.ScalarInt64(Sql.Of($"PRAGMA application_id")));
        Assert.Equal(0, db.ScalarInt64(Sql.Of($"SELECT count(*) FROM pragma_table_list WHERE schema = 'main' AND type = 'table' AND substr(name, 1, 7) <> 'sqlite_' AND strict = 0")));
        var names = db.Query(Sql.Of($"SELECT name FROM sqlite_schema WHERE type IN ('table', 'index') AND substr(name, 1, 7) <> 'sqlite_' ORDER BY name"), r => r.GetString(0));
        Assert.Equal(["bookmarked_week", "item_ref", "item_ref_fingerprint", "item_ref_problem", "setting", "shelf_profile", "shelf_profile_choice", "shelf_profile_default"], names);
    }

    [Fact]
    public void Item_refs_are_unique_per_source_kind_and_id_and_status_defaults_to_ok()
    {
        using var db = UserDatabase.Open(_path);
        db.Execute(Sql.Of($"INSERT INTO item_ref (source, kind, source_id, snap_title, created_at) VALUES ('gcd', 'issue', '1', 'A', '2026-12-03T10:00:00Z')"));

        Assert.Equal("ok", db.ScalarString(Sql.Of($"SELECT status FROM item_ref")));
        AssertRefused(db, Sql.Of($"INSERT INTO item_ref (source, kind, source_id, snap_title, created_at) VALUES ('gcd', 'issue', '1', 'B', '2026-12-03T10:00:00Z')"));
    }

    [Fact]
    public void Item_refs_refuse_a_bad_kind_status_or_timestamp()
    {
        using var db = UserDatabase.Open(_path);

        AssertRefused(db, Sql.Of($"INSERT INTO item_ref (source, kind, source_id, snap_title, created_at) VALUES ('gcd', 'comic', '1', 'A', '2026-12-03T10:00:00Z')"));
        AssertRefused(db, Sql.Of($"INSERT INTO item_ref (source, kind, source_id, snap_title, status, created_at) VALUES ('gcd', 'issue', '1', 'A', 'gone', '2026-12-03T10:00:00Z')"));
        AssertRefused(db, Sql.Of($"INSERT INTO item_ref (source, kind, source_id, snap_title, created_at) VALUES ('gcd', 'issue', '1', 'A', '2026-12-03 10:00:00')"));
        db.Execute(Sql.Of($"INSERT INTO item_ref (source, kind, source_id, snap_title, created_at) VALUES ('gcd', 'issue', '1', 'A', '2026-12-03T10:00:00Z')"));
    }

    [Fact]
    public void Item_ref_key_dates_may_be_a_year_a_month_or_a_day()
    {
        using var db = UserDatabase.Open(_path);

        db.Execute(Sql.Of($"INSERT INTO item_ref (source, kind, source_id, snap_title, snap_key_date, created_at) VALUES ('gcd', 'issue', '1', 'A', '1991', '2026-12-03T10:00:00Z')"));
        db.Execute(Sql.Of($"INSERT INTO item_ref (source, kind, source_id, snap_title, snap_key_date, created_at) VALUES ('gcd', 'issue', '2', 'A', '1991-07', '2026-12-03T10:00:00Z')"));
        db.Execute(Sql.Of($"INSERT INTO item_ref (source, kind, source_id, snap_title, snap_key_date, created_at) VALUES ('gcd', 'issue', '3', 'A', '1991-07-15', '2026-12-03T10:00:00Z')"));
        AssertRefused(db, Sql.Of($"INSERT INTO item_ref (source, kind, source_id, snap_title, snap_key_date, created_at) VALUES ('gcd', 'issue', '4', 'A', '91-07', '2026-12-03T10:00:00Z')"));
    }

    [Fact]
    public void Deleting_a_profile_removes_its_defaults_and_choices()
    {
        using var db = UserDatabase.Open(_path);
        AddProfile(db);
        db.Execute(Sql.Of($"INSERT INTO shelf_profile_default (profile_id, kind, show) VALUES (1, 'language', 0)"));
        db.Execute(Sql.Of($"INSERT INTO shelf_profile_choice (profile_id, kind, choice_key, show) VALUES (1, 'language', 'en', 1)"));

        db.Execute(Sql.Of($"DELETE FROM shelf_profile WHERE profile_id = 1"));

        Assert.Equal(0, db.ScalarInt64(Sql.Of($"SELECT count(*) FROM shelf_profile_default")));
        Assert.Equal(0, db.ScalarInt64(Sql.Of($"SELECT count(*) FROM shelf_profile_choice")));
    }

    [Fact]
    public void Profiles_refuse_a_bad_kind_show_value_blank_or_duplicate_name()
    {
        using var db = UserDatabase.Open(_path);
        AddProfile(db);

        AssertRefused(db, Sql.Of($"INSERT INTO shelf_profile_default (profile_id, kind, show) VALUES (1, 'colour', 0)"));
        AssertRefused(db, Sql.Of($"INSERT INTO shelf_profile_choice (profile_id, kind, choice_key, show) VALUES (1, 'language', 'en', 2)"));
        AssertRefused(db, Sql.Of($"INSERT INTO shelf_profile (name, created_at, updated_at) VALUES ('  ', '2026-12-03T10:00:00Z', '2026-12-03T10:00:00Z')"));
        AssertRefused(db, Sql.Of($"INSERT INTO shelf_profile (name, created_at, updated_at) VALUES ('Mine', '2026-12-03T10:00:00Z', '2026-12-03T10:00:00Z')"));
    }

    [Fact]
    public void Bookmarked_weeks_must_be_real_mondays()
    {
        using var db = UserDatabase.Open(_path);

        db.Execute(Sql.Of($"INSERT INTO bookmarked_week (week_start, created_at) VALUES ('2026-11-30', '2026-12-03T10:00:00Z')"));
        AssertRefused(db, Sql.Of($"INSERT INTO bookmarked_week (week_start, created_at) VALUES ('2026-12-01', '2026-12-03T10:00:00Z')"));
        AssertRefused(db, Sql.Of($"INSERT INTO bookmarked_week (week_start, created_at) VALUES ('2026-02-30', '2026-12-03T10:00:00Z')"));
    }

    [Fact]
    public void Settings_round_trip_and_need_a_name()
    {
        using var db = UserDatabase.Open(_path);

        db.Execute(Sql.Of($"INSERT INTO setting (name, value) VALUES ('theme', 'dark')"));

        Assert.Equal("dark", db.ScalarString(Sql.Of($"SELECT value FROM setting WHERE name = 'theme'")));
        AssertRefused(db, Sql.Of($"INSERT INTO setting (name, value) VALUES ('', 'x')"));
    }

    private static void AddProfile(SqliteConnection db)
    {
        db.Execute(Sql.Of($"INSERT INTO shelf_profile (profile_id, name, created_at, updated_at) VALUES (1, 'Mine', '2026-12-03T10:00:00Z', '2026-12-03T10:00:00Z')"));
    }

    private static void AssertRefused(SqliteConnection db, SqlStatement insert)
    {
        var ex = Assert.Throws<SqliteException>(() => db.Execute(insert));
        Assert.Equal(19, ex.SqliteErrorCode); // SQLITE_CONSTRAINT
    }
}
