namespace PullList.Core;

/// <summary>
/// The physical format of an item.
/// </summary>
/// <remarks>
/// Graphic novels are their own format. Annuals and prestige books still count
/// as single issues. The importer's format mapping (#62) decides which GCD
/// records are which. New members go last, so existing members keep their
/// numeric values.
/// </remarks>
public enum Format
{
    /// <summary>A single issue, including annuals and prestige books.</summary>
    SingleIssue,

    /// <summary>A collected edition such as a trade paperback or hardcover.</summary>
    CollectedEdition,

    /// <summary>A magazine.</summary>
    Magazine,

    /// <summary>A graphic novel: an original book-length story, not a collection of earlier issues.</summary>
    GraphicNovel,
}
