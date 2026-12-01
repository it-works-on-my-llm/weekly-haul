namespace PullList.Core;

/// <summary>
/// The physical format of an item.
/// </summary>
/// <remarks>
/// Graphic novels, annuals and prestige books count as single issues. The
/// importer decides how GCD's publishing formats map to these values.
/// </remarks>
public enum Format
{
    /// <summary>A single issue, including graphic novels, annuals and prestige books.</summary>
    SingleIssue,

    /// <summary>A collected edition such as a trade paperback or hardcover.</summary>
    CollectedEdition,

    /// <summary>A magazine.</summary>
    Magazine,
}
