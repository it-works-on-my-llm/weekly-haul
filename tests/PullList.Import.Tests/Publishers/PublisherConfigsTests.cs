using System.Globalization;
using System.Text;
using PullList.Core;

namespace PullList.Import.Tests;

public sealed class PublisherConfigsTests
{
    private const string Valid = """
        {
          "format": 1,
          "id": "acme",
          "displayName": "Acme",
          "source": "gcd",
          "gcdPublisherIds": [101],
          "newComicDays": [ { "from": "1990-01-01", "day": "wednesday" } ]
        }
        """;

    [Fact]
    public void The_shipped_configs_load_with_their_records()
    {
        var configs = PublisherConfigs.LoadShipped();

        Assert.Equal(["dc", "marvel"], configs.Select(c => c.Id));
        Assert.Equal([54L, 647, 674, 2618, 2873, 3707, 4987, 14035, 17792], configs[0].GcdPublisherIds);
        Assert.Equal([78L, 370, 824, 865, 895, 909, 1133, 2806, 3088, 3321, 3409, 4796, 11325, 17811], configs[1].GcdPublisherIds);
        Assert.Equal(["DC", "Marvel"], configs.Select(c => c.DisplayName));
    }

    [Theory]
    [InlineData("dc", "1950-06-15", null)]
    [InlineData("dc", "1964-05-14", "Thursday")]
    [InlineData("dc", "1966-05-12", "Tuesday")]
    [InlineData("dc", "1990-06-07", "Thursday")]
    [InlineData("dc", "2020-04-01", "Tuesday")]
    [InlineData("dc", "2024-07-03", "Wednesday")]
    [InlineData("marvel", "1955-03-10", null)]
    [InlineData("marvel", "1988-06-01", "Thursday")]
    [InlineData("marvel", "1990-01-10", "Tuesday")]
    [InlineData("marvel", "1995-10-04", "Thursday")]
    [InlineData("marvel", "1996-05-01", "Wednesday")]
    public void The_shipped_periods_give_the_surveyed_days(string id, string date, string? day)
    {
        var config = PublisherConfigs.LoadShipped().Single(c => c.Id == id);
        var week = ShopWeek.Containing(DateOnly.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture));

