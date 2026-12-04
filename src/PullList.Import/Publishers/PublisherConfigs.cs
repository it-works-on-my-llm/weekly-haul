using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using PullList.Core;

namespace PullList.Import;

/// <summary>
/// Reads publisher config files (format 1) and checks them strictly.
/// </summary>
/// <remarks>
/// Every mistake is reported with the file it came from, not just the first,
/// so a person fixing a file sees everything at once. A file with any mistake
/// is left out rather than half used. Files are checked one by one, then
/// against each other: a config id or GCD publisher id may appear in only one
/// file, and the earlier file keeps it. Load takes any origin and stream, so
/// user configs can be added later through the same checks.
/// </remarks>
public static class PublisherConfigs
{
    /// <summary>The config format this version reads.</summary>
    public const int FormatVersion = 1;

    /// <summary>The largest file read; anything bigger is refused before parsing.</summary>
    public const int MaxBytes = 1024 * 1024;

    private const string ResourcePrefix = "publishers/";
    private const int MaxDisplayName = 100;

    private static readonly string[] TopNames = ["format", "id", "displayName", "source", "gcdPublisherIds", "newComicDays"];
    private static readonly string[] PeriodNames = ["from", "day"];
    // The self-check expects exactly these ids; add a new shipped config here too, or the self-check fails on purpose.
    private static readonly string[] ShippedIds = ["dc", "marvel"];

    /// <summary>Reads and checks <paramref name="files"/>; the configs returned have no mistakes.</summary>
    public static (IReadOnlyList<PublisherConfig> Configs, IReadOnlyList<PublisherConfigError> Errors) Load(IEnumerable<(string Origin, Stream Json)> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        var configs = new List<PublisherConfig>();
        var errors = new List<PublisherConfigError>();
        var idOwners = new Dictionary<string, string>(StringComparer.Ordinal);
        var gcdOwners = new Dictionary<long, string>();
        foreach (var (origin, json) in files)
        {
            var problems = new List<string>();
            var config = Read(json, problems);
            if (config is not null)
            {
                if (idOwners.TryGetValue(config.Id, out string? idOwner))
                {
                    problems.Add($"id \"{config.Id}\" is already used by {idOwner}");
                }

                foreach (long id in config.GcdPublisherIds)
                {
                    if (gcdOwners.TryGetValue(id, out string? gcdOwner))
                    {
                        problems.Add($"GCD publisher {id} is already in {gcdOwner}");
                    }
                }
            }

            errors.AddRange(problems.Select(message => new PublisherConfigError(origin, message)));
            if (config is null || problems.Count > 0)
            {
                continue;
            }

            idOwners.Add(config.Id, origin);
            foreach (long id in config.GcdPublisherIds)
            {
                gcdOwners.Add(id, origin);
            }

            configs.Add(config);
        }

        return (configs, errors);
    }

    /// <summary>Loads the configs shipped inside the app.</summary>
    /// <exception cref="InvalidOperationException">A shipped config has a mistake, which is a bug.</exception>
    public static IReadOnlyList<PublisherConfig> LoadShipped()
    {
        var assembly = typeof(PublisherConfigs).Assembly;
        var names = assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .ToList();
        // Can't be null: the name comes from this assembly's own resource list.
        var streams = names.Select(n => assembly.GetManifestResourceStream(n)!).ToList();
        try
        {
            var (configs, errors) = Load(names.Zip(streams));
            if (errors.Count > 0)
            {
                throw new InvalidOperationException("The shipped publisher configs have mistakes: " + string.Join("; ", errors.Select(e => $"{e.Origin}: {e.Message}")));
            }

            return configs;
        }
        finally
        {
            streams.ForEach(s => s.Dispose());
        }
    }

    /// <summary>
    /// The published app's self-check step: loads the shipped configs and writes
    /// one line. Returns false, with a "self-check failed" line, instead of throwing.
    /// </summary>
    /// <remarks>
    /// It also expects exactly the shipped ids, so a config left out of the build
    /// fails the check instead of quietly loading fewer configs. Calling this from
    /// the app also keeps the trimmer from dropping the embedded files.
    /// </remarks>
    public static bool CheckShipped(TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(output);
        try
        {
            var ids = LoadShipped().Select(c => c.Id).ToList();
            if (!ids.SequenceEqual(ShippedIds))
            {
                throw new InvalidOperationException($"expected {string.Join(", ", ShippedIds)} but loaded {(ids.Count == 0 ? "none" : string.Join(", ", ids))}.");
            }

            output.WriteLine($"ok: publisher configs ({string.Join(", ", ids)})");
            return true;
        }
        catch (Exception ex)
        {
            output.WriteLine($"self-check failed: publisher configs: {ex.Message}");
            return false;
        }
    }

