namespace AstroTool.Core.Sky;

/// <summary>
/// A Transverse Mercator grid: its ellipsoid, central meridian, scale and false origin. Angles in degrees, lengths in
/// metres.
/// </summary>
public sealed record TmGrid(string Id, string Name, double A, double F, double Lat0Deg, double Lon0Deg, double K0,
    double FalseEastingM, double FalseNorthingM);

/// <summary>A point projected onto a grid: easting and northing, grid convergence and point scale factor.</summary>
/// <param name="ConvergenceDeg">Meridian convergence γ: the bearing of grid north clockwise from true north. A true
/// azimuth is the grid bearing plus γ. Positive east of the central meridian in the northern hemisphere (grid north
/// lies east of true north there, as the Ordnance Survey puts it).</param>
public readonly record struct TmPoint(double EastingM, double NorthingM, double ConvergenceDeg, double ScaleFactor);

/// <summary>
/// The Transverse Mercator projection on the ellipsoid, forward direction, with grid convergence: Krüger's n-series to
/// order n⁶ as given by C. F. F. Karney, "Transverse Mercator with an accuracy of a few nanometers", J. Geodesy 85,
/// 475–485 (2011), arXiv:1002.1417: conformal latitude, the series for ξ and η, and the series for the convergence γ
/// and the scale k. The same series is Geoscience Australia's "Krueger n-series" (GDA2020 Technical Manual §4.1.1). It is accurate to
/// a few nanometres within 3900 km of the central meridian, so the convergence it gives is exact for every purpose here.
/// <para>
/// The grids: UTM (WGS84; DMA TM 8358.2), the Ordnance Survey National Grid (Airy 1830, OSGB36), the Irish Grid
/// (Airy 1830 modified, TM65/TM75) and Irish Transverse Mercator (GRS80, IRENET95/ETRS89). Constants for the British and
/// Irish grids from Ordnance Survey, "A guide to coordinate systems in Great Britain" (v3.6, 2020), Annexe A, "Datum,
/// ellipsoid and projection information"; ITM from the EPSG registry, EPSG:2157.
/// </para>
/// <para>
/// The latitude and longitude are taken as they come (the app's are WGS84). A grid on another datum (OSGB36, the Irish
/// Grid) puts the same place up to about 120 m away; the convergence changes by about 10⁻⁵° over that, far below any
/// reading, so no datum shift is applied for the convergence. The arc-to-chord ("t − T") correction, the difference
/// between a straight line on the grid and the projected geodesic, is under 1″ for lines shorter than about 10 km and
/// is not applied.
/// </para>
/// </summary>
public static class TransverseMercator
{
    private const double Deg = Math.PI / 180;

    /// <summary>GRS80 inverse flattening (Moritz, "Geodetic Reference System 1980", Bull. Géod. 54, 1980).</summary>
    public const double Grs80InvF = 298.257222101;

    public static readonly TmGrid NationalGrid = new("osgb", "Ordnance Survey National Grid (OSGB36, Airy 1830)",
        6377563.396, (6377563.396 - 6356256.909) / 6377563.396, 49, -2, 0.9996012717, 400000, -100000);

    public static readonly TmGrid IrishGrid = new("irish-grid", "Irish Grid (TM75, Airy 1830 modified)",
        6377340.189, (6377340.189 - 6356034.447) / 6377340.189, 53.5, -8, 1.000035, 200000, 250000);

    public static readonly TmGrid IrishTm = new("itm", "Irish Transverse Mercator (ITM, GRS80)",
        Geodesy.WgsA, 1 / Grs80InvF, 53.5, -8, 0.99982, 600000, 750000);

    /// <summary>A UTM zone (1–60) on WGS84; the southern-hemisphere version has a false northing of 10 000 km.</summary>
    public static TmGrid Utm(int zone, bool south)
    {
        if (zone < 1 || zone > 60) throw new ArgumentOutOfRangeException(nameof(zone), "UTM zones run from 1 to 60");
        return new TmGrid("utm", $"UTM zone {zone}{(south ? "S" : "N")} (WGS84)", Geodesy.WgsA, Geodesy.WgsF, 0, -183 + 6 * zone,
            0.9996, 500000, south ? 10_000_000 : 0);
    }

    /// <summary>
    /// The UTM zone a place falls in, with the two standard exceptions (DMA TM 8358.2 §2-6): zone 32 widened to 3°–12° E
    /// between 56° and 64° N (south-west Norway), and zones 31, 33, 35, 37 widened over Svalbard (72°–84° N).
    /// </summary>
    public static int UtmZone(double latDeg, double lonDeg)
    {
        double lon = ((lonDeg + 180) % 360 + 360) % 360 - 180;
        int zone = Math.Clamp((int)Math.Floor((lon + 180) / 6) + 1, 1, 60);
        if (latDeg >= 56 && latDeg < 64 && lon >= 3 && lon < 12) return 32;
        if (latDeg >= 72 && latDeg <= 84 && lon >= 0 && lon < 42)
            return lon < 9 ? 31 : lon < 21 ? 33 : lon < 33 ? 35 : 37;
        return zone;
    }

