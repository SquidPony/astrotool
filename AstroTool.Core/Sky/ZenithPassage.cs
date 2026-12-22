using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>
/// The Sun at one transit (upper = local apparent noon, lower = local apparent midnight). Declination is topocentric,
/// apparent, of date. <see cref="OffsetDeg"/> is declination minus the target: δ − φ at noon (positive = the Sun's
/// centre passes north of the zenith), δ + φ at midnight (positive = north of the nadir). Altitude is geometric (no
/// refraction) for the centre; <see cref="SemiDiameterDeg"/> from the Sun's distance that day.
/// </summary>
public sealed record SunTransit(SkyTime Time, double DeclinationDeg, double OffsetDeg, double AltitudeDeg,
    double SemiDiameterDeg);

/// <summary>
/// One zenith (or nadir) passage: the transit nearest the moment the Sun's declination equals the latitude (or minus
/// the latitude), the moment itself, and the transits on the days around it.
/// </summary>
/// <param name="Zenith">True for a zenith passage (noon), false for a nadir passage (midnight).</param>
/// <param name="Day">The transit (noon or midnight) of the passage day: the one with the smallest offset.</param>
/// <param name="Crossing">When the Sun's (topocentric) declination equals the target; not in general at a transit.</param>
/// <param name="Northward">True when the Sun is moving north at the passage (before the June solstice).</param>
/// <param name="Around">Transits from 4 days before to 4 days after <see cref="Day"/>.</param>
public sealed record SolarPassage(bool Zenith, SunTransit Day, SkyTime Crossing, bool Northward, IReadOnlyList<SunTransit> Around);

/// <summary>Sunrise or sunset on one day: azimuth (true, degrees) on the chosen horizon and limb, and its declination.</summary>
public readonly record struct HorizonEvent(SkyTime Time, double AzimuthDeg, double DeclinationDeg, double HorizonAltDeg);

/// <summary>
/// A date on which the Sun rises or sets at a given azimuth, found by interpolating the day-by-day azimuths.
/// <see cref="Nearest"/> is the event on the nearest whole day; <see cref="MissDeg"/> its azimuth minus the target;
/// <see cref="StepDeg"/> how far the azimuth moves per day there; <see cref="Days"/> whole days from the reference
/// event (local mean solar days, signed); <see cref="ExactDays"/> the interpolated interval.
/// </summary>
public sealed record AzimuthMatch(bool Rising, HorizonEvent Nearest, double MissDeg, double StepDeg, int Days, double ExactDays);

/// <summary>
/// One line of the horizon calendar: an event (sunrise or sunset on a passage day) and the other dates the Sun is
/// seen at the same azimuth (<see cref="Same"/>) and at the opposite azimuth (<see cref="Opposite"/>, the other
/// end of a straight alignment: sunset when the reference is a sunrise and the reverse), within half a year of it.
/// </summary>
public sealed record HorizonCalendarLine(SolarPassage Passage, bool Rising, HorizonEvent Event, IReadOnlyList<AzimuthMatch> Same,
    IReadOnlyList<AzimuthMatch> Opposite);

/// <summary>Everything for one year at one site.</summary>
public sealed record PassageYear(double LatitudeDeg, double ObliquityDeg, IReadOnlyList<SolarPassage> Zenith,
    IReadOnlyList<SolarPassage> Nadir, SunTransit ClosestNoon, SunTransit ClosestMidnight,
    IReadOnlyList<HorizonCalendarLine> Horizon, string HorizonNote)
{
    /// <summary>The first zenith passage after the year (for the interval that runs into the next year).</summary>
    public SolarPassage? NextZenith { get; init; }

    /// <summary>The first nadir passage after the year.</summary>
    public SolarPassage? NextNadir { get; init; }

    /// <summary>True when the Sun reaches the zenith at some noon of the year (|latitude| within the tropics).</summary>
    public bool InTropics => Zenith.Count > 0;
}

/// <summary>Which point of the Sun's disc touches the horizon for the horizon calendar.</summary>
public enum SunLimb { Centre, UpperLimb, LowerLimb }

