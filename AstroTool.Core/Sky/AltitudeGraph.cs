using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>The graph's time window.</summary>
public enum GraphWindow
{
    /// <summary>Sunset on the evening of the date to the next sunrise (noon to noon where the Sun does not set or rise).</summary>
    Night,
    /// <summary>Sunrise to sunset of the date (midnight to midnight where the Sun does not rise or set).</summary>
    Day,
    /// <summary>Local noon of the date to the next local noon.</summary>
    NoonToNoon,
    /// <summary>A start and length chosen by the user.</summary>
    Custom,
}

public enum GraphEventKind
{
    /// <summary>Rises over a level horizon: the almanac convention (see <see cref="AltitudeGraph"/>).</summary>
    Rise,
    /// <summary>Sets below a level horizon (almanac convention).</summary>
    Set,
    /// <summary>Upper transit (hour angle 0): culmination.</summary>
    Transit,
    /// <summary>Lower transit (hour angle 180°): lowest point, above the horizon for a circumpolar object.</summary>
    LowerTransit,
    /// <summary>The chosen limb comes out above the site's skyline.</summary>
    ClearsSkyline,
    /// <summary>The chosen limb goes behind the site's skyline.</summary>
    BehindSkyline,
}

/// <summary>The sky's state from the Sun's geometric centre altitude.</summary>
public enum TwilightLevel { Day, Civil, Nautical, Astronomical, Night }

/// <summary>One stretch of the window in one twilight state.</summary>
public readonly record struct TwilightSpan(SkyTime From, SkyTime To, TwilightLevel Level);

/// <summary>One sample of the graph.</summary>
/// <param name="LimbApparentDeg">Apparent altitude of the chosen limb (the centre for point objects).</param>
/// <param name="SkylineDeg">The site's skyline altitude at the object's azimuth (apparent, as stored); 0 with no skyline.</param>
/// <param name="SkylineErrDeg">The skyline's stated ± there (null: not stated, or no skyline).</param>
/// <param name="SunGeometricDeg">The Sun's geometric centre altitude (for the twilight bands).</param>
public sealed record GraphSample(EphemerisPoint Point, double LimbApparentDeg, double SkylineDeg, double? SkylineErrDeg, double SunGeometricDeg)
{
    /// <summary>How far the chosen limb is above the skyline (negative: hidden).</summary>
    public double ClearanceDeg => LimbApparentDeg - SkylineDeg;
}

/// <summary>A marked moment on the graph.</summary>
/// <param name="Point">The object's place at the moment.</param>
/// <param name="SkylineDeg">Skyline altitude at the object's azimuth then (skyline events, and any event when a skyline is set).</param>
/// <param name="SkylineSpreadMinutes">For a skyline event with a stated skyline ±: how many minutes that ± moves the moment
/// (the ± divided by the rate at which the limb climbs past the skyline); null when not stated.</param>
/// <param name="DeltaTShiftSeconds">How far the moment moves when ΔT is larger by its 1σ (<see cref="DeltaT.CautiousSigmaSeconds(double)"/>):
/// about 0 for stars (their place at a UT instant does not depend on ΔT), larger for the Moon.</param>
public sealed record GraphEvent(GraphEventKind Kind, SkyTime Time, EphemerisPoint Point, double? SkylineDeg,
    double? SkylineSpreadMinutes, double DeltaTShiftSeconds);

/// <summary>Choices for <see cref="AltitudeGraph.Compute"/>.</summary>
public sealed record AltitudeGraphOptions
{
    /// <summary>The part of a disc counted against the skyline (Sun and Moon; ignored for points). Default upper limb: first
    /// and last gleam.</summary>
    public LimbChoice Limb { get; init; } = LimbChoice.UpperLimb;

    /// <summary>Sample step in minutes; 0 picks one from the window (about 360 samples, at least 1 minute).</summary>
    public double StepMinutes { get; init; }

    /// <summary>Also find how far each moment moves with ΔT + 1σ (one more search per event).</summary>
    public bool DeltaTShifts { get; init; } = true;
}

