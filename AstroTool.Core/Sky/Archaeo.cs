using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>A declination of interest at an epoch (solstice, standstill…) and where it meets a flat horizon.</summary>
public sealed record ArchaeoTarget(string Id, string Name, string Group, double DeclinationDeg, string Note);

/// <summary>
/// A target matching a sightline. <see cref="DeclinationDeg"/> is the target's own geocentric declination of date;
/// <see cref="OffsetDeg"/> is target minus sightline, where the sightline's declination is the one that applies to
/// the target's kind: the plain one for stars, the Sun's centre for solar targets, the Moon's centre (corrected for
/// parallax) for lunar targets. <see cref="Detail"/> gives the offsets for the upper and lower limb.
/// </summary>
public sealed record SightlineMatch(string Id, string Name, string Kind, double DeclinationDeg, double OffsetDeg,
    string Detail = "");

/// <summary>
/// Geocentric declination of a disc's centre when its upper limb, its centre or its lower limb stands on the sighted
/// horizon point ("upper limb" = first or last gleam; "lower limb" = the whole disc standing on the horizon).
/// </summary>
public readonly record struct LimbDeclinations(double UpperLimbDeg, double CentreDeg, double LowerLimbDeg);

/// <summary>
/// Result of reducing a sightline (azimuth + apparent horizon altitude) to declination, with uncertainty.
/// <see cref="DeclinationDeg"/> is the astronomical declination of the horizon point itself (what a star there has).
/// <see cref="Sun"/> and <see cref="Moon"/> give the declination of the Sun's or Moon's centre for each limb
/// convention; the Moon's includes its mean horizontal parallax, as in Thom's and Ruggles' lunar declinations.
/// </summary>
public sealed record SightlineResult(double DeclinationDeg, double MinDeg, double MaxDeg, double TrueAltitudeDeg,
    List<SightlineMatch> Matches)
{
    /// <summary>Refraction removed from the apparent altitude (degrees).</summary>
    public double RefractionDeg { get; init; }
    public double PressureHPa { get; init; } = Archaeo.StandardPressureHPa;
    public double TemperatureC { get; init; } = Archaeo.StandardTemperatureC;
    public LimbDeclinations Sun { get; init; }
    public LimbDeclinations Moon { get; init; }
    /// <summary>Range of the Moon-centre declination over the azimuth and altitude uncertainties.</summary>
    public double MoonMinDeg { get; init; }
    public double MoonMaxDeg { get; init; }
}

/// <summary>
/// The sightline to a near foresight seen from a point a few steps from the observer's (<see cref="Archaeo.StepAway"/>):
/// <see cref="AcrossM"/> to the right (+) or left (−) of the line, facing the foresight; <see cref="AlongM"/> towards it
/// (+) or back (−). <see cref="Valid"/> is false when the step reaches or passes the foresight.
/// </summary>
public readonly record struct StepShift(double AcrossM, double AlongM, double AzimuthDeg, double ApparentAltitudeDeg,
    double DistanceM, double DeclinationDeg, bool Valid);

/// <summary>One step size of the "a few steps away" table: the shifts left, right, back and forward.</summary>
public sealed record FewStepsRow(double StepM, StepShift Left, StepShift Right, StepShift Back, StepShift Forward);

/// <summary>
/// Archaeoastronomy calculations: obliquity over millennia, declination lines (as in Stellarium's ArchaeoLines),
/// and the azimuth/altitude to declination reduction used for site alignments.
/// </summary>
public static class Archaeo
{
    private const double Deg = Math.PI / 180;

    /// <summary>Mean inclination of the Moon's orbit to the ecliptic (degrees; 5°08′43″). The real value swings ±0.15°.</summary>
    public const double LunarInclination = 5.145;

    /// <summary>
    /// Amplitude (degrees) of the 173-day oscillation of the inclination caused by the Sun: Thom's Δ ≈ 9′. Near a
    /// standstill the monthly extremes reach ε ± i ± Δ when the Sun is near a lunar node (eclipse seasons).
    /// Checked against the engine: 2025 maxima ±28.72° = ε + i + 0.14°; 3002 BCE +29.31° = ε + i + 0.15°.
    /// </summary>
    public const double LunarInclinationWobble = 0.15;

    /// <summary>Mean equatorial horizontal parallax of the Moon (degrees, 57′02.6″); the real value runs 0.90°–1.02°.</summary>
    public const double LunarParallax = 0.9507;

    /// <summary>Horizontal parallax of the Sun (degrees, 8.794″).</summary>
    public const double SolarParallax = 0.00244;

