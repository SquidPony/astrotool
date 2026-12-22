using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>One monthly declination extreme of the Moon (geocentric, of date) and where it rises and sets at the site.</summary>
public sealed record LunarExtreme(SkyTime Time, bool North, double DeclinationDeg, double? RiseAzimuthDeg, double? SetAzimuthDeg)
{
    /// <summary>The Moon's equatorial horizontal parallax at that instant (degrees).</summary>
    public double ParallaxDeg { get; init; } = Archaeo.LunarParallax;
}

/// <summary>
/// The Moon's monthly declination extremes ("lunistices") and the 18.6-year standstill envelope. Uses the corrected
/// engine, so the answers hold for ancient epochs too. Declinations are geocentric, for the Moon's centre, on the
/// true equator of date. Rise/set azimuths are for the Moon's centre on a flat (0° apparent) horizon seen from the
/// surface, with the parallax of that instant and standard refraction (1010 hPa, 10 °C), for a Moon that has
/// exactly the extreme declination. The real moonrise falls up to half a day from the extreme, when the declination
/// is up to 0.2° short of it (typically 0.05°), which Thom met by extrapolating between nights.
/// </summary>
public static class LunarExtremes
{
    private const double Deg = Math.PI / 180;

    private static double Dec(SkyTime t)
    {
        var at = t.Astro;
        var v = AE.RotateVector(AE.Rotation_EQJ_EQD(at), AE.GeoMoon(at));
        return Math.Asin(v.z / v.Length()) / Deg;
    }

    /// <summary>Equatorial horizontal parallax of the Moon (degrees) at an instant, from its geocentric distance.</summary>
    public static double Parallax(SkyTime t) =>
        Math.Asin(6378.137 / (AE.GeoMoon(t.Astro).Length() * 149597870.7)) / Deg;

    /// <summary>All monthly extremes between two instants, in time order.</summary>
    public static List<LunarExtreme> Find(SkyTime from, SkyTime to, GeoLocation where)
    {
        var result = new List<LunarExtreme>();
        const double step = 0.5; // days; extremes are ~13.7 days apart and smooth
        double prev2 = Dec(from.AddDays(-step)), prev1 = Dec(from);
        for (double d = step; from.Ut + d <= to.Ut + step; d += step)
        {
            double cur = Dec(from.AddDays(d));
            bool max = prev1 > prev2 && prev1 >= cur, min = prev1 < prev2 && prev1 <= cur;
            if (max || min)
            {
                var (t, dec) = Refine(from.AddDays(d - 2 * step), from.AddDays(d), max);
                if (t >= from && t <= to)
                {
                    // Refraction raises the apparent Moon by ~0.57° at the horizon; parallax lowers it by 0.90°–1.02°
                    // (the value at this instant, from the Moon's distance): its centre appears on a flat horizon
                    // when its geocentric altitude is about +0.95° − 0.57°.
                    double hp = Parallax(t);
                    result.Add(new LunarExtreme(t, max, dec,
                        Archaeo.RiseAzimuth(dec, where.LatitudeDeg, null, true, true, 0, hp),
                        Archaeo.RiseAzimuth(dec, where.LatitudeDeg, null, false, true, 0, hp)) { ParallaxDeg = hp });
                }
            }
            prev2 = prev1; prev1 = cur;
        }
        return result;
    }

    /// <summary>Golden-section search for the extreme inside [a, b].</summary>
    private static (SkyTime, double) Refine(SkyTime a, SkyTime b, bool max)
    {
        double lo = a.Ut, hi = b.Ut, g = (Math.Sqrt(5) - 1) / 2;
        double f(double ut) => max ? Dec(new SkyTime(ut)) : -Dec(new SkyTime(ut));
        double x1 = hi - g * (hi - lo), x2 = lo + g * (hi - lo), f1 = f(x1), f2 = f(x2);
        while (hi - lo > 1.0 / 1440)
        {
            if (f1 < f2) { lo = x1; x1 = x2; f1 = f2; x2 = lo + g * (hi - lo); f2 = f(x2); }
            else { hi = x2; x2 = x1; f2 = f1; x1 = hi - g * (hi - lo); f1 = f(x1); }
        }
        var t = new SkyTime((lo + hi) / 2);
        return (t, Dec(t));
    }

    /// <summary>The largest northern and southern extremes in a window (the standstill when the window spans one).</summary>
    public static (LunarExtreme? North, LunarExtreme? South) Envelope(IEnumerable<LunarExtreme> extremes)
    {
        var list = extremes.ToList();
        return (list.Where(e => e.North).MaxBy(e => e.DeclinationDeg), list.Where(e => !e.North).MinBy(e => e.DeclinationDeg));
    }
}
