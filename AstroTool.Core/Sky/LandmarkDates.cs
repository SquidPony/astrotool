using System.Globalization;
using System.Text;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>The body whose rising or setting at a landmark is wanted.</summary>
public enum LandmarkBody { Sun, Moon }

/// <summary>
/// A skyline landmark (a hilltop, a notch, a cairn on the skyline) as seen from the observer: the true azimuth of its
/// middle and the apparent altitude of its top (or of the notch's floor), each with its ±, and its angular width in
/// azimuth (0 = a point). <see cref="WidthDeg"/> is the whole width: the disc's centre is "on" the landmark within
/// ± half of it. Pressure and temperature are those of the refraction removed from the altitude.
/// </summary>
public sealed record Landmark(double AzimuthDeg, double AzimuthErrDeg, double ApparentAltitudeDeg, double AltitudeErrDeg,
    double WidthDeg = 0, string Label = "", double PressureHPa = Archaeo.StandardPressureHPa,
    double TemperatureC = Archaeo.StandardTemperatureC)
{
    /// <summary>East of the meridian (azimuth under 180°): bodies rise there; west of it they set.</summary>
    public bool Rising => Norm(AzimuthDeg) < 180;

    internal static double Norm(double az) => (az % 360 + 360) % 360;

    /// <summary>The angle (degrees) a landmark <paramref name="sizeM"/> wide (or high) subtends at <paramref name="distanceM"/>.</summary>
    public static double AngleOf(double sizeM, double distanceM) =>
        sizeM > 0 && distanceM > 0 ? 2 * Math.Atan(sizeM / 2 / distanceM) * 180 / Math.PI : 0;

    /// <summary>A saved sightline as a landmark: its azimuth, altitude, ±, atmosphere and note.</summary>
    public static Landmark FromSightline(Measurement m, double widthDeg = 0) =>
        new(Norm(m.AzimuthDeg), Math.Abs(m.AzimuthErrDeg), m.ApparentAltitudeDeg, Math.Abs(m.AltitudeErrDeg), Math.Max(0, widthDeg),
            m.Note?.Trim() ?? "", m.PressureHPa, m.TemperatureC);
}

/// <summary>
/// One rising (setting) of the body near the landmark: the moment its chosen limb is at the landmark's altitude
/// (<see cref="Time"/>, on the observer's clock <see cref="Local"/>) and the azimuth of the disc's centre then.
/// <see cref="OffsetDeg"/> is that azimuth minus the landmark's (−180…180; × 60 for arcminutes of azimuth).
/// <see cref="ToleranceDeg"/> is how far the measurement's ± moves the landmark in the same sense: the azimuth ± plus the
/// altitude ± turned into azimuth along the body's path at that moment. The ΔT columns are the same rising found with
/// ΔT − σ and + σ (null where none was searched): offsets and the shift of the moment in seconds (later positive).
/// <see cref="YearsFromMajorStandstill"/> and <see cref="YearsFromMinorStandstill"/>: the Moon only (NaN for the Sun),
/// from the mean ascending node, after the standstill positive.
/// </summary>
public sealed record LandmarkEvent(SkyTime Time, CalendarDate Local, string ZoneLabel, double AzimuthDeg, double OffsetDeg,
    double ToleranceDeg, double DeclinationDeg, double SemiDiameterDeg,
    double? MinusOffsetDeg, double? PlusOffsetDeg, double? MinusShiftSeconds, double? PlusShiftSeconds,
    double YearsFromMajorStandstill, double YearsFromMinorStandstill)
{
    public bool OnLandmark { get; init; }
    public bool InRange { get; init; }
    public bool OnUnderDeltaT { get; init; }
    public double OffsetArcmin => OffsetDeg * 60;
    /// <summary>Within a year of a major (minor) lunar standstill on the mean node.</summary>
    public bool NearMajorStandstill => Math.Abs(YearsFromMajorStandstill) <= 1;
    public bool NearMinorStandstill => Math.Abs(YearsFromMinorStandstill) <= 1;
}

