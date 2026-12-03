using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>A declination of interest at an epoch (solstice, standstill…) and where it meets a flat horizon.</summary>
public sealed record ArchaeoTarget(string Id, string Name, string Group, double DeclinationDeg, string Note);

/// <summary>A target matching a sightline's declination range.</summary>
public sealed record SightlineMatch(string Id, string Name, string Kind, double DeclinationDeg, double OffsetDeg);

/// <summary>Result of reducing a sightline (azimuth + apparent horizon altitude) to declination, with uncertainty.</summary>
public sealed record SightlineResult(double DeclinationDeg, double MinDeg, double MaxDeg, double TrueAltitudeDeg,
    List<SightlineMatch> Matches);

/// <summary>
/// Archaeoastronomy calculations: obliquity over millennia, declination lines (as in Stellarium's ArchaeoLines),
/// and the azimuth/altitude to declination reduction used for site alignments.
/// </summary>
public static class Archaeo
{
    private const double Deg = Math.PI / 180;

    /// <summary>Mean inclination of the Moon's orbit to the ecliptic (degrees). The real value swings ±0.15°.</summary>
    public const double LunarInclination = 5.145;

    /// <summary>Mean lunar horizontal parallax (degrees), used for lunar lines seen from the Earth's surface.</summary>
    public const double LunarParallax = 0.9507;

    /// <summary>Mean obliquity of the ecliptic in degrees (Laskar 1986, valid ±10,000 years from J2000).</summary>
    public static double MeanObliquity(SkyTime t)
    {
        double u = t.Astro.tt / 3_652_500.0; // units of 10,000 Julian years
        double[] c = { 84381.448, -4680.93, -1.55, 1999.25, -51.38, -249.67, -39.05, 7.12, 27.87, 5.79, 2.45 };
        double s = 0, p = 1;
        foreach (double k in c) { s += k * p; p *= u; }
        return s / 3600.0;
    }

    /// <summary>The classic alignment declinations at an epoch.</summary>
    public static List<ArchaeoTarget> Targets(SkyTime t)
    {
        double e = MeanObliquity(t);
        double cross = Math.Asin(Math.Sin(e * Deg) * Math.Sin(45 * Deg)) / Deg; // Sun at ecliptic longitude 45°/135°…
        return new List<ArchaeoTarget>
        {
            new("sol-n", "June solstice", "sun", e, "Sun's northernmost rising and setting"),
            new("xq-n", "Cross-quarter (May/Aug)", "sun", cross, "Sun halfway in longitude between equinox and solstice"),
            new("equinox", "Equinox", "sun", 0, "Sun on the celestial equator"),
            new("xq-s", "Cross-quarter (Nov/Feb)", "sun", -cross, "Sun halfway in longitude between equinox and solstice"),
            new("sol-s", "December solstice", "sun", -e, "Sun's southernmost rising and setting"),
            new("major-n", "Major lunar standstill (N)", "moon", e + LunarInclination, "Moon's northern limit every 18.6 years"),
            new("minor-n", "Minor lunar standstill (N)", "moon", e - LunarInclination, "Moon's northern limit at the minor standstill"),
            new("minor-s", "Minor lunar standstill (S)", "moon", -(e - LunarInclination), "Moon's southern limit at the minor standstill"),
            new("major-s", "Major lunar standstill (S)", "moon", -(e + LunarInclination), "Moon's southern limit every 18.6 years"),
        };
    }

    /// <summary>Altitude (geometric) and azimuth of a point at declination/hour angle for a latitude, degrees.</summary>
    public static (double Alt, double Az) HorizonOf(double decDeg, double hourAngleDeg, double latDeg)
    {
        double d = decDeg * Deg, h = hourAngleDeg * Deg, f = latDeg * Deg;
        double sinAlt = Math.Sin(f) * Math.Sin(d) + Math.Cos(f) * Math.Cos(d) * Math.Cos(h);
        double alt = Math.Asin(Math.Clamp(sinAlt, -1, 1));
        double az = Math.Atan2(-Math.Cos(d) * Math.Sin(h), Math.Sin(d) * Math.Cos(f) - Math.Cos(d) * Math.Sin(f) * Math.Cos(h));
        return (alt / Deg, ((az / Deg) % 360 + 360) % 360);
    }