        Assert.Equal(day is null ? null : Enum.Parse<DayOfWeek>(day), config.Schedule.DayFor(week));
    }

    [Fact]
    public void The_self_check_step_reports_the_shipped_ids()
    {
        using var output = new StringWriter();

        Assert.True(PublisherConfigs.CheckShipped(output));
        Assert.Equal("ok: publisher configs (dc, marvel)" + Environment.NewLine, output.ToString());
    }

    [Fact]
    public void A_minimal_file_with_comments_loads()
    {
        var (configs, errors) = Load(("a.json", "// top\n" + Valid.Replace("\"source\": \"gcd\",", "\"source\": \"gcd\", /* inline */", StringComparison.Ordinal)));

        Assert.Empty(errors);
        var config = Assert.Single(configs);
        Assert.Equal(("acme", "Acme", "gcd"), (config.Id, config.DisplayName, config.Source));
        Assert.Equal([101L], config.GcdPublisherIds);
        Assert.Equal(new NewComicDayPeriod(new DateOnly(1990, 1, 1), DayOfWeek.Wednesday), Assert.Single(config.Schedule.Periods));
    }

    [Theory]
    [InlineData("\"format\": 1", "\"format\": 2", "format 2 isn't supported; this version of Weekly Haul reads format 1")]
    [InlineData("\"acme\"", "\"Acme-\"", "id \"Acme-\" isn't valid: use 1 to 64 lowercase letters, digits and single hyphens, starting with a letter and not ending with a hyphen")]
    [InlineData("\"Acme\"", "\"   \"", "displayName must be 1 to 100 characters")]
    [InlineData("\"gcd\"", "\"metron\"", "source \"metron\" isn't supported; the only source is \"gcd\"")]
    [InlineData("[101]", "[]", "gcdPublisherIds needs at least one id")]
    [InlineData("[101]", "[0]", "gcdPublisherIds: 0 isn't a GCD publisher id")]
    [InlineData("[101]", "[101, 5, 101]", "gcdPublisherIds lists 101 more than once")]
    [InlineData("[ { \"from\": \"1990-01-01\", \"day\": \"wednesday\" } ]", "[]", "newComicDays needs at least one period")]
    [InlineData("1990-01-01", "1990-01-03", "newComicDays[0]: 1990-01-03 is a Wednesday, not a Monday")]
    [InlineData("{ \"from\": \"1990-01-01\"", "{ \"from\": \"1990-01-08\" }, { \"from\": \"1990-01-01\"", "newComicDays[1]: 1990-01-01 must be after 1990-01-08")]
    [InlineData("\"wednesday\"", "\"Wedsday\"", "newComicDays[0]: \"Wedsday\" isn't a weekday name")]
    [InlineData("\"source\": \"gcd\",", "\"source\": \"gcd\",\n  \"colour\": \"red\",", "unknown property \"colour\" on line 6")]
    [InlineData("[101]", "[101,]", "JSON syntax error on line 6")]
    [InlineData("\"format\": 1", "\"format\": \"1\"", "format on line 2 has the wrong type")]
    [InlineData("\"day\": \"wednesday\" }", "\"day\": \"wednesday\",\n    \"id\": 5 }", "unknown property \"id\" on line 8")]
    [InlineData("\"source\": \"gcd\",", "\"source\": \"gcd\",\n  \"id\": \"acme\",", "property \"id\" appears more than once on line 6")]
    public void Each_rule_reports_its_message_and_origin(string oldText, string newText, string message)
    {
        var (configs, errors) = Load(("a.json", Change(oldText, newText)));

        Assert.Empty(configs);
        Assert.Equal(new PublisherConfigError("a.json", message), Assert.Single(errors));
    }

    [Theory]
    [InlineData("[ 1 ]")]
    [InlineData("null")]
    public void A_file_that_isnt_an_object_is_refused(string json)
    {
        var (configs, errors) = Load(("a.json", json));

        Assert.Empty(configs);
        Assert.Equal(new PublisherConfigError("a.json", "the file doesn't hold a config object"), Assert.Single(errors));
    }

    [Fact]
    public void The_same_gcd_id_in_two_files_names_both_and_the_second_is_left_out()
    {
        var (configs, errors) = Load(("a.json", Valid), ("b.json", Change("\"acme\"", "\"beta\"").Replace("[101]", "[7, 101]", StringComparison.Ordinal)));

        Assert.Equal("acme", Assert.Single(configs).Id);
        Assert.Equal(new PublisherConfigError("b.json", "GCD publisher 101 is already in a.json"), Assert.Single(errors));
    }

    [Fact]
    public void The_same_config_id_in_two_files_is_refused()
    {
        var (configs, errors) = Load(("a.json", Valid), ("b.json", Change("[101]", "[7]")));

        Assert.Equal([101L], Assert.Single(configs).GcdPublisherIds);
        Assert.Equal(new PublisherConfigError("b.json", "id \"acme\" is already used by a.json"), Assert.Single(errors));
    }

    [Fact]
    public void Input_over_1_MiB_is_refused_before_parsing()
    {
        var (configs, errors) = Load(("big.json", Valid + new string(' ', PublisherConfigs.MaxBytes)));

        Assert.Empty(configs);
        Assert.Equal(new PublisherConfigError("big.json", "the file is over 1 MiB, so it wasn't read"), Assert.Single(errors));
    }

    [Fact]
    public void Every_mistake_in_a_file_is_reported()
    {
        string json = Change("\"acme\"", "\"9acme\"").Replace("\"gcd\"", "\"metron\"", StringComparison.Ordinal)
            .Replace("[101]", "[-4]", StringComparison.Ordinal).Replace("1990-01-01", "1990-01-02", StringComparison.Ordinal);

        var (_, errors) = Load(("a.json", json));

        Assert.Equal(
            [
                "id \"9acme\" isn't valid: use 1 to 64 lowercase letters, digits and single hyphens, starting with a letter and not ending with a hyphen",
                "source \"metron\" isn't supported; the only source is \"gcd\"",
                "gcdPublisherIds: -4 isn't a GCD publisher id",
                "newComicDays[0]: 1990-01-02 is a Tuesday, not a Monday",
            ],
            errors.Select(e => e.Message));
        Assert.All(errors, e => Assert.Equal("a.json", e.Origin));
    }

    [Fact]
    public void A_bad_file_is_left_out_while_a_good_one_loads()
    {
        var (configs, errors) = Load(("bad.json", Change("\"gcd\"", "\"metron\"")), ("good.json", Valid));

        Assert.Equal("acme", Assert.Single(configs).Id);
        Assert.Equal("bad.json", Assert.Single(errors).Origin);
    }

    private static string Change(string oldText, string newText)
    {
        Assert.Equal(1, Valid.Split(oldText).Length - 1);
        return Valid.Replace(oldText, newText, StringComparison.Ordinal);
    }

    private static (IReadOnlyList<PublisherConfig> Configs, IReadOnlyList<PublisherConfigError> Errors) Load(params (string Origin, string Json)[] files)
    {
        return PublisherConfigs.Load(files.Select(f => (f.Origin, (Stream)new MemoryStream(Encoding.UTF8.GetBytes(f.Json)))).ToList());
    }
}
