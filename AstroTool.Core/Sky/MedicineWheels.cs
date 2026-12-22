using System.Globalization;
using System.Text;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>Which horizon a wheel's sightlines are reduced against.</summary>
public enum WheelHorizonMode
{
    /// <summary>The horizon altitude published with each line (Eddy's dip angles); level at that altitude around it.</summary>
    Published,
    /// <summary>A level horizon at apparent altitude 0°.</summary>
    Level,
    /// <summary>A skyline profile (terrain model or survey).</summary>
    Profile,
}

/// <summary>A target the wheel studies compare the lines with: the June solstice Sun or a bright star.</summary>
public sealed record WheelTarget(string Id, string Name, CatalogStar? Star)
{
    public bool IsSun => Star == null;
}

/// <summary>A line reduced at one epoch: its declination with the range from its azimuth and altitude uncertainties.</summary>
public sealed record WheelLineResult(WheelAlignment Line, double HorizonAltDeg, bool HorizonFromProfile,
    double DeclinationDeg, double MinDeg, double MaxDeg, LimbDeclinations Sun, IReadOnlyList<WheelTargetMatch> Targets);

/// <summary>
/// How a target compares with a line at an epoch. <see cref="OffsetDeg"/> is the target's declination minus the line's
/// (for the Sun: its centre, or upper limb, minus the Sun-centre declination of the line). <see cref="AzimuthDeg"/> is where
/// the target rises (sets) on the horizon used; <see cref="AzimuthDiffDeg"/> is that minus the line's azimuth (Eddy's last column).
/// </summary>
public sealed record WheelTargetMatch(WheelTarget Target, double TargetDecDeg, double OffsetDeg, double? UpperLimbOffsetDeg,
    double? AzimuthDeg, double? AzimuthDiffDeg, bool Within);

/// <summary>
/// A star's heliacal rising at an epoch, by the arcus visionis criterion taken against the site's horizon: the first morning
/// on which, when the star reaches the apparent horizon in its rising direction, the Sun is at least
/// <see cref="ArcusVisionisDeg"/> below that horizon line (Eddy's "heliacal horizon", 1974 p. 1041).
/// <see cref="SolsticeSeparationDeg"/> is the same separation on the morning of the June solstice: Eddy's dating quantity
/// (Aldebaran about 11° in about A.D. 1700).
/// </summary>
public sealed record WheelHeliacal(WheelTarget Target, int Year, double ArcusVisionisDeg, double HorizonAltDeg,
    SkyTime? Rising, double? DaysAfterSolstice, double? RisingAzimuthDeg, double SolsticeSeparationDeg, SkyTime Solstice);

/// <summary>One epoch of a scan: the line offsets for the claimed targets and the heliacal risings.</summary>
public sealed record WheelEpochRow(int Year, double ObliquityDeg, IReadOnlyList<WheelLineResult> Lines,
    IReadOnlyList<WheelHeliacal> Heliacal);

/// <summary>A star near the celestial pole at an epoch, and the azimuths it swings between at the site.</summary>
public sealed record PoleStarRow(int Year, CatalogStar Star, double PolarDistanceDeg, double? WestElongationAzDeg,
    double? EastElongationAzDeg);

/// <summary>A bright star's culmination at an epoch: how far from the zenith it passes (+ = south of the zenith).</summary>
public sealed record ZenithStarRow(int Year, CatalogStar Star, double DeclinationDeg, double ZenithDistanceDeg);

/// <summary>
/// Astronomy of the medicine-wheel alignments with the app's engines: each published line reduced to declination at any
/// epoch (Bennett refraction for the site's pressure, the line's published or measured horizon), the targets scholars
/// proposed compared with it, the heliacal risings of the stars at that epoch, Eddy's solstice-separation dating, and
/// the pole and zenith stars over the precession cycle. Hypotheses, not the builders' intent: see MedicineWheelData.
/// </summary>
public static class MedicineWheels
{
    private const double Deg = Math.PI / 180;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>
    /// The targets of the published studies (Eddy 1974; Robinson 1980; Robinson 1986's Pleiades and Spica as reproduced
    /// by Merriot 2014), and Capella and Betelgeuse, which Eddy also plotted.
    /// </summary>
    public static IReadOnlyList<WheelTarget> DefaultTargets => _targets.Value;
    private static readonly Lazy<List<WheelTarget>> _targets = new(() =>
    {
        var list = new List<WheelTarget> { new("sun", "June solstice Sun", null) };
        foreach (var (id, name) in new[] { ("hip:21421", "Aldebaran"), ("hip:24436", "Rigel"), ("hip:32349", "Sirius"),
                     ("hip:113368", "Fomalhaut"), ("hip:27989", "Betelgeuse"), ("hip:24608", "Capella"),
                     ("hip:17702", "Pleiades (Alcyone)"), ("hip:65474", "Spica") })
            if (SkyCatalog.Star(id) is { } s) list.Add(new WheelTarget(id, name, s));
        return list;
    });

