using PullList.Core;

namespace PullList.Import;

/// <summary>
/// A publisher as the importer sees it: the GCD publisher records that belong
/// to it and the days its new comics reached shops over time.
/// </summary>
public sealed record PublisherConfig(
    string Id,
    string DisplayName,
    string Source,
    IReadOnlyList<long> GcdPublisherIds,
    NewComicDaySchedule Schedule);

/// <summary>A mistake in a publisher config, with the file or resource it came from.</summary>
public sealed record PublisherConfigError(string Origin, string Message);
