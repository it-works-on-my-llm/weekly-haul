using System.Globalization;

namespace PullList.Data.Tests;

public sealed class SqlBuilderTests
{
    [Fact]
    public void Holes_become_numbered_parameters()
    {
        string name = "Daredevil";
        int number = 7;

        var statement = Sql.Of($"SELECT id FROM issue WHERE name = {name} AND number = {number}");

        Assert.Equal("SELECT id FROM issue WHERE name = $p0 AND number = $p1", statement.Text);
        Assert.DoesNotContain("Daredevil", statement.Text, StringComparison.Ordinal);
        Assert.Equal([new("$p0", "Daredevil"), new("$p1", 7)], statement.Parameters);
    }

    [Fact]
    public void Values_are_converted_for_sqlite()
    {
        string? noName = null;
        int? noInt = null;
        bool? noBool = null;
        DateOnly? noDate = null;

        var statement = Sql.Of($"{noName} {noInt} {noBool} {noDate} {true} {false} {(bool?)true} {new DateOnly(1999, 1, 5)} {(DateOnly?)new DateOnly(2026, 12, 1)}");

        Assert.Equal("$p0 $p1 $p2 $p3 $p4 $p5 $p6 $p7 $p8", statement.Text);
        object[] expected = [DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value, 1, 0, 1, "1999-01-05", "2026-12-01"];
        Assert.Equal(expected, statement.Parameters.Select(p => p.Value));
    }

    [Fact]
    public void Date_values_do_not_depend_on_culture()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            // Thai uses the Buddhist calendar: 1999 would be 2542 if the culture leaked in.
            CultureInfo.CurrentCulture = new CultureInfo("th-TH");
            var statement = Sql.Of($"{new DateOnly(1999, 1, 5)} {(DateOnly?)new DateOnly(1999, 1, 5)}");

            Assert.Equal(["1999-01-05", "1999-01-05"], statement.Parameters.Select(p => p.Value));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void A_statement_without_holes_has_no_parameters()
    {
        var statement = Sql.Of($"SELECT 1");

        Assert.Equal("SELECT 1", statement.Text);
        Assert.Empty(statement.Parameters);
    }

    [Fact]
    public void A_default_builder_is_rejected()
    {
        Assert.Throws<InvalidOperationException>(() => Sql.Of(default));
    }
}