    private static PublisherConfig? Read(Stream json, List<string> problems)
    {
        ArgumentNullException.ThrowIfNull(json);
        byte[]? bytes = ReadCapped(json);
        if (bytes is null)
        {
            problems.Add("the file is over 1 MiB, so it wasn't read");
            return null;
        }

        ConfigFile? file;
        try
        {
            // The reader alone finds syntax errors and repeated names (the serializer
            // refuses those too, but can't say which name); the serializer then finds shape errors.
            var reader = new Utf8JsonReader(bytes, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip });
            var names = new Stack<HashSet<string>>();
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.StartObject)
                {
                    names.Push([]);
                }
                else if (reader.TokenType == JsonTokenType.EndObject)
                {
                    names.Pop();
                }
                else if (reader.TokenType == JsonTokenType.PropertyName && !names.Peek().Add(reader.GetString()!))
                {
                    int line = bytes.AsSpan(0, (int)reader.TokenStartIndex).Count((byte)'\n') + 1;
                    return Fail(problems, $"property \"{reader.GetString()}\" appears more than once on line {line}");
                }
            }
        }
        catch (JsonException ex)
        {
            problems.Add($"JSON syntax error on line {ex.LineNumber + 1}");
            return null;
        }

        try
        {
            file = JsonSerializer.Deserialize(bytes, PublisherConfigJson.Default.ConfigFile);
        }
        catch (JsonException ex)
        {
            // The path ends at the property that failed; its parent says which names are allowed there.
            string path = ex.Path ?? "$";
            int dot = path.LastIndexOf('.');
            if (dot < 0)
            {
                return Fail(problems, "the file doesn't hold a config object");
            }

            string name = path[(dot + 1)..].Split('[')[0];
            string[] allowed = path[..dot].Contains('[', StringComparison.Ordinal) ? PeriodNames : TopNames;
            return Fail(problems, allowed.Contains(name)
                ? $"{path[2..]} on line {ex.LineNumber + 1} has the wrong type"
                : $"unknown property \"{name}\" on line {ex.LineNumber + 1}");
        }

        return file is null ? Fail(problems, "the file doesn't hold a config object") : Check(file, problems);
    }

    private static PublisherConfig? Check(ConfigFile file, List<string> problems)
    {
        if (file.Format != FormatVersion)
        {
            return Fail(problems, file.Format is int n
                ? $"format {n} isn't supported; this version of Weekly Haul reads format {FormatVersion}"
                : "format is missing");
        }

        if (!Slug.IsValid(file.Id))
        {
            problems.Add(file.Id is null ? "id is missing" : $"id \"{file.Id}\" isn't valid: use 1 to 64 lowercase letters, digits and single hyphens, starting with a letter and not ending with a hyphen");
        }

        string displayName = file.DisplayName?.Trim() ?? "";
        if (displayName.Length is 0 or > MaxDisplayName)
        {
            problems.Add($"displayName must be 1 to {MaxDisplayName} characters");
        }

        if (file.Source != "gcd")
        {
            problems.Add(file.Source is null ? "source is missing" : $"source \"{file.Source}\" isn't supported; the only source is \"gcd\"");
        }

        var ids = file.GcdPublisherIds ?? [];
        if (ids.Count == 0)
        {
            problems.Add("gcdPublisherIds needs at least one id");
        }

        foreach (long id in ids.Where(id => id <= 0))
        {
            problems.Add($"gcdPublisherIds: {id} isn't a GCD publisher id");
        }

        foreach (long id in ids.Where(id => id > 0).GroupBy(id => id).Where(g => g.Count() > 1).Select(g => g.Key))
        {
            problems.Add($"gcdPublisherIds lists {id} more than once");
        }

        var periods = ReadPeriods(file.NewComicDays ?? [], problems);
        if (problems.Count > 0)
        {
            return null;
        }

        try
        {
            // Id and Source can't be null here, because the checks above add a problem when they are.
            return new PublisherConfig(file.Id!, displayName, file.Source!, ids.AsReadOnly(), new NewComicDaySchedule(periods));
        }
        catch (ArgumentException ex)
        {
            return Fail(problems, ex.Message);
        }
    }

    private static List<NewComicDayPeriod> ReadPeriods(List<PeriodFile> items, List<string> problems)
    {
        if (items.Count == 0)
        {
            problems.Add("newComicDays needs at least one period");
        }

        var periods = new List<NewComicDayPeriod>();
        DateOnly? previous = null;
        for (int i = 0; i < items.Count; i++)
        {
            string at = $"newComicDays[{i}]";
            if (!DateOnly.TryParseExact(items[i].From, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var from))
            {
                problems.Add($"{at}: \"{items[i].From}\" isn't a yyyy-MM-dd date");
                continue;
            }

            if (from.DayOfWeek != DayOfWeek.Monday)
            {
                problems.Add($"{at}: {from:yyyy-MM-dd} is a {from.DayOfWeek}, not a Monday");
            }

            if (from <= previous)
            {
                problems.Add($"{at}: {from:yyyy-MM-dd} must be after {previous:yyyy-MM-dd}");
            }

            previous = from;
            DayOfWeek? day = null;
            if (items[i].Day is string name)
            {
                day = Enum.GetValues<DayOfWeek>().Cast<DayOfWeek?>().FirstOrDefault(d => string.Equals(d.ToString(), name, StringComparison.OrdinalIgnoreCase));
                if (day is null)
                {
                    problems.Add($"{at}: \"{name}\" isn't a weekday name");
                }
            }

            periods.Add(new NewComicDayPeriod(from, day));
        }

        return periods;
    }

    private static PublisherConfig? Fail(List<string> problems, string message)
    {
        problems.Add(message);
        return null;
    }

    private static byte[]? ReadCapped(Stream json)
    {
        using var buffer = new MemoryStream();
        byte[] chunk = new byte[81920];
        int read;
        while ((read = json.Read(chunk, 0, chunk.Length)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > MaxBytes)
            {
                return null;
            }
        }

        return buffer.ToArray();
    }
}

/// <summary>A config file as written, before checking.</summary>
internal sealed class ConfigFile
{
    public int? Format { get; set; }

    public string? Id { get; set; }

    public string? DisplayName { get; set; }

    public string? Source { get; set; }

    public List<long>? GcdPublisherIds { get; set; }

    public List<PeriodFile>? NewComicDays { get; set; }
}

/// <summary>One new-comic-day period as written.</summary>
internal sealed class PeriodFile
{
    public string? From { get; set; }

    public string? Day { get; set; }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    AllowDuplicateProperties = false)]
[JsonSerializable(typeof(ConfigFile))]
internal sealed partial class PublisherConfigJson : JsonSerializerContext;
