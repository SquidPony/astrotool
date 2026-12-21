using System.Globalization;
using System.Text;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>Which part of the disc must be inside the window for the target to count as lit.</summary>
public enum DiscCriterion { AnyPart, Centre, WholeDisc }

/// <summary>Which body's light (Tools › Passage and light-box illumination).</summary>
public enum PassageBody { Sun, Moon }

/// <summary>The dates scanned: the days either side of a solstice (the Sun at apparent longitude 270° or 90°), both, or
/// the whole calendar year.</summary>
public enum PassageSpan { DecemberSolstice, JuneSolstice, BothSolstices, WholeYear }

/// <summary>
/// The opening as seen from the target point: azimuths (degrees east of north) from <see cref="AzLeftDeg"/> clockwise
/// to <see cref="AzRightDeg"/> ("left" as seen looking out of the passage), and apparent altitudes from
/// <see cref="AltLowDeg"/> to <see cref="AltHighDeg"/>. Light from a direction reaches the target when that direction is
/// inside the box (an angular rectangle: for a window a few degrees across this is the same as a planar opening to well
/// under an arcminute).
/// </summary>
public readonly record struct LightWindow(double AzLeftDeg, double AzRightDeg, double AltLowDeg, double AltHighDeg)
{
    /// <summary>Width in azimuth, degrees: the clockwise turn from left to right taken within −180…180 (a window is
    /// narrower than 180°), so negative once narrowed past nothing.</summary>
    public double AzWidthDeg => Wrap180(AzRightDeg - AzLeftDeg);

    public bool IsEmpty => AltHighDeg <= AltLowDeg || AzWidthDeg <= 0;

    /// <summary>Azimuth of the middle of the window (0…360).</summary>
    public double AzMidDeg => Norm(AzLeftDeg + AzWidthDeg / 2);

    /// <summary>How far an azimuth lies outside the azimuth range, degrees (0 inside).</summary>
    public double AzOutsideDeg(double az)
    {
        double off = Wrap180(az - AzMidDeg), half = AzWidthDeg / 2;
        return Math.Max(0, Math.Abs(off) - half);
    }

    public bool Contains(double az, double appAlt) =>
        appAlt >= AltLowDeg && appAlt <= AltHighDeg && Math.Abs(Wrap180(az - AzMidDeg)) <= AzWidthDeg / 2;

    /// <summary>Every edge moved outward (<paramref name="sign"/> +1) or inward (−1) by its error.</summary>
    public LightWindow Grow(EdgeErrors e, double sign) => new(AzLeftDeg - sign * e.AzLeftDeg, AzRightDeg + sign * e.AzRightDeg,
        AltLowDeg - sign * e.AltLowDeg, AltHighDeg + sign * e.AltHighDeg);

    internal static double Norm(double a) => (a % 360 + 360) % 360;
    internal static double Wrap180(double a) { a = Norm(a); return a > 180 ? a - 360 : a; }
}

/// <summary>± on each window edge, degrees.</summary>
public readonly record struct EdgeErrors(double AzLeftDeg, double AzRightDeg, double AltLowDeg, double AltHighDeg)
{
    public static EdgeErrors Same(double azDeg, double altDeg) => new(azDeg, azDeg, altDeg, altDeg);
}

/// <summary>
/// A passage described by what can be measured on site, all from the target point (the centre of the patch the light
/// should reach). <see cref="LengthM"/>: horizontal distance from the target to the plane of the outer opening, along
/// the axis. <see cref="FloorSlopeDeg"/>: how steeply the floor rises from the opening towards the target (positive when
/// the target end is higher, as at Newgrange). <see cref="SillHeightM"/>: height of the opening's lower edge above the
/// floor at the opening (0 for a doorway; for a roof-box, the box's sill). Target sizes are those of the lit patch, in
/// a plane square to the axis.
/// </summary>
public sealed record PassageDimensions(double AxisAzDeg, double LengthM, double FloorSlopeDeg, double SillHeightM,
    double OpeningHeightM, double OpeningWidthM, double TargetCentreHeightM, double TargetWidthM, double TargetHeightM);