/// <summary>Everything the graph shows.</summary>
/// <param name="LevelRiseGeometricDeg">Geometric altitude of the upper limb (centre for points) at the level-horizon rise and
/// set: −34′ × the air density at the site's height (Astronomy Engine's rise/set convention).</param>
public sealed record AltitudeGraphResult(
    EphemerisTarget Target,
    GeoLocation Where,
    SkyTime From,
    SkyTime To,
    double StepMinutes,
    LimbChoice Limb,
    bool HasSkyline,
    IReadOnlyList<GraphSample> Samples,
    IReadOnlyList<GraphEvent> Events,
    IReadOnlyList<TwilightSpan> Twilight,
    double LevelRiseGeometricDeg,
    double DeltaTSigmaSeconds)
{
    /// <summary>The sample nearest an instant.</summary>
    public GraphSample Nearest(SkyTime t)
    {
        if (Samples.Count == 0) throw new InvalidOperationException("No samples");
        double step = StepMinutes / 1440.0;
        int i = (int)Math.Round((t - From) / step);
        return Samples[Math.Clamp(i, 0, Samples.Count - 1)];
    }
}

/// <summary>One whole-hour tick on the observer's clock.</summary>
public readonly record struct HourTick(SkyTime Time, CalendarDate Local);

/// <summary>
/// Altitude against time for one object at one site, with the site's skyline at the object's azimuth, the Sun's
/// twilight, and the moments it rises, culminates and sets over a level horizon and over the skyline.
/// </summary>
/// <remarks>
/// Conventions (also in the ephemeris CSV header, <see cref="EphemerisTable.HeaderLines"/>):
/// <list type="bullet">
/// <item>Curve: apparent altitude of the centre, standard refraction (Astronomy Engine "normal": Sæmundsson 1986 for
/// 1010 hPa and 10 °C; below −1° true altitude the inverse of Bennett, as the sky view).</item>
/// <item>Level rise and set: the almanac convention of the app's events (<see cref="EventEngine"/>): the upper limb of the
/// Sun and Moon (centre of anything else) at geometric altitude −34′ × air density at the site height. Found here by
/// bisection to under a second, so they agree with the event list to a few seconds.</item>
/// <item>Transit: hour angle 0 (topocentric apparent RA of date against local apparent sidereal time), as the events.</item>
/// <item>Skyline: the chosen limb's apparent altitude (geometric limb, refracted at its own altitude) against the skyline
/// altitude at the object's azimuth, both apparent. Over a skyline of exactly 0° this differs from the level rise by up to
/// about 0.05° (a few seconds of time): the level rise keeps the fixed 34′ of the almanacs.</item>
/// <item>Twilight: the Sun's geometric centre at −6°, −12°, −18°; "day" while its upper limb is above the level horizon by
/// the rise convention.</item>
/// <item>Crossings are found on the sample grid, then bisected to 0.5 s: a dip shorter than one step can be missed.</item>
/// </list>
/// </remarks>
public static class AltitudeGraph
{
    /// <summary>Longest window drawn as a graph (days). The table can be longer.</summary>
    public const double MaxGraphDays = 4;

    private static readonly double[] NiceMinutes = { 1, 2, 3, 4, 5, 6, 10, 12, 15, 20, 30, 60, 120, 180, 360, 720, 1440 };

    /// <summary>A sample step (minutes) giving at most about <paramref name="samples"/> samples over the window.</summary>
    public static double AutoStepMinutes(SkyTime from, SkyTime to, int samples = 360)
    {
        double want = (to - from) * 1440 / Math.Max(10, samples);
        foreach (var m in NiceMinutes) if (m >= want) return m;
        return NiceMinutes[^1];
    }

    /// <summary>Geometric altitude of the upper limb at a level-horizon rise or set at this site: −34′ × the air density at
    /// its height (Astronomy Engine's <c>SearchRiseSet</c>, the app's event list).</summary>
    public static double LevelRiseGeometricDeg(GeoLocation where) => -34.0 / 60.0 * AE.Atmosphere(where.HeightM).density;

