using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>
/// One date on which the Sun's declination meets a sightline's (Sightline panel › Which days?; feature-gaps item 5).
/// <see cref="Crossing"/> is the instant the Sun's centre has exactly the declination; <see cref="Event"/> is the
/// sunrise (sunset) of the day nearest it in declination, when the Sun rises at all that day, with the Sun's
/// declination <see cref="SunDecDeg"/> and apparent longitude <see cref="SunLonDeg"/> at that moment.
/// <see cref="RangeFrom"/>–<see cref="RangeTo"/> are the first and last such events whose declination lies in the
/// sightline's ± range (null when no rising falls in it); <see cref="TakesInSolstice"/> when that range includes the
/// solstice, so the two dates either side of it run together.
/// </summary>
public sealed record SunDateMatch(SkyTime Crossing, bool Increasing, SkyTime Event, bool HasEvent, double SunDecDeg,
    double SunLonDeg, SkyTime? RangeFrom, SkyTime? RangeTo, bool TakesInSolstice);

/// <summary>
/// Whether the Moon's centre can reach a declination in an era, on the mean model: its monthly extremes run
/// ε + i·cos Ω, from ε − i at a minor standstill to ε + i at a major one (Ω the longitude of the ascending node), with a
/// ±<see cref="Archaeo.LunarInclinationWobble"/>° swing on top. <see cref="YearsEitherSide"/> is half the window in
/// which it is reached around each major standstill (Ω regressing 19.3413° a year): NaN when every month reaches it,
/// 0 when only the wobble at a major standstill does.
/// </summary>
public sealed record MoonReach(double DeclinationDeg, double ObliquityDeg, bool EveryMonth, bool AtMajorOnly, bool WobbleOnly,
    bool Never, double YearsEitherSide)
{
    public double MajorLimitDeg => ObliquityDeg + Archaeo.LunarInclination;
    public double MinorLimitDeg => ObliquityDeg - Archaeo.LunarInclination;
}

/// <summary>"Which days?": when in a year the Sun rises (sets) at a declination, and whether the Moon can.</summary>
public static class WhichDays
{
    private const double Deg = Math.PI / 180;

    /// <summary>
    /// The Sun's apparent geocentric declination (true equator and equinox of date, aberration included) in degrees,
    /// as <see cref="Archaeo.TimeMidpoints"/> uses.
    /// </summary>
    public static double SunDeclination(SkyTime t)
    {
        var at = t.Astro;
        var v = AE.RotateVector(AE.Rotation_EQJ_EQD(at), AE.GeoVector(Body.Sun, at, Aberration.Corrected));
        return Math.Asin(Math.Clamp(v.z / v.Length(), -1, 1)) / Deg;
    }