    /// <summary>Mean semi-diameter of the Sun (degrees, 16′00″; 15′45″–16′16″ over the year).</summary>
    public const double SunSemiDiameter = 0.2666;

    /// <summary>Mean semi-diameter of the Moon (degrees, 15′33″ = 0.2725 × mean parallax; 14′42″–16′44″).</summary>
    public const double MoonSemiDiameter = 0.2591;

    /// <summary>The atmosphere Bennett's and Sæmundsson's refraction formulas assume: 1010 hPa, 10 °C.</summary>
    public const double StandardPressureHPa = 1010, StandardTemperatureC = 10;

    /// <summary>
    /// Pressure (hPa) of the ICAO standard atmosphere at a height above sea level, scaled so that sea level gives the
    /// refraction formulas' own 1010 hPa. At 2,400 m it is 25% lower, and so is the refraction.
    /// </summary>
    public static double PressureAtHeight(double heightM) =>
        StandardPressureHPa * Math.Pow(Math.Max(0.05, 1 - 2.25577e-5 * heightM), 5.25588);

    /// <summary>
    /// Mean obliquity of the ecliptic in degrees: the angle between the mean equator and ecliptic poles of Vondrák,
    /// Capitaine &amp; Wallace 2011 (the same model as the ecliptic drawn in the sky view). Laskar 1986, used here
    /// before, agrees within 6″ back to 3000 BCE and 11″ at 4000 BCE.
    /// </summary>
    public static double MeanObliquity(SkyTime t) => Precession.MeanObliquityDeg(Precession.JulianEpoch(t.Astro.tt));