/// <summary>One stretch of light on the target.</summary>
public sealed record LitInterval(SkyTime Start, SkyTime End)
{
    public double Minutes => (End - Start) * 1440;
}

/// <summary>One local calendar day: the stretches of light (none when unlit) and the largest fraction of the disc
/// inside the window that day, with when.</summary>
public sealed record LitDay(CalendarDate Date, SkyTime Midnight, IReadOnlyList<LitInterval> Intervals, double MaxFraction, SkyTime? MaxAt)
{
    public bool Lit => Intervals.Count > 0;
    public double Minutes => Intervals.Sum(i => i.Minutes);
    public SkyTime? First => Intervals.Count > 0 ? Intervals[0].Start : null;
    public SkyTime? Last => Intervals.Count > 0 ? Intervals[^1].End : null;
}

/// <summary>
/// A day of the result: the nominal day, the minutes with every window edge moved in (<see cref="NarrowMinutes"/>) and out
/// (<see cref="WideMinutes"/>) by its ±, and the start and end shifts (seconds, later positive) with ΔT − σ and + σ.
/// </summary>
public sealed record PassageDayRow(LitDay Nominal, double NarrowMinutes, double WideMinutes,
    double? StartShiftMinusSec, double? StartShiftPlusSec, double? EndShiftMinusSec, double? EndShiftPlusSec)
{
    public double MinMinutes => Math.Min(NarrowMinutes, Math.Min(Nominal.Minutes, WideMinutes));
    public double MaxMinutes => Math.Max(WideMinutes, Math.Max(Nominal.Minutes, NarrowMinutes));
}

/// <summary>What to compute.</summary>
public sealed record PassageLightRequest(GeoLocation Where, ObserverClock Clock, HorizonProfile? Skyline, LightWindow Window,
    EdgeErrors Errors, int Year, PassageSpan Span = PassageSpan.DecemberSolstice, int DaysEitherSide = 20,
    PassageBody Body = PassageBody.Sun, DiscCriterion Criterion = DiscCriterion.AnyPart, bool WithDeltaT = true);

/// <summary>Everything the card shows.</summary>
public sealed record PassageLightResult(PassageLightRequest Request, IReadOnlyList<PassageDayRow> Days,
    IReadOnlyList<(SkyTime Time, string Name)> Solstices, double DeltaTSeconds, double DeltaTSigmaSeconds)
{
    public int LitDays => Days.Count(d => d.Nominal.Lit);
    public int LitDaysNarrow => Days.Count(d => d.NarrowMinutes > 0);
    public int LitDaysWide => Days.Count(d => d.WideMinutes > 0);
}

/// <summary>
/// Passage-tomb and light-box illumination: on which days, from when to when and for how long the Sun's (or the Moon's)
/// light reaches a target inside a monument through an opening, judged from the body's apparent position against the
/// opening as seen from the target, and against the site's skyline.
/// </summary>
/// <remarks>
/// Model. From the target point the opening is an angular box <see cref="LightWindow"/>. The disc (topocentric place,
/// true semi-diameter of the moment) is sampled at its centre, 48 points on its rim and 200 spread evenly over it; each
/// point is refracted (Bennett, inverted, at the site's pressure and 10 °C, linearised across the disc) and is in the
/// light when it is inside the window and above the skyline's apparent altitude (a level 0° horizon without one).
/// The target is lit while: any point is in (<see cref="DiscCriterion.AnyPart"/>, the first gleam), the centre is in, or
/// every point is in (the whole disc). The fraction is the share of the 200 spread points that are in (±0.5 %).
/// Positions: Astronomy Engine, topocentric apparent of date, hourly, interpolated quadratically in hour angle and
/// declination (for the Moon under 0.005°); scanned every 10 s where the body comes within 2° of the window and edges
/// bisected to under a second. Days are local calendar days from local midnight; a stretch of light running over
/// midnight is split at it.
/// </remarks>
public static class PassageLight
{
    private const double Deg = Math.PI / 180;
    private const double MoonRadiusKm = 1737.4, KmPerAu = 149_597_870.7;
    private const double StepDays = 10.0 / 86400;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static readonly (double U, double V)[] Rim = Enumerable.Range(0, 48)
        .Select(k => (Math.Cos(k * 2 * Math.PI / 48), Math.Sin(k * 2 * Math.PI / 48))).ToArray();