/// <summary>
/// A run of consecutive risings (settings) at the landmark. <see cref="Best"/> has the least offset. The nominal dates
/// (<see cref="NominalFirst"/>–<see cref="NominalLast"/>) have the disc's centre within the landmark's width; the ±
/// dates (<see cref="RangeFirst"/>–<see cref="RangeLast"/>) within it widened by the measurement's ±; the ΔT dates
/// (<see cref="DeltaTFirst"/>–<see cref="DeltaTLast"/>) within the width at nominal ΔT or ΔT ± σ. A nominal end is null
/// when no rising falls within the width itself (a point landmark: <see cref="Best"/> is then the date).
/// </summary>
public sealed record LandmarkWindow(IReadOnlyList<LandmarkEvent> Events, LandmarkEvent Best,
    LandmarkEvent? NominalFirst, LandmarkEvent? NominalLast, LandmarkEvent RangeFirst, LandmarkEvent RangeLast,
    LandmarkEvent DeltaTFirst, LandmarkEvent DeltaTLast)
{
    /// <summary>The nominal dates, or the best one when none is within the width.</summary>
    public (LandmarkEvent First, LandmarkEvent Last) Core => (NominalFirst ?? Best, NominalLast ?? Best);

    /// <summary>Days the ± range reaches beyond the core dates, before and after.</summary>
    public (double Before, double After) RangeDays => (Days(RangeFirst, Core.First), Days(Core.Last, RangeLast));
    public (double Before, double After) DeltaTDays => (Days(DeltaTFirst, Core.First), Days(Core.Last, DeltaTLast));
    private static double Days(LandmarkEvent a, LandmarkEvent b) => Math.Max(0, Math.Round(b.Time - a.Time));
}

/// <summary>Everything "When does the Sun (Moon) sit on that landmark?" finds.</summary>
public sealed record LandmarkResult(Landmark Landmark, LandmarkBody Body, LimbChoice Limb, int FromYear, int ToYear,
    GeoLocation Where, CalendarKind Calendar, double NeededDeclinationDeg, double DeclinationLoDeg, double DeclinationHiDeg,
    IReadOnlyList<LandmarkEvent> Events, IReadOnlyList<LandmarkWindow> Windows,
    DeltaTModel DeltaTModel, double DeltaTSeconds, double DeltaTSigmaSeconds, string? Unreachable)
{
    public bool Rising => Landmark.Rising;
}

/// <summary>
/// "When does the Sun (or Moon) sit on that hill, in my epoch?": the dates and local times in a year (or a run of years)
/// on which the body rises (sets) at a landmark on the skyline, with how well the disc centres on it and the dates the
/// measurement's ± and the ΔT ± add.
/// </summary>
/// <remarks>
/// Method (also in the CSV header, <see cref="HeaderLines"/>). The landmark's apparent altitude is turned into a true
/// altitude by Bennett's refraction for its pressure and temperature (<see cref="Archaeo.RefractionFromApparent"/>, as
/// the Sightline panel); the disc's chosen limb is at the landmark when its centre's true topocentric altitude is that
/// less (upper limb) or more (lower limb: the disc stands on the top) the semi-diameter, the Sun's mean 16.0′ and the
/// Moon's actual one at that moment. Each rising (setting) is the engine's own search for that altitude
/// (Astronomy Engine <c>SearchAltitude</c>: topocentric, so the Moon's parallax is that of the night, not the mean),
/// and the azimuth is the centre's at that moment. Only risings when the body's geocentric declination is near the one
/// the landmark needs are searched (a band wide enough for the width, the ±, the Moon's parallax and size, and ΔT).
/// The landmark's altitude is taken as the same across its width.
/// </remarks>
public static class LandmarkDates
{
    private const double Deg = Math.PI / 180;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private const double MoonRadiusKm = 1737.4;

    /// <summary>Longest span searched, in years.</summary>
    public const int MaxYears = 40;

    /// <summary>The usual span for the Moon: a whole nodal cycle (18.6 years) and a little.</summary>
    public const int MoonCycleYears = 19;

    /// <summary>Semi-diameter offset of the centre below the limb on the landmark: + for the upper limb.</summary>
    private static double LimbSign(LimbChoice limb) => limb switch { LimbChoice.UpperLimb => 1, LimbChoice.LowerLimb => -1, _ => 0 };

    /// <summary>
    /// The geocentric declination of the body's centre (of date) with its chosen limb on the skyline point at
    /// <paramref name="azDeg"/>, apparent altitude <paramref name="apparentAltDeg"/>: the reduction of
    /// <see cref="Archaeo.Sightline"/> (mean semi-diameters; the Moon's mean parallax).
    /// </summary>
    public static double NeededDeclination(LandmarkBody body, LimbChoice limb, double azDeg, double apparentAltDeg, double latDeg,
        double pressureHPa = Archaeo.StandardPressureHPa, double temperatureC = Archaeo.StandardTemperatureC)
    {
        bool moon = body == LandmarkBody.Moon;
        double trueAlt = apparentAltDeg - Archaeo.RefractionFromApparent(apparentAltDeg, pressureHPa, temperatureC);
        double centre = trueAlt - LimbSign(limb) * (moon ? Archaeo.MoonSemiDiameter : Archaeo.SunSemiDiameter);
        double hp = moon ? Archaeo.LunarParallax : Archaeo.SolarParallax;
        double geo = centre + Math.Asin(Math.Sin(hp * Deg) * Math.Cos(centre * Deg)) / Deg;
        return Archaeo.DeclinationOf(azDeg, geo, latDeg);
    }

