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
