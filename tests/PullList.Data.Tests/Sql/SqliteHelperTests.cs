using System.Globalization;
using Microsoft.Data.Sqlite;

namespace PullList.Data.Tests;

public sealed class SqliteHelperTests : IDisposable
{
    private readonly TempDatabase _db = new();

    public SqliteHelperTests()
    {
        Db.Execute(Sql.Of($"CREATE TABLE t (id INTEGER PRIMARY KEY, name TEXT, n INTEGER, x REAL, flag INTEGER, day TEXT)"));
    }

    private SqliteConnection Db => _db.Connection;

    public void Dispose()
    {
        _db.Dispose();
    }

    private string? NameOf(long id)
    {
        return Db.ScalarString(Sql.Of($"SELECT name FROM t WHERE id = {id}"));
    }

    [Fact]
    public void Injection_text_is_stored_as_data()
    {
        string hostile = "'; DROP TABLE t; --";

        Db.Execute(Sql.Of($"INSERT INTO t (id, name) VALUES (1, {hostile})"));

        Assert.Equal(hostile, NameOf(1));
        Assert.Equal(1, Db.ScalarInt64(Sql.Of($"SELECT count(*) FROM sqlite_master WHERE type = 'table' AND name = 't'")));
    }

    [Theory]
    [InlineData("Araña")]
    [InlineData("½")]
    [InlineData("X-Men")]
    [InlineData(null)]
    public void Text_round_trips(string? name)
    {
        Db.Execute(Sql.Of($"INSERT INTO t (id, name) VALUES (1, {name})"));

        Assert.Equal(name, Db.QuerySingleOrDefault(Sql.Of($"SELECT name FROM t"), r => r.GetNullableString(0)));
    }

    [Fact]
    public void Numbers_and_flags_round_trip()
    {
        int? noInt = null;
        long? noLong = null;
        double? noDouble = null;
        Db.Execute(Sql.Of($"INSERT INTO t (id, n, x, flag) VALUES (1, {int.MinValue}, {-0.25}, {true}), (2, {int.MaxValue}, {1.5e300}, {false})"));
        Db.Execute(Sql.Of($"INSERT INTO t (id, n, x, flag) VALUES (3, {long.MinValue}, {(double?)2.5}, {(bool?)false}), (4, {long.MaxValue}, {noDouble}, {(bool?)null})"));
        Db.Execute(Sql.Of($"INSERT INTO t (id, n) VALUES (5, {(int?)42}), (6, {noInt}), (7, {(long?)-1}), (8, {noLong})"));

        var rows = Db.Query(Sql.Of($"SELECT n, x, flag FROM t ORDER BY id"), r => (r.GetNullableInt64(0), r.IsDBNull(1) ? (double?)null : r.GetDouble(1), r.GetNullableInt64(2)));

        Assert.Equal(
            [
                (int.MinValue, -0.25, 1), (int.MaxValue, 1.5e300, 0), (long.MinValue, 2.5, 0), (long.MaxValue, null, null),
                (42, null, null), (null, null, null), (-1, null, null), (null, null, null),
            ],
            rows);
    }

    [Fact]
    public void Dates_round_trip()
    {
        DateOnly? noDate = null;
        Db.Execute(Sql.Of($"INSERT INTO t (id, day) VALUES (1, {new DateOnly(1999, 1, 5)}), (2, {noDate}), (3, {(DateOnly?)new DateOnly(2026, 12, 1)})"));

        var days = Db.Query(Sql.Of($"SELECT day FROM t ORDER BY id"), r => r.GetNullableDateOnly(0));

        Assert.Equal([new DateOnly(1999, 1, 5), null, new DateOnly(2026, 12, 1)], days);
        Assert.Equal(new DateOnly(1999, 1, 5), Db.QuerySingleOrDefault(Sql.Of($"SELECT day FROM t WHERE id = 1"), r => r.GetDateOnly(0)));
    }

