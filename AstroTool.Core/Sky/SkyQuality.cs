namespace AstroTool.Core.Sky;

/// <summary>
/// Plain words for a sky's darkness, from the faintest star seen at the zenith (naked-eye limiting magnitude).
/// Classes and limits are Bortle's (J. E. Bortle 2001, "Introducing the Bortle Dark-Sky Scale", Sky and Telescope
/// 101(2), 126): class 1 reaches 7.6 to 8.0 for a practised observer, class 9 stops at 4.0 or brighter.
/// </summary>
public static class SkyQuality
{
    /// <summary>Faintest catalogue star the sky view can draw: Hipparcos to V 7.99 (<see cref="SkyCatalog"/>), then the
    /// Tycho-2 stars to V 10 that the view loads when it goes that deep (<see cref="FaintStars"/>).</summary>
    public const double CatalogueLimit = FaintStars.Limit;

    public static int BortleClass(double limitingMag) => limitingMag switch
    {
        >= 7.55 => 1,
        >= 7.05 => 2,
        >= 6.55 => 3,
        >= 6.05 => 4,
        >= 5.55 => 5,
        >= 5.05 => 6,
        >= 4.55 => 7,
        >= 4.05 => 8,
        _ => 9,
    };

    public static string Describe(double limitingMag) => BortleClass(limitingMag) switch
    {
        1 => "darkest sites, keenest eyes (Bortle 1)",
        2 => "truly dark site (Bortle 2)",
        3 => "rural sky (Bortle 3)",
        4 => "rural edge (Bortle 4)",
        5 => "suburban (Bortle 5)",
        6 => "bright suburban (Bortle 6)",
        7 => "edge of a city (Bortle 7)",
        8 => "city (Bortle 8)",
        _ => limitingMag >= 3 ? "inner city (Bortle 9)" : "inner city, haze or bright moonlight",
    };
}