    public static WheelTarget? Target(string id) => DefaultTargets.FirstOrDefault(t => t.Id == id);

    /// <summary>1 January (proleptic Gregorian from 1583, Julian before) of an astronomical year, 0h UT.</summary>
    public static SkyTime YearStart(int year) => SkyTime.FromCalendar(new CalendarDate(year, 1, 1));

    /// <summary>The June solstice (Sun's apparent longitude 90°) of an astronomical year.</summary>
    public static SkyTime JuneSolstice(int year)
    {
        var t = AE.SearchSunLongitude(90, YearStart(year).AddDays(120).Astro, 120)
            ?? throw new InvalidOperationException("Solstice search failed");
        return SkyTime.FromAstro(t);
    }

    /// <summary>Pressure the reductions use at the site: the standard atmosphere at its height (Archaeo.PressureAtHeight).</summary>
    public static double SitePressure(MedicineWheelSite site) => Archaeo.PressureAtHeight(site.ElevationM);

    /// <summary>Geocentric declination of date of a catalogue star at an instant (proper motion and precession).</summary>
    public static double StarDeclination(CatalogStar s, SkyTime t)
    {
        var (ra, de) = s.PositionAt(t.Astro.tt / 365.25);
        var v = AE.RotateVector(AE.Rotation_EQJ_EQD(t.Astro), new AstroVector(Math.Cos(de * Deg) * Math.Cos(ra * Deg),
            Math.Cos(de * Deg) * Math.Sin(ra * Deg), Math.Sin(de * Deg), t.Astro));
        return Math.Asin(Math.Clamp(v.z / v.Length(), -1, 1)) / Deg;
    }

    /// <summary>
    /// The horizon a line is reduced against: the published altitude (level), 0°, or the profile at the line's azimuth.
    /// A line without a published altitude falls back to the profile if there is one, else to 0°.
    /// </summary>
    public static (double AltDeg, bool FromProfile) HorizonFor(WheelAlignment line, WheelHorizonMode mode, HorizonProfile? profile)
    {
        if (mode == WheelHorizonMode.Profile && profile != null) return (profile.AltitudeAt(line.AzimuthDeg), true);
        if (mode == WheelHorizonMode.Published && line.HorizonAltDeg is { } a) return (a, false);
        if (mode == WheelHorizonMode.Published && profile != null) return (profile.AltitudeAt(line.AzimuthDeg), true);
        return (0, false);
    }

    /// <summary>A level horizon at one apparent altitude.</summary>
    public static HorizonProfile Level(double altDeg) => new(new[] { (0.0, altDeg), (120.0, altDeg), (240.0, altDeg) });

