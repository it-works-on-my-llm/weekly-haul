namespace PullList.Core;

/// <summary>
/// The day an issue went on sale, with where that date came from.
/// </summary>
public readonly record struct OnSaleDate(DateOnly Date, DateSource Source)
{
    /// <summary>The source of <see cref="Date"/>; always a defined value.</summary>
    public DateSource Source { get; } = Enum.IsDefined(Source)
        ? Source
        : throw new ArgumentOutOfRangeException(nameof(Source), Source, "Unknown date source.");

    /// <summary>How far <see cref="Date"/> can be trusted.</summary>
    public DateConfidence Confidence => Source.Confidence();

    /// <summary>The shop week that contains <see cref="Date"/>.</summary>
    public ShopWeek Week => ShopWeek.Containing(Date);
}
