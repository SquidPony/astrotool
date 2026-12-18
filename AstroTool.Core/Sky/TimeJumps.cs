using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>A unit to step the sky's time by (Time panel, feature-gaps item 13).</summary>
public enum TimeStep
{
    /// <summary>24 hours of UT (a mean solar day).</summary>
    SolarDay,
    /// <summary>One turn of the Earth against the stars: the stars return to the same place in the sky.</summary>
    SiderealDay,
    /// <summary>The mean synodic month, a fixed 29.530589 days.</summary>
    SynodicMonthMean,
    /// <summary>To the next or previous time the Moon has exactly this phase (elongation in longitude).</summary>
    SamePhase,
    /// <summary>To the next or previous time the Sun is at exactly this apparent longitude (a tropical year).</summary>
    TropicalYear,
}

/// <summary>An event to jump to, before or after the current time.</summary>
public enum TimeTarget
{
    NewMoon, FullMoon,
    Solstice, JuneSolstice, DecemberSolstice,
    Equinox, MarchEquinox, SeptemberEquinox,
    /// <summary>The Sun at apparent longitude 45°, 135°, 225° or 315° (halfway in longitude, not in time).</summary>
    CrossQuarter,
    MajorStandstill, MinorStandstill,
}

/// <summary>A lunar standstill: the largest (major) or smallest (minor) monthly extremes of the Moon near it.</summary>
public sealed record StandstillResult(bool Major, LunarExtreme North, LunarExtreme South);

/// <summary>
/// Steps and jumps for the Time panel, exact at any epoch: they search the engine's Sun and Moon (apparent longitude of
/// the Sun, the Moon's phase, its monthly declination extremes) instead of adding fixed periods, except where the
/// period is fixed by definition (the solar and sidereal day in UT, and the stated mean synodic month).
/// </summary>
public static class TimeJumps
{
    /// <summary>
    /// Earth's rotation rate in turns per UT day: the IERS Earth Rotation Angle, θ = 2π(0.7790572732640 +
    /// 1.00273781191135448 D_UT) (IERS Conventions 2010, eq. 5.15). UT is Earth rotation by definition, so in UT
    /// this period holds at any epoch; the slowing of the Earth is carried by ΔT. This is the stellar day (against
    /// the stars), 8 ms longer than the sidereal day against the precessing equinox.
    /// </summary>
    public const double StellarDayUt = 1 / 1.00273781191135448;

    /// <summary>
    /// The mean synodic month in days: the coefficient of k in Meeus, Astronomical Algorithms (2nd ed. 1998), eq. 49.1.
    /// It changes by a few seconds over 10,000 years, far less than one real month's departure from the mean
    /// (up to about 7 h each way), which <see cref="TimeStep.SamePhase"/> follows.
    /// </summary>
    public const double MeanSynodicMonth = 29.530588861;

    /// <summary>A minute: jumps start this far past the current time so that pressing again moves on.</summary>
    private const double Eps = 1.0 / 1440;

    /// <summary>The Sun's apparent geocentric ecliptic longitude λ☉ in degrees (true equinox and ecliptic of date, with aberration).</summary>
    public static double SunLongitude(SkyTime t) => AE.SunPosition(t.Astro).elon;

    /// <summary>Step <paramref name="t"/> one unit forward (<paramref name="direction"/> &gt; 0) or back.</summary>
    public static SkyTime Step(SkyTime t, TimeStep step, int direction)
    {
        bool fwd = direction >= 0;
        int sign = fwd ? 1 : -1;
        switch (step)
        {
            case TimeStep.SolarDay: return t.AddDays(sign);
            case TimeStep.SiderealDay: return t.AddDays(sign * StellarDayUt);
            case TimeStep.SynodicMonthMean: return t.AddDays(sign * MeanSynodicMonth);
            case TimeStep.SamePhase:
            {
                double phase = AE.MoonPhase(t.Astro);
                // Start a day away so this instant's own phase is not found again.
                return MoonPhase(phase, t.AddDays(sign), fwd);
            }
            case TimeStep.TropicalYear:
            {
                double lon = SunLongitude(t);
                return SunAtLongitude(lon, t.AddDays(sign * 300), fwd);
            }
            default: throw new ArgumentOutOfRangeException(nameof(step));
        }
    }