    /// <summary>
    /// Reduce every line of a wheel at an epoch and compare the targets. <paramref name="altErrDeg"/> is the uncertainty
    /// of the horizon altitude (0.2° default). A target "matches" when its declination lies within the line's range
    /// widened by <paramref name="toleranceDeg"/> (Eddy took ±1° for the stars, p. 1041).
    /// </summary>
    public static List<WheelLineResult> Reduce(MedicineWheelSite site, SkyTime t, WheelHorizonMode mode,
        HorizonProfile? profile = null, double altErrDeg = 0.2, double toleranceDeg = 1.0, IReadOnlyList<WheelTarget>? targets = null)
    {
        targets ??= DefaultTargets;
        var where = site.Where;
        double p = SitePressure(site);
        double e = Archaeo.MeanObliquity(t);
        var starDec = targets.Where(x => x.Star != null).ToDictionary(x => x.Id, x => StarDeclination(x.Star!, t));
        var result = new List<WheelLineResult>();
        foreach (var line in site.Alignments)
        {
            var (alt, fromProfile) = HorizonFor(line, mode, profile);
            var r = Archaeo.Sightline(line.AzimuthDeg, alt, line.AzimuthErrDeg, altErrDeg, where, t, p);
            var horizon = mode == WheelHorizonMode.Profile && profile != null ? profile : Level(alt);
            var matches = new List<WheelTargetMatch>();
            foreach (var target in targets)
            {
                if (target.IsSun)
                {
                    // June solstice Sun: centre at +ε; the line's Sun-centre declination for centre / upper limb on the horizon point.
                    double off = e - r.Sun.CentreDeg, upper = e - r.Sun.UpperLimbDeg;
                    double? az = Archaeo.RiseAzimuth(e, where.LatitudeDeg, horizon, line.Rising, false, Archaeo.SunSemiDiameter);
                    bool within = e >= r.MinDeg - toleranceDeg - 0.3 && e <= r.MaxDeg + toleranceDeg + 0.3;
                    matches.Add(new WheelTargetMatch(target, e, off, upper, az, az is { } a ? Wrap180(a - line.AzimuthDeg) : null, within));
                }
                else
                {
                    double d = starDec[target.Id];
                    double? az = Archaeo.RiseAzimuth(d, where.LatitudeDeg, horizon, line.Rising, false);
                    bool within = d >= r.MinDeg - toleranceDeg && d <= r.MaxDeg + toleranceDeg;
                    matches.Add(new WheelTargetMatch(target, d, d - r.DeclinationDeg, null, az, az is { } a ? Wrap180(a - line.AzimuthDeg) : null, within));
                }
            }
            result.Add(new WheelLineResult(line, alt, fromProfile, r.DeclinationDeg, r.MinDeg, r.MaxDeg, r.Sun, matches));
        }
        return result;
    }

    /// <summary>
    /// Heliacal rising of a star at a wheel in an astronomical year, against the horizon in its rising direction: the first
    /// morning on which the Sun is at least <paramref name="arcusVisionisDeg"/> below that horizon's true altitude when the
    /// star reaches it (refraction for the site's pressure). Default arcus visionis: 11° (Eddy 1974, after Lockyer, for a
    /// first-magnitude star). Also the separation on the solstice morning (Eddy's dating quantity).
    /// </summary>
    public static WheelHeliacal HeliacalAt(MedicineWheelSite site, WheelTarget target, int year, WheelHorizonMode mode,
        HorizonProfile? profile = null, double arcusVisionisDeg = 11.0)
    {
        if (target.Star is not { } star) throw new ArgumentException("A star is needed", nameof(target));
        var where = site.Where;
        var t0 = YearStart(year);
        var solstice = JuneSolstice(year);
        double dec = StarDeclination(star, solstice);
        // The horizon in the star's rising direction: published altitude of the line that claims it, else 0 (level), or the profile.
        double hApp = 0;
        if (mode == WheelHorizonMode.Profile && profile != null)
        {
            double? az0 = Archaeo.RiseAzimuth(dec, where.LatitudeDeg, null, true, false);
            hApp = az0 is { } a0 ? profile.AltitudeAt(a0) : 0;
        }
        else if (mode == WheelHorizonMode.Published)
            hApp = site.Alignments.FirstOrDefault(l => l.ClaimTarget == target.Id && l.HorizonAltDeg != null)?.HorizonAltDeg ?? 0;
        double p = SitePressure(site);
        double hTrue = hApp - Archaeo.RefractionFromApparent(hApp, p);
        double? riseAz = Archaeo.RiseAzimuth(dec, where.LatitudeDeg, mode == WheelHorizonMode.Profile && profile != null ? profile : Level(hApp), true, false);

        // Heliacal.Find compares the Sun's altitude with −AV at the star's chosen true altitude: shift AV so that the
        // Sun is AV below the horizon line itself (hTrue − AV), as Eddy drew his heliacal horizon.
        var h = Heliacal.Find(star, t0, where, arcusVisionisDeg - hTrue, hTrue);
        double sep = SolsticeSeparation(star, solstice, where, hTrue);
        double? days = h.Rising is { } r ? r - solstice : null;
        return new WheelHeliacal(target, year, arcusVisionisDeg, hApp, h.Rising, days, riseAz, sep, solstice);
    }

