using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>
/// The surface a gnomon stands on. <see cref="SlopeDeg"/> 0 = horizontal, 90 = a vertical wall; <see cref="FacingAzDeg"/>
/// is the azimuth the surface faces (the downhill direction; for a wall, the direction its face looks).
/// <see cref="Perpendicular"/>: the gnomon stands at right angles to the surface (a nail in a wall) instead of plumb.
/// </summary>
public readonly record struct GnomonPlane(double SlopeDeg = 0, double FacingAzDeg = 180, bool Perpendicular = false)
{
    public static GnomonPlane Horizontal => new(0, 180, false);
}

/// <summary>A point on the plane in its own coordinates (metres): <see cref="Right"/> and <see cref="Up"/> as seen facing it.</summary>
public readonly record struct PlanePoint(double Right, double Up)
{
    public double Length => Math.Sqrt(Right * Right + Up * Up);
}

/// <summary>
/// The shadow of the gnomon's tip at one moment. Lengths are measured on the plane from the foot of the gnomon.
/// Centre = shadow of the tip cast by the Sun's centre (the middle of the penumbra; what sundial tables use);
/// UpperLimb = the end of the full shadow (the upper limb just hidden: the sharp-looking edge, shortest);
/// LowerLimb = the outer end of the penumbra (longest). Null when the Sun does not light the face.
/// </summary>
public sealed record ShadowAt(SkyTime Time, double SunAltApparentDeg, double SunAltGeometricDeg, double SunAzDeg,
    double SemiDiameterDeg, PlanePoint? Centre, PlanePoint? UpperLimb, PlanePoint? LowerLimb, double? DirectionAzDeg)
{
    /// <summary>The Sun's declination (topocentric, apparent, of date).</summary>
    public double DeclinationDeg { get; init; }
}

/// <summary>Noon shadow on one day (at the Sun's upper transit).</summary>
public sealed record NoonShadow(string Name, SkyTime Time, double DeclinationDeg, double SunAltApparentDeg,
    PlanePoint? Centre, PlanePoint? UpperLimb, PlanePoint? LowerLimb, double? DirectionAzDeg);

/// <summary>
/// Gnomon and shadow geometry. Coordinates east-north-up; the Sun's direction comes from its apparent altitude
/// (Bennett refraction at the site's pressure, 10 °C) and azimuth. The tip's shadow is where the ray from the Sun
/// through the tip meets the plane through the gnomon's foot (Savoie 2009, ch. 2–4, for the horizontal, vertical
/// and inclined dials; Rohr 1970, the same in vector form).
/// </summary>
public static class Gnomon
{
    private const double Deg = Math.PI / 180;

    private static (double X, double Y, double Z) Unit(double altDeg, double azDeg)
    {
        double h = altDeg * Deg, a = azDeg * Deg;
        return (Math.Cos(h) * Math.Sin(a), Math.Cos(h) * Math.Cos(a), Math.Sin(h));
    }

    /// <summary>The plane's unit normal and its in-plane axes (right, up as seen facing it).</summary>
    public static ((double X, double Y, double Z) N, (double X, double Y, double Z) R, (double X, double Y, double Z) U) Axes(GnomonPlane p)
    {
        double b = p.SlopeDeg * Deg, a = p.FacingAzDeg * Deg;
        var n = (Math.Sin(b) * Math.Sin(a), Math.Sin(b) * Math.Cos(a), Math.Cos(b));
        var u = (-Math.Cos(b) * Math.Sin(a), -Math.Cos(b) * Math.Cos(a), Math.Sin(b));
        var r = (u.Item2 * n.Item3 - u.Item3 * n.Item2, u.Item3 * n.Item1 - u.Item1 * n.Item3, u.Item1 * n.Item2 - u.Item2 * n.Item1);
        return (n, r, u);
    }