    /// <summary>
    /// The next (or previous) time after (before) <paramref name="t"/> the Sun's apparent longitude is
    /// <paramref name="lonDeg"/>. Events within a minute of <paramref name="t"/> are skipped.
    /// </summary>
    public static SkyTime SunAtLongitude(double lonDeg, SkyTime t, bool forward)
    {
        lonDeg = Mod(lonDeg, 360);
        var start = t.AddDays(forward ? Eps : -Eps);
        double cur = SunLongitude(start);
        // First guess from the mean motion; the real Sun is within about ±3 days of it (equation of centre ≤ 2.2°
        // for the eccentricities of the last 12,000 years), so search ±6 days.
        double est = (forward ? Mod(lonDeg - cur, 360) : Mod(cur - lonDeg, 360)) / 360 * 365.2422;
        if (forward)
        {
            var a = start.Ut + Math.Max(0, est - 6);
            if (AE.SearchSunLongitude(lonDeg, new AstroTime(a), start.Ut + est + 6 - a) is { } hit && hit.ut > start.Ut)
                return SkyTime.FromAstro(hit);
            for (int k = 0; k < 40; k++)
                if (AE.SearchSunLongitude(lonDeg, start.Astro.AddDays(k * 10.0), 10.0) is { } h && h.ut > start.Ut)
                    return SkyTime.FromAstro(h);
        }
        else
        {
            double a = start.Ut - est - 6, b = Math.Min(start.Ut, start.Ut - est + 6);
            if (AE.SearchSunLongitude(lonDeg, new AstroTime(a), b - a) is { } hit && hit.ut < start.Ut)
                return SkyTime.FromAstro(hit);
            AstroTime? last = null;
            for (int k = 0; k < 40; k++)
                if (AE.SearchSunLongitude(lonDeg, start.Astro.AddDays(-380 + k * 10.0), 10.0) is { } h && h.ut < start.Ut)
                    last = h;
            if (last != null) return SkyTime.FromAstro(last);
        }
        throw new InvalidOperationException("Sun longitude search failed");
    }

    /// <summary>The next (previous) time the Moon's phase angle (its longitude minus the Sun's: 0° new, 180° full) is <paramref name="phaseDeg"/>.</summary>
    public static SkyTime MoonPhase(double phaseDeg, SkyTime t, bool forward)
    {
        var start = t.AddDays(forward ? Eps : -Eps);
        var hit = AE.SearchMoonPhase(Mod(phaseDeg, 360), start.Astro, forward ? 40 : -40)
            ?? throw new InvalidOperationException("Moon phase search failed");
        // The engine searches ±1.5 days about a mean-motion guess, so in principle the window can reach past the start:
        // a hit on the wrong side is stepped over.
        if (forward ? hit.ut <= start.Ut : hit.ut >= start.Ut)
            hit = AE.SearchMoonPhase(Mod(phaseDeg, 360), hit.AddDays(forward ? 1 : -1), forward ? 40 : -40)!;
        return SkyTime.FromAstro(hit);
    }

    /// <summary>The next (previous) event of a kind that is fixed by the Sun's longitude or the Moon's phase.</summary>
    public static SkyTime Jump(TimeTarget target, SkyTime t, bool forward)
    {
        double[] lons = target switch
        {
            TimeTarget.NewMoon => [],
            TimeTarget.FullMoon => [],
            TimeTarget.MarchEquinox => [0],
            TimeTarget.JuneSolstice => [90],
            TimeTarget.SeptemberEquinox => [180],
            TimeTarget.DecemberSolstice => [270],
            TimeTarget.Solstice => [90, 270],
            TimeTarget.Equinox => [0, 180],
            TimeTarget.CrossQuarter => [45, 135, 225, 315],
            _ => throw new ArgumentOutOfRangeException(nameof(target), "Standstills: use Standstill()"),
        };
        if (target == TimeTarget.NewMoon) return MoonPhase(0, t, forward);
        if (target == TimeTarget.FullMoon) return MoonPhase(180, t, forward);
        var hits = lons.Select(l => SunAtLongitude(l, t, forward));
        return forward ? hits.Min() : hits.Max();
    }