/// <summary>
/// Zenith and nadir passages of the Sun and the horizon calendar built on them (Šprajc's approach: the dates the
/// Sun rises or sets at the azimuths it has on those days, and the intervals between them).
/// </summary>
/// <remarks>
/// Method. Every upper and lower transit of the Sun at the site is found (Astronomy Engine's hour-angle search,
/// topocentric apparent place of date, so aberration, nutation and the Sun's 8.8″ parallax are in). A zenith passage
/// is where (δ − φ) at noon changes sign; the passage day is the noon with the smaller |δ − φ|, and the crossing
/// moment is found by bisection on δ(t). Nadir passages are the same with −φ at the lower transits. The zenith is
/// taken as the direction of the geodetic latitude (deflection of the vertical, a few arcseconds, ignored).
/// Sunrise and sunset azimuths use <see cref="Archaeo.RiseAzimuth"/> (Bennett refraction at 1010 hPa and 10 °C, the
/// site's skyline if one is given) with the Sun's declination interpolated to the moment of the event.
/// </remarks>
public static class ZenithPassages
{
    private const double Deg = Math.PI / 180;

    /// <summary>Sun's semi-diameter at 1 au (degrees): 959.63″ (IAU solar radius 696,000 km).</summary>
    public const double SemiDiameterAt1Au = 959.63 / 3600;

    /// <summary>
    /// Passages with transit times in [<paramref name="from"/>, <paramref name="to"/>), and the horizon calendar.
    /// The days scanned run half a year either side so that every match within half a year is found.
    /// </summary>
    /// <param name="horizon">Apparent horizon altitudes (the site's skyline), or null for a level horizon at 0°.</param>
    /// <param name="limb">Which point of the disc touches the horizon in the horizon calendar.</param>
    public static PassageYear Find(SkyTime from, SkyTime to, GeoLocation where, HorizonProfile? horizon = null,
        SunLimb limb = SunLimb.Centre, CancellationToken cancel = default, Action<double>? progress = null)
    {
        double lat = where.LatitudeDeg;
        var obs = where.ToObserver();
        const double Margin = 190;
        var noons = Transits(obs, from.AddDays(-Margin), to.AddDays(Margin), 0, lat, cancel, f => progress?.Invoke(0.35 * f));
        var mids = Transits(obs, from.AddDays(-Margin), to.AddDays(Margin), 12, -lat, cancel, f => progress?.Invoke(0.35 + 0.25 * f));

        var allZenith = Passages(noons, obs, lat, true).ToList();
        var allNadir = Passages(mids, obs, -lat, false).ToList();
        var zenith = allZenith.Where(p => p.Day.Time >= from && p.Day.Time < to).ToList();
        var nadir = allNadir.Where(p => p.Day.Time >= from && p.Day.Time < to).ToList();
        var inYear = noons.Where(n => n.Time >= from && n.Time < to).ToList();
        var inYearMid = mids.Where(n => n.Time >= from && n.Time < to).ToList();
        var closestNoon = inYear.MinBy(n => Math.Abs(n.OffsetDeg))!;
        var closestMid = inYearMid.MinBy(n => Math.Abs(n.OffsetDeg))!;

        // Horizon calendar: sunrise and sunset azimuths every day, then the matches for each passage day.
        var lines = new List<HorizonCalendarLine>();
        string note = "";
        if (zenith.Count + nadir.Count > 0)
        {
            var series = new DeclinationSeries(noons, mids);
            var rises = new List<HorizonEvent?>();
            var sets = new List<HorizonEvent?>();
            for (int i = 0; i < noons.Count; i++)
            {
                cancel.ThrowIfCancellationRequested();
                rises.Add(Event(noons[i], series, lat, where, horizon, limb, true));
                sets.Add(Event(noons[i], series, lat, where, horizon, limb, false));
                if (i % 20 == 0) progress?.Invoke(0.6 + 0.4 * i / noons.Count);
            }
            foreach (var p in zenith.Concat(nadir))
            {
                // The events of the passage day: for a nadir passage, the sunset before and the sunrise after the midnight.
                int k = NearestIndex(noons, p.Zenith ? p.Day.Time : p.Day.Time.AddDays(-0.5));
                int kRise = p.Zenith ? k : Math.Min(k + 1, noons.Count - 1);
                foreach (bool rising in new[] { true, false })
                {
                    var ev = rising ? rises[kRise] : sets[k];
                    if (ev is not { } e) continue;
                    double opp = (e.AzimuthDeg + 180) % 360;
                    var same = Matches(rising ? rises : sets, rising, e.AzimuthDeg, e, where)
                        .Where(m => Math.Abs(m.ExactDays) > 2).ToList();
                    var opposite = Matches(rising ? sets : rises, !rising, opp, e, where);
                    lines.Add(new HorizonCalendarLine(p, rising, e, same, opposite));
                }
            }
            note = horizon is null ? "level horizon at 0° apparent altitude" : "the site's skyline";
        }
        progress?.Invoke(1);
        return new PassageYear(lat, Archaeo.MeanObliquity(from.AddDays((to - from) / 2)), zenith, nadir, closestNoon,
            closestMid, lines, note)
        {
            NextZenith = allZenith.FirstOrDefault(p => p.Day.Time >= to),
            NextNadir = allNadir.FirstOrDefault(p => p.Day.Time >= to),
        };
    }