    /// <summary>The classic alignment declinations at an epoch.</summary>
    public static List<ArchaeoTarget> Targets(SkyTime t)
    {
        double e = MeanObliquity(t);
        double cross = Math.Asin(Math.Sin(e * Deg) * Math.Sin(45 * Deg)) / Deg; // Sun at ecliptic longitude 45°/135°…
        return new List<ArchaeoTarget>
        {
            new("sol-n", "June solstice", "sun", e, "Sun's centre at its northern limit: δ = +ε (mean obliquity of date)"),
            new("xq-n", "Cross-quarter (May/Aug)", "sun", cross, "Sun at ecliptic longitude 45° or 135°: halfway in longitude, not in time, between equinox and solstice"),
            new("equinox", "Equinox", "sun", 0, "Sun's centre on the celestial equator (the astronomical equinox, δ = 0)"),
            new("xq-s", "Cross-quarter (Nov/Feb)", "sun", -cross, "Sun at ecliptic longitude 225° or 315°: halfway in longitude, not in time, between equinox and solstice"),
            new("sol-s", "December solstice", "sun", -e, "Sun's centre at its southern limit: δ = −ε (mean obliquity of date)"),
            new("major-n", "Major lunar standstill (N)", "moon", e + LunarInclination, "Mean northern limit of the Moon's centre, geocentric: δ = ε + i (i = 5.145°). Monthly extremes swing ±0.15° about it"),
            new("minor-n", "Minor lunar standstill (N)", "moon", e - LunarInclination, "Mean northern limit at the minor standstill, geocentric: δ = ε − i. Monthly extremes swing ±0.15° about it"),
            new("minor-s", "Minor lunar standstill (S)", "moon", -(e - LunarInclination), "Mean southern limit at the minor standstill, geocentric: δ = −(ε − i). Monthly extremes swing ±0.15° about it"),
            new("major-s", "Major lunar standstill (S)", "moon", -(e + LunarInclination), "Mean southern limit of the Moon's centre, geocentric: δ = −(ε + i). Monthly extremes swing ±0.15° about it"),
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

    /// <summary>
    /// Refraction (degrees) to subtract from an apparent altitude: Bennett 1982 (J. Navigation 35, 255; Meeus 16.3),
    /// for 1010 hPa and 10 °C, scaled by (P/1010)·(283/(273+T)) for other conditions. Bennett fitted it for 0°–90°
    /// (within 0.07′); below the astronomical horizon it is an extrapolation, held constant under −1.5° (56′), and
    /// good to a few arcminutes there. Real refraction at the horizon also varies from day to day by about 0.15°
    /// (1σ; Schaefer and Liller 1990, PASP 102, 796), more over water or ice.
    /// </summary>
    public static double RefractionFromApparent(double apparentAltDeg, double pressureHPa = StandardPressureHPa,
        double temperatureC = StandardTemperatureC)
    {
        double h = Math.Max(apparentAltDeg, -1.5);
        double scale = pressureHPa / StandardPressureHPa * (283.0 / (273.0 + temperatureC));
        return scale / Math.Tan((h + 7.31 / (h + 4.4)) * Deg) / 60.0;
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
    /// <remarks>
    /// The disc's centre by default. <paramref name="limbDeg"/> picks the part of the disc that touches the horizon:
    /// 0 = centre, +semi-diameter = upper limb (first or last gleam), −semi-diameter = lower limb (the whole disc
    /// standing on the horizon). <paramref name="parallaxDeg"/> is the Moon's horizontal parallax (mean by default).
    /// </remarks>
    public static double? RiseAzimuth(double decDeg, double latDeg, HorizonProfile? horizon, bool rising, bool moon,
        double limbDeg = 0, double parallaxDeg = LunarParallax)
    {
        // Walk the circle from lower culmination to upper culmination on the chosen side and find the first point
        // whose apparent altitude reaches the horizon's.
        double prevDiff = double.NaN, prevAz = 0;
        for (double ha = 180; ha >= 0; ha -= 0.5)
        {
            double h = rising ? -ha : ha;
            var (alt, az) = HorizonOf(decDeg, h, latDeg);
            if (moon) alt -= Math.Asin(Math.Sin(parallaxDeg * Deg) * Math.Cos(alt * Deg)) / Deg;
            alt += limbDeg;
            double apparent = alt + RefractionForTrue(alt);
            double diff = apparent - (horizon?.AltitudeAt(az) ?? 0);
            if (!double.IsNaN(prevDiff) && prevDiff < 0 && diff >= 0)
                return prevAz + (az - prevAz + (Math.Abs(az - prevAz) > 180 ? (az > prevAz ? -360 : 360) : 0)) * (-prevDiff / (diff - prevDiff));
            prevDiff = diff; prevAz = az;
        }
        return null;
    }

    /// <summary>
    /// Refraction (degrees) to add to a true altitude: the exact inverse of <see cref="RefractionFromApparent"/>, so
    /// that lines drawn from a declination and declinations reduced from a sightline agree at every altitude. Above
    /// the horizon it equals Sæmundsson's 1986 formula within 0.1′ (the form used here before, which was held
    /// constant below −1° true and so fell 3′ short at an apparent altitude of −0.5° and 11′ at −1°).
    /// </summary>
    public static double RefractionForTrue(double trueAltDeg, double pressureHPa = StandardPressureHPa,
        double temperatureC = StandardTemperatureC)
    {
        double r = 0;
        for (int i = 0; i < 12; i++) r = RefractionFromApparent(trueAltDeg + r, pressureHPa, temperatureC);
        return r;
    }

    /// <summary>
    /// Reduce a sightline to declination: azimuth (true, degrees) and apparent horizon altitude with their
    /// uncertainties, at the observer's latitude and epoch. Matches the classic targets and named stars.
    /// <para>
    /// Conventions. The main declination is that of the horizon point itself (refraction removed; what a star seen
    /// there has). For the Sun and the Moon the result also gives the geocentric declination of the disc's centre
    /// when its upper limb, centre or lower limb stands on that point: semi-diameters 16.0′ (Sun) and 15.5′ (Moon),
    /// parallax 8.8″ (Sun) and the mean 57.0′ × cos(altitude) (Moon). Solar and lunar targets are compared with the
    /// centre values; a match lists the offsets for the limbs too. Refraction is Bennett's for the given pressure and
    /// temperature (default 1010 hPa, 10 °C: the formula's own standard atmosphere).
    /// </para>
    /// </summary>
    public static SightlineResult Sightline(double azDeg, double apparentAltDeg, double azErrDeg, double altErrDeg,
        GeoLocation where, SkyTime t, double? pressureHPa = null, double? temperatureC = null)
    {
        double p = pressureHPa ?? StandardPressureHPa, temp = temperatureC ?? StandardTemperatureC;
        double lat = where.LatitudeDeg;
        double TrueAlt(double apparent) => apparent - RefractionFromApparent(apparent, p, temp);
        // Geocentric altitude of a body's centre seen at topocentric true altitude h (centre), horizontal parallax hp.
        static double Geocentric(double h, double hp) => h + Math.Asin(Math.Sin(hp * Deg) * Math.Cos(h * Deg)) / Deg;
        LimbDeclinations Limbs(double az, double trueAltOfPoint, double semiDiameter, double hp) => new(
            DeclinationOf(az, Geocentric(trueAltOfPoint - semiDiameter, hp), lat),
            DeclinationOf(az, Geocentric(trueAltOfPoint, hp), lat),
            DeclinationOf(az, Geocentric(trueAltOfPoint + semiDiameter, hp), lat));

        double trueAlt = TrueAlt(apparentAltDeg);
        double dec = DeclinationOf(azDeg, trueAlt, lat);
        var sun = Limbs(azDeg, trueAlt, SunSemiDiameter, SolarParallax);
        var moon = Limbs(azDeg, trueAlt, MoonSemiDiameter, LunarParallax);
        double lo = double.MaxValue, hi = double.MinValue, moonLo = double.MaxValue, moonHi = double.MinValue;
        foreach (int sa in new[] { -1, 0, 1 })
            foreach (int sh in new[] { -1, 0, 1 })
            {
                double h = TrueAlt(apparentAltDeg + sh * altErrDeg), a = azDeg + sa * azErrDeg;
                double d = DeclinationOf(a, h, lat);
                lo = Math.Min(lo, d); hi = Math.Max(hi, d);
                double dm = DeclinationOf(a, Geocentric(h, LunarParallax), lat);
                moonLo = Math.Min(moonLo, dm); moonHi = Math.Max(moonHi, dm);
            }

        static string S(double v) => (v < 0 ? "−" : "+") + Math.Abs(v).ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
        var matches = new List<SightlineMatch>();
        foreach (var target in Targets(t))
        {
            bool isMoon = target.Group == "moon";
            double tdec = target.DeclinationDeg;
            var limbs = isMoon ? moon : sun;
            // Solar targets against the Sun-centre declination, lunar ones against the parallax-corrected Moon-centre
            // declination; ±0.5° of slack takes in either limb and, for the Moon, the ±0.15° wobble of its limits.
            double rangeLo = isMoon ? moonLo : lo, rangeHi = isMoon ? moonHi : hi;
            if (tdec < rangeLo - 0.5 || tdec > rangeHi + 0.5) continue;
            string detail = $"upper limb {S(tdec - limbs.UpperLimbDeg)}°, lower limb {S(tdec - limbs.LowerLimbDeg)}°";
            matches.Add(new SightlineMatch(target.Id, target.Name,
                isMoon ? "Moon's centre, geocentric, mean limit ±0.15°" : "Sun's centre", tdec, tdec - limbs.CentreDeg, detail));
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
            if (sdec < lo || sdec > hi) continue;
            // Thom's rule of thumb (Megalithic Sites in Britain, 1967): in clear air a star is lost below an
            // altitude in degrees about equal to its magnitude. Schaefer (1986, Archaeoastronomy 10, S32) finds larger
            // angles for ordinary skies, so this flags only the clear cases.
            double extinctionAngle = Math.Max(0, s.VMag);
            string kind = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Star, mag {s.VMag:F1}")
                + (apparentAltDeg < extinctionAngle
                    ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"; not visible this low: extinction angle about {extinctionAngle:F0}° or more")
                    : "");
            matches.Add(new SightlineMatch(s.Id, s.DisplayName, kind, sdec, sdec - dec));
        }
        matches.Sort((a, b) => Math.Abs(a.OffsetDeg).CompareTo(Math.Abs(b.OffsetDeg)));
        return new SightlineResult(dec, lo, hi, trueAlt, matches)
        {
            RefractionDeg = apparentAltDeg - trueAlt, PressureHPa = p, TemperatureC = temp,
            Sun = sun, Moon = moon, MoonMinDeg = moonLo, MoonMaxDeg = moonHi,
        };
    }

    /// <summary>
    /// "A few steps away" (Zotti et al.'s question; feature-gaps 2026-12 §3 #6, review 2026-12-18 item 13): the sightline
    /// to a foresight at horizontal distance <paramref name="distanceM"/>, seen at azimuth <paramref name="azDeg"/> and
    /// apparent altitude <paramref name="apparentAltDeg"/>, from a point <paramref name="acrossM"/> to the right of the
    /// line and <paramref name="alongM"/> towards the foresight. In the plane of the ground the new azimuth is
    /// az + atan2(−across, D − along) (a step of N to the side turns it by atan(N/D)) and the distance
    /// √(across² + (D − along)²). The foresight's height above the eye is found from the altitude and D and kept
    /// (<see cref="PointPair.HeightFor"/>: Earth curvature on the ellipsoid's radius along the line and terrestrial
    /// refraction k), so the new altitude follows from it at the new distance; the eye is taken to stay at the same height
    /// (level ground). The latitude moves with the step. δ is the horizon point's declination, Bennett refraction removed
    /// at <paramref name="pressureHPa"/> and <paramref name="temperatureC"/>, as in <see cref="Sightline"/>.
    /// </summary>
    public static StepShift StepAway(double azDeg, double apparentAltDeg, double distanceM, double acrossM, double alongM,
        double latDeg, double pressureHPa = StandardPressureHPa, double temperatureC = StandardTemperatureC,
        double k = PointPair.StandardK, double? radiusM = null)
    {
        double r = radiusM ?? PointPair.RadiusAlong(latDeg, azDeg);
        double ahead = distanceM - alongM;
        if (!(distanceM > 0) || !(ahead > 0) || !double.IsFinite(acrossM))
            return new StepShift(acrossM, alongM, double.NaN, double.NaN, double.NaN, double.NaN, false);
        double height = PointPair.HeightFor(apparentAltDeg, distanceM, r, k);
        double az = azDeg + Math.Atan2(-acrossM, ahead) / Deg;
        az = (az % 360 + 360) % 360;
        double d = Math.Sqrt(acrossM * acrossM + ahead * ahead);
        double alt = double.IsFinite(height) ? PointPair.ApparentAltitude(0, height, d, r, k) : apparentAltDeg;
        // The step's northward part: along the line (cos az) and to its right (az + 90°: −sin az).
        double north = alongM * Math.Cos(azDeg * Deg) - acrossM * Math.Sin(azDeg * Deg);
        double lat = Math.Clamp(latDeg + north / PointPair.RadiusAlong(latDeg, 0) / Deg, -90, 90);
        double dec = DeclinationOf(az, alt - RefractionFromApparent(alt, pressureHPa, temperatureC), lat);
        return new StepShift(acrossM, alongM, az, alt, d, dec, double.IsFinite(height));
    }

    /// <summary>The sightline as measured (no step) and, for each step size, the shifts left and right, back and
    /// forward (<see cref="StepAway"/>).</summary>
    public static (StepShift Here, List<FewStepsRow> Rows) FewSteps(double azDeg, double apparentAltDeg, double distanceM,
        IEnumerable<double> stepsM, double latDeg, double pressureHPa = StandardPressureHPa, double temperatureC = StandardTemperatureC,
        double k = PointPair.StandardK)
    {
        StepShift At(double across, double along) => StepAway(azDeg, apparentAltDeg, distanceM, across, along, latDeg, pressureHPa, temperatureC, k);
        var rows = stepsM.Where(n => double.IsFinite(n) && n > 0).Distinct().OrderBy(n => n)
            .Select(n => new FewStepsRow(n, At(-n, 0), At(n, 0), At(0, -n), At(0, n))).ToList();
        return (At(0, 0), rows);
    }

    /// <summary>
    /// The Sun's declination at dates fixed by counting days instead of by its longitude, for the year around
    /// <paramref name="t"/>: halfway in time between each equinox and solstice (one reading of "cross-quarter day")
    /// and halfway in time between the solstices (Thom's "megalithic equinox"; Ruggles 1997, "Whose equinox?", Archaeoastronomy 22, S45: about +0.5°
    /// in 2000 BCE because the summer half of the year was the longer one). Geocentric, true equator of date.
    /// </summary>
    public static SolarTimeMidpoints TimeMidpoints(SkyTime t)
    {
        static AstroTime Next(double lon, AstroTime from)
        {
            for (int k = 0; k < 40; k++)
                if (AE.SearchSunLongitude(lon, from.AddDays(k * 10.0), 10.0) is { } r) return r;
            throw new InvalidOperationException("Sun longitude search failed");
        }
        static double SunDec(AstroTime at)
        {
            var v = AE.RotateVector(AE.Rotation_EQJ_EQD(at), AE.GeoVector(Body.Sun, at, Aberration.Corrected));
            return Math.Asin(v.z / v.Length()) / Deg;
        }
        static double Mid(AstroTime a, AstroTime b) => SunDec(a.AddDays((b.ut - a.ut) / 2));
        var e1 = Next(0, t.AddDays(-200).Astro);
        var s1 = Next(90, e1); var e2 = Next(180, s1); var s2 = Next(270, e2); var e3 = Next(0, s2); var s3 = Next(90, e3);
        return new SolarTimeMidpoints(Mid(e1, s1), Mid(s1, e2), Mid(e2, s2), Mid(s2, e3), Mid(s2, s3), Mid(s1, s2));
    }
}

/// <summary>
/// The Sun's declination (degrees) halfway in time between the March equinox and June solstice (early May), the June
/// solstice and September equinox (early August), and so on; and halfway in time between the solstices.
/// </summary>
public sealed record SolarTimeMidpoints(double MayDeg, double AugustDeg, double NovemberDeg, double FebruaryDeg,
    double SpringMidSolsticeDeg, double AutumnMidSolsticeDeg);