    /// <summary>Compute the dates in astronomical years <paramref name="fromYear"/>…<paramref name="toYear"/> (inclusive,
    /// on <paramref name="clock"/>'s calendar) at <paramref name="where"/>.</summary>
    public static LandmarkResult Compute(Landmark landmark, LandmarkBody body, LimbChoice limb, int fromYear, int toYear,
        ObserverClock clock, GeoLocation where, CancellationToken cancel = default)
    {
        if (toYear < fromYear) (fromYear, toYear) = (toYear, fromYear);
        if (toYear - fromYear + 1 > MaxYears) throw new ArgumentOutOfRangeException(nameof(toYear), $"At most {MaxYears} years at once.");
        bool moon = body == LandmarkBody.Moon, rising = landmark.Rising;
        var lm = landmark with { AzimuthDeg = Landmark.Norm(landmark.AzimuthDeg), AzimuthErrDeg = Math.Abs(landmark.AzimuthErrDeg),
            AltitudeErrDeg = Math.Abs(landmark.AltitudeErrDeg), WidthDeg = Math.Max(0, landmark.WidthDeg) };
        double lat = where.LatitudeDeg, half = lm.WidthDeg / 2;
        var cal = clock.Calendar;
        var start = clock.FromLocal(new CalendarDate(fromYear, 1, 1, 0, 0, 0, cal));
        var end = clock.FromLocal(new CalendarDate(toYear + 1, 1, 1, 0, 0, 0, cal));
        var mid = new SkyTime(start.Ut + (end - start) / 2);
        var model = DeltaT.Current;
        double sigma = DeltaT.CautiousSigmaSeconds(model, mid.Ut);

        // The declination band to search: the landmark's width and ±, slack for the Moon's parallax and size (and for
        // the altitude ± turned into azimuth), and how far ΔT ± σ moves the body against the stars.
        double motionDeg = (moon ? 0.55 : 0.04) * sigma / 3600;
        double azReach = half + lm.AzimuthErrDeg + 1 + 3 * motionDeg;
        double need = NeededDeclination(body, limb, lm.AzimuthDeg, lm.ApparentAltitudeDeg, lat, lm.PressureHPa, lm.TemperatureC);
        double lo = double.MaxValue, hi = double.MinValue;
        for (int i = -4; i <= 4; i++)
            foreach (int s in new[] { -1, 0, 1 })
            {
                double d = NeededDeclination(body, limb, lm.AzimuthDeg + i * azReach / 4, lm.ApparentAltitudeDeg + s * (lm.AltitudeErrDeg + 0.2),
                    lat, lm.PressureHPa, lm.TemperatureC);
                lo = Math.Min(lo, d); hi = Math.Max(hi, d);
            }
        double margin = (moon ? 0.35 : 0.05) + motionDeg;
        lo -= margin; hi += margin;

        var obs = where.ToObserver();
        var spans = Spans(moon, start, end, lo, hi, cancel);
        var events = new List<LandmarkEvent>();
        foreach (var (a, b) in spans)
        {
            var t = a;
            while (t < b)
            {
                cancel.ThrowIfCancellationRequested();
                var e = Find(moon, obs, rising, limb, lm, t, b - t + 0.02);
                if (e is not { } found) break;
                if (found.Time >= start && found.Time < end && !events.Any(x => Math.Abs(x.Time - found.Time) < 0.3))
                    events.Add(Describe(found, lm, moon, clock));
                t = found.Time.AddDays(0.5);
            }
        }
        events.Sort((x, y) => x.Time.CompareTo(y.Time));

        // ΔT ± σ for the risings that could be on the landmark under either.
        for (int k = 0; k < events.Count; k++)
        {
            var e = events[k];
            if (Math.Abs(e.OffsetDeg) > half + e.ToleranceDeg + 3 * motionDeg + 0.05) continue;
            cancel.ThrowIfCancellationRequested();
            var m = Shifted(moon, obs, rising, limb, lm, e.Time, -sigma);
            var p = Shifted(moon, obs, rising, limb, lm, e.Time, sigma);
            events[k] = e with
            {
                MinusOffsetDeg = m?.Offset, PlusOffsetDeg = p?.Offset,
                MinusShiftSeconds = m is { } mm ? (mm.Time - e.Time) * 86400 : null,
                PlusShiftSeconds = p is { } pp ? (pp.Time - e.Time) * 86400 : null,
            };
        }
        for (int k = 0; k < events.Count; k++)
        {
            var e = events[k];
            bool on = Math.Abs(e.OffsetDeg) <= half;
            events[k] = e with
            {
                OnLandmark = on,
                InRange = Math.Abs(e.OffsetDeg) <= half + e.ToleranceDeg,
                OnUnderDeltaT = on || e.MinusOffsetDeg is { } mo && Math.Abs(mo) <= half || e.PlusOffsetDeg is { } po && Math.Abs(po) <= half,
            };
        }

        var windows = Windows(events, moon);
        string? unreachable = null;
        if (windows.Count == 0)
        {
            if (moon)
            {
                var reach = WhichDays.Moon(need, mid);
                if (reach.Never) unreachable = string.Create(Inv, $"the Moon's centre would need δ {Signed(need)}°, beyond ε + i + 0.15° = {reach.MajorLimitDeg + Archaeo.LunarInclinationWobble:F2}° in this era");
            }
            else
            {
                var (smin, smax) = WhichDays.SunExtremes(fromYear, clock);
                if (need < smin - 0.05 || need > smax + 0.05)
                    unreachable = string.Create(Inv, $"the Sun's centre would need δ {Signed(need)}°; it runs only {Signed(smin)}° to {Signed(smax)}° in {AstroCalendar.YearText(fromYear)}");
            }
        }
        return new LandmarkResult(lm, body, limb, fromYear, toYear, where, cal, need, lo, hi, events, windows,
            model, DeltaT.Seconds(model, mid.Ut), sigma, unreachable);
    }