    /// <summary>Upper (<paramref name="hourAngle"/> = 0) or lower (12) transits from <paramref name="a"/> to <paramref name="b"/>.</summary>
    private static List<SunTransit> Transits(Observer obs, SkyTime a, SkyTime b, double hourAngle, double target,
        CancellationToken cancel, Action<double> progress)
    {
        var list = new List<SunTransit>();
        var t = a.Astro;
        double span = b - a;
        while (true)
        {
            cancel.ThrowIfCancellationRequested();
            var hi = AE.SearchHourAngle(Body.Sun, obs, hourAngle, t, +1);
            if (hi.time.ut >= b.Ut) break;
            list.Add(Transit(hi.time, obs, hourAngle, target));
            t = hi.time.AddDays(0.5);
            if (list.Count % 25 == 0) progress((hi.time.ut - a.Ut) / span);
        }
        return list;
    }

    private static SunTransit Transit(AstroTime time, Observer obs, double hourAngle, double target)
    {
        var eq = AE.Equator(Body.Sun, time, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        double lat = obs.latitude;
        // At an upper transit the altitude is 90° − |φ − δ|; at a lower transit it is |φ + δ| − 90° (signed by hemisphere).
        double alt = hourAngle == 0 ? 90 - Math.Abs(lat - eq.dec) : Math.Abs(lat + eq.dec) - 90;
        return new SunTransit(SkyTime.FromAstro(time), eq.dec, eq.dec - target, alt, SemiDiameterAt1Au / eq.dist);
    }

    private static IEnumerable<SolarPassage> Passages(List<SunTransit> transits, Observer obs, double target, bool zenith)
    {
        for (int i = 0; i + 1 < transits.Count; i++)
        {
            var a = transits[i];
            var b = transits[i + 1];
            if (a.OffsetDeg == 0 || Math.Sign(a.OffsetDeg) == Math.Sign(b.OffsetDeg)) continue;
            int day = Math.Abs(a.OffsetDeg) <= Math.Abs(b.OffsetDeg) ? i : i + 1;
            // Bisection on the declination between the two transits (it changes by at most 0.4° a day; the Sun's
            // diurnal parallax wobble of 8.8″ cannot create a false root unless the daily change is under 0.003°).
            double lo = a.Time.Ut, hi = b.Time.Ut, flo = a.OffsetDeg;
            for (int it = 0; it < 40 && hi - lo > 1e-6; it++)
            {
                double mid = (lo + hi) / 2;
                double f = AE.Equator(Body.Sun, new AstroTime(mid), obs, EquatorEpoch.OfDate, Aberration.Corrected).dec - target;
                if (Math.Sign(f) == Math.Sign(flo)) { lo = mid; flo = f; } else hi = mid;
            }
            var around = transits.Skip(Math.Max(0, day - 4)).Take(day - Math.Max(0, day - 4) + 5).ToList();
            yield return new SolarPassage(zenith, transits[day], new SkyTime((lo + hi) / 2), b.DeclinationDeg > a.DeclinationDeg, around);
        }
    }

    private static int NearestIndex(List<SunTransit> list, SkyTime t)
    {
        int best = 0;
        for (int i = 1; i < list.Count; i++)
            if (Math.Abs(list[i].Time - t) < Math.Abs(list[best].Time - t)) best = i;
        return best;
    }

    /// <summary>Sunrise (before the noon) or sunset (after it): azimuth on the horizon, iterated for the declination then.</summary>
    private static HorizonEvent? Event(SunTransit noon, DeclinationSeries series, double lat, GeoLocation where,
        HorizonProfile? horizon, SunLimb limb, bool rising)
    {
        double ha = 90; // first guess: six hours from noon
        double? az = null;
        double dec = noon.DeclinationDeg, sd = noon.SemiDiameterDeg;
        double limbDeg = limb switch { SunLimb.UpperLimb => sd, SunLimb.LowerLimb => -sd, _ => 0 };
        for (int it = 0; it < 3; it++)
        {
            var t = noon.Time.AddDays((rising ? -ha : ha) / 360.0);
            dec = series.At(t);
            az = Archaeo.RiseAzimuth(dec, lat, horizon, rising, false, limbDeg);
            if (az is not { } a) return null;
            double hAlt = horizon?.AltitudeAt(a) ?? 0;
            double trueAlt = hAlt - Archaeo.RefractionFromApparent(hAlt) - limbDeg;
            ha = Math.Abs(HourAngleOf(a, trueAlt, lat));
        }
        double alt = horizon?.AltitudeAt(az!.Value) ?? 0;
        return new HorizonEvent(noon.Time.AddDays((rising ? -ha : ha) / 360.0), az!.Value, dec, alt);
    }

    /// <summary>Hour angle (degrees, −180…180) of the direction at azimuth/true altitude for a latitude.</summary>
    internal static double HourAngleOf(double azDeg, double altDeg, double latDeg)
    {
        double a = azDeg * Deg, h = altDeg * Deg, f = latDeg * Deg;
        double y = -Math.Sin(a) * Math.Cos(h);
        double x = Math.Sin(h) * Math.Cos(f) - Math.Cos(h) * Math.Sin(f) * Math.Cos(a);
        return Math.Atan2(y, x) / Deg;
    }

    /// <summary>Days within half a year of <paramref name="reference"/> on which the azimuth series crosses <paramref name="az"/>.</summary>
    private static List<AzimuthMatch> Matches(List<HorizonEvent?> events, bool rising, double az, HorizonEvent reference,
        GeoLocation where)
    {
        var list = new List<AzimuthMatch>();
        for (int i = 0; i + 1 < events.Count; i++)
        {
            if (events[i] is not { } a || events[i + 1] is not { } b) continue;
            double da = Wrap(a.AzimuthDeg - az), db = Wrap(b.AzimuthDeg - az);
            if (Math.Abs(da) > 10 || Math.Abs(db) > 10) continue;
            if (da != 0 && Math.Sign(da) == Math.Sign(db)) continue;
            if (db == 0) continue; // counted at the next pair
            double f = da == db ? 0 : da / (da - db);
            double exact = a.Time.Ut + f * (b.Time.Ut - a.Time.Ut);
            if (Math.Abs(exact - reference.Time.Ut) > 183) continue;
            var nearest = f < 0.5 ? a : b;
            double miss = f < 0.5 ? da : db;
            int days = DayNumber(nearest.Time, where) - DayNumber(reference.Time, where);
            list.Add(new AzimuthMatch(rising, nearest, miss, Wrap(b.AzimuthDeg - a.AzimuthDeg), days, exact - reference.Time.Ut));
        }
        return list;
    }

    private static double Wrap(double d) => ((d % 360) + 540) % 360 - 180;

    /// <summary>Local mean solar day number of an instant: whole days count the same whatever the time zone.</summary>
    public static int DayNumber(SkyTime t, GeoLocation where) => (int)Math.Floor(t.Ut + 0.5 + where.LongitudeDeg / 360.0);

    /// <summary>
    /// Whether a count of days is a multiple of 13 or 20 (Šprajc's calendrically significant intervals) or of 260 / 365:
    /// a short label such as "4 × 13", "260", or "" when none applies.
    /// </summary>
    public static string Calendrical(int days)
    {
        days = Math.Abs(days);
        if (days == 0) return "";
        var parts = new List<string>();
        if (days % 260 == 0) parts.Add(days == 260 ? "260 (tzolk'in)" : $"{days / 260} × 260");
        if (days % 20 == 0) parts.Add($"{days / 20} × 20");
        if (days % 13 == 0) parts.Add($"{days / 13} × 13");
        return string.Join(", ", parts);
    }

    /// <summary>The Sun's declination between transits, interpolated linearly (error under 0.001°).</summary>
    private sealed class DeclinationSeries
    {
        private readonly double[] _t, _d;
        public DeclinationSeries(List<SunTransit> a, List<SunTransit> b)
        {
            var all = a.Concat(b).OrderBy(x => x.Time.Ut).ToList();
            _t = all.Select(x => x.Time.Ut).ToArray();
            _d = all.Select(x => x.DeclinationDeg).ToArray();
        }
        public double At(SkyTime t)
        {
            int i = Array.BinarySearch(_t, t.Ut);
            if (i >= 0) return _d[i];
            i = ~i;
            if (i <= 0) return _d[0];
            if (i >= _t.Length) return _d[^1];
            double f = (t.Ut - _t[i - 1]) / (_t[i] - _t[i - 1]);
            return _d[i - 1] + f * (_d[i] - _d[i - 1]);
        }
    }
}