    /// <summary>
    /// At the June solstice: when the star reaches true altitude <paramref name="horizonTrueDeg"/> (the horizon in its
    /// direction), how far below that line the Sun's centre is (degrees, positive = Sun below), interpolated between the
    /// mornings either side of the solstice instant.
    /// </summary>
    public static double SolsticeSeparation(CatalogStar star, SkyTime solstice, GeoLocation where, double horizonTrueDeg)
    {
        var obs = where.ToObserver();
        lock (StarSlot.Gate)
        {
            var (ra, dec) = star.PositionAt(solstice.Astro.tt / 365.25);
            AE.DefineStar(Body.Star1, ra / 15, dec, star.ParallaxMas > 0 ? 3261.56 / star.ParallaxMas : 1000);
            // The separation changes by about 0.6° from one morning to the next (the Sun gains about 4 minutes a day on
            // the stars), so take the risings just before and just after the solstice instant and interpolate to it.
            var before = AE.SearchAltitude(Body.Star1, obs, Direction.Rise, solstice.AddDays(-1.05).Astro, 1.05, horizonTrueDeg);
            var after = AE.SearchAltitude(Body.Star1, obs, Direction.Rise, solstice.Astro, 1.05, horizonTrueDeg);
            if (before == null || after == null) throw new InvalidOperationException("The star does not rise here");
            double s0 = horizonTrueDeg - Heliacal.SunAltitude(before, obs), s1 = horizonTrueDeg - Heliacal.SunAltitude(after, obs);
            double f = (solstice.Ut - before.ut) / (after.ut - before.ut);
            return s0 + (s1 - s0) * f;
        }
    }

    /// <summary>
    /// Scan epochs: every line reduced and every claimed star's heliacal rising, each <paramref name="step"/> years from
    /// <paramref name="fromYear"/> to <paramref name="toYear"/> (astronomical years).
    /// </summary>
    public static List<WheelEpochRow> Scan(MedicineWheelSite site, int fromYear, int toYear, int step, WheelHorizonMode mode,
        HorizonProfile? profile = null, double arcusVisionisDeg = 11.0, IReadOnlyList<WheelTarget>? stars = null,
        IProgress<double>? progress = null, CancellationToken ct = default)
    {
        if (step <= 0) throw new ArgumentOutOfRangeException(nameof(step));
        if (toYear < fromYear) (fromYear, toYear) = (toYear, fromYear);
        stars ??= ClaimedStars(site);
        var rows = new List<WheelEpochRow>();
        int n = (toYear - fromYear) / step + 1, i = 0;
        for (int y = fromYear; y <= toYear; y += step)
        {
            ct.ThrowIfCancellationRequested();
            var mid = JuneSolstice(y);
            var lines = Reduce(site, mid, mode, profile);
            var hel = stars.Select(s => HeliacalAt(site, s, y, mode, profile, arcusVisionisDeg)).ToList();
            rows.Add(new WheelEpochRow(y, Archaeo.MeanObliquity(mid), lines, hel));
            progress?.Report((double)++i / n);
        }
        return rows;
    }

    /// <summary>The stars a wheel's lines are claimed for, in the order of the lines.</summary>
    public static List<WheelTarget> ClaimedStars(MedicineWheelSite site) => site.Alignments
        .Select(l => l.ClaimTarget).Where(id => id != null && id.StartsWith("hip:", StringComparison.Ordinal)).Distinct()
        .Select(id => Target(id!)).Where(t => t != null).Select(t => t!).ToList();

    /// <summary>
    /// The years (by linear interpolation between scan rows) at which a star's solstice separation equals
    /// <paramref name="separationDeg"/>, and the span over which it lies within ±<paramref name="toleranceDeg"/>:
    /// Eddy's dating (Aldebaran, 11° ± 1° → A.D. 1500–1900, most probably 1700).
    /// </summary>
    public static (double? Year, double? From, double? To) DateBySeparation(IReadOnlyList<WheelEpochRow> rows, string starId,
        double separationDeg = 11, double toleranceDeg = 1)
    {
        var pts = rows.Select(r => (r.Year, r.Heliacal.FirstOrDefault(h => h.Target.Id == starId)?.SolsticeSeparationDeg))
            .Where(p => p.Item2 != null).Select(p => (Y: (double)p.Year, S: p.Item2!.Value)).ToList();
        double? Cross(double level)
        {
            for (int i = 1; i < pts.Count; i++)
            {
                var (a, b) = (pts[i - 1], pts[i]);
                if ((a.S - level) * (b.S - level) <= 0 && a.S != b.S) return a.Y + (level - a.S) / (b.S - a.S) * (b.Y - a.Y);
            }
            return null;
        }
        double? lo = Cross(separationDeg - toleranceDeg), hi = Cross(separationDeg + toleranceDeg);
        return (Cross(separationDeg), lo is { } l && hi is { } h ? Math.Min(l, h) : lo ?? hi, lo is { } l2 && hi is { } h2 ? Math.Max(l2, h2) : null);
    }

