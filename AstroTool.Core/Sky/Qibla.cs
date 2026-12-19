namespace AstroTool.Core.Sky;

/// <summary>A way of facing the Kaaba: what it is, where it was used and who documents it.</summary>
public sealed record QiblaConvention(string Id, string Name, string UsedIn, string Source);

/// <summary>A convention's azimuth (degrees true, from north through east) at a site and epoch; null when it has none
/// there (Canopus never rises, or the site is at the Kaaba). <see cref="Detail"/> says how it was found.</summary>
public sealed record QiblaDirection(QiblaConvention Convention, double? AzimuthDeg, string Detail);

/// <summary>
/// Qibla directions (feature-gaps 2026-12: "historical qiblas"): the modern great-circle direction to the Kaaba and,
/// for old mosques, the rhumb line, the medieval approximate formula, and the astronomical and cardinal directions
/// that D. A. King documents as qiblas in medieval practice. The astronomical ones are computed at the site and epoch
/// with the app's own engine: the Sun's centre at the solstices (δ = ±ε, mean obliquity of date) and Canopus (Hipparcos
/// position with proper motion and precession), rising or setting on the measured skyline if there is one, else on a
/// level horizon, with standard refraction.
/// </summary>
public static class Qibla
{
    /// <summary>The Kaaba (WGS84 degrees, east positive), as most modern qibla calculators take it.</summary>
    public const double KaabaLatDeg = 21.4225, KaabaLonDeg = 39.8262;

    public const string GreatCircle = "gc", Rhumb = "rhumb", Approximate = "approx", WinterSunrise = "winter-sunrise",
        WinterSunset = "winter-sunset", SummerSunset = "summer-sunset", CanopusRise = "canopus-rise",
        CanopusSet = "canopus-set", South = "south", West = "west";

    private const string King2019 = "King 2019, 'Islamic sacred geography for finding the qibla by the sun and stars'";
    private const string King1995 = "King 1995, 'The orientation of medieval Islamic religious architecture and cities' (JHA 26)";

    public static readonly IReadOnlyList<QiblaConvention> Conventions =
    [
        new(GreatCircle, "Qibla, great circle", "the modern direction: the shortest path to the Kaaba",
            "WGS84 geodesic (Vincenty 1975)"),
        new(Rhumb, "Qibla, rhumb line", "the constant compass bearing to the Kaaba (a straight line on a Mercator map)",
            "loxodrome on the WGS84 ellipsoid"),
        new(Approximate, "Qibla, medieval approximate formula", "the approximate method of the 8th century, used for a thousand years (e.g. by astronomers in al-Andalus; 113° at Córdoba)",
            "tan q = sin Δλ / sin Δφ from the meridian, on modern coordinates; after " + King2019 + ", where it is noted as wrongly attributed to al-Battānī"),
        new(WinterSunrise, "Winter sunrise", "the qibla of the Companions in Egypt (Fusṭāṭ, Cairo); competed with the computed qibla at Córdoba",
            "after " + King2019 + "; " + King1995),
        new(WinterSunset, "Winter sunset", "the qibla of the Companions in Iraq and at Samarqand; early mosques in Iraq, Iran and Central Asia",
            "after " + King2019 + "; " + King1995),
        new(SummerSunset, "Summer sunset", "eastern Yemen, India and southern China (Ibn al-Ajdābī, c. 1225); the earliest mosques in China",
            "after " + King2019),
        new(CanopusRise, "Rising of Canopus (Suhayl)", "prescribed in some texts (written at Mecca) even for Syria and al-Andalus; the Kaaba's main axis points to it; with the setting, the limits of the qibla in some suburbs of Cairo",
            "after " + King2019 + "; Hawkins & King 1982, 'On the orientation of the Kaʿba' (JHA 13)"),
        new(CanopusSet, "Setting of Canopus (Suhayl)", "with the rising, the limits of the qibla used in some suburbs of Cairo (Canopus as a south indicator)",
            "after " + King2019),
        new(South, "Due south", "the Prophet's qibla at Medina: early mosques in southern Syria and Jordan; the Shāfiʿīs at Samarqand",
            "after " + King2019 + "; " + King1995),
        new(West, "Due west", "the Ḥanafīs at Samarqand (the road to Mecca left westwards)",
            "after " + King2019 + "; King 1983, 'Al-Bazdawī on the qibla in early Islamic Transoxania'"),
    ];

    public static QiblaConvention? Find(string id) => Conventions.FirstOrDefault(c => c.Id == id);

    private const double Deg = Math.PI / 180;

    /// <summary>The great-circle initial bearing on a sphere (degrees true); null for coincident points or the poles.</summary>
    public static double? SphericalBearing(double lat1Deg, double lon1Deg, double lat2Deg, double lon2Deg)
    {
        double f1 = lat1Deg * Deg, f2 = lat2Deg * Deg, dl = (lon2Deg - lon1Deg) * Deg;
        double y = Math.Sin(dl) * Math.Cos(f2), x = Math.Cos(f1) * Math.Sin(f2) - Math.Sin(f1) * Math.Cos(f2) * Math.Cos(dl);
        if (Math.Abs(y) < 1e-15 && Math.Abs(x) < 1e-15) return null;
        return Mod360(Math.Atan2(y, x) / Deg);
    }