    /// <summary>
    /// The major (minor) lunar standstill after (before) <paramref name="t"/>: the largest (smallest) northern and
    /// southern monthly declination extremes found by <see cref="LunarExtremes"/> within a year either side of the
    /// time the Moon's ascending node passes the March (September) equinox. The jump goes to the northern extreme.
    /// The node's longitude is read from the engine at its next ascending node; its mean regression, 19.3413° a year
    /// (Meeus 1998 eq. 47.7: 1934.136° a century), only places the search window.
    /// </summary>
    public static StandstillResult Standstill(bool major, SkyTime t, GeoLocation where, bool forward)
    {
        var node = AE.SearchMoonNode(t.Astro);
        if (node.kind != NodeEventKind.Ascending) node = AE.NextMoonNode(node);
        double omega = AE.EclipticGeoMoon(node.time).lon;
        const double rate = 19.3413 / 365.25, period = 360 / rate;
        double target = major ? 0 : 180;
        // Ω decreases: the first epoch after the node when Ω = target, then whole periods either way.
        double epoch0 = node.time.ut + Mod(omega - target, 360) / rate;
        int k = (int)Math.Floor((t.Ut - epoch0) / period);
        k += forward ? -1 : 2; // start one period before the first candidate in the search direction
        for (int tries = 0; tries < 4; tries++, k += forward ? 1 : -1)
        {
            double e = epoch0 + k * period;
            if (forward ? e + 400 < t.Ut : e - 400 > t.Ut) continue;
            var list = LunarExtremes.Find(new SkyTime(e - 365), new SkyTime(e + 365), where);
            var north = major ? list.Where(x => x.North).MaxBy(x => x.DeclinationDeg) : list.Where(x => x.North).MinBy(x => x.DeclinationDeg);
            var south = major ? list.Where(x => !x.North).MinBy(x => x.DeclinationDeg) : list.Where(x => !x.North).MaxBy(x => x.DeclinationDeg);
            if (north == null || south == null) continue;
            if (forward ? north.Time.Ut > t.Ut + Eps : north.Time.Ut < t.Ut - Eps)
                return new StandstillResult(major, north, south);
        }
        throw new InvalidOperationException("Standstill search failed");
    }

    /// <summary>
    /// The next (previous) rising of a sky object at the site: its upper limb (a star's centre) on a level horizon with
    /// standard refraction, as the almanacs give it. Null when it does not rise within two days (circumpolar or never
    /// up) or the id is not a planet, the Sun, the Moon, a star or a deep-sky object.
    /// </summary>
    public static SkyTime? Rising(string id, SkyTime t, GeoLocation where, bool forward)
    {
        var obs = where.ToObserver();
        var start = t.AddDays(forward ? Eps : -Eps).Astro;
        double limit = forward ? 2 : -2;
        if (SkyEngine.Bodies.FirstOrDefault(b => b.Id == id) is { } body)
            return AE.SearchRiseSet(body.Body, obs, Direction.Rise, start, limit) is { } r ? SkyTime.FromAstro(r) : null;
        double raDeg, decDeg, distLy;
        if (SkyCatalog.Star(id) is { } s)
        {
            (raDeg, decDeg) = s.PositionAt(t.Astro.tt / 365.25);
            distLy = s.ParallaxMas > 0 ? 3261.563777 / s.ParallaxMas : 1000;
        }
        else if (FaintStars.Find(id) is { } f) { (raDeg, decDeg) = f.PositionAt(t.Astro.tt / 365.25); distLy = 1000; }
        else if (SkyCatalog.DeepSky(id) is { } d) { raDeg = d.RaDeg; decDeg = d.DecDeg; distLy = 1e6; }
        else return null;
        lock (StarSlot.Gate)
        {
            AE.DefineStar(Body.Star1, raDeg / 15, decDeg, Math.Max(distLy, 1));
            return AE.SearchRiseSet(Body.Star1, obs, Direction.Rise, start, limit) is { } r ? SkyTime.FromAstro(r) : null;
        }
    }