    /// <summary>Declination (degrees) of the direction at azimuth/altitude (geometric altitude, degrees) for a latitude.</summary>
    public static double DeclinationOf(double azDeg, double altDeg, double latDeg)
    {
        double a = azDeg * Deg, h = altDeg * Deg, f = latDeg * Deg;
        return Math.Asin(Math.Clamp(Math.Sin(f) * Math.Sin(h) + Math.Cos(f) * Math.Cos(h) * Math.Cos(a), -1, 1)) / Deg;
    }

    /// <summary>Refraction (degrees) to subtract from an apparent altitude (Bennett 1982, standard atmosphere).</summary>
    public static double RefractionFromApparent(double apparentAltDeg)
    {
        double h = Math.Max(apparentAltDeg, -1.5);
        return 1.0 / Math.Tan((h + 7.31 / (h + 4.4)) * Deg) / 60.0;
    }

    /// <summary>
    /// Azimuth (degrees east of north) where a declination meets a horizon of the given geometric altitude,
    /// rising (east) or setting (west); null if it never reaches that altitude.
    /// </summary>
    public static double? AzimuthAt(double decDeg, double latDeg, double horizonAltDeg, bool rising)
    {
        double d = decDeg * Deg, f = latDeg * Deg, h = horizonAltDeg * Deg;
        double cosA = (Math.Sin(d) - Math.Sin(f) * Math.Sin(h)) / (Math.Cos(f) * Math.Cos(h));
        if (cosA < -1 || cosA > 1) return null;
        double a = Math.Acos(cosA) / Deg;
        return rising ? a : 360 - a;
    }

    /// <summary>
    /// Declination lines for the sky view: each target's diurnal circle as (azimuth, geometric altitude) pairs.
    /// Lunar lines include the Moon's horizontal parallax (as seen from the surface), as ArchaeoLines does.
    /// </summary>
    public static List<ScenePath> Lines(SkyTime t, GeoLocation where, HorizonProfile? horizon = null)
    {
        var result = new List<ScenePath>();
        foreach (var target in Targets(t))
        {
            var pts = new List<double>();
            bool moon = target.Group == "moon";
            for (int ha = -180; ha <= 180; ha += 2)
            {
                var (alt, az) = HorizonOf(target.DeclinationDeg, ha, where.LatitudeDeg);
                if (moon) alt -= Math.Asin(Math.Sin(LunarParallax * Deg) * Math.Cos(alt * Deg)) / Deg;
                pts.Add(Math.Round(az, 3));
                pts.Add(Math.Round(alt, 3));
            }
            var ticks = new List<SceneTick>();
            foreach (bool rising in new[] { true, false })
            {
                if (RiseAzimuth(target.DeclinationDeg, where.LatitudeDeg, horizon, rising, moon) is not { } az) continue;
                int best = 0; double bestD = 999;
                for (int i = 0; i < pts.Count / 2; i++)
                {
                    double dd = Math.Abs(((pts[2 * i] - az + 540) % 360) - 180);
                    if (dd < bestD) { bestD = dd; best = i; }
                }
                ticks.Add(new SceneTick(best, $"{target.Name} {az:F1}°"));
            }
            result.Add(new ScenePath(target.Id, "hor-" + target.Group, pts.ToArray(), ticks));
        }
        return result;
    }

    /// <summary>
    /// Azimuth where a declination's diurnal circle meets the horizon (flat, or a measured profile in apparent
    /// altitude), rising or setting. Lunar circles include parallax. Null if it never does.
    /// </summary>
    public static double? RiseAzimuth(double decDeg, double latDeg, HorizonProfile? horizon, bool rising, bool moon)
    {
        // Walk the circle from lower culmination to upper culmination on the chosen side and find the first point
        // whose apparent altitude reaches the horizon's.
        double prevDiff = double.NaN, prevAz = 0;
        for (double ha = 180; ha >= 0; ha -= 0.5)
        {
            double h = rising ? -ha : ha;
            var (alt, az) = HorizonOf(decDeg, h, latDeg);
            if (moon) alt -= Math.Asin(Math.Sin(LunarParallax * Deg) * Math.Cos(alt * Deg)) / Deg;
            double apparent = alt + RefractionForTrue(alt);
            double diff = apparent - (horizon?.AltitudeAt(az) ?? 0);
            if (!double.IsNaN(prevDiff) && prevDiff < 0 && diff >= 0)
                return prevAz + (az - prevAz + (Math.Abs(az - prevAz) > 180 ? (az > prevAz ? -360 : 360) : 0)) * (-prevDiff / (diff - prevDiff));
            prevDiff = diff; prevAz = az;
        }
        return null;
    }