    private readonly record struct Found(SkyTime Time, double Az, double Offset, double SlopeAzPerAlt, double DecDeg, double SdDeg);

    private static double GeoDeclination(bool moon, SkyTime t)
    {
        if (!moon) return WhichDays.SunDeclination(t);
        var at = t.Astro;
        var v = AE.RotateVector(AE.Rotation_EQJ_EQD(at), AE.GeoMoon(at));
        return Math.Asin(Math.Clamp(v.z / v.Length(), -1, 1)) / Deg;
    }

    /// <summary>Time spans in [from, to) in which the body's geocentric declination is within [lo, hi] (sampled, with the
    /// segment between two samples counted when it meets the band), merged.</summary>
    private static List<(SkyTime From, SkyTime To)> Spans(bool moon, SkyTime from, SkyTime to, double lo, double hi, CancellationToken cancel)
    {
        double step = moon ? 0.25 : 0.5;
        var list = new List<(SkyTime, SkyTime)>();
        var t0 = from.AddDays(-step);
        double d0 = GeoDeclination(moon, t0);
        for (var t = t0.AddDays(step); t0 < to; t = t.AddDays(step))
        {
            cancel.ThrowIfCancellationRequested();
            double d = GeoDeclination(moon, t);
            if (Math.Max(d0, d) >= lo && Math.Min(d0, d) <= hi)
            {
                var a = t0.AddDays(-0.05); var b = t.AddDays(0.05);
                if (list.Count > 0 && list[^1].Item2 >= a) list[^1] = (list[^1].Item1, b);
                else list.Add((a, b));
            }
            t0 = t; d0 = d;
        }
        return list;
    }

    private static double CentreAltitude(Landmark lm, LimbChoice limb, double sdDeg) =>
        lm.ApparentAltitudeDeg - Archaeo.RefractionFromApparent(lm.ApparentAltitudeDeg, lm.PressureHPa, lm.TemperatureC) - LimbSign(limb) * sdDeg;

    /// <summary>The first rising (setting) after <paramref name="from"/> within <paramref name="days"/>: the moment the
    /// limb is at the landmark's altitude, the centre's azimuth then, and how the azimuth moves with altitude there.</summary>
    private static Found? Find(bool moon, Observer obs, bool rising, LimbChoice limb, Landmark lm, SkyTime from, double days)
    {
        var body = moon ? Body.Moon : Body.Sun;
        var dir = rising ? Direction.Rise : Direction.Set;
        double sd = moon ? Archaeo.MoonSemiDiameter : Archaeo.SunSemiDiameter;
        var r = AE.SearchAltitude(body, obs, dir, new AstroTime(from.Ut), days, CentreAltitude(lm, limb, sd));
        if (r is null) return null;
        var (eq, hor) = Place(body, r, obs);
        if (moon && limb != LimbChoice.Centre)
        {
            // The Moon's own semi-diameter that night (14.7′–16.7′), from its topocentric distance.
            double actual = Math.Asin(MoonRadiusKm / (eq.dist * AE.KM_PER_AU)) / Deg;
            var r2 = AE.SearchAltitude(body, obs, dir, new AstroTime(r.ut - 0.05), 0.1, CentreAltitude(lm, limb, actual));
            if (r2 != null) { r = r2; (eq, hor) = Place(body, r, obs); }
            sd = actual;
        }
        var later = new AstroTime(r.ut + 120.0 / 86400);
        var (_, h2) = Place(body, later, obs);
        double dAz = Wrap(h2.azimuth - hor.azimuth), dAlt = h2.altitude - hor.altitude;
        double slope = Math.Abs(dAlt) > 1e-9 ? dAz / dAlt : 0;
        var t = SkyTime.FromAstro(r);
        return new Found(t, hor.azimuth, Wrap(hor.azimuth - lm.AzimuthDeg), slope, GeoDeclination(moon, t), sd);
    }