    /// <summary>The window for a kind on a local calendar date, and a note when it had to fall back (polar day or night).</summary>
    public static (SkyTime From, SkyTime To, string? Note) Window(GraphWindow kind, CalendarDate localDate, GeoLocation where, ObserverClock clock)
    {
        var date = localDate with { Hour = 0, Minute = 0, Second = 0, Calendar = clock.Calendar };
        var midnight = clock.FromLocal(date);
        var noon = clock.FromLocal(date with { Hour = 12 });
        var nextNoon = clock.FromLocal(clock.Local(noon.AddDays(1)) with { Hour = 12, Minute = 0, Second = 0 });
        var obs = where.ToObserver();
        switch (kind)
        {
            case GraphWindow.Night:
            {
                var set = AE.SearchRiseSet(Body.Sun, obs, Direction.Set, noon.Astro, 1.0);
                var rise = set is null ? null : AE.SearchRiseSet(Body.Sun, obs, Direction.Rise, set, 1.0);
                if (set is not null && rise is not null && SkyTime.FromAstro(set) < nextNoon)
                    return (SkyTime.FromAstro(set), SkyTime.FromAstro(rise), null);
                return (noon, nextNoon, SunUpAt(noon, where)
                    ? "The Sun does not set that night (midnight sun): noon to noon shown."
                    : "The Sun does not rise or set then (polar night): noon to noon shown.");
            }
            case GraphWindow.Day:
            {
                var nextMidnight = clock.FromLocal(clock.Local(midnight.AddDays(1)) with { Hour = 0, Minute = 0, Second = 0 });
                var rise = AE.SearchRiseSet(Body.Sun, obs, Direction.Rise, midnight.Astro, 1.0);
                var set = rise is null ? null : AE.SearchRiseSet(Body.Sun, obs, Direction.Set, rise, 1.0);
                if (rise is not null && set is not null && SkyTime.FromAstro(rise) < nextMidnight)
                    return (SkyTime.FromAstro(rise), SkyTime.FromAstro(set), null);
                return (midnight, nextMidnight, SunUpAt(noon, where)
                    ? "The Sun does not rise or set that day (midnight sun): midnight to midnight shown."
                    : "The Sun does not rise that day (polar night): midnight to midnight shown.");
            }
            default:
                return (noon, nextNoon, null);
        }
    }

    private static bool SunUpAt(SkyTime t, GeoLocation where) =>
        SkyEngine.Place(SkyEngine.Bodies[0], t, where).AltitudeDeg > 0;