    /// <summary>Refraction (degrees) for a true altitude (Saemundsson 1986, standard atmosphere).</summary>
    public static double RefractionForTrue(double trueAltDeg)
    {
        double h = Math.Max(trueAltDeg, -1.0);
        return 1.02 / Math.Tan((h + 10.3 / (h + 5.11)) * Deg) / 60.0;
    }

    /// <summary>
    /// Reduce a sightline to declination: azimuth (true, degrees) and apparent horizon altitude with their
    /// uncertainties, at the observer's latitude and epoch. Matches the classic targets and named stars.
    /// </summary>
    public static SightlineResult Sightline(double azDeg, double apparentAltDeg, double azErrDeg, double altErrDeg,
        GeoLocation where, SkyTime t)
    {
        double trueAlt = apparentAltDeg - RefractionFromApparent(apparentAltDeg);
        double dec = DeclinationOf(azDeg, trueAlt, where.LatitudeDeg);
        double lo = double.MaxValue, hi = double.MinValue;
        foreach (int sa in new[] { -1, 0, 1 })
            foreach (int sh in new[] { -1, 0, 1 })
            {
                double h = apparentAltDeg + sh * altErrDeg;
                double d = DeclinationOf(azDeg + sa * azErrDeg, h - RefractionFromApparent(h), where.LatitudeDeg);
                lo = Math.Min(lo, d); hi = Math.Max(hi, d);
            }

        var matches = new List<SightlineMatch>();
        foreach (var target in Targets(t))
        {
            double tdec = target.DeclinationDeg;
            if (target.Group == "moon")
            {
                // Seen from the surface the Moon sits lower by its parallax, so it meets this horizon where the
                // direction's declination is smaller in magnitude than the geocentric one.
                double geoAlt = trueAlt + Math.Asin(Math.Sin(LunarParallax * Deg) * Math.Cos(trueAlt * Deg)) / Deg;
                bool east = azDeg < 180;
                if (AzimuthAt(tdec, where.LatitudeDeg, geoAlt, east) is { } az) tdec = DeclinationOf(az, trueAlt, where.LatitudeDeg);
            }
            if (tdec >= lo - 0.5 && tdec <= hi + 0.5)
                matches.Add(new SightlineMatch(target.Id, target.Name, target.Group == "moon" ? "Moon" : "Sun", tdec, tdec - dec));
        }
        // Named stars at the epoch (declination of date).
        var toDate = AE.Rotation_EQJ_EQD(t.Astro);
        foreach (var s in SkyCatalog.Stars)
        {
            if (s.VMag > 2.5 && s.ProperName.Length == 0) continue;
            if (s.VMag > 3.5) break;
            var (ra, de) = s.PositionAt(t.Astro.tt / 365.25);
            var v = AE.RotateVector(toDate, new AstroVector(Math.Cos(de * Deg) * Math.Cos(ra * Deg), Math.Cos(de * Deg) * Math.Sin(ra * Deg), Math.Sin(de * Deg), t.Astro));
            double sdec = Math.Asin(Math.Clamp(v.z / v.Length(), -1, 1)) / Deg;
            if (sdec >= lo && sdec <= hi)
                matches.Add(new SightlineMatch(s.Id, s.DisplayName, $"Star, mag {s.VMag:F1}", sdec, sdec - dec));
        }
        matches.Sort((a, b) => Math.Abs(a.OffsetDeg).CompareTo(Math.Abs(b.OffsetDeg)));
        return new SightlineResult(dec, lo, hi, trueAlt, matches);
    }
}