    // Sunflower (Vogel) spiral: equal-area points over the unit disc.
    private static readonly (double U, double V)[] Spread = Enumerable.Range(0, 200).Select(k =>
    {
        double r = Math.Sqrt((k + 0.5) / 200), th = k * Math.PI * (3 - Math.Sqrt(5));
        return (r * Math.Cos(th), r * Math.Sin(th));
    }).ToArray();

    /// <summary>
    /// The window for passage dimensions, and each edge's ± from the inputs' ± (linear, worst case: the sum of
    /// |∂edge/∂input|·±input). With D the length, z_b = sill − D·tan(slope) − target-centre height and z_t = z_b +
    /// opening height (heights relative to the target centre), w the opening's and w_t the target's width, h_t the
    /// target's height:
    /// alt_low = atan((z_b − h_t/2)/D), alt_high = atan((z_t + h_t/2)/D), az = axis ∓ atan((w + w_t)/(2D)).
    /// (A ray reaches some point of the target when it passes the opening: the target's size widens the window.)
    /// </summary>
    public static (LightWindow Window, EdgeErrors Errors) FromPassage(PassageDimensions p, PassageDimensions errors)
    {
        var w = Edges(p);
        double[] x = Vector(p), e = Vector(errors), sum = new double[4];
        for (int i = 0; i < x.Length; i++)
        {
            if (e[i] == 0) continue;
            double h = Math.Max(1e-6, Math.Abs(x[i]) * 1e-6);
            var up = (double[])x.Clone(); up[i] += h;
            var dn = (double[])x.Clone(); dn[i] -= h;
            var a = Edges(FromVector(up)); var b = Edges(FromVector(dn));
            double[] da = { a.AzLeftDeg - b.AzLeftDeg, a.AzRightDeg - b.AzRightDeg, a.AltLowDeg - b.AltLowDeg, a.AltHighDeg - b.AltHighDeg };
            for (int k = 0; k < 4; k++) sum[k] += Math.Abs(da[k] / (2 * h)) * Math.Abs(e[i]);
        }
        return (w, new EdgeErrors(sum[0], sum[1], sum[2], sum[3]));
    }

    /// <summary>The window's edges for passage dimensions (formulas in <see cref="FromPassage"/>).</summary>
    public static LightWindow Edges(PassageDimensions p)
    {
        double d = Math.Max(1e-6, p.LengthM);
        double zb = p.SillHeightM - d * Math.Tan(p.FloorSlopeDeg * Deg) - p.TargetCentreHeightM;
        double zt = zb + p.OpeningHeightM;
        double half = Math.Atan((p.OpeningWidthM + p.TargetWidthM) / (2 * d)) / Deg;
        return new LightWindow(LightWindow.Norm(p.AxisAzDeg - half), LightWindow.Norm(p.AxisAzDeg + half),
            Math.Atan((zb - p.TargetHeightM / 2) / d) / Deg, Math.Atan((zt + p.TargetHeightM / 2) / d) / Deg);
    }

