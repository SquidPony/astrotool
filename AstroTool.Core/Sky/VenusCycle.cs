using System.Globalization;
using System.Text;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>What to compute: <paramref name="Cycles"/> synodic cycles of Venus from the first heliacal rising on or after
/// 1 January of <paramref name="StartYear"/> (in <paramref name="Calendar"/>, local mean time at the site).</summary>
/// <param name="Options">Visibility rule as for <see cref="PlanetPhenomena.Find"/> (conjunctions are always taken).</param>
/// <param name="Skyline">For the rising and setting azimuths (<see cref="Archaeo.RiseAzimuth"/>); null = level horizon.</param>
/// <param name="DeltaTShifts">Also run the search at ΔT ∓ σ (<see cref="PlanetPhenomena.DeltaTDayShifts"/>): about three times the cost.</param>
public sealed record VenusCycleRequest(GeoLocation Where, int StartYear, CalendarKind Calendar, int Cycles,
    PlanetPhenomenaOptions Options, HorizonProfile? Skyline, bool DeltaTShifts = true);

/// <summary>One of the four stations of a cycle: the phenomenon, its local civil day (JDN, local mean time) and how many
/// days that day moves with ΔT − σ and + σ (null: not run, or the apparition was lost on that side).</summary>
public sealed record VenusStation(PlanetPhenomenon Event, long LocalJdn, int? ShiftMinus, int? ShiftPlus);

/// <summary>Venus's rising (morning star) or setting (evening star) at its extreme declination within one apparition.</summary>
/// <param name="AzimuthDeg">Where that declination meets the skyline (or a level horizon), degrees east of north.</param>
public sealed record VenusExtreme(SkyTime Time, long LocalJdn, double DecDeg, double AzimuthDeg, bool Rising)
{
    /// <summary>Degrees north (+) or south (−) of due east (rising) or due west (setting).</summary>
    public double AmplitudeDeg => Rising ? 90 - AzimuthDeg : AzimuthDeg - 270;
}

/// <summary>One apparition (morning star from Γ to Σ, or evening star from Ξ to Ω) and its two horizon extremes.</summary>
public sealed record VenusApparition(bool Evening, VenusExtreme? North, VenusExtreme? South);

/// <summary>
/// One synodic cycle in the order of the Dresden Codex Venus table: morning first (heliacal rising, Γ), morning last (Σ),
/// evening first (Ξ), evening last (Ω), and the next morning first. A station is null when that visibility was not
/// found (an apparition lost to the rule or the latitude).
/// </summary>
public sealed record VenusSynodicCycle(int Index, SkyTime InferiorConjunction, VenusStation? MorningFirst, VenusStation? MorningLast,
    VenusStation? EveningFirst, VenusStation? EveningLast, VenusStation? NextMorningFirst, VenusApparition Morning, VenusApparition Evening)
{
    private static int? Days(VenusStation? a, VenusStation? b) => a != null && b != null ? (int)(b.LocalJdn - a.LocalJdn) : null;
    /// <summary>Morning star: Γ to Σ (both days counted as one apart, as a day count would).</summary>
    public int? MorningDays => Days(MorningFirst, MorningLast);
    /// <summary>Invisible round superior conjunction: Σ to Ξ.</summary>
    public int? SuperiorGapDays => Days(MorningLast, EveningFirst);
    /// <summary>Evening star: Ξ to Ω.</summary>
    public int? EveningDays => Days(EveningFirst, EveningLast);
    /// <summary>Invisible round inferior conjunction: Ω to the next Γ.</summary>
    public int? InferiorGapDays => Days(EveningLast, NextMorningFirst);
    /// <summary>Γ to the next Γ.</summary>
    public int? SynodicDays => Days(MorningFirst, NextMorningFirst);
    public bool Complete => MorningFirst != null && MorningLast != null && EveningFirst != null && EveningLast != null && NextMorningFirst != null;
    public IEnumerable<VenusStation?> Stations => new[] { MorningFirst, MorningLast, EveningFirst, EveningLast };
}

/// <summary>The same station <paramref name="Periods"/> × 5 synodic cycles later (that many 8-year cycles).</summary>
/// <param name="Days">Days between the two local days.</param>
/// <param name="CalendarYearDays">Days between the first date and the same date 8 × <paramref name="Periods"/> years later in
/// the shown calendar (2922 Julian, 2920 or 2921 Gregorian per 8 years).</param>
public sealed record VenusReturn(PlanetPhase Kind, int Periods, int Days, int CalendarYearDays)
{
    /// <summary>Against 8 × 365 days per period (the vague year: Maya Haab', Egyptian civil year; the Dresden table's 5 × 584 = 2920).</summary>
    public int VagueYearDrift => Days - 2920 * Periods;
    /// <summary>Against the shown calendar: negative when the station comes on an earlier date.</summary>
    public int CalendarDrift => Days - CalendarYearDays;
}

