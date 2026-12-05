using Microsoft.Data.Sqlite;

namespace PullList.Data.Tests;

public sealed class QueryEachTests : IDisposable
{
    private readonly TempDatabase _db = new();

    public QueryEachTests()
    {
        Db.Execute(Sql.Of($"CREATE TABLE t (id INTEGER PRIMARY KEY, name TEXT)"));
        foreach (var (id, name) in new[] { (3L, "c"), (1L, "a"), (5L, "e"), (2L, "b"), (4L, "d") })
        {
            Db.Execute(Sql.Of($"INSERT INTO t (id, name) VALUES ({id}, {name})"));
        }
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private SqliteConnection Db => _db.Connection;

    public void Dispose()
    {
        _db.Dispose();
    }

    [Fact]
    public void Rows_come_in_query_order()
    {
        var rows = Db.QueryEach(Sql.Of($"SELECT id, name FROM t ORDER BY id"), r => (r.GetInt64(0), r.GetString(1)), cancellationToken: Ct);

        Assert.Equal([(1L, "a"), (2L, "b"), (3L, "c"), (4L, "d"), (5L, "e")], rows);
    }

    [Fact]
    public void Nothing_runs_until_enumeration_and_each_enumeration_runs_again()
    {
        var names = Db.QueryEach(Sql.Of($"SELECT name FROM t ORDER BY id"), r => r.GetString(0), cancellationToken: Ct);
        Db.Execute(Sql.Of($"INSERT INTO t (id, name) VALUES (6, 'f')"));

        Assert.Equal(["a", "b", "c", "d", "e", "f"], names);
        Db.Execute(Sql.Of($"DELETE FROM t WHERE id > 2"));
        Assert.Equal(["a", "b"], names);
    }

    [Fact]
    public void Parameters_bind()
    {
        long min = 3;
        string skip = "d";

        var ids = Db.QueryEach(Sql.Of($"SELECT id FROM t WHERE id >= {min} AND name <> {skip} ORDER BY id"), r => r.GetInt64(0), cancellationToken: Ct);

        Assert.Equal([3L, 5L], ids);
    }

    [Fact]
    public void Stopping_early_releases_the_reader()
    {
        var seen = new List<long>();
        foreach (long id in Db.QueryEach(Sql.Of($"SELECT id FROM t ORDER BY id"), r => r.GetInt64(0), cancellationToken: Ct))
        {
            seen.Add(id);
            if (seen.Count == 2)
            {
                break;
            }
        }

        // An open reader would lock the table ("database table is locked").
        Db.Execute(Sql.Of($"DROP TABLE t"));

        Assert.Equal([1L, 2L], seen);
        Assert.Equal(0, Db.ScalarInt64(Sql.Of($"SELECT count(*) FROM sqlite_master WHERE name = 't'")));
    }

    [Fact]
    public void Cancelling_stops_the_read_between_rows()
    {
        using var cts = new CancellationTokenSource();
        var seen = new List<long>();

        Assert.Throws<OperationCanceledException>(void () =>
        {
            foreach (long id in Db.QueryEach(Sql.Of($"SELECT id FROM t ORDER BY id"), r => r.GetInt64(0), cancellationToken: cts.Token))
            {
                seen.Add(id);
                if (id == 2)
                {
                    cts.Cancel();
                }
            }
        });

        Assert.Equal([1L, 2L], seen);
        Db.Execute(Sql.Of($"DROP TABLE t"));
    }

    [Fact]
    public void An_already_cancelled_token_reads_nothing()
    {
        var rows = Db.QueryEach(Sql.Of($"SELECT id FROM t"), r => r.GetInt64(0), cancellationToken: new CancellationToken(canceled: true));

        Assert.Throws<OperationCanceledException>(() => rows.First());
    }

    [Fact]
    public void Missing_arguments_are_refused_at_the_call()
    {
        var statement = Sql.Of($"SELECT id FROM t");

        Assert.Throws<ArgumentNullException>(() => Db.QueryEach<long>(statement, null!, cancellationToken: Ct));
        Assert.Throws<ArgumentNullException>(() => Db.QueryEach(null!, r => r.GetInt64(0), cancellationToken: Ct));
        Assert.Throws<ArgumentNullException>(() => ((SqliteConnection)null!).QueryEach(statement, r => r.GetInt64(0), cancellationToken: Ct));
    }
}
