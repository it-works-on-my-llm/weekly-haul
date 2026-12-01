namespace PullList.Core.Tests.Labels;

/// <summary>ID strings shared by the label and imprint ID tests.</summary>
public static class SlugCases
{
    public static TheoryData<string> Valid =>
    [
        "promo",
        "store-exclusive",
        "a",
        "x-men-2",
        new string('a', 64),
    ];

    public static TheoryData<string> Invalid =>
    [
        "",
        " ",
        "Promo",
        "-promo",
        "promo-",
        "promo--x",
        "1promo",
        "promo_x",
        "promó",
        "promo ",
        new string('a', 65),
    ];
}