    /// <summary>
    /// Stars near the north celestial pole at each epoch: those within <paramref name="maxPolarDistanceDeg"/> of it and
    /// brighter than <paramref name="magLimit"/>, nearest first, with the azimuths of their greatest western and eastern
    /// elongation at the latitude (null if the star is not circumpolar there or passes the zenith).
    /// </summary>
    public static List<PoleStarRow> PoleStars(double latDeg, IEnumerable<int> years, double magLimit = 3.5, double maxPolarDistanceDeg = 10)
    {
        var rows = new List<PoleStarRow>();
        var stars = SkyCatalog.Stars.Where(s => s.VMag <= magLimit && s.DecDeg > 40).ToList();
        foreach (int y in years)
        {
            var t = YearStart(y).AddDays(182);
            foreach (var s in stars)
            {
                double pd = 90 - StarDeclination(s, t);
                if (pd > maxPolarDistanceDeg) continue;
                double? w = null, e = null;
                double sinA = Math.Cos((90 - pd) * Deg) / Math.Cos(latDeg * Deg);
                if (sinA <= 1 && 90 - pd > latDeg) { double a = Math.Asin(sinA) / Deg; w = 360 - a; e = a; }
                rows.Add(new PoleStarRow(y, s, pd, w, e));
            }
        }
        return rows.OrderBy(r => r.Year).ThenBy(r => r.PolarDistanceDeg).ToList();
    }

    /// <summary>
    /// Bright stars culminating near the zenith at each epoch (within <paramref name="maxZenithDistanceDeg"/>), nearest first.
    /// The zenith distance at upper culmination is latitude − declination: positive = the star passes south of the zenith.
    /// </summary>
    public static List<ZenithStarRow> ZenithStars(double latDeg, IEnumerable<int> years, double magLimit = 2.0, double maxZenithDistanceDeg = 5)
    {
        var rows = new List<ZenithStarRow>();
        var stars = SkyCatalog.Stars.Where(s => s.VMag <= magLimit && Math.Abs(s.DecDeg - latDeg) < 40).ToList();
        foreach (int y in years)
        {
            var t = YearStart(y).AddDays(182);
            foreach (var s in stars)
            {
                double d = StarDeclination(s, t);
                double z = latDeg - d; // + = culminates south of the zenith
                if (Math.Abs(z) <= maxZenithDistanceDeg) rows.Add(new ZenithStarRow(y, s, d, z));
            }
        }
        return rows.OrderBy(r => r.Year).ThenBy(r => Math.Abs(r.ZenithDistanceDeg)).ToList();
    }

    /// <summary>
    /// The lines as a list the Curvigram card's "Pasted list" reads: name, azimuth, ± azimuth, altitude, ± altitude, latitude.
    /// Lines without a horizon altitude use the given one (or 0).
    /// </summary>
    public static string CurvigramText(MedicineWheelSite site, WheelHorizonMode mode, HorizonProfile? profile, double altErrDeg = 0.2)
    {
        var sb = new StringBuilder();
        sb.AppendLine("name\taz\taz_sd\talt\talt_sd\tlat");
        foreach (var l in site.Alignments)
        {
            var (alt, _) = HorizonFor(l, mode, profile);
            sb.AppendLine(string.Create(Inv, $"{site.Id} {l.From}{l.To}\t{l.AzimuthDeg:0.0#}\t{l.AzimuthErrDeg:0.0#}\t{alt:0.0##}\t{altErrDeg:0.0#}\t{site.LatitudeDeg:0.0####}"));
        }
        return sb.ToString();
    }

    /// <summary>Position of a cairn relative to the hub (east, north metres).</summary>
    public static (double East, double North) CairnXY(WheelCairn c) =>
        (c.DistanceM * Math.Sin(c.AzimuthFromHubDeg * Deg), c.DistanceM * Math.Cos(c.AzimuthFromHubDeg * Deg));

    /// <summary>Azimuth (degrees) from one cairn (or the hub "O") to another, from the published cairn positions.</summary>
    public static double AzimuthBetween(MedicineWheelSite site, string from, string to)
    {
        (double E, double N) P(string id) => id == "O" ? (0, 0) : CairnXY(site.Cairns.First(c => c.Id == id));
        var (a, b) = (P(from), P(to));
        double az = Math.Atan2(b.E - a.E, b.N - a.N) / Deg;
        return (az + 360) % 360;
    }

    public static double Wrap180(double d) => ((d + 540) % 360) - 180;
}