public sealed record VenusCycleResult(VenusCycleRequest Request, IReadOnlyList<VenusSynodicCycle> Cycles,
    double DeltaTSigmaSeconds, string? Note)
{
    private static double? Mean(IEnumerable<int?> v) { var l = v.OfType<int>().ToList(); return l.Count > 0 ? l.Average() : null; }
    public double? MeanMorningDays => Mean(Cycles.Select(c => c.MorningDays));
    public double? MeanSuperiorGapDays => Mean(Cycles.Select(c => c.SuperiorGapDays));
    public double? MeanEveningDays => Mean(Cycles.Select(c => c.EveningDays));
    public double? MeanInferiorGapDays => Mean(Cycles.Select(c => c.InferiorGapDays));
    public double? MeanSynodicDays => Mean(Cycles.Select(c => c.SynodicDays));
    /// <summary>Mean interval between the inferior conjunctions that open the cycles (instants; null with fewer than two cycles).</summary>
    public double? MeanConjunctionSynodicDays => Cycles.Count >= 2
        ? (Cycles[^1].InferiorConjunction.Ut - Cycles[0].InferiorConjunction.Ut) / (Cycles.Count - 1) : null;
    public int MissingStations => Cycles.Sum(c => c.Stations.Count(s => s == null));
}

/// <summary>
/// The Venus cycle at a site: synodic cycles in the convention of the Dresden Codex Venus table (heliacal rising first),
/// their visibility and invisibility intervals against the textbook means, the 8-year return (5 synodic periods ≈ 2919.6 days
/// against 8 × 365 = 2920), and the horizon extremes of each morning and evening apparition. Visibilities come from
/// <see cref="PlanetPhenomena.Find"/> (arcus visionis or the physical model) and their ΔT day shifts from
/// <see cref="PlanetPhenomena.DeltaTDayShifts"/>; azimuths from <see cref="Archaeo.RiseAzimuth"/> with the skyline.
/// </summary>
public static class VenusCycle
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Mean synodic period of Venus (days; e.g. Meeus, Astronomical Algorithms, ch. 36).</summary>
    public const double MeanSynodicDays = 583.92;
    /// <summary>The Maya canonical synodic period of the Dresden table.</summary>
    public const int CanonicalSynodicDays = 584;

    /// <summary>Textbook mean intervals (days): morning star, invisible at superior conjunction, evening star, invisible at
    /// inferior conjunction (e.g. Aveni, Skywatchers, 2001, ch. 3: 263, 50, 263, 8).</summary>
    public static readonly (string Name, double Days, int Dresden)[] Textbook =
    {
        ("morning star", 263, 236),
        ("invisible (superior conjunction)", 50, 90),
        ("evening star", 263, 250),
        ("invisible (inferior conjunction)", 8, 8),
    };

    /// <summary>Spans offered (years) and the whole synodic cycles they hold: 8 = 5, 16 = 10, 40 = 25, 48 = 30, 104 = 65.</summary>
    public static readonly int[] SpanYears = { 8, 16, 40, 48, 104 };
    public static int CyclesFor(int years) => (int)Math.Round(years * 365.25 / MeanSynodicDays);

    public static readonly PlanetPhase[] Order = { PlanetPhase.FirstMorning, PlanetPhase.LastMorning, PlanetPhase.FirstEvening, PlanetPhase.LastEvening };

    public static long LocalJdn(SkyTime t, GeoLocation where) => (long)Math.Floor(t.JulianDay + 0.5 + where.LongitudeDeg / 360);

    /// <summary>Local mean time midnight starting 1 January of the year in the calendar.</summary>
    public static SkyTime YearStart(int year, CalendarKind cal, GeoLocation where) =>
        new(AstroCalendar.UtDays(new CalendarDate(year, 1, 1, 0, 0, 0, cal)) - where.LongitudeDeg / 360);

    /// <summary>CPU-bound (arcus visionis: about a second per 8 years with the ΔT runs on a PC); off the UI thread.</summary>
    public static VenusCycleResult Compute(VenusCycleRequest q, Action<double>? progress = null, CancellationToken ct = default)
    {
        int n = Math.Clamp(q.Cycles, 1, 200);
        var where = q.Where;
        var options = q.Options with { Conjunctions = true };
        var start = YearStart(q.StartYear, q.Calendar, where);
        // Reach back past the inferior conjunction before the first rising, and on past the rising that closes the last cycle.
        var from = start.AddDays(-30);
        var to = start.AddDays(588.5 * (n + 1) + 40);
        double w = q.DeltaTShifts ? 1.0 / 3 : 0.9;
        var all = PlanetPhenomena.Find(Body.Venus, where, from, to, options, f => progress?.Invoke(w * f), ct);
        double sigma = DeltaT.CautiousSigmaSeconds(start.Ut + 292 * n);
        Dictionary<PlanetPhenomenon, (int? Minus, int? Plus)> shifts = new(ReferenceEqualityComparer.Instance);
        if (q.DeltaTShifts)
            shifts = PlanetPhenomena.DeltaTDayShifts(Body.Venus, where, from, to, all, sigma, options, ct);
        progress?.Invoke(0.9);

        var ics = all.Where(p => p.Kind == PlanetPhase.InferiorConjunction).Select(p => p.Time.Ut).ToList();
        var vis = all.Where(p => p.IsVisibility && !p.Missing && p.Kind != PlanetPhase.AcronychalRising).ToList();
        VenusStation? Station(PlanetPhenomenon? p) => p == null ? null
            : new VenusStation(p, LocalJdn(p.Time, where), shifts.TryGetValue(p, out var s) ? s.Minus : null, shifts.TryGetValue(p, out var s2) ? s2.Plus : null);
        PlanetPhenomenon? FirstOf(PlanetPhase k, double a, double b) => vis.FirstOrDefault(p => p.Kind == k && p.Time.Ut >= a && p.Time.Ut < b);

        // The cycle opens at the inferior conjunction before its heliacal rising; the first cycle is the first whose rising
        // (or, if that is lost, its conjunction) is on or after the start.
        int k0 = ics.FindIndex(ic =>
        {
            double next = ics.FirstOrDefault(x => x > ic + 1, ic + 584);
            var mf = FirstOf(PlanetPhase.FirstMorning, ic, next);
            return (mf?.Time.Ut ?? ic) >= start.Ut;
        });
        var cycles = new List<VenusSynodicCycle>();
        string? note = null;
        if (k0 < 0) note = "No inferior conjunction found in the span.";
        var obs = where.ToObserver();
        for (int i = 0; k0 >= 0 && i < n; i++)
        {
            ct.ThrowIfCancellationRequested();
            int k = k0 + i;
            if (k + 1 >= ics.Count) { note = "The search ended before the last cycle closed."; break; }
            double a = ics[k], b = ics[k + 1], c = k + 2 < ics.Count ? ics[k + 2] : b + 584;
            var mf = FirstOf(PlanetPhase.FirstMorning, a, b);
            var ml = FirstOf(PlanetPhase.LastMorning, mf?.Time.Ut ?? a, b);
            var ef = FirstOf(PlanetPhase.FirstEvening, ml?.Time.Ut ?? a, b);
            var el = FirstOf(PlanetPhase.LastEvening, ef?.Time.Ut ?? a, b);
            var next = FirstOf(PlanetPhase.FirstMorning, b, c);
            var morning = Apparition(obs, where, q.Skyline, mf, ml, false);
            var evening = Apparition(obs, where, q.Skyline, ef, el, true);
            cycles.Add(new VenusSynodicCycle(i + 1, new SkyTime(a), Station(mf), Station(ml), Station(ef), Station(el), Station(next), morning, evening));
            progress?.Invoke(0.9 + 0.1 * (i + 1) / n);
        }
        return new VenusCycleResult(q, cycles, q.DeltaTShifts ? sigma : 0, note);
    }

    private static double DecOfDate(Observer obs, double ut) =>
        AE.Equator(Body.Venus, new AstroTime(ut), obs, EquatorEpoch.OfDate, Aberration.Corrected).dec;

    /// <summary>
    /// The extremes of declination over the apparition, day by day at the local hour of the planet's rising (setting) as
    /// estimated from the first and last sightings; the extreme day and its neighbours then at the true moment Venus is on a
    /// level horizon, and that declination carried to the skyline by <see cref="Archaeo.RiseAzimuth"/>. A higher
    /// declination's circle meets any skyline further north, so the extreme of declination is the extreme of azimuth.
    /// </summary>
    private static VenusApparition Apparition(Observer obs, GeoLocation where, HorizonProfile? skyline,
        PlanetPhenomenon? first, PlanetPhenomenon? last, bool evening)
    {
        if (first == null || last == null || last.Time.Ut <= first.Time.Ut) return new VenusApparition(evening, null, null);
        double t0 = first.Time.Ut, t1 = last.Time.Ut;
        int days = (int)Math.Round(t1 - t0);
        int iMax = 0, iMin = 0; double dMax = double.MinValue, dMin = double.MaxValue;
        for (int d = 0; d <= days; d++)
        {
            double ut = t0 + d + (days > 0 ? (t1 - t0 - days) * d / days : 0);
            double dec = DecOfDate(obs, ut);
            if (dec > dMax) { dMax = dec; iMax = d; }
            if (dec < dMin) { dMin = dec; iMin = d; }
        }
        VenusExtreme? Refine(int d0, bool north)
        {
            VenusExtreme? best = null;
            for (int d = Math.Max(0, d0 - 1); d <= Math.Min(days, d0 + 1); d++)
            {
                double approx = t0 + d;
                AstroTime? at = null;
                try { at = AE.SearchRiseSet(Body.Venus, obs, evening ? Direction.Set : Direction.Rise, new AstroTime(approx - 0.5), 1); }
                catch (InternalError) { }
                double ut = at?.ut ?? approx;
                double dec = DecOfDate(obs, ut);
                if (best != null && (north ? dec <= best.DecDeg : dec >= best.DecDeg)) continue;
                if (Archaeo.RiseAzimuth(dec, where.LatitudeDeg, skyline, rising: !evening, moon: false) is not { } az) continue;
                best = new VenusExtreme(new SkyTime(ut), LocalJdn(new SkyTime(ut), where), dec, az, !evening);
            }
            return best;
        }
        return new VenusApparition(evening, Refine(iMax, true), Refine(iMin, false));
    }

    /// <summary>
    /// The return of each station after 5, 10, … synodic cycles (1, 2, … 8-year cycles), from the first cycle that has
    /// that station, as far as the result reaches.
    /// </summary>
    public static List<VenusReturn> Returns(VenusCycleResult r)
    {
        var list = new List<VenusReturn>();
        var cal = r.Request.Calendar;
        foreach (var kind in Order)
        {
            var st = r.Cycles.Select(c => StationOf(c, kind)).ToList();
            int i0 = st.FindIndex(s => s != null);
            if (i0 < 0) continue;
            var s0 = st[i0]!;
            var d0 = DayCount.Date(s0.LocalJdn, cal);
            for (int p = 1; i0 + 5 * p < st.Count; p++)
            {
                if (st[i0 + 5 * p] is not { } s) continue;
                // The same date 8p years on, counted in the calendar of the first date (a 29 Feb counts as 1 Mar).
                long same = DayCount.Jdn(d0.Year + 8 * p, d0.Month, d0.Day, d0.Calendar) - s0.LocalJdn;
                list.Add(new VenusReturn(kind, p, (int)(s.LocalJdn - s0.LocalJdn), (int)same));
            }
        }
        return list;
    }

    /// <summary>Range (min, max) of the day count of each station after one 8-year cycle, over every pair in the result.</summary>
    public static (int Min, int Max, int Count)? EightYearRange(VenusCycleResult r)
    {
        var v = new List<int>();
        foreach (var kind in Order)
        {
            var st = r.Cycles.Select(c => StationOf(c, kind)).ToList();
            for (int i = 0; i + 5 < st.Count; i++)
                if (st[i] is { } a && st[i + 5] is { } b) v.Add((int)(b.LocalJdn - a.LocalJdn));
        }
        return v.Count > 0 ? (v.Min(), v.Max(), v.Count) : null;
    }

    public static VenusStation? StationOf(VenusSynodicCycle c, PlanetPhase kind) => kind switch
    {
        PlanetPhase.FirstMorning => c.MorningFirst,
        PlanetPhase.LastMorning => c.MorningLast,
        PlanetPhase.FirstEvening => c.EveningFirst,
        _ => c.EveningLast,
    };

    /// <summary>The extremes of the span: greatest northern and southern, evening (setting) and morning (rising).</summary>
    public static (VenusExtreme? EveningNorth, VenusExtreme? EveningSouth, VenusExtreme? MorningNorth, VenusExtreme? MorningSouth)
        SpanExtremes(IEnumerable<VenusSynodicCycle> cycles)
    {
        var list = cycles.ToList();
        static VenusExtreme? Max(IEnumerable<VenusExtreme?> v) => v.OfType<VenusExtreme>().MaxBy(e => e.AmplitudeDeg);
        static VenusExtreme? Min(IEnumerable<VenusExtreme?> v) => v.OfType<VenusExtreme>().MinBy(e => e.AmplitudeDeg);
        return (Max(list.Select(c => c.Evening.North)), Min(list.Select(c => c.Evening.South)),
            Max(list.Select(c => c.Morning.North)), Min(list.Select(c => c.Morning.South)));
    }

    public static string KindText(PlanetPhase k) => k switch
    {
        PlanetPhase.FirstMorning => "morning first",
        PlanetPhase.LastMorning => "morning last",
        PlanetPhase.FirstEvening => "evening first",
        _ => "evening last",
    };

    // ---------------------------------------------------------------- CSV

    public static readonly IReadOnlyList<string> Columns = new[]
    {
        "cycle", "event", "local_date", "calendar", "jd_ut", "local_jdn", "maya_long_count", "tzolkin", "haab",
        "days_to_next", "textbook_days", "dt_shift_minus_d", "dt_shift_plus_d", "declination_deg", "azimuth_deg",
    };

    /// <summary>The result as CSV: four station rows per cycle (with the interval to the next station) and four extreme rows.</summary>
    public static string ToCsv(VenusCycleResult r, string siteName, long mayaCorrelation, string? appVersion = null)
    {
        var q = r.Request;
        var sb = new StringBuilder();
        sb.Append("# AstroTool Venus cycle").Append(appVersion is null ? "" : " " + appVersion).Append('\n');
        sb.Append(Inv, $"# site: {siteName}, lat {q.Where.LatitudeDeg:0.#####}, lon {q.Where.LongitudeDeg:0.#####}, height {q.Where.HeightM:0} m; skyline for azimuths: {(q.Skyline != null ? q.Skyline.Source ?? "saved" : "level 0°")}\n");
        sb.Append(Inv, $"# {r.Cycles.Count} synodic cycles from the first heliacal rising on or after 1 Jan {q.StartYear} ({q.Calendar}); rule {q.Options.Rule}{(q.Options.Rule == PlanetVisibilityRule.ArcusVisionis ? $", arcus visionis {(q.Options.ArcusVisionisDeg ?? PlanetPhenomena.PtolemyArcusVisionis(Body.Venus)):0.#}°" : "")}\n");
        sb.Append(Inv, $"# dates: local civil day, local mean time; Maya correlation {mayaCorrelation}; ΔT shifts: days the local date moves with ΔT − σ / + σ, σ = {r.DeltaTSigmaSeconds:0} s (empty: not run or lost)\n");
        sb.Append("# extremes: Venus's extreme declination within the apparition, at the moment it is on the horizon, carried to the skyline; azimuth east of north\n");
        sb.Append(string.Join(",", Columns)).Append('\n');
        string I(int? v) => v is { } x ? x.ToString(Inv) : "";
        foreach (var c in r.Cycles)
        {
            var st = new[] { c.MorningFirst, c.MorningLast, c.EveningFirst, c.EveningLast };
            var gaps = new[] { c.MorningDays, c.SuperiorGapDays, c.EveningDays, c.InferiorGapDays };
            for (int j = 0; j < 4; j++)
            {
                var s = st[j];
                sb.Append(Inv, $"{c.Index},{KindText(Order[j]).Replace(' ', '_')},");
                if (s == null) { sb.Append(",,,,,,,").Append(I(gaps[j])).Append(Inv, $",{Textbook[j].Days:0},,,,\n"); continue; }
                var d = DayCount.Date(s.LocalJdn, q.Calendar);
                var m = MayaCalendar.FromJdn(s.LocalJdn, mayaCorrelation);
                sb.Append(Inv, $"{d.Year:0000}-{d.Month:00}-{d.Day:00},{(d.Calendar == CalendarKind.Julian ? "Julian" : "Gregorian")},{s.Event.Time.JulianDay:0.0000},{s.LocalJdn},");
                sb.Append(Inv, $"{m.LongCount},{m.Tzolkin},{m.Haab},{I(gaps[j])},{Textbook[j].Days:0},{I(s.ShiftMinus)},{I(s.ShiftPlus)},,\n");
            }
            foreach (var (name, e) in new[] { ("evening_north_extreme", c.Evening.North), ("evening_south_extreme", c.Evening.South),
                ("morning_north_extreme", c.Morning.North), ("morning_south_extreme", c.Morning.South) })
            {
                if (e == null) continue;
                var d = DayCount.Date(e.LocalJdn, q.Calendar);
                sb.Append(Inv, $"{c.Index},{name},{d.Year:0000}-{d.Month:00}-{d.Day:00},{(d.Calendar == CalendarKind.Julian ? "Julian" : "Gregorian")},{e.Time.JulianDay:0.0000},{e.LocalJdn},,,,,,,,{e.DecDeg:0.000},{e.AzimuthDeg:0.000}\n");
            }
        }
        return sb.ToString();
    }
}