    /// <summary>
    /// The rhumb line (loxodrome) from a site to the Kaaba on the WGS84 ellipsoid: the bearing that stays constant,
    /// tan α = Δλ / Δψ with ψ the isometric latitude, taking the shorter way round in longitude. Null at the Kaaba.
    /// </summary>
    public static double? RhumbBearing(double latDeg, double lonDeg)
    {
        double dl = Wrap180(KaabaLonDeg - lonDeg) * Deg, dpsi = Isometric(KaabaLatDeg) - Isometric(latDeg);
        if (Math.Abs(dl) < 1e-12 && Math.Abs(dpsi) < 1e-12) return null;
        return Mod360(Math.Atan2(dl, dpsi) / Deg);
    }

    /// <summary>
    /// The medieval approximate qibla: tan q = sin Δλ / sin Δφ, q measured from the meridian towards the Kaaba's side,
    /// Δλ and Δφ the differences in longitude and latitude between the site and Mecca (here the modern coordinates; a
    /// medieval astronomer used his own, which can differ by degrees). Null at the Kaaba.
    /// </summary>
    public static double? ApproximateBearing(double latDeg, double lonDeg)
    {
        double east = Math.Sin(Wrap180(KaabaLonDeg - lonDeg) * Deg), north = Math.Sin((KaabaLatDeg - latDeg) * Deg);
        if (Math.Abs(east) < 1e-12 && Math.Abs(north) < 1e-12) return null;
        return Mod360(Math.Atan2(east, north) / Deg);
    }

    /// <summary>Canopus (α Car, HIP 30438): its declination of date at <paramref name="epoch"/>; null if the catalogue lacks it.</summary>
    public static double? CanopusDeclination(SkyTime epoch) =>
        SkyCatalog.Star("hip:30438") is { } s ? MedicineWheels.StarDeclination(s, epoch) : null;

    /// <summary>One convention's direction at a site and epoch.</summary>
    public static QiblaDirection Compute(QiblaConvention c, GeoLocation where, HorizonProfile? horizon, SkyTime epoch)
    {
        double lat = where.LatitudeDeg, lon = where.LongitudeDeg;
        string sky = horizon != null ? "on the measured skyline" : "on a level horizon";
        string year = AstroCalendar.YearText((int)Math.Round(epoch.Year));
        switch (c.Id)
        {
            case GreatCircle:
                {
                    var g = Geodesy.Inverse(lat, lon, KaabaLatDeg, KaabaLonDeg);
                    string sphere = SphericalBearing(lat, lon, KaabaLatDeg, KaabaLonDeg) is { } s ? $"; on a sphere {F1(s)}°" : "";
                    return new(c, g?.InitialBearingDeg, g is { } v ? $"{SkyLines.DistanceText(v.DistanceM)} to the Kaaba{sphere}" : "no bearing from here");
                }
            case Rhumb:
                return new(c, RhumbBearing(lat, lon), "constant bearing");
            case Approximate:
                return new(c, ApproximateBearing(lat, lon), "modern coordinates");
            case WinterSunrise:
            case WinterSunset:
            case SummerSunset:
                {
                    double e = Archaeo.MeanObliquity(epoch), dec = c.Id == SummerSunset ? e : -e;
                    var az = Archaeo.RiseAzimuth(dec, lat, horizon, rising: c.Id == WinterSunrise, moon: false);
                    return new(c, az, $"Sun's centre, δ {SkyLine.Signed(dec, 2)}° ({year}), {sky}");
                }
            case CanopusRise:
            case CanopusSet:
                {
                    if (CanopusDeclination(epoch) is not { } dec) return new(c, null, "Canopus is not in the catalogue");
                    var az = Archaeo.RiseAzimuth(dec, lat, horizon, rising: c.Id == CanopusRise, moon: false);
                    return new(c, az, az is null ? $"Canopus (δ {SkyLine.Signed(dec, 2)}°, {year}) does not rise here"
                        : $"δ {SkyLine.Signed(dec, 2)}° ({year}), {sky}");
                }
            case South: return new(c, 180, "the meridian");
            case West: return new(c, 270, "the prime vertical");
            default: return new(c, null, "unknown convention");
        }
    }

    public static QiblaDirection? Compute(string id, GeoLocation where, HorizonProfile? horizon, SkyTime epoch) =>
        Find(id) is { } c ? Compute(c, where, horizon, epoch) : null;

    /// <summary>Every convention at a site and epoch, in the order of <see cref="Conventions"/>.</summary>
    public static List<QiblaDirection> All(GeoLocation where, HorizonProfile? horizon, SkyTime epoch) =>
        Conventions.Select(c => Compute(c, where, horizon, epoch)).ToList();

    private static double Isometric(double latDeg)
    {
        double e = Math.Sqrt(Geodesy.WgsF * (2 - Geodesy.WgsF)), s = Math.Sin(Math.Clamp(latDeg, -89.999999, 89.999999) * Deg);
        return Math.Atanh(s) - e * Math.Atanh(e * s);
    }

    private static string F1(double v) => v.ToString("F1", SkyLine.Inv);
    private static double Wrap180(double x) => ((x % 360) + 540) % 360 - 180;
    private static double Mod360(double x) => ((x % 360) + 360) % 360;
}
