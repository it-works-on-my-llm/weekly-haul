using Microsoft.Data.Sqlite;
using PullList.Core;
using PullList.Data;

namespace PullList.Import.Tests;

public sealed class GcdValuesTests : IDisposable
{
    private readonly string _folder;
    private readonly SqliteConnection _db;
    private readonly GcdReadReport _report = new();

    public GcdValuesTests()
    {
        _folder = Path.Combine(Path.GetTempPath(), "pulllist-gcd-values-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
        _db = SqliteSetup.Open(Path.Combine(_folder, "values.db"), pooling: false);

        // No declared types, so every storage class is kept as stored.
        _db.Execute(Sql.Of($"CREATE TABLE v (a, b)"));
    }

    public void Dispose()
    {
        _db.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private List<T> Read<T>(Func<SqliteDataReader, T> map)
    {
        return [.. _db.QueryEach(Sql.Of($"SELECT a, b FROM v ORDER BY rowid"), map, cancellationToken: TestContext.Current.CancellationToken)];
    }

    [Fact]
    public void Wrong_storage_classes_are_unknown_and_counted_per_column()
    {
        _db.Execute(Sql.Of($"INSERT INTO v (a, b) VALUES (7, 'Kip'), (NULL, NULL), ('seven', CAST('Kip' AS BLOB)), (7.0, 5), (CAST('7' AS BLOB), 1.5)"));

        var rows = Read(r => (GcdValues.Integer(r, 0, "v.a", _report), GcdValues.Text(r, 1, "v.b", GcdValues.MaxText, _report)));

        Assert.Equal([(7L, "Kip"), (null, null), (null, null), (null, null), (null, null)], rows);
        Assert.Equal(new Dictionary<string, long> { ["v.a"] = 3, ["v.b"] = 3 }, _report.BadValues);
    }

    [Fact]
    public void Numbers_take_whole_numbers_and_reals_within_range()
    {
        _db.Execute(Sql.Of($"INSERT INTO v (a) VALUES (36), (36.5), (NULL), ('thirty-six'), (9e999), (-9e999), (1e15), (CAST('36' AS BLOB))"));

        var values = Read(r => GcdValues.Number(r, 0, "v.a", _report));

        Assert.Equal([36m, 36.5m, null, null, null, null, null, null], values);
        Assert.Equal(new Dictionary<string, long> { ["v.a"] = 5 }, _report.BadValues);
    }

    [Fact]
    public void Long_text_is_cut_on_a_character_boundary_and_counted()
    {
        string face = char.ConvertFromUtf32(0x1F600);
        string straddling = new string('a', 3_998) + face + "zz";
        string exact = new('e', GcdValues.MaxNotes);
        _db.Execute(Sql.Of($"INSERT INTO v (a, b) VALUES ({new string('n', 10_000)}, 'short'), ({straddling}, {new string('t', 600)}), ({exact}, {new string('s', 500)})"));

        var rows = Read(r => (GcdValues.Text(r, 0, "v.notes", GcdValues.MaxNotes, _report), GcdValues.Text(r, 1, "v.title", GcdValues.MaxText, _report)));

        Assert.Equal((new string('n', 3_999) + "\u2026", "short"), rows[0]);
        Assert.Equal((new string('a', 3_998) + "\u2026", new string('t', 499) + "\u2026"), rows[1]);
        Assert.Equal((exact, new string('s', 500)), rows[2]);
        Assert.Equal(new Dictionary<string, long> { ["v.notes"] = 2, ["v.title"] = 1 }, _report.CutText);
        Assert.Empty(_report.BadValues);
    }

    [Fact]
    public void Language_codes_must_be_valid_text()
    {
        _db.Execute(Sql.Of($"INSERT INTO v (a) VALUES ('fr'), (NULL), ('english!'), (5)"));

        var codes = Read(r => GcdValues.Language(r, 0, "stddata_language.code", _report));

        Assert.Equal([new LanguageCode("fr"), null, null, null], codes);
        Assert.Equal(new Dictionary<string, long> { ["stddata_language.code"] = 2 }, _report.BadValues);
    }

    [Fact]
    public void The_report_adds_up_per_column()
    {
        var report = new GcdReadReport();
        var badView = report.BadValues;

        report.AddRead();
        report.AddRead();
        report.AddSkipped();
        report.AddBadValue("gcd_issue.page_count");
        report.AddBadValue("gcd_issue.page_count");
        report.AddBadValue("gcd_issue.notes");
        report.AddCut("gcd_series.notes");

        Assert.Equal((2, 1), (report.RowsRead, report.RowsSkipped));
        Assert.Equal(new Dictionary<string, long> { ["gcd_issue.page_count"] = 2, ["gcd_issue.notes"] = 1 }, badView);
        Assert.Equal(new Dictionary<string, long> { ["gcd_series.notes"] = 1 }, report.CutText);
        Assert.False(report.BadValues is IDictionary<string, long> { IsReadOnly: false });
    }
}