    /// <summary>
    /// Shadow of the tip of a gnomon of height (length) <paramref name="h"/> for the Sun at apparent altitude/azimuth;
    /// null if the Sun is behind the plane or below the horizon.
    /// </summary>
    public static PlanePoint? Tip(double sunAltDeg, double sunAzDeg, double h, GnomonPlane plane)
    {
        if (sunAltDeg <= 0) return null;
        var (n, r, u) = Axes(plane);
        var s = Unit(sunAltDeg, sunAzDeg);
        var g = plane.Perpendicular ? n : (0.0, 0.0, 1.0);
        double ns = n.X * s.X + n.Y * s.Y + n.Z * s.Z;
        double ng = n.X * g.Item1 + n.Y * g.Item2 + n.Z * g.Item3;
        if (ns <= 1e-9 || ng <= 1e-9) return null;
        double t = h * ng / ns;
        double px = h * g.Item1 - t * s.X, py = h * g.Item2 - t * s.Y, pz = h * g.Item3 - t * s.Z;
        return new PlanePoint(px * r.X + py * r.Y + pz * r.Z, px * u.X + py * u.Y + pz * u.Z);
    }

    /// <summary>
    /// The plane point as an east-north-up offset from the foot, and the azimuth of the horizontal direction from the foot
    /// to the shadow's tip (null when the tip is straight above or below the foot).
    /// </summary>
    public static double? DirectionAz(PlanePoint p, GnomonPlane plane)
    {
        var (_, r, u) = Axes(plane);
        double x = p.Right * r.X + p.Up * u.X, y = p.Right * r.Y + p.Up * u.Y;
        if (Math.Abs(x) < 1e-12 && Math.Abs(y) < 1e-12) return null;
        double az = Math.Atan2(x, y) / Deg;
        if (az < 0) az += 360;
        return az >= 360 - 1e-7 ? 0 : az;
    }