    /// <summary>Sample the object over [<paramref name="from"/>, <paramref name="to"/>] and find its moments.</summary>
    /// <param name="skyline">The site's skyline, or null for a level horizon (then no skyline moments are looked for).</param>
    public static AltitudeGraphResult Compute(EphemerisTarget target, GeoLocation where, SkyTime from, SkyTime to,
        HorizonProfile? skyline, AltitudeGraphOptions? options = null, CancellationToken cancel = default)
    {
        var o = options ?? new AltitudeGraphOptions();
        if (to < from) (from, to) = (to, from);
        if (to - from < 1.0 / 1440) to = from.AddMinutes(1);
        double stepMin = o.StepMinutes > 0 ? Math.Clamp(o.StepMinutes, 1.0 / 60, 1440) : AutoStepMinutes(from, to);
        var limb = target.HasDisc ? o.Limb : LimbChoice.Centre;
        var sun = EphemerisTarget.Resolve("sun")!;
        bool targetIsSun = target.Kind == SkyObjectKind.Sun;

        int n = (int)Math.Floor((to - from) * 1440 / stepMin + 1e-9) + 1;
        var times = new List<SkyTime>(n + 1);
        for (int i = 0; i < n; i++) times.Add(from.AddMinutes(i * stepMin));
        if (to - times[^1] > 0.5 / 86400) times.Add(to);

        var samples = new List<GraphSample>(times.Count);
        foreach (var t in times)
        {
            cancel.ThrowIfCancellationRequested();
            var p = target.At(t, where);
            double sunGeo = targetIsSun ? p.GeometricAltitudeDeg : sun.At(t, where).GeometricAltitudeDeg;
            var (sk, err) = Skyline(skyline, p.AzimuthDeg);
            samples.Add(new GraphSample(p, p.ApparentAltitude(limb), sk, err, sunGeo));
        }

        double levelGeo = LevelRiseGeometricDeg(where);
        double sigma = DeltaT.CautiousSigmaSeconds(from.Ut + (to - from) / 2);
        var events = new List<GraphEvent>();
        var levelLimb = target.HasDisc ? LimbChoice.UpperLimb : LimbChoice.Centre;

        // Level rise and set: geometric upper limb against −34′ρ.
        double LevelF(SkyTime t) => target.At(t, where).GeometricAltitude(levelLimb) - levelGeo;
        foreach (var (t, rising) in Crossings(times, samples.Select(s => s.Point.GeometricAltitude(levelLimb) - levelGeo).ToList(), LevelF, null, cancel))
            events.Add(MakeEvent(rising ? GraphEventKind.Rise : GraphEventKind.Set, t, LevelF));

        // Transits: hour angle through 0 (upper) and through 180° (lower), rising only; the wrap itself is not a crossing.
        double Ha(SkyTime t) => EphemerisTarget.HourAngleDeg(target.At(t, where), where);
        double LowHa(SkyTime t) => EphemerisTarget.Wrap180(Ha(t) - 180);
        var ha = samples.Select(s => EphemerisTarget.HourAngleDeg(s.Point, where)).ToList();
        static bool NoWrap(double a, double b) => Math.Abs(a) < 90 && Math.Abs(b) < 90;
        foreach (var (t, rising) in Crossings(times, ha, Ha, NoWrap, cancel))
            if (rising) events.Add(MakeEvent(GraphEventKind.Transit, t, Ha));
        foreach (var (t, rising) in Crossings(times, ha.Select(h => EphemerisTarget.Wrap180(h - 180)).ToList(), LowHa, NoWrap, cancel))
            if (rising) events.Add(MakeEvent(GraphEventKind.LowerTransit, t, LowHa));

        // Skyline: the chosen limb's apparent altitude against the skyline at its azimuth.
        if (skyline != null)
        {
            double Clear(SkyTime t)
            {
                var p = target.At(t, where);
                return p.ApparentAltitude(limb) - skyline.AltitudeAt(p.AzimuthDeg);
            }
            foreach (var (t, rising) in Crossings(times, samples.Select(s => s.ClearanceDeg).ToList(), Clear, null, cancel))
            {
                var ev = MakeEvent(rising ? GraphEventKind.ClearsSkyline : GraphEventKind.BehindSkyline, t, Clear);
                double? spread = null;
                if (ev.SkylineDeg != null && skyline.UncertaintyAt(ev.Point.AzimuthDeg) is { } err && err > 0)
                {
                    double rate = Math.Abs(Clear(t.AddSeconds(30)) - Clear(t.AddSeconds(-30))) / 1.0; // degrees per minute
                    spread = rate > 1e-6 ? err / rate : double.PositiveInfinity;
                }
                events.Add(ev with { SkylineSpreadMinutes = spread });
            }
        }
        events.Sort((a, b) => a.Time.CompareTo(b.Time));

        // Twilight spans from the Sun's geometric centre.
        var sunSd = targetIsSun ? samples[0].Point.SemiDiameterDeg : sun.At(from, where).SemiDiameterDeg;
        double dayLimit = levelGeo - sunSd;
        double SunGeo(SkyTime t) => sun.At(t, where).GeometricAltitudeDeg;
        var cuts = new List<SkyTime> { from, to };
        foreach (double thr in new[] { dayLimit, -6, -12, -18 })
            foreach (var (t, _) in Crossings(times, samples.Select(s => s.SunGeometricDeg - thr).ToList(), t => SunGeo(t) - thr, null, cancel))
                cuts.Add(t);
        cuts.Sort();
        // A crossing within half a second of the previous cut (a window that starts at sunset) is dropped; the window's own
        // end is kept.
        var kept = new List<SkyTime> { from };
        foreach (var c in cuts.Skip(1))
            if (c - kept[^1] >= 0.5 / 86400 && to - c >= 0.5 / 86400) kept.Add(c);
        kept.Add(to);
        var twilight = new List<TwilightSpan>();
        for (int i = 1; i < kept.Count; i++)
        {
            var mid = new SkyTime((kept[i].Ut + kept[i - 1].Ut) / 2);
            var level = TwilightOf(SunGeo(mid), dayLimit);
            if (twilight.Count > 0 && twilight[^1].Level == level) twilight[^1] = twilight[^1] with { To = kept[i] };
            else twilight.Add(new TwilightSpan(kept[i - 1], kept[i], level));
        }

        return new AltitudeGraphResult(target, where, from, to, stepMin, limb, skyline != null, samples, events, twilight, levelGeo, sigma);

        GraphEvent MakeEvent(GraphEventKind kind, SkyTime t, Func<SkyTime, double> f)
        {
            var p = target.At(t, where);
            double? sk = skyline != null ? skyline.AltitudeAt(p.AzimuthDeg) : null;
            double shift = 0;
            if (o.DeltaTShifts && sigma >= 1)
            {
                using var scope = DeltaT.ShiftOnThisThread(DeltaT.ShiftSecondsOnThisThread + sigma);
                shift = (Refine(f, t) - t) * 86400;
            }
            return new GraphEvent(kind, t, p, sk, null, shift);
        }
    }