    /// <summary>
    /// The star's next (previous) heliacal rising at the site by the classical arcus visionis (<see cref="Heliacal.Find"/>,
    /// its default arcus visionis for the star's magnitude), to repeat the same rising year after year. Null if there is none.
    /// </summary>
    public static SkyTime? HeliacalRising(CatalogStar star, SkyTime t, GeoLocation where, bool forward)
    {
        // Heliacal.Find samples one moment a day from its start's time of day; it can miss or repeat a morning where
        // that moment meets the star's rising (about half a year after a start half a day from a rising). So every
        // answer is found again from a start half a day before a rising about two weeks earlier: the same mornings
        // are then sampled whichever way the user steps, and stepping back from a rising found going forward
        // returns to it.
        SkyTime? Find(SkyTime from)
        {
            if (Rising(star.Id, from, where, true) is not { } r) return null;
            return Heliacal.Find(star, r.AddDays(-0.5), where).Rising;
        }
        SkyTime Settle(SkyTime approx) => Find(approx.AddDays(-15)) is { } c && Math.Abs(c - approx) < 3 ? c : approx;

        if (forward)
        {
            if (Find(t.AddDays(Eps)) is not { } f) return null;
            var c = Settle(f);
            return c.Ut > t.Ut + Eps ? c : f;
        }
        // Find returns the first rising on or after its start: start a year and a bit back, and move on while a later
        // rising still falls before t.
        if (Find(t.AddDays(-380)) is not { } b || b.Ut >= t.Ut - Eps) return null;
        for (int k = 0; k < 2 && Find(b.AddDays(Eps)) is { } later && later.Ut < t.Ut - Eps; k++) b = later;
        var s = Settle(b);
        return s.Ut < t.Ut - Eps ? s : b;
    }

    /// <summary>
    /// The Sun at apparent longitude <paramref name="lonDeg"/> in calendar year <paramref name="year"/> (astronomical
    /// numbering, 0 = 1 BCE) on the observer's clock and calendar. A calendar year can hold none of a given event (a
    /// 365-day year whose event falls on 31 Dec of the year before and 1 Jan of the next) or two (Julian years are 11
    /// minutes longer than tropical years). With none, the nearer of the two either side is given and <c>InYear</c> is
    /// false; with two, the first.
    /// </summary>
    public static (SkyTime Time, bool InYear) SunLongitudeInYear(int year, double lonDeg, ObserverClock clock)
    {
        var cal = clock.Calendar;
        var start = clock.FromLocal(new CalendarDate(year, 1, 1, 0, 0, 0, cal));
        var end = clock.FromLocal(new CalendarDate(year + 1, 1, 1, 0, 0, 0, cal));
        var hit = SunAtLongitude(lonDeg, start.AddDays(-Eps), true);
        if (hit < end) return (hit, true);
        var before = SunAtLongitude(lonDeg, start, false);
        return (start - before < hit - end ? before : hit, false);
    }

    /// <summary>
    /// Where the Sun's longitude sits in the seasons: "19.6° after the June solstice", "at the March equinox".
    /// Season points are the solstices and equinoxes (0°, 90°, 180°, 270°).
    /// </summary>
    public static string SeasonText(double lonDeg)
    {
        string[] names = ["March equinox", "June solstice", "September equinox", "December solstice"];
        lonDeg = Mod(lonDeg, 360);
        // Halfway points (the cross-quarters by longitude) count as "after" the earlier point.
        double nearest = lonDeg % 90 == 45 ? Math.Floor(lonDeg / 90) : Math.Round(lonDeg / 90);
        int q = (int)nearest % 4;
        double off = lonDeg - nearest * 90;
        string n = names[q];
        if (Math.Abs(off) < 0.05) return "at the " + n;
        return string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"{Math.Abs(off):0.0}° {(off > 0 ? "after" : "before")} the {n}");
    }

    private static double Mod(double x, double m) => ((x % m) + m) % m;
}
