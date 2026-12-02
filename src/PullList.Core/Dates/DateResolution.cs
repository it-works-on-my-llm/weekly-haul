namespace PullList.Core;

/// <summary>
/// The on-sale date the date chain chose, plus GCD's own date when the typo
/// override replaced it, so it can be suggested as a correction to GCD.
/// </summary>
public sealed record DateResolution(OnSaleDate Date, DateOnly? SuggestedGcdCorrection);