    private static (Equatorial Eq, Topocentric Hor) Place(Body body, AstroTime t, Observer obs)
    {
        var eq = AE.Equator(body, t, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        var hor = AE.Horizon(t, obs, eq.ra, eq.dec, Refraction.None);
        return (eq, hor);
    }

    /// <summary>The same rising found with ΔT shifted by <paramref name="shiftSeconds"/> (every time inside built afresh).</summary>
    private static (SkyTime Time, double Offset)? Shifted(bool moon, Observer obs, bool rising, LimbChoice limb, Landmark lm,
        SkyTime near, double shiftSeconds)
    {
        if (!(shiftSeconds != 0) || !double.IsFinite(shiftSeconds)) return null;
        using var scope = DeltaT.ShiftOnThisThread(DeltaT.ShiftSecondsOnThisThread + shiftSeconds);
        double window = Math.Min(0.45, 0.1 + Math.Abs(shiftSeconds) / 86400 * 2);
        var f = Find(moon, obs, rising, limb, lm, near.AddDays(-window), 2 * window);
        return f is { } x ? (x.Time, x.Offset) : null;
    }

    private static LandmarkEvent Describe(Found f, Landmark lm, bool moon, ObserverClock clock)
    {
        double tol = lm.AzimuthErrDeg + Math.Abs(f.SlopeAzPerAlt) * lm.AltitudeErrDeg;
        double major = double.NaN, minor = double.NaN;
        if (moon)
        {
            double node = MeanNode(f.Time);
            major = -Wrap(node) / NodeRegressionDegPerYear;
            minor = -Wrap(node - 180) / NodeRegressionDegPerYear;
        }
        return new LandmarkEvent(f.Time, clock.Local(f.Time), clock.Offset(f.Time).Label, f.Az, f.Offset, tol, f.DecDeg, f.SdDeg,
            null, null, null, null, major, minor);
    }

    /// <summary>Regression of the Moon's node, degrees a year (Meeus 1998 eq. 47.7: 1934.136° a century).</summary>
    public const double NodeRegressionDegPerYear = 19.34136;

    /// <summary>Longitude of the Moon's mean ascending node, degrees (Meeus 1998 eq. 47.7, TT). A major standstill when it
    /// is 0° (node at the equinox: the inclination adds to the obliquity), a minor one at 180°.</summary>
    public static double MeanNode(SkyTime t)
    {
        double T = t.Astro.tt / 36525;
        double om = 125.0445479 - 1934.1362891 * T + 0.0020754 * T * T + T * T * T / 467441 - T * T * T * T / 60616000;
        return (om % 360 + 360) % 360;
    }

    private static double Wrap(double a) => ((a % 360) + 540) % 360 - 180;

    /// <summary>Group consecutive risings that are on the landmark, in the ± range or on it under ΔT ± σ. For the Sun the
    /// nearer of two days either side of the landmark is taken in too, so a point landmark still gets its date.</summary>
    private static List<LandmarkWindow> Windows(List<LandmarkEvent> ev, bool moon)
    {
        var pick = new bool[ev.Count];
        for (int k = 0; k < ev.Count; k++) pick[k] = ev[k].InRange || ev[k].OnUnderDeltaT;
        if (!moon)
            for (int k = 0; k + 1 < ev.Count; k++)
            {
                var (a, b) = (ev[k], ev[k + 1]);
                if (b.Time - a.Time > 1.6 || Math.Sign(a.OffsetDeg) == Math.Sign(b.OffsetDeg) || Math.Abs(a.OffsetDeg - b.OffsetDeg) > 5) continue;
                pick[Math.Abs(a.OffsetDeg) <= Math.Abs(b.OffsetDeg) ? k : k + 1] = true;
            }
        var result = new List<LandmarkWindow>();
        int i = 0;
        while (i < ev.Count)
        {
            if (!pick[i]) { i++; continue; }
            int j = i;
            while (j + 1 < ev.Count && pick[j + 1] && ev[j + 1].Time - ev[j].Time < 1.6) j++;
            var run = ev.GetRange(i, j - i + 1);
            var best = run.MinBy(e => Math.Abs(e.OffsetDeg))!;
            var nominal = run.Where(e => e.OnLandmark).ToList();
            var range = run.Where(e => e.InRange).DefaultIfEmpty(best).ToList();
            var dt = run.Where(e => e.OnUnderDeltaT).DefaultIfEmpty(best).ToList();
            static LandmarkEvent Early(LandmarkEvent a, LandmarkEvent b) => a.Time <= b.Time ? a : b;
            static LandmarkEvent Late(LandmarkEvent a, LandmarkEvent b) => a.Time >= b.Time ? a : b;
            // The ± and ΔT ranges always hold the core dates (a best date outside the ± would otherwise be left out).
            var core = (First: nominal.Count > 0 ? nominal[0] : best, Last: nominal.Count > 0 ? nominal[^1] : best);
            result.Add(new LandmarkWindow(run, best, nominal.FirstOrDefault(), nominal.LastOrDefault(),
                Early(range[0], core.First), Late(range[^1], core.Last), Early(dt[0], core.First), Late(dt[^1], core.Last)));
            i = j + 1;
        }
        return result;
    }

    // ---------- text ----------

    private static string Signed(double v) => v.ToString("+0.00;−0.00", Inv);

    /// <summary>"3–5 May", "30 Apr–2 May", "21 Jun"; with the year when <paramref name="withYear"/>.</summary>
    public static string DateRange(CalendarDate a, CalendarDate b, bool withYear)
    {
        string y(CalendarDate d) => withYear ? " " + AstroCalendar.YearText(d.Year) : "";
        if (a.Year == b.Year && a.Month == b.Month && a.Day == b.Day) return RiseAzimuthYear.DateText(a) + y(a);
        if (a.Year == b.Year && a.Month == b.Month) return $"{a.Day}–{b.Day} {TimeText.MonthName(a.Month)}{y(a)}";
        if (a.Year == b.Year) return $"{RiseAzimuthYear.DateText(a)}–{RiseAzimuthYear.DateText(b)}{y(a)}";
        return $"{RiseAzimuthYear.DateText(a)}{y(a)}–{RiseAzimuthYear.DateText(b)}{y(b)}";
    }

    private static string Verb(LandmarkResult r) => (r.Body == LandmarkBody.Sun ? "Sun" : "Moon") + " " + (r.Limb == LimbChoice.LowerLimb
        ? (r.Rising ? "rises to stand on" : "sets standing on")
        : r.Rising ? (r.Limb == LimbChoice.UpperLimb ? "first gleams at" : "rises with its centre at")
        : r.Limb == LimbChoice.UpperLimb ? "last gleams at" : "sets with its centre at");

    private static string YearsText(LandmarkResult r) => r.FromYear == r.ToYear ? AstroCalendar.YearText(r.FromYear)
        : $"{AstroCalendar.YearText(r.FromYear)}–{AstroCalendar.YearText(r.ToYear)}";

    private static string Days(double d) => d == 1 ? "1 day" : d.ToString("0", Inv) + " days";

    /// <summary>The plain-English line: "Sun last gleams at the notch on 3–5 May and 7–9 Aug (±1 day from the ±0.5°
    /// azimuth and ±0.2° altitude) in 2500 BCE."</summary>
    public static string Summary(LandmarkResult r)
    {
        string what = r.Landmark.Label is { Length: > 0 } l ? "“" + OneLine(l) + "”" : "the landmark";
        string lead = Verb(r) + " " + what;
        if (r.Windows.Count == 0)
            return r.Unreachable is { } u ? $"{lead}: never in {YearsText(r)}: {u}."
                : $"{lead}: no date in {YearsText(r)} brings the disc's centre within the landmark{(r.Landmark.AzimuthErrDeg > 0 || r.Landmark.AltitudeErrDeg > 0 ? " or its ±" : "")}.";
        bool multi = r.FromYear != r.ToYear;
        double plus = r.Windows.Max(w => Math.Max(w.RangeDays.Before, w.RangeDays.After));
        string meas = string.Create(Inv, $"±{r.Landmark.AzimuthErrDeg:0.0#}° azimuth") + (r.Landmark.AltitudeErrDeg > 0 ? string.Create(Inv, $" and ±{r.Landmark.AltitudeErrDeg:0.0#}° altitude") : "");
        if (!multi)
        {
            string dates = Join(r.Windows.Select(w => DateRange(w.Core.First.Local, w.Core.Last.Local, false)).ToList());
            string pm = plus > 0 ? $"±{Days(plus)} from the {meas}" : $"the {meas} adds no day";
            double dt = r.Windows.Max(w => Math.Max(w.DeltaTDays.Before, w.DeltaTDays.After));
            string dts = string.Create(Inv, $"ΔT ±{r.DeltaTSigmaSeconds:0} s {(dt > 0 ? "±" + Days(dt) : "adds none")}");
            return $"{lead} on {dates} ({pm}; {dts}) in {YearsText(r)}.";
        }
        int onlyDt = r.Windows.Count(w => !w.Events.Any(e => e.OnLandmark || e.InRange));
        int n = r.Windows.Count - onlyDt;
        int nearMajor = r.Body == LandmarkBody.Moon ? r.Windows.Count(w => w.Best.NearMajorStandstill) : 0;
        int nearMinor = r.Body == LandmarkBody.Moon ? r.Windows.Count(w => w.Best.NearMinorStandstill) : 0;
        string first = DateRange(r.Windows[0].Best.Local, r.Windows[0].Best.Local, true), last = DateRange(r.Windows[^1].Best.Local, r.Windows[^1].Best.Local, true);
        string flag = r.Body == LandmarkBody.Moon && (nearMajor > 0 || nearMinor > 0)
            ? $"; {(nearMajor > 0 ? $"{nearMajor} within a year of a major standstill" : "")}{(nearMajor > 0 && nearMinor > 0 ? ", " : "")}{(nearMinor > 0 ? $"{nearMinor} within a year of a minor one" : "")}" : "";
        var shifts = r.Windows.SelectMany(w => new[] { w.Best.MinusShiftSeconds, w.Best.PlusShiftSeconds }).OfType<double>().ToList();
        double maxShift = shifts.Count > 0 ? shifts.Max(Math.Abs) / 60 : 0;
        string dtText = string.Create(Inv, $"ΔT ±{r.DeltaTSigmaSeconds:0} s moves the moment by {(maxShift < 1 ? "under a minute" : $"up to {maxShift:0.#} min")}")
            + (onlyDt > 0 ? $" and brings in {onlyDt} more date{(onlyDt == 1 ? "" : "s")}" : "");
        return $"{lead} {(n == 1 ? "once" : n + " times")} in {YearsText(r)}{(n > 1 ? $", from {first} to {last}" : $", on {first}")}{flag} (the {meas} {(plus > 0 ? "widens a date by up to ±" + Days(plus) : "adds no date")}; {dtText}).";
    }

    private static string Join(List<string> parts) => parts.Count switch
    {
        0 => "",
        1 => parts[0],
        _ => string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[^1],
    };

    private static string OneLine(string s) => s.Replace('\n', ' ').Replace('\r', ' ');
    private static string Csv(string s) => OneLine(s).Replace(',', ';');

    /// <summary>The CSV column names, in order.</summary>
    public static readonly IReadOnlyList<string> Columns = new[]
    {
        "window", "local_date", "calendar", "local_time", "jd_ut", "azimuth_deg", "offset_arcmin", "on_landmark", "in_pm_range",
        "tolerance_deg", "declination_deg", "semi_diameter_arcmin",
        "dt_minus_offset_arcmin", "dt_plus_offset_arcmin", "dt_minus_shift_s", "dt_plus_shift_s", "on_under_dt",
        "years_from_major_standstill", "years_from_minor_standstill",
    };

    /// <summary>The CSV header block, one line per item without the leading "# ".</summary>
    public static List<string> HeaderLines(LandmarkResult r, string siteName, ObserverClock clock, string? appVersion = null)
    {
        var l = new List<string>();
        var w = r.Where; var lm = r.Landmark;
        l.Add($"AstroTool {(r.Body == LandmarkBody.Sun ? "Sun" : "Moon")} on a landmark{(appVersion is { Length: > 0 } v ? " (AstroTool " + v + ")" : "")}: {YearsText(r)}");
        l.Add("Summary: " + Summary(r));
        l.Add(string.Create(Inv, $"Site: {Csv(siteName)}: latitude {w.LatitudeDeg:F5}° (north +), longitude {w.LongitudeDeg:F5}° (east +), height {w.HeightM:F0} m above sea level"));
        l.Add(string.Create(Inv, $"Landmark: {(lm.Label.Length > 0 ? Csv(lm.Label) + ": " : "")}true azimuth {lm.AzimuthDeg:F3}° ± {lm.AzimuthErrDeg:0.0##}°, apparent altitude {lm.ApparentAltitudeDeg:F3}° ± {lm.AltitudeErrDeg:0.0##}°, width {lm.WidthDeg:0.0##}° in azimuth (on the landmark: centre within ± half of it); refraction removed by Bennett's formula for {lm.PressureHPa:F0} hPa and {lm.TemperatureC:F0} °C; its altitude is taken as the same across its width"));
        l.Add($"Event: the {(r.Body == LandmarkBody.Sun ? "Sun's" : "Moon's")} {EphemerisTable.LimbText(r.Limb)} at the landmark's altitude while {(r.Rising ? "rising" : "setting")}" +
              (r.Limb == LimbChoice.LowerLimb ? " (the disc standing on it)" : "") +
              (r.Body == LandmarkBody.Sun ? string.Create(Inv, $"; mean semi-diameter {Archaeo.SunSemiDiameter * 60:F1} arcmin") : "; the Moon's actual semi-diameter at the moment (semi_diameter_arcmin)") +
              ". The moment is the engine's search for the centre's true topocentric altitude (Astronomy Engine SearchAltitude; the Moon's parallax that night, not the mean); azimuth_deg is the centre's then, offset_arcmin its azimuth minus the landmark's.");
        l.Add(string.Create(Inv, $"Declination the landmark needs (body's centre, geocentric, mean semi-diameter{(r.Body == LandmarkBody.Moon ? " and parallax" : "")}): {Signed(r.NeededDeclinationDeg)}°; risings searched where the body's declination is within {Signed(r.DeclinationLoDeg)}° to {Signed(r.DeclinationHiDeg)}°."));
        l.Add("tolerance_deg: how far the measurement's ± moves the landmark in azimuth for that rising (the azimuth ± plus the altitude ± along the body's path); in_pm_range when |offset| is within half the width plus it.");
        l.Add(string.Create(Inv, $"Time scale: UT; local times on the observer's clock. ΔT from {DeltaT.Name(r.DeltaTModel)}: {r.DeltaTSeconds:F0} s ± {r.DeltaTSigmaSeconds:F0} s (cautious σ) mid-span. dt_* columns: the same rising found with ΔT − σ and + σ (at the same UT the Earth has turned the same; the body has moved); on_under_dt when the centre is on the landmark under any of the three."));
        l.Add(r.Calendar switch
        {
            CalendarKind.Gregorian => "Calendar: proleptic Gregorian at all dates",
            CalendarKind.Julian => "Calendar: proleptic Julian at all dates",
            _ => "Calendar: Julian before 15 October 1582, Gregorian from then on",
        } + "; astronomical year numbering in local_date (0 = 1 BCE).");
        if (r.Body == LandmarkBody.Moon)
            l.Add("years_from_*_standstill: from the Moon's mean ascending node (Meeus 1998 eq. 47.7; major at 0°, minor at 180°), after positive.");
        l.Add("Rows: every rising (setting) searched near the landmark; window is the number of the run of dates it belongs to (blank: none).");
        var rel = DateReliability.Describe(r.FromYear, r.DeltaTModel);
        if (rel.Level != DateReliabilityLevel.Ok) l.Add("Reliability: " + rel.Message);
        return l;
    }

    /// <summary>The whole CSV: "# " header lines, the column row, one row per rising searched (invariant culture).</summary>
    public static string ToCsv(LandmarkResult r, string siteName, ObserverClock clock, string? appVersion = null)
    {
        var sb = new StringBuilder();
        foreach (var h in HeaderLines(r, siteName, clock, appVersion)) sb.Append("# ").Append(h).Append('\n');
        sb.Append(string.Join(",", Columns)).Append('\n');
        var windowOf = new Dictionary<LandmarkEvent, int>(ReferenceEqualityComparer.Instance);
        for (int k = 0; k < r.Windows.Count; k++) foreach (var e in r.Windows[k].Events) windowOf[e] = k + 1;
        static string N(double? v, string f) => v is { } x && double.IsFinite(x) ? x.ToString(f, Inv) : "";
        foreach (var e in r.Events)
        {
            var (ld, lt, c) = EphemerisTable.DateTimeText(e.Time, clock.Offset(e.Time).Hours, r.Calendar);
            sb.Append(string.Join(",",
                windowOf.TryGetValue(e, out var wn) ? wn.ToString(Inv) : "", ld, c, lt, e.Time.JulianDay.ToString("F5", Inv),
                e.AzimuthDeg.ToString("F3", Inv), (e.OffsetDeg * 60).ToString("F1", Inv), e.OnLandmark ? "1" : "0", e.InRange ? "1" : "0",
                e.ToleranceDeg.ToString("F3", Inv), e.DeclinationDeg.ToString("F4", Inv), (e.SemiDiameterDeg * 60).ToString("F2", Inv),
                N(e.MinusOffsetDeg * 60, "F1"), N(e.PlusOffsetDeg * 60, "F1"), N(e.MinusShiftSeconds, "F0"), N(e.PlusShiftSeconds, "F0"),
                e.OnUnderDeltaT ? "1" : "0", N(e.YearsFromMajorStandstill, "F2"), N(e.YearsFromMinorStandstill, "F2")));
            sb.Append('\n');
        }
        return sb.ToString();
    }
}