    /// <summary>The point projected on the grid, or null for a place more than 60° of longitude from the central
    /// meridian (where the projection is not meant to be used) or an impossible latitude.</summary>
    public static TmPoint? Forward(TmGrid g, double latDeg, double lonDeg)
    {
        if (!double.IsFinite(latDeg) || !double.IsFinite(lonDeg) || Math.Abs(latDeg) > 90) return null;
        double dLon = ((lonDeg - g.Lon0Deg) % 360 + 540) % 360 - 180;
        if (Math.Abs(dLon) > 60) return null;
        var (xi, eta, gamma, k) = Series(g, latDeg * Deg, dLon * Deg);
        var (xi0, _, _, _) = Series(g, g.Lat0Deg * Deg, 0);
        double kA = g.K0 * RectifyingRadius(g);
        return new TmPoint(g.FalseEastingM + kA * eta, g.FalseNorthingM + kA * (xi - xi0), gamma / Deg, k);
    }

    /// <summary>The grid convergence γ (degrees, bearing of grid north clockwise from true north) at a place, or null
    /// where <see cref="Forward"/> is.</summary>
    public static double? Convergence(TmGrid g, double latDeg, double lonDeg) => Forward(g, latDeg, lonDeg)?.ConvergenceDeg;

    private static double RectifyingRadius(TmGrid g)
    {
        double n = g.F / (2 - g.F), n2 = n * n;
        return g.A / (1 + n) * (1 + n2 / 4 + n2 * n2 / 64 + n2 * n2 * n2 / 256);
    }

    private static double[] Alpha(double f)
    {
        double n = f / (2 - f), n2 = n * n, n3 = n2 * n, n4 = n3 * n, n5 = n4 * n, n6 = n5 * n;
        return new[]
        {
            0,
            n / 2 - 2 * n2 / 3 + 5 * n3 / 16 + 41 * n4 / 180 - 127 * n5 / 288 + 7891 * n6 / 37800,
            13 * n2 / 48 - 3 * n3 / 5 + 557 * n4 / 1440 + 281 * n5 / 630 - 1983433 * n6 / 1935360,
            61 * n3 / 240 - 103 * n4 / 140 + 15061 * n5 / 26880 + 167603 * n6 / 181440,
            49561 * n4 / 161280 - 179 * n5 / 168 + 6601661 * n6 / 7257600,
            34729 * n5 / 80640 - 3418889 * n6 / 1995840,
            212378941 * n6 / 319334400,
        };
    }

    // ξ, η (in units of the rectifying radius), convergence γ (rad) and point scale k for latitude φ, longitude from the
    // central meridian λ (rad).
    private static (double Xi, double Eta, double Gamma, double K) Series(TmGrid g, double phi, double lambda)
    {
        double e = Math.Sqrt(g.F * (2 - g.F));
        double[] alpha = Alpha(g.F);
        double cosL = Math.Cos(lambda), sinL = Math.Sin(lambda), tanL = Math.Tan(lambda);
        double tau = Math.Tan(phi);
        double sigma = Math.Sinh(e * Math.Atanh(e * tau / Math.Sqrt(1 + tau * tau)));
        double tauP = tau * Math.Sqrt(1 + sigma * sigma) - sigma * Math.Sqrt(1 + tau * tau);
        double xiP = Math.Atan2(tauP, cosL);
        double etaP = Math.Asinh(sinL / Math.Sqrt(tauP * tauP + cosL * cosL));
        double xi = xiP, eta = etaP, p = 1, q = 0;
        for (int j = 1; j <= 6; j++)
        {
            double c = Math.Cos(2 * j * xiP), s = Math.Sin(2 * j * xiP), ch = Math.Cosh(2 * j * etaP), sh = Math.Sinh(2 * j * etaP);
            xi += alpha[j] * s * ch;
            eta += alpha[j] * c * sh;
            p += 2 * j * alpha[j] * c * ch;
            q += 2 * j * alpha[j] * s * sh;
        }
        double gamma = Math.Atan(tauP / Math.Sqrt(1 + tauP * tauP) * tanL) + Math.Atan2(q, p);
        double sinPhi = Math.Sin(phi);
        double k = g.K0 * Math.Sqrt(1 - e * e * sinPhi * sinPhi) * Math.Sqrt(1 + tau * tau) / Math.Sqrt(tauP * tauP + cosL * cosL)
                   * (RectifyingRadius(g) / g.A) * Math.Sqrt(p * p + q * q);
        return (xi, eta, gamma, k);
    }
}