    public static TwilightLevel TwilightOf(double sunGeo, double dayLimit) =>
        sunGeo >= dayLimit ? TwilightLevel.Day
        : sunGeo >= -6 ? TwilightLevel.Civil
        : sunGeo >= -12 ? TwilightLevel.Nautical
        : sunGeo >= -18 ? TwilightLevel.Astronomical
        : TwilightLevel.Night;

    /// <summary>The skyline altitude and its ± at an azimuth (0° and none without a skyline).</summary>
    internal static (double Alt, double? Err) Skyline(HorizonProfile? skyline, double az)
    {
        if (skyline == null) return (0, null);
        var r = skyline.At(az);
        return (r.Alt, r.Err);
    }

    /// <summary>
    /// The sign changes of a sampled function, each bisected on <paramref name="f"/> to under 0.5 s. Rising = from negative
    /// to zero or positive. <paramref name="valid"/> may reject a pair of neighbouring values (a wrap of an angle).
    /// </summary>
    public static List<(SkyTime Time, bool Rising)> Crossings(IReadOnlyList<SkyTime> times, IReadOnlyList<double> values,
        Func<SkyTime, double> f, Func<double, double, bool>? valid = null, CancellationToken cancel = default)
    {
        var list = new List<(SkyTime, bool)>();
        for (int i = 1; i < times.Count; i++)
        {
            double a = values[i - 1], b = values[i];
            if (!double.IsFinite(a) || !double.IsFinite(b) || (a < 0) == (b < 0)) continue;
            if (valid != null && !valid(a, b)) continue;
            cancel.ThrowIfCancellationRequested();
            double lo = times[i - 1].Ut, hi = times[i].Ut;
            bool loNeg = a < 0;
            while ((hi - lo) * 86400 > 0.5)
            {
                double mid = (lo + hi) / 2;
                if ((f(new SkyTime(mid)) < 0) == loNeg) lo = mid; else hi = mid;
            }
            list.Add((new SkyTime((lo + hi) / 2), loNeg));
        }
        return list;
    }

    /// <summary>Newton steps for the root of <paramref name="f"/> near <paramref name="t"/> (for the ΔT shift of a moment).</summary>
    internal static SkyTime Refine(Func<SkyTime, double> f, SkyTime t)
    {
        for (int k = 0; k < 6; k++)
        {
            double v = f(t);
            double slope = (f(t.AddSeconds(20)) - f(t.AddSeconds(-20))) / (40.0 / 86400);
            if (!double.IsFinite(slope) || Math.Abs(slope) < 1e-9) break;
            double dt = -v / slope;
            dt = Math.Clamp(dt, -0.25, 0.25);
            t = new SkyTime(t.Ut + dt);
            if (Math.Abs(dt) * 86400 < 0.5) break;
        }
        return t;
    }

    /// <summary>Apparent altitude of another object at the same instants (an overlay curve), centre.</summary>
    public static double[] Overlay(EphemerisTarget other, GeoLocation where, IReadOnlyList<GraphSample> at, CancellationToken cancel = default)
    {
        var r = new double[at.Count];
        for (int i = 0; i < at.Count; i++)
        {
            cancel.ThrowIfCancellationRequested();
            r[i] = other.At(at[i].Point.Time, where).AltitudeDeg;
        }
        return r;
    }

    /// <summary>
    /// Whole hours of the observer's clock inside the window, every 1, 2, 3, 4, 6, 12 or 24 hours so that there are at most
    /// <paramref name="maxTicks"/>.
    /// </summary>
    public static List<HourTick> HourTicks(SkyTime from, SkyTime to, ObserverClock clock, int maxTicks = 9)
    {
        double hours = (to - from) * 24;
        int step = new[] { 1, 2, 3, 4, 6, 12, 24 }.FirstOrDefault(s => hours / s <= maxTicks);
        if (step == 0) step = 24 * (int)Math.Ceiling(hours / 24 / maxTicks);
        var list = new List<HourTick>();
        // Local time as days since the local midnight of 2000-01-01 (UT days + offset + 0.5).
        double off = clock.Offset(from).Hours / 24;
        double localStart = from.Ut + off + 0.5;
        double first = Math.Ceiling(localStart * 24 / step - 1e-9) * step / 24;
        for (int k = 0; k < 10_000; k++)
        {
            double local = first + k * step / 24.0;
            var guess = new SkyTime(local - 0.5 - off);
            var t = new SkyTime(local - 0.5 - clock.Offset(guess).Hours / 24);
            if (t > to) break;
            if (t >= from) list.Add(new HourTick(t, clock.Local(t)));
        }
        return list;
    }
}