    /// <summary>
    /// The dates in calendar <paramref name="year"/> (astronomical numbering, on <paramref name="clock"/>'s calendar)
    /// when the Sun's centre, at sunrise (<paramref name="rising"/>) or sunset, has declination
    /// <paramref name="decDeg"/>: usually two, none when the Sun never gets there that year. Ranges are for
    /// <paramref name="decLoDeg"/>…<paramref name="decHiDeg"/>. Sunrise and sunset are the almanac's (upper limb on a
    /// level horizon, standard refraction); over a raised skyline the Sun appears a few minutes later or earlier,
    /// which changes its declination by under 0.01°.
    /// </summary>
    public static List<SunDateMatch> Sun(double decDeg, double decLoDeg, double decHiDeg, int year, ObserverClock clock,
        GeoLocation where, bool rising)
    {
        if (decLoDeg > decHiDeg) (decLoDeg, decHiDeg) = (decHiDeg, decLoDeg);
        decLoDeg = Math.Min(decLoDeg, decDeg); decHiDeg = Math.Max(decHiDeg, decDeg);
        var cal = clock.Calendar;
        var start = clock.FromLocal(new CalendarDate(year, 1, 1, 0, 0, 0, cal));
        var end = clock.FromLocal(new CalendarDate(year + 1, 1, 1, 0, 0, 0, cal));
        // Samples a day apart from two months before the year to two months after (ranges can run over New Year),
        // with the Sun's turning points (solstices) put in exactly, so that the declination is monotonic between any
        // two neighbouring samples and each change of side is one crossing.
        var samples = Samples(start.AddDays(-60), end.AddDays(60));
        var result = new List<SunDateMatch>();
        var lo = Crossings(samples, decLoDeg);
        var hi = Crossings(samples, decHiDeg);
        var turns = samples.Where(s => s.Turn).Select(s => s.T).ToList();
        var obs = where.ToObserver();
        foreach (var (t, inc) in Crossings(samples, decDeg))
        {
            if (t < start || t >= end) continue;
            var (ev, has) = NearestEvent(t, decDeg, obs, rising);
            // The ± range: back to the last time the Sun crossed into it and on to the first time it leaves.
            var bounds = lo.Concat(hi).Select(c => c.T).OrderBy(x => x.Ut).ToList();
            SkyTime from = bounds.LastOrDefault(b => b < t, samples[0].T), to = bounds.FirstOrDefault(b => b > t, samples[^1].T);
            bool solstice = turns.Any(x => x > from && x < to);
            var (rf, rt) = EventsWithin(from, to, obs, rising);
            result.Add(new SunDateMatch(t, inc, ev, has, SunDeclination(ev), TimeJumps.SunLongitude(ev), rf, rt, solstice));
        }
        return result;
    }

    /// <summary>The Sun's least and greatest declination in the year (its solstice values), degrees.</summary>
    public static (double Min, double Max) SunExtremes(int year, ObserverClock clock)
    {
        var cal = clock.Calendar;
        var start = clock.FromLocal(new CalendarDate(year, 1, 1, 0, 0, 0, cal));
        var s = Samples(start, start.AddDays(366));
        return (s.Min(x => x.Dec), s.Max(x => x.Dec));
    }

    /// <summary>Whether, and in which years of the 18.6-year cycle, the Moon's centre reaches |<paramref name="decDeg"/>|
    /// at the epoch <paramref name="t"/> (geocentric declination; the sign does not matter: the limits are symmetric).</summary>
    public static MoonReach Moon(double decDeg, SkyTime t)
    {
        double e = Archaeo.MeanObliquity(t), i = Archaeo.LunarInclination, w = Archaeo.LunarInclinationWobble;
        double d = Math.Abs(decDeg);
        double c = (d - e) / i; // cos Ω needed
        if (c <= -1) return new MoonReach(decDeg, e, true, false, false, false, double.NaN);
        if (c <= 1)
        {
            // Ω regresses 19.3413° a year (Meeus 1998 eq. 47.7: 1934.136° a century); reached while |Ω| ≤ acos c.
            double years = Math.Acos(c) / Deg / 19.3413;
            return new MoonReach(decDeg, e, false, true, false, false, years);
        }
        if (d <= e + i + w) return new MoonReach(decDeg, e, false, true, true, false, 0);
        return new MoonReach(decDeg, e, false, false, false, true, 0);
    }

    private readonly record struct Sample(SkyTime T, double Dec, bool Turn);

    private static List<Sample> Samples(SkyTime from, SkyTime to)
    {
        var list = new List<Sample>();
        for (var t = from; t <= to; t = t.AddDays(1)) list.Add(new Sample(t, SunDeclination(t), false));
        var withTurns = new List<Sample>(list.Count + 4) { list[0] };
        for (int k = 1; k < list.Count - 1; k++)
        {
            double a = list[k - 1].Dec, b = list[k].Dec, c = list[k + 1].Dec;
            if ((b - a) * (c - b) <= 0)
            {
                // A turning point in [k−1, k+1]: find it (golden-section search, to about a second) and put it in.
                var turn = Extremum(list[k - 1].T, list[k + 1].T, b > a);
                if (turn < list[k].T) { withTurns.Add(new Sample(turn, SunDeclination(turn), true)); withTurns.Add(list[k]); }
                else { withTurns.Add(list[k]); withTurns.Add(new Sample(turn, SunDeclination(turn), true)); }
            }
            else withTurns.Add(list[k]);
        }
        withTurns.Add(list[^1]);
        return withTurns;
    }