    private static double[] Vector(PassageDimensions p) => new[] { p.AxisAzDeg, p.LengthM, p.FloorSlopeDeg, p.SillHeightM,
        p.OpeningHeightM, p.OpeningWidthM, p.TargetCentreHeightM, p.TargetWidthM, p.TargetHeightM };
    private static PassageDimensions FromVector(double[] v) => new(v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7], v[8]);

    /// <summary>
    /// The disc's state at one moment for a body whose topocentric centre is at true altitude <paramref name="altDeg"/>,
    /// azimuth <paramref name="azDeg"/>, semi-diameter <paramref name="sdDeg"/>: whether the target is lit by the
    /// criterion, and the fraction of the disc in the light.
    /// </summary>
    public static (bool Lit, double Fraction) DiscState(double altDeg, double azDeg, double sdDeg, LightWindow w,
        HorizonProfile? skyline, double pressureHPa, DiscCriterion criterion)
    {
        double r0 = Archaeo.RefractionForTrue(altDeg, pressureHPa);
        double app = altDeg + r0;
        // Quick rejects: the whole disc is clear of the window.
        if (w.IsEmpty || app - sdDeg - 0.02 > w.AltHighDeg || app + sdDeg + 0.02 < w.AltLowDeg) return (false, 0);
        double cosAlt = Math.Max(0.02, Math.Cos(altDeg * Deg));
        if (w.AzOutsideDeg(azDeg) > sdDeg / cosAlt + 0.02) return (false, 0);
        double dr = (Archaeo.RefractionForTrue(altDeg + 0.02, pressureHPa) - Archaeo.RefractionForTrue(altDeg - 0.02, pressureHPa)) / 0.04;
        bool In(double u, double v)
        {
            double dv = v * sdDeg;
            double a = app + dv * (1 + dr);
            double z = azDeg + u * sdDeg / cosAlt;
            if (!w.Contains(z, a)) return false;
            return a > (skyline?.AltitudeAt(z) ?? 0);
        }
        int n = 0;
        foreach (var (u, v) in Spread) if (In(u, v)) n++;
        double frac = n / (double)Spread.Length;
        bool lit = criterion switch
        {
            DiscCriterion.Centre => In(0, 0),
            DiscCriterion.WholeDisc => n == Spread.Length && Rim.All(p => In(p.U, p.V)),
            _ => n > 0 || In(0, 0) || Rim.Any(p => In(p.U, p.V)),
        };
        return (lit, frac);
    }

    /// <summary>The local days scanned and the solstices they are centred on.</summary>
    public static (List<(CalendarDate Date, SkyTime Midnight, SkyTime Next)> Days, List<(SkyTime Time, string Name)> Solstices)
        DaysOf(int year, PassageSpan span, int either, ObserverClock clock)
    {
        var cal = clock.Calendar;
        double jd0 = AstroCalendar.JulianDay(new CalendarDate(year, 1, 1, 0, 0, 0, cal));
        double jd1 = AstroCalendar.JulianDay(new CalendarDate(year + 1, 1, 1, 0, 0, 0, cal));
        var start = clock.FromLocal(new CalendarDate(year, 1, 1, 0, 0, 0, cal));
        var sols = new List<(SkyTime, string)>();
        var jds = new SortedSet<double>();
        if (span == PassageSpan.WholeYear)
            for (double j = jd0; j < jd1 - 0.5; j++) jds.Add(j);
        else
        {
            foreach (var (lon, name) in new[] { (270.0, "December solstice"), (90.0, "June solstice") })
            {
                if (span == PassageSpan.DecemberSolstice && lon != 270 || span == PassageSpan.JuneSolstice && lon != 90) continue;
                var hit = AE.SearchSunLongitude(lon, start.Astro, 367);
                if (hit is null) continue;
                var t = SkyTime.FromAstro(hit);
                sols.Add((t, name));
                var local = clock.Local(t);
                double jd = AstroCalendar.JulianDay(local with { Hour = 0, Minute = 0, Second = 0 });
                for (int k = -either; k <= either; k++) jds.Add(Math.Round(jd - 0.5) + 0.5 + k);
            }
        }
        var days = new List<(CalendarDate, SkyTime, SkyTime)>();
        foreach (var j in jds)
        {
            var date = AstroCalendar.FromJulianDay(j, cal) with { Hour = 0, Minute = 0, Second = 0, Calendar = cal };
            var next = AstroCalendar.FromJulianDay(j + 1, cal) with { Hour = 0, Minute = 0, Second = 0, Calendar = cal };
            days.Add((date, clock.FromLocal(date), clock.FromLocal(next)));
        }
        sols.Sort((a, b) => a.Item1.CompareTo(b.Item1));
        return (days, sols);
    }

    /// <summary>Compute the request: nominal, window narrowed and widened by its ±, and ΔT ± σ.</summary>
    public static PassageLightResult Compute(PassageLightRequest q, CancellationToken cancel = default)
    {
        var (days, sols) = DaysOf(q.Year, q.Span, Math.Clamp(q.DaysEitherSide, 0, 200), q.Clock);
        var mid = days.Count > 0 ? days[days.Count / 2].Midnight : q.Clock.FromLocal(new CalendarDate(q.Year, 7, 1, 0, 0, 0, q.Clock.Calendar));
        double sigma = DeltaT.CautiousSigmaSeconds(mid.Ut);
        var nominal = Run(q, days, q.Window, 0, cancel);
        var narrow = Run(q, days, q.Window.Grow(q.Errors, -1), 0, cancel);
        var wide = Run(q, days, q.Window.Grow(q.Errors, +1), 0, cancel);
        List<LitDay>? minus = null, plus = null;
        if (q.WithDeltaT && sigma > 0)
        {
            minus = Run(q, days, q.Window, -sigma, cancel);
            plus = Run(q, days, q.Window, sigma, cancel);
        }
        static double? Shift(SkyTime? a, SkyTime? b) => a is { } x && b is { } y ? (y - x) * 86400 : null;
        var rows = new List<PassageDayRow>(days.Count);
        for (int k = 0; k < days.Count; k++)
        {
            var n = nominal[k];
            rows.Add(new PassageDayRow(n, narrow[k].Minutes, wide[k].Minutes,
                Shift(n.First, minus?[k].First), Shift(n.First, plus?[k].First), Shift(n.Last, minus?[k].Last), Shift(n.Last, plus?[k].Last)));
        }
        return new PassageLightResult(q, rows, sols, DeltaT.Seconds(mid.Ut), sigma);
    }

    private readonly record struct Node(double Ut, double Ha, double Dec, double Sd);

    private static List<LitDay> Run(PassageLightRequest q, List<(CalendarDate Date, SkyTime Midnight, SkyTime Next)> days,
        LightWindow w, double shiftSeconds, CancellationToken cancel)
    {
        using var scope = DeltaT.ShiftOnThisThread(DeltaT.ShiftSecondsOnThisThread + shiftSeconds);
        var obs = q.Where.ToObserver();
        double p = Archaeo.PressureAtHeight(q.Where.HeightM);
        var body = q.Body == PassageBody.Moon ? Body.Moon : Body.Sun;
        var list = new List<LitDay>(days.Count);
        foreach (var (date, midnight, next) in days)
        {
            cancel.ThrowIfCancellationRequested();
            list.Add(w.IsEmpty ? new LitDay(date, midnight, Array.Empty<LitInterval>(), 0, null)
                : ScanDay(date, midnight, next, body, obs, q.Where.LatitudeDeg, q.Where.LongitudeDeg, w, q.Skyline, p, q.Criterion));
        }
        return list;
    }

    private static Node NodeAt(double ut, Body body, Observer obs, double lonDeg)
    {
        var at = new AstroTime(ut);
        var eq = AE.Equator(body, at, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        double ha = AE.SiderealTime(at) * 15 + lonDeg - eq.ra * 15;
        double sd = body == Body.Moon ? Math.Asin(MoonRadiusKm / (eq.dist * KmPerAu)) / Deg : ZenithPassages.SemiDiameterAt1Au / eq.dist;
        return new Node(ut, ha, eq.dec, sd);
    }

    private static LitDay ScanDay(CalendarDate date, SkyTime midnight, SkyTime next, Body body, Observer obs, double lat,
        double lon, LightWindow w, HorizonProfile? skyline, double pressure, DiscCriterion criterion)
    {
        // Hourly nodes from an hour before midnight to an hour after the next, hour angle unwrapped.
        int hours = (int)Math.Ceiling((next - midnight) * 24 - 1e-9);
        var nodes = new Node[hours + 3];
        for (int k = 0; k < nodes.Length; k++)
        {
            var n = NodeAt(midnight.Ut + (k - 1) / 24.0, body, obs, lon);
            if (k > 0) { double ha = n.Ha; while (ha - nodes[k - 1].Ha < -180) ha += 360; while (ha - nodes[k - 1].Ha > 180) ha -= 360; n = n with { Ha = ha }; }
            nodes[k] = n;
        }
        (double Alt, double Az, double Sd) At(double ut)
        {
            // The three nodes around ut (ut half to one and a half hours after the first).
            int j = Math.Clamp((int)Math.Round((ut - nodes[0].Ut) * 24) - 1, 0, nodes.Length - 3);
            Node a = nodes[j], b = nodes[j + 1], c = nodes[j + 2];
            double s = (ut - a.Ut) * 24;
            double La = (s - 1) * (s - 2) / 2, Lb = -s * (s - 2), Lc = s * (s - 1) / 2;
            double ha = La * a.Ha + Lb * b.Ha + Lc * c.Ha, dec = La * a.Dec + Lb * b.Dec + Lc * c.Dec, sd = La * a.Sd + Lb * b.Sd + Lc * c.Sd;
            var (alt, az) = Archaeo.HorizonOf(dec, ha, lat);
            return (alt, az, sd);
        }
        (bool Lit, double Frac) State(double ut)
        {
            var (alt, az, sd) = At(ut);
            return DiscState(alt, az, sd, w, skyline, pressure, criterion);
        }
        bool Near(double ut)
        {
            var (alt, az, sd) = At(ut);
            double m = sd + 2;
            if (alt + 0.7 + m < w.AltLowDeg || alt - m > w.AltHighDeg) return false;
            return w.AzOutsideDeg(az) <= m / Math.Max(0.05, Math.Cos(alt * Deg));
        }
        var intervals = new List<LitInterval>();
        double maxFrac = 0; SkyTime? maxAt = null;
        double t0 = midnight.Ut, t1 = next.Ut;
        double? open = null;
        bool prevLit = false; double prevUt = t0;
        for (int h = 0; h < hours; h++)
        {
            double hs = t0 + h / 24.0, he = Math.Min(t1, t0 + (h + 1) / 24.0);
            bool near = false;
            for (int k = 0; k <= 12 && !near; k++) near = Near(Math.Min(he, hs + k * 5 / 1440.0));
            if (!near)
            {
                if (prevLit) { intervals.Add(new LitInterval(new SkyTime(open!.Value), new SkyTime(hs))); prevLit = false; open = null; }
                prevUt = he;
                continue;
            }
            for (double ut = hs; ut < he + 1e-12; ut += StepDays)
            {
                double u = Math.Min(ut, he);
                var (lit, frac) = State(u);
                if (frac > maxFrac) { maxFrac = frac; maxAt = new SkyTime(u); }
                if (lit != prevLit)
                {
                    // Bisect the change between prevUt and u.
                    double a = prevUt, b = u;
                    for (int it = 0; it < 8; it++) { double m = (a + b) / 2; if (State(m).Lit == prevLit) a = m; else b = m; }
                    double edge = (a + b) / 2;
                    if (lit) open = Math.Max(t0, edge);
                    else { intervals.Add(new LitInterval(new SkyTime(open!.Value), new SkyTime(edge))); open = null; }
                    prevLit = lit;
                }
                prevUt = u;
                if (u >= he) break;
            }
        }
        if (prevLit && open is { } o) intervals.Add(new LitInterval(new SkyTime(o), new SkyTime(t1)));
        if (maxFrac == 0 && intervals.Count > 0) maxAt = intervals[0].Start; // lit only by a sliver between the spread points
        return new LitDay(date, midnight, intervals, maxFrac, maxAt);
    }

    /// <summary>Minutes as "17.3 min", with the input ± range "(15.0–19.4)" when it differs.</summary>
    public static string MinutesText(PassageDayRow r)
    {
        string n = r.Nominal.Minutes.ToString("0.0", Inv);
        return Math.Abs(r.MaxMinutes - r.MinMinutes) < 0.05 ? n : $"{n} ({r.MinMinutes.ToString("0.0", Inv)}–{r.MaxMinutes.ToString("0.0", Inv)})";
    }

    /// <summary>The CSV column names.</summary>
    public static readonly IReadOnlyList<string> Columns = new[]
    {
        "local_date", "lit", "start_local", "end_local", "start_jd_ut", "end_jd_ut", "minutes", "minutes_narrow", "minutes_wide",
        "max_fraction", "start_shift_dt_minus_s", "start_shift_dt_plus_s", "stretches",
    };

    /// <summary>The result as CSV, with a header of comment lines stating the model and inputs.</summary>
    public static string ToCsv(PassageLightResult r, string siteName, string? appVersion = null)
    {
        var q = r.Request;
        var w = q.Window; var e = q.Errors;
        var sb = new StringBuilder();
        sb.Append("# AstroTool passage / light-box illumination").Append(appVersion is null ? "" : " " + appVersion).Append('\n');
        sb.Append(Inv, $"# site: {siteName}, lat {q.Where.LatitudeDeg:0.#####}, lon {q.Where.LongitudeDeg:0.#####}, height {q.Where.HeightM:0} m; skyline: {(q.Skyline != null ? q.Skyline.Source ?? "saved" : "level 0°")}\n");
        sb.Append(Inv, $"# body: {q.Body}; criterion: {q.Criterion}; year {q.Year}; span {q.Span} ±{q.DaysEitherSide} d\n");
        sb.Append(Inv, $"# window from the target: az {w.AzLeftDeg:0.###}° (±{e.AzLeftDeg:0.###}) to {w.AzRightDeg:0.###}° (±{e.AzRightDeg:0.###}) clockwise; apparent alt {w.AltLowDeg:0.###}° (±{e.AltLowDeg:0.###}) to {w.AltHighDeg:0.###}° (±{e.AltHighDeg:0.###})\n");
        sb.Append(Inv, $"# minutes_narrow / minutes_wide: every edge moved in / out by its ±. ΔT {r.DeltaTSeconds:0} s ± {r.DeltaTSigmaSeconds:0} s (shifts: start with ΔT − σ / + σ, seconds of UT, later positive)\n");
        sb.Append("# disc: centre, 48 rim and 200 spread points, Bennett refraction at the site's pressure, 10 °C; positions Astronomy Engine topocentric apparent of date\n");
        sb.Append(string.Join(",", Columns)).Append('\n');
        foreach (var d in r.Days)
        {
            var n = d.Nominal;
            string Loc(SkyTime? t) => t is { } x ? EphemerisTable.DateTimeText(x, q.Clock.Offset(x).Hours, q.Clock.Calendar).Time : "";
            string Jd(SkyTime? t) => t is { } x ? x.JulianDay.ToString("0.000000", Inv) : "";
            string S(double? v) => v is { } x ? x.ToString("0.#", Inv) : "";
            sb.Append(Inv, $"{n.Date.Year:0000}-{n.Date.Month:00}-{n.Date.Day:00},{(n.Lit ? 1 : 0)},{Loc(n.First)},{Loc(n.Last)},{Jd(n.First)},{Jd(n.Last)},");
            sb.Append(Inv, $"{n.Minutes:0.00},{d.NarrowMinutes:0.00},{d.WideMinutes:0.00},{n.MaxFraction:0.000},{S(d.StartShiftMinusSec)},{S(d.StartShiftPlusSec)},{n.Intervals.Count}\n");
        }
        return sb.ToString();
    }
}