    [Fact]
    public void Date_text_does_not_depend_on_culture()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            // Thai uses the Buddhist calendar: 1999 would be 2542 if the culture leaked in.
            CultureInfo.CurrentCulture = new CultureInfo("th-TH");
            Db.Execute(Sql.Of($"INSERT INTO t (id, day) VALUES (1, {new DateOnly(1999, 1, 5)})"));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }

        Assert.Equal("1999-01-05", Db.ScalarString(Sql.Of($"SELECT day FROM t")));
    }

    [Theory]
    [InlineData("1999-1-5")]
    [InlineData("05/01/1999")]
    public void Dates_must_be_exactly_yyyy_MM_dd(string text)
    {
        Db.Execute(Sql.Of($"INSERT INTO t (id, day) VALUES (1, {text})"));

        Assert.Throws<FormatException>(() => Db.Query(Sql.Of($"SELECT day FROM t"), r => r.GetDateOnly(0)));
        Assert.Throws<FormatException>(() => Db.Query(Sql.Of($"SELECT day FROM t"), r => r.GetNullableDateOnly(0)));
    }

    [Fact]
    public void Query_maps_rows_in_order()
    {
        Db.Execute(Sql.Of($"INSERT INTO t (id, name) VALUES (1, 'b'), (2, 'c'), (3, 'a')"));

        Assert.Equal(["a", "b", "c"], Db.Query(Sql.Of($"SELECT name FROM t ORDER BY name"), r => r.GetString(0)));
        Assert.Equal(["a", "c", "b"], Db.Query(Sql.Of($"SELECT name FROM t ORDER BY id DESC"), r => r.GetString(0)));
    }

    [Fact]
    public void Query_single_or_default_needs_at_most_one_row()
    {
        Db.Execute(Sql.Of($"INSERT INTO t (id, name) VALUES (1, 'a'), (2, 'b')"));

        Assert.Null(Db.QuerySingleOrDefault(Sql.Of($"SELECT name FROM t WHERE id = {99}"), r => r.GetString(0)));
        Assert.Equal(0L, Db.QuerySingleOrDefault(Sql.Of($"SELECT id FROM t WHERE id = {99}"), r => r.GetInt64(0)));
        Assert.Equal("b", Db.QuerySingleOrDefault(Sql.Of($"SELECT name FROM t WHERE id = {2}"), r => r.GetString(0)));
        Assert.Throws<InvalidOperationException>(() => Db.QuerySingleOrDefault(Sql.Of($"SELECT name FROM t ORDER BY id"), r => r.GetString(0)));
    }

    [Fact]
    public void Execute_returns_rows_affected()
    {
        Assert.Equal(3, Db.Execute(Sql.Of($"INSERT INTO t (id, n) VALUES (1, 1), (2, 1), (3, 2)")));
        Assert.Equal(2, Db.Execute(Sql.Of($"UPDATE t SET name = 'x' WHERE n = {1}")));
        Assert.Equal(0, Db.Execute(Sql.Of($"DELETE FROM t WHERE n = {9}")));
    }

    [Fact]
    public void Scalars_read_values_and_null()
    {
        Db.Execute(Sql.Of($"INSERT INTO t (id, name, n) VALUES (1, 'a', 5), (2, NULL, NULL)"));

        Assert.Equal(5, Db.ScalarInt64(Sql.Of($"SELECT n FROM t WHERE id = 1")));
        Assert.Null(Db.ScalarInt64(Sql.Of($"SELECT n FROM t WHERE id = 2")));
        Assert.Null(Db.ScalarInt64(Sql.Of($"SELECT n FROM t WHERE id = 99")));
        Assert.Equal("a", NameOf(1));
        Assert.Null(NameOf(2));
        Assert.Null(NameOf(99));
    }

    [Fact]
    public void A_rolled_back_transaction_leaves_no_rows()
    {
        using (var transaction = Db.BeginTransaction())
        {
            Db.Execute(Sql.Of($"INSERT INTO t (id, name) VALUES (1, 'a')"), transaction);
            Assert.Equal(1, Db.ScalarInt64(Sql.Of($"SELECT count(*) FROM t"), transaction));
            transaction.Rollback();
        }

        Assert.Equal(0, Db.ScalarInt64(Sql.Of($"SELECT count(*) FROM t")));
    }

    [Fact]
    public void Helpers_leave_no_command_or_reader_open()
    {
        Db.Execute(Sql.Of($"INSERT INTO t (id, name) VALUES (1, 'a'), (2, 'b')"));
        Db.Query(Sql.Of($"SELECT name FROM t"), r => r.GetString(0));
        Db.ScalarInt64(Sql.Of($"SELECT id FROM t"));
        Assert.Throws<InvalidOperationException>(() => Db.QuerySingleOrDefault(Sql.Of($"SELECT name FROM t"), r => r.GetString(0)));
        Assert.Throws<FormatException>(() => Db.Query(Sql.Of($"SELECT name FROM t"), r => r.GetDateOnly(0)));

        // A statement left mid-read would lock the table and make this fail.
        Db.Execute(Sql.Of($"DROP TABLE t"));
        _db.Close();
        File.Delete(_db.FilePath);

        Assert.False(File.Exists(_db.FilePath));
    }

    [Fact]
    public void Rejects_null_arguments()
    {
        var statement = Sql.Of($"SELECT 1");

        Assert.Throws<ArgumentNullException>(() => ((SqliteConnection)null!).Execute(statement));
        Assert.Throws<ArgumentNullException>(() => Db.Execute(null!));
        Assert.Throws<ArgumentNullException>(() => Db.Query<int>(statement, null!));
        Assert.Throws<ArgumentNullException>(() => Db.QuerySingleOrDefault<int>(statement, null!));
        Assert.Throws<ArgumentNullException>(() => Db.ScalarInt64(null!));
        Assert.Throws<ArgumentNullException>(() => Db.ScalarString(null!));
        Assert.Throws<ArgumentNullException>(() => SqliteDataReaderExtensions.GetDateOnly(null!, 0));
    }
}