    private static SkyTime Extremum(SkyTime a, SkyTime b, bool max)
    {
        double g = (Math.Sqrt(5) - 1) / 2, x0 = a.Ut, x1 = b.Ut;
        double F(double x) => max ? -SunDeclination(new SkyTime(x)) : SunDeclination(new SkyTime(x));
        double c = x1 - g * (x1 - x0), d = x0 + g * (x1 - x0), fc = F(c), fd = F(d);
        while (x1 - x0 > 1e-5)
        {
            if (fc < fd) { x1 = d; d = c; fd = fc; c = x1 - g * (x1 - x0); fc = F(c); }
            else { x0 = c; c = d; fc = fd; d = x0 + g * (x1 - x0); fd = F(d); }
        }
        return new SkyTime((x0 + x1) / 2);
    }

    /// <summary>Every instant in the samples' span at which the declination passes <paramref name="v"/>, by bisection to
    /// about a second, with whether it is rising through it.</summary>
    private static List<(SkyTime T, bool Increasing)> Crossings(List<Sample> s, double v)
    {
        var r = new List<(SkyTime, bool)>();
        for (int k = 0; k + 1 < s.Count; k++)
        {
            double fa = s[k].Dec - v, fb = s[k + 1].Dec - v;
            if (fa == 0 && k > 0) continue; // counted as the end of the previous step
            if (fa * fb > 0 || (fa == 0 && fb == 0)) continue;
            if (fb == 0 && k + 2 < s.Count && (s[k + 2].Dec - v) * fa > 0) continue; // touches and turns back: not a crossing
            double a = s[k].T.Ut, b = s[k + 1].T.Ut;
            for (int it = 0; it < 40 && b - a > 1e-6; it++)
            {
                double m = (a + b) / 2, fm = SunDeclination(new SkyTime(m)) - v;
                if ((fm < 0) == (fa < 0) && fm != 0) { a = m; fa = fm; } else b = m;
            }
            r.Add((new SkyTime((a + b) / 2), s[k + 1].Dec > s[k].Dec));
        }
        return r;
    }

    private static SkyTime? RiseSet(Observer obs, bool rising, SkyTime from, double days)
    {
        var r = AE.SearchRiseSet(Body.Sun, obs, rising ? Direction.Rise : Direction.Set, from.Astro, days);
        return r is null ? null : SkyTime.FromAstro(r);
    }

    /// <summary>The sunrise (sunset) on either side of <paramref name="t"/> whose declination is nearer <paramref name="v"/>.</summary>
    private static (SkyTime Event, bool Has) NearestEvent(SkyTime t, double v, Observer obs, bool rising)
    {
        var before = RiseSet(obs, rising, t, -1.2);
        var after = RiseSet(obs, rising, t, 1.2);
        if (before is null && after is null) return (t, false);
        if (before is null) return (after!.Value, true);
        if (after is null) return (before.Value, true);
        return Math.Abs(SunDeclination(before.Value) - v) <= Math.Abs(SunDeclination(after.Value) - v)
            ? (before.Value, true) : (after.Value, true);
    }

    /// <summary>The first sunrise (sunset) at or after <paramref name="from"/> and the last at or before
    /// <paramref name="to"/>; nulls when none falls between them.</summary>
    private static (SkyTime? First, SkyTime? Last) EventsWithin(SkyTime from, SkyTime to, Observer obs, bool rising)
    {
        var first = RiseSet(obs, rising, from, to - from);
        if (first is null || first.Value > to) return (null, null);
        var last = RiseSet(obs, rising, to, -(to - from));
        if (last is null || last.Value < from) return (null, null);
        return (first, last);
    }
}