    /// <summary>The shadow at an instant at a site; the Sun topocentric, apparent of date.</summary>
    public static ShadowAt At(SkyTime t, GeoLocation where, double h, GnomonPlane plane)
    {
        var obs = where.ToObserver();
        var eq = AE.Equator(Body.Sun, t.Astro, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        var hor = AE.Horizon(t.Astro, obs, eq.ra, eq.dec, Refraction.None);
        double sd = ZenithPassages.SemiDiameterAt1Au / eq.dist;
        return Shadow(t, hor.altitude, hor.azimuth, sd, where, h, plane) with { DeclinationDeg = eq.dec };
    }

    private static ShadowAt Shadow(SkyTime t, double geoAlt, double az, double sd, GeoLocation where, double h, GnomonPlane plane)
    {
        double p = Archaeo.PressureAtHeight(where.HeightM);
        double App(double a) => a + Archaeo.RefractionForTrue(a, p);
        var c = Tip(App(geoAlt), az, h, plane);
        var up = Tip(App(geoAlt + sd), az, h, plane);
        var lo = Tip(App(geoAlt - sd), az, h, plane);
        return new ShadowAt(t, App(geoAlt), geoAlt, az, sd, c, up, lo, c is { } cc ? DirectionAz(cc, plane) : null);
    }

    /// <summary>
    /// The noon shadow at the equinoxes and solstices of the year starting at <paramref name="from"/> (the Sun at
    /// apparent ecliptic longitude 0°, 90°, 180°, 270°; the noon of that local day).
    /// </summary>
    public static List<NoonShadow> Seasons(SkyTime from, GeoLocation where, double h, GnomonPlane plane)
    {
        var obs = where.ToObserver();
        var list = new List<NoonShadow>();
        foreach (var (lon, name) in new[] { (0.0, "March equinox"), (90.0, "June solstice"), (180.0, "September equinox"), (270.0, "December solstice") })
        {
            AstroTime? hit = null;
            for (int k = 0; k < 40 && hit is null; k++)
                hit = AE.SearchSunLongitude(lon, from.Astro.AddDays(k * 10.0), 10.0);
            if (hit is null) continue;
            // The upper transit nearest the moment.
            var noon = AE.SearchHourAngle(Body.Sun, obs, 0, hit.AddDays(-0.5), +1).time;
            var eq = AE.Equator(Body.Sun, noon, obs, EquatorEpoch.OfDate, Aberration.Corrected);
            var hor = AE.Horizon(noon, obs, eq.ra, eq.dec, Refraction.None);
            var s = Shadow(SkyTime.FromAstro(noon), hor.altitude, hor.azimuth, ZenithPassages.SemiDiameterAt1Au / eq.dist, where, h, plane);
            list.Add(new NoonShadow(name, s.Time, eq.dec, s.SunAltApparentDeg, s.Centre, s.UpperLimb, s.LowerLimb, s.DirectionAzDeg));
        }
        return list.OrderBy(n => n.Time.Ut).ToList();
    }

    /// <summary>
    /// A day curve: the tip's shadow (Sun's centre, refraction included) through the day for a fixed declination,
    /// sampled every <paramref name="stepDeg"/> of hour angle, as polylines (broken where the Sun is down, behind the
    /// plane, or the shadow longer than <paramref name="maxLength"/>). Each point carries its hour angle (degrees).
    /// </summary>
    public static List<List<(PlanePoint P, double HourAngleDeg)>> DayCurve(double decDeg, double latDeg, double heightM,
        double h, GnomonPlane plane, double maxLength, double stepDeg = 1)
    {
        double p = Archaeo.PressureAtHeight(heightM);
        var runs = new List<List<(PlanePoint, double)>>();
        List<(PlanePoint, double)>? run = null;
        for (double ha = -180; ha <= 180 + 1e-9; ha += stepDeg)
        {
            var (alt, az) = Archaeo.HorizonOf(decDeg, ha, latDeg);
            var tip = alt > -1 ? Tip(alt + Archaeo.RefractionForTrue(alt, p), az, h, plane) : null;
            if (tip is { } pt && pt.Length <= maxLength)
            {
                run ??= new List<(PlanePoint, double)>();
                run.Add((pt, ha));
            }
            else if (run != null) { if (run.Count > 1) runs.Add(run); run = null; }
        }
        if (run is { Count: > 1 }) runs.Add(run);
        return runs;
    }

    /// <summary>
    /// An hour line of apparent solar time (hour angle <paramref name="hourAngleDeg"/>): the tip's shadow for
    /// declinations from <paramref name="decLo"/> to <paramref name="decHi"/>. On a horizontal dial without refraction it
    /// is a straight line (the plane of that hour circle through the tip, cut by the dial).
    /// </summary>
    public static List<PlanePoint> HourLine(double hourAngleDeg, double decLo, double decHi, double latDeg, double heightM,
        double h, GnomonPlane plane, double maxLength)
    {
        double p = Archaeo.PressureAtHeight(heightM);
        var list = new List<PlanePoint>();
        for (int i = 0; i <= 24; i++)
        {
            double d = decLo + (decHi - decLo) * i / 24;
            var (alt, az) = Archaeo.HorizonOf(d, hourAngleDeg, latDeg);
            if (alt <= -1) continue;
            if (Tip(alt + Archaeo.RefractionForTrue(alt, p), az, h, plane) is { } pt && pt.Length <= maxLength) list.Add(pt);
        }
        return list;
    }

    /// <summary>
    /// What an observer would infer from noon shadows read at the solstices: latitude φ = (z_June + z_December)/2 and
    /// obliquity ε = (z_December − z_June)/2 from the noon zenith distances (northern hemisphere sign convention:
    /// z positive when the Sun is south of the zenith). Read at the edge of the full shadow (upper limb) both |z| are
    /// short by the semi-diameter: outside the tropics φ comes out about 16′ low and ε nearly right; inside them, where
    /// the June Sun is north of the zenith, φ comes out right and ε about 16′ low.
    /// </summary>
    public static (double LatitudeDeg, double ObliquityDeg) FromSolstices(double zJuneDeg, double zDecemberDeg) =>
        ((zJuneDeg + zDecemberDeg) / 2, (zDecemberDeg - zJuneDeg) / 2);
}
