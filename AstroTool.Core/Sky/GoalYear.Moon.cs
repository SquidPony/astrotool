using System.Globalization;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>One Lunar Six interval of a month: UŠ (time degrees, 1 UŠ = 4 minutes) and the day of the Babylonian month.</summary>
/// <param name="Time">The sunrise or sunset it was measured at (computed values only).</param>
public sealed record GoalYearSixValue(double Us, int? Day, SkyTime? Time = null);

/// <summary>
/// The Lunar Six of one month as a Goal-Year text lists them: NAN on day 1 (with the length of the month before: day 1 =
/// "30" after a 29-day month, "1" after a 30-day one), ŠÚ, na, ME, GE₆ around full moon, KUR at the end.
/// Values are positive UŠ as the texts write them. Either computed (<see cref="GoalYear.ComputeMonth"/>) or read from a text.
/// </summary>
public sealed record GoalYearMonthSix(long Lunation, int? PreviousMonthDays,
    GoalYearSixValue? Nan, GoalYearSixValue? Su, GoalYearSixValue? Na, GoalYearSixValue? Me, GoalYearSixValue? Ge6,
    GoalYearSixValue? Kur, SkyTime? MonthStart = null)
{
    /// <summary>ŠÚ + na: the daily retardation of the setting full moon.</summary>
    public double? SuNa => Su != null && Na != null ? Su.Us + Na.Us : null;
    /// <summary>ME + GE₆: the daily retardation of the rising full moon.</summary>
    public double? MeGe6 => Me != null && Ge6 != null ? Me.Us + Ge6.Us : null;
    /// <summary>"XII₂ SE 175".</summary>
    public string Label => GoalYear.MonthLabel(Lunation);

    public GoalYearSixValue? Get(string name) => name switch
    {
        "NAN" => Nan, "ŠÚ" => Su, "na" => Na, "ME" => Me, "GE₆" => Ge6, "KUR" => Kur, _ => null,
    };
}

/// <summary>A Lunar Six value predicted by the Goal-Year method. <paramref name="Corrected"/>: the corrected rule applied.</summary>
public sealed record GoalYearSixPrediction(string Name, double Us, int? Day, bool Corrected, string Rule);

/// <summary>
/// The Goal-Year prediction of one month. <see cref="NanAddition"/>: NAN came out under 10 UŠ, so the crescent is put a
/// day later (TU 11 obv. 37; BM 42282+42294 section 3). <see cref="PreviousMonthDays"/>: the length of the month before
/// that follows (29 or 30; anything else is shown as it comes out).
/// </summary>
public sealed record GoalYearSixForecast(IReadOnlyList<GoalYearSixPrediction> Values, bool? NanAddition, int? PreviousMonthDays)
{
    public GoalYearSixPrediction? Get(string name) => Values.FirstOrDefault(v => v.Name == name);
}

/// <summary>
/// One month of the goal year: its source month 223 lunations (one Saros, "18 years") before, the month 6 lunations
/// before that (whose sums enter NAN and KUR), the prediction, and the values computed for the goal-year month.
/// </summary>
public sealed record GoalYearMoonRow(long Lunation, GoalYearMonthSix? Source, GoalYearMonthSix? Back6,
    GoalYearSixForecast? Forecast, GoalYearMonthSix? Computed)
{
    public string Label => GoalYear.MonthLabel(Lunation);
    /// <summary>The source month lies before the Nisannu of goal year − 18 (the texts list it all the same: LBAT 1285 begins with XII₂ of Y − 19).</summary>
    public bool SourceBeforeYear(int goalSe) => Lunation - 223 < BabylonianCalendar.NisannuLunation(goalSe - 18);
}

/// <summary>
/// An eclipse possibility of the source span (the 223 months before the goal year's) and its recurrence one Saros
/// later. <see cref="InScheme"/>: the full (new) moon nearest the node in its eclipse season, the one a Saros scheme of
/// 5- and 6-month intervals would list; other syzygies appear only when an eclipse actually happened at them.
/// <see cref="PredictedTime"/>: the source eclipse's onset + 6585⅓ days (the simple Saros shift).
/// </summary>
public sealed record GoalYearEclipseRow(bool Solar, long SourceLunation, SkyTime SourceSyzygy, double SourceLatDeg,
    HistoricalEclipse? Source, BabylonianDate? SourceDate, int? MonthsAfterPrevious,
    SkyTime? PredictedTime, BabylonianDate? PredictedDate,
    SkyTime? TargetSyzygy, double? TargetLatDeg, HistoricalEclipse? Target, BabylonianDate? TargetDate, bool InScheme)
{
    /// <summary>Computed onset − predicted onset, hours.</summary>
    public double? DeltaHours => PredictedTime is { } p && Target != null ? (GoalYear.Onset(Target).Ut - p.Ut) * 24 : null;
}

/// <summary>The Moon sections of a Goal-Year text for goal year <see cref="GoalSe"/>, with the goal year computed beside them.</summary>
/// <param name="Sums">The six months before the first source month: their ŠÚ+na and ME+GE₆ (section 8 of the texts).</param>
public sealed record GoalYearMoonResult(int GoalSe, IReadOnlyList<GoalYearMonthSix> Sums, IReadOnlyList<GoalYearMoonRow> Rows,
    IReadOnlyList<GoalYearEclipseRow> Eclipses);

/// <summary>Predicted against computed for one of the Lunar Six over a goal year: Δ = computed − predicted.</summary>
public sealed record GoalYearSixStat(string Name, int Count, double MeanUs, double RmsUs, double MaxAbsUs, int SameDay, int DayCount);

/// <summary>
/// The Moon in the Goal-Year Texts (Hunger, ADART VI, 2006, pp. ix–xiii, as summarised by Steele 2007; Brack-Bernsen
/// 1999, Brack-Bernsen and Hunger 2002 and 2008, Brack-Bernsen "Prediction of Days and Pattern of the Babylonian Lunar
/// Six", AfO 52).
/// <para><b>What the texts copy.</b> For goal year Y: the Lunar Six of the 12 or 13 months that lie 223 months before
/// Y's months (Brack-Bernsen 1999 on LBAT 1285: for SE 194, whose months are I–XII and XII₂, the months XII₂ of SE 175
/// and I–XII of SE 176, so not exactly Nisannu to Addaru of Y − 18); the eclipses (observed or predicted) of the same
/// span; and the sums ŠÚ+na and ME+GE₆ of the six months before it, "the last six months of Y − 19" (LBAT 1285: months
/// VII–XII of SE 175). Each sum is one number per
/// month.</para>
/// <para><b>The Goal-Year rules</b> (Brack-Bernsen and Hunger 2002, eqs. V.1–V.6; 2008, eqs. 1–6, 1c–5c, 7–10; texts
/// TU 11 and BM 42282+42294). Month i from month i − 223 and the sums of i − 229:
/// NAN = NAN₋₂₂₃ − ⅓(ŠÚ+na)₋₂₂₉, and if that is under 10 UŠ, NAN₋₂₂₃ + ⅔(ŠÚ+na)₋₂₂₉ (the crescent a day later);
/// ŠÚ = ŠÚ₋₂₂₃ + ⅓(ŠÚ+na)₋₂₂₃, na = na₋₂₂₃ − ⅓(ŠÚ+na)₋₂₂₃, and when ⅓(ŠÚ+na) exceeds na:
/// ŠÚ = ⅓(ŠÚ+na) − na, na = (ŠÚ+na) − ŠÚ (BM 42282+ rev. 14′–16′), both a day later; equal: "no ŠÚ or na" (rev. 17′–18′);
/// ME and GE₆ the same with ME+GE₆ (rev. 19′–26′); KUR = KUR₋₂₂₃ + ⅓(ME+GE₆)₋₂₂₉ (reconstructed, eq. 6), corrected to
/// KUR₋₂₂₃ − ⅔(ME+GE₆)₋₂₂₉ a day later when the old moon would still be seen the next morning (Brack-Bernsen AfO 52,
/// eq. 6C; she gives no threshold: 10 UŠ, as for NAN, is this app's assumption).</para>
/// <para><b>Days</b> (Brack-Bernsen, AfO 52): with the normal rule an event keeps its day number of a Saros before;
/// a corrected rule puts it a day later; when NAN needs the addition the month begins a day later, so every other day
/// number of that month is one less. The length of the month before follows from the two months' NAN rules.</para>
/// <para><b>Eclipses</b>: the eclipses of the source span at the site (<see cref="HistoricalEclipses"/>), magnitude in
/// fingers (12 fingers = totality, Huber and De Meis 2004), with the Saros prediction: the same syzygy 223 lunations
/// later, onset 6585⅓ days later. The Babylonians' own Saros scheme of eclipse possibilities and their refinements of the
/// time (Steele 2000; Brack-Bernsen and Steele 2005) are not reconstructed: possibilities here are the syzygies nearest
/// the node in each season.</para>
/// </summary>
public static partial class GoalYear
{
    /// <summary>The 223 synodic months of the Saros ("18 years").</summary>
    public const int SarosMonths = 223;
    /// <summary>NAN under this many UŠ: the crescent is not yet seen (TU 11 obv. 37).</summary>
    public const double NanLimitUs = 10;
    /// <summary>KUR the next morning still this many UŠ: the old moon is still seen (assumed, by analogy with NAN).</summary>
    public const double KurLimitUs = 10;
    /// <summary>6585⅓ days: the Saros as the time shift of the texts (223 months; "the time ... shifted by 1/3 day").</summary>
    public const double SarosDays = 6585 + 1.0 / 3;

    public static readonly string[] SixNames = { "NAN", "ŠÚ", "na", "ME", "GE₆", "KUR" };

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>"XII₂ SE 175".</summary>
    public static string MonthLabel(long lunation)
    {
        var (y, m, ic) = BabylonianCalendar.Label(lunation);
        return $"{BabylonianCalendar.Numeral(m, ic)} {BabylonianCalendar.YearShort(y)}";
    }

    /// <summary>True: NAN of the month needs the addition (under 10 UŠ); null when the data are missing.</summary>
    public static bool? NanAddition(GoalYearMonthSix? source, GoalYearMonthSix? back6) =>
        source?.Nan is { } nan && back6?.SuNa is { } s6 ? nan.Us - s6 / 3 < NanLimitUs : null;

    /// <summary>
    /// The Goal-Year prediction of a month from its source month (223 before), the month 6 before that, and, for the
    /// length of the month before, the source month's predecessor and its own month 6 before. Pure arithmetic: works on
    /// computed values or on values read from a text.
    /// </summary>
    public static GoalYearSixForecast PredictMonth(GoalYearMonthSix source, GoalYearMonthSix? back6,
        GoalYearMonthSix? sourcePrevious = null, GoalYearMonthSix? back6Previous = null)
    {
        var list = new List<GoalYearSixPrediction>();
        bool? addition = NanAddition(source, back6);
        int cn = addition == true ? 1 : 0;
        int? Day(GoalYearSixValue v, int c) => v.Day is { } d ? d + c - cn : null;

        if (source.Nan is { } nan && back6?.SuNa is { } s6)
        {
            double pre = nan.Us - s6 / 3;
            list.Add(addition == true
                ? new GoalYearSixPrediction("NAN", nan.Us + 2 * s6 / 3, 1, true, "under 10 UŠ: a day later, NAN + ⅔(ŠÚ+na) of 6 months before")
                : new GoalYearSixPrediction("NAN", pre, 1, false, "NAN − ⅓(ŠÚ+na) of 6 months before"));
        }
        Pair(source.Su, source.Na, "ŠÚ", "na");
        Pair(source.Me, source.Ge6, "ME", "GE₆");
        if (source.Kur is { } kur && back6?.MeGe6 is { } r6)
        {
            double k = kur.Us + r6 / 3;
            list.Add(k - r6 >= KurLimitUs
                ? new GoalYearSixPrediction("KUR", k - r6, Day(kur, 1), true, "still seen next morning: a day later, KUR − ⅔(ME+GE₆) of 6 months before")
                : new GoalYearSixPrediction("KUR", k, Day(kur, 0), false, "KUR + ⅓(ME+GE₆) of 6 months before"));
        }

        int? prevDays = null;
        if (source.PreviousMonthDays is { } pl && addition is { } a && NanAddition(sourcePrevious, back6Previous) is { } ap)
            prevDays = pl + (a ? 1 : 0) - (ap ? 1 : 0);
        list.Sort((x, y) => Array.IndexOf(SixNames, x.Name).CompareTo(Array.IndexOf(SixNames, y.Name)));
        return new GoalYearSixForecast(list, addition, prevDays);

        // ŠÚ/na (morning) or ME/GE₆ (evening): the first grows by a third of the sum, the second shrinks by it; when the
        // third exceeds the second, the pair moves a day on (BM 42282+42294 rev. 14′–16′, 22′–24′).
        void Pair(GoalYearSixValue? before, GoalYearSixValue? after, string nb, string na)
        {
            if (before == null || after == null) return;
            double s = before.Us + after.Us, third = s / 3;
            if (Math.Abs(after.Us - third) < 1e-9)
            {
                list.Add(new GoalYearSixPrediction(nb, 0, Day(before, 0), false, $"⅓({nb}+{na}) equals {na}: \"no {nb} or {na}\""));
                list.Add(new GoalYearSixPrediction(na, 0, Day(after, 0), false, $"⅓({nb}+{na}) equals {na}: \"no {nb} or {na}\""));
            }
            else if (after.Us > third)
            {
                list.Add(new GoalYearSixPrediction(nb, before.Us + third, Day(before, 0), false, $"{nb} + ⅓({nb}+{na})"));
                list.Add(new GoalYearSixPrediction(na, after.Us - third, Day(after, 0), false, $"{na} − ⅓({nb}+{na})"));
            }
            else
            {
                double b = third - after.Us;
                list.Add(new GoalYearSixPrediction(nb, b, Day(before, 1), true, $"⅓({nb}+{na}) exceeds {na}: a day later, ⅓({nb}+{na}) − {na}"));
                list.Add(new GoalYearSixPrediction(na, s - b, Day(after, 1), true, $"a day later, ({nb}+{na}) − {nb}"));
            }
        }
    }

    /// <summary>
    /// The Lunar Six of lunation <paramref name="k"/> at <paramref name="where"/> (<see cref="LunarCrescent.LunarSix"/>,
    /// the calendar's crescent rule, no ΔT variants), with day numbers counted from the calendar's day 1 of that month.
    /// Where the calendar's day 1 is not the rule's first evening (the 29-or-30-day rule moved it), NAN is the lag on the
    /// calendar's evening. Null when the calendar has no month there.
    /// </summary>
    public static GoalYearMonthSix? ComputeMonth(long k, GeoLocation where, BabylonianCalendar cal, LunarSixOptions? options = null,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var ms = cal.MonthOf(k, ct);
        if (ms == null) return null;
        double start = ms.Sighting.SunEvent.Ut;
        int? prev = cal.MonthOf(k - 1, ct) is { } p ? (int)Math.Round(start - p.Sighting.SunEvent.Ut) : null;
        var crescent = new CrescentOptions { Physical = cal.Criterion == CrescentCriterion.Schaefer, DeltaTVariants = false };
        var six = LunarCrescent.LunarSix(where, new SkyTime(start + 14), cal.Criterion, options, crescent).Nominal;

        GoalYearSixValue? V(LunarSixValue? v) => v == null || !double.IsFinite(v.Us) ? null
            : new GoalYearSixValue(v.Us, 1 + (int)Math.Floor(v.SunEvent.Ut - start + 0.02), v.SunEvent);
        var nan = V(six.NewCrescent);
        // No moonset found on the calendar's evening (only at extreme latitudes): NAN is missing, not NaN.
        if (nan?.Day != 1)
            nan = double.IsFinite(ms.Sighting.LagMinutes) ? new GoalYearSixValue(ms.Sighting.LagMinutes / 4, 1, ms.Sighting.SunEvent) : null;
        return new GoalYearMonthSix(k, prev, nan, V(six.Su), V(six.Na), V(six.Me), V(six.Ge6), V(six.Kur), new SkyTime(start));
    }

    /// <summary>
    /// The Moon sections for goal year <paramref name="goalSe"/>: the Lunar Six of the 223-months-earlier months with
    /// their Goal-Year predictions beside the values computed for the goal year, the six sums before them, and the
    /// eclipses. CPU-bound (about 35 months of Lunar Six and two years of eclipses: a few seconds on a PC).
    /// </summary>
    public static GoalYearMoonResult Moon(int goalSe, GeoLocation where, BabylonianCalendar cal, LunarSixOptions? options = null,
        Action<double>? progress = null, CancellationToken ct = default)
    {
        long n0 = BabylonianCalendar.NisannuLunation(goalSe), n1 = BabylonianCalendar.NisannuLunation(goalSe + 1);
        // Source side: from 230 before the first goal month (the month 6 before the source of its predecessor) to 223 before the last.
        long a = n0 - SarosMonths - 7, b = n1 - 1 - SarosMonths;
        int total = (int)(b - a + 1 + n1 - n0), done = 0;
        var months = new Dictionary<long, GoalYearMonthSix?>();
        void Get(long k)
        {
            months[k] = ComputeMonth(k, where, cal, options, ct);
            progress?.Invoke(0.85 * ++done / total);
        }
        for (long k = a; k <= b; k++) Get(k);
        for (long k = n0; k < n1; k++) Get(k);

        var rows = new List<GoalYearMoonRow>();
        for (long k = n0; k < n1; k++)
        {
            var src = months[k - SarosMonths];
            var back = months[k - SarosMonths - 6];
            var fc = src == null ? null : PredictMonth(src, back, months[k - SarosMonths - 1], months[k - SarosMonths - 7]);
            rows.Add(new GoalYearMoonRow(k, src, back, fc, months[k]));
        }
        var sums = Enumerable.Range(0, 6).Select(i => months[n0 - SarosMonths - 6 + i]).Where(m => m != null).Select(m => m!).ToList();

        var eclipses = Eclipses(goalSe, where, cal, ct);
        progress?.Invoke(1);
        return new GoalYearMoonResult(goalSe, sums, rows, eclipses);
    }

    /// <summary>Δ = computed − predicted for each of the Lunar Six over the rows (values in UŠ; days where both have one).</summary>
    public static List<GoalYearSixStat> Stats(IEnumerable<GoalYearMoonRow> rows)
    {
        var list = new List<GoalYearSixStat>();
        var rs = rows.ToList();
        foreach (var name in SixNames)
        {
            var d = new List<double>();
            int same = 0, days = 0;
            foreach (var r in rs)
            {
                if (r.Forecast?.Get(name) is not { } p || r.Computed?.Get(name) is not { } c) continue;
                d.Add(c.Us - p.Us);
                if (p.Day is { } pd && c.Day is { } cd) { days++; if (pd == cd) same++; }
            }
            if (d.Count == 0) continue;
            list.Add(new GoalYearSixStat(name, d.Count, d.Average(), Math.Sqrt(d.Average(x => x * x)), d.Max(Math.Abs), same, days));
        }
        return list;
    }

    // ---------------------------------------------------------------- eclipses

    /// <summary>The onset the Babylonian reports time: first umbral contact of a lunar eclipse (maximum if penumbral), first contact of a solar one at the site.</summary>
    public static SkyTime Onset(HistoricalEclipse e) => e switch
    {
        HistoricalLunarEclipse l => l.Nominal.Moments[Math.Max(0, IndexOf(l, l.Kind == EclipseKind.Penumbral ? "Max" : "U1"))].Ut,
        HistoricalSolarEclipse s => s.Nominal.Begin?.Ut ?? s.Nominal.Max?.Ut ?? s.Greatest,
        _ => e.Greatest,
    };

    private static int IndexOf(HistoricalLunarEclipse l, string code)
    {
        for (int i = 0; i < l.Contacts.Count; i++) if (l.Contacts[i].Code == code) return i;
        return -1;
    }

    /// <summary>Magnitude in fingers, 12 = the whole diameter (lunar: umbral; solar: the largest phase seen at the site, else at greatest eclipse there).</summary>
    public static double Fingers(HistoricalEclipse e) => e switch
    {
        HistoricalLunarEclipse l => Math.Max(0, l.UmbralMagnitude) * 12,
        HistoricalSolarEclipse s => (s.Nominal.SeenMagnitude > 0 ? s.Nominal.SeenMagnitude : s.Nominal.Magnitude) * 12,
        _ => 0,
    };

    /// <summary>Seen at the site at the nominal ΔT (lunar: some of the umbral phase, or the penumbral maximum, above the horizon).</summary>
    public static bool Seen(HistoricalEclipse e) => e switch
    {
        HistoricalLunarEclipse l => l.MainUp(l.Nominal).Any(u => u),
        HistoricalSolarEclipse s => s.Nominal.Seen != SiteSolarType.None,
        _ => false,
    };

    /// <summary>"25 UŠ after sunset", "40 UŠ before sunrise", "by day, 12 UŠ after sunrise": the way the texts time eclipses.</summary>
    public static string HorizonTime(SkyTime t, GeoLocation where)
    {
        var obs = where.ToObserver();
        var from = new AstroTime(t.Ut - 1.05);
        double? lastSet = Last(Direction.Set), lastRise = Last(Direction.Rise);
        var nextRise = AE.SearchRiseSet(Body.Sun, obs, Direction.Rise, new AstroTime(t.Ut), 1.05);
        var nextSet = AE.SearchRiseSet(Body.Sun, obs, Direction.Set, new AstroTime(t.Ut), 1.05);
        if (lastSet == null || lastRise == null || nextRise == null || nextSet == null) return "";
        static string Us(double days) => (days * 360).ToString("F0", Inv) + " UŠ";
        if (lastSet > lastRise) // night
            return t.Ut - lastSet.Value <= nextRise.ut - t.Ut ? $"{Us(t.Ut - lastSet.Value)} after sunset" : $"{Us(nextRise.ut - t.Ut)} before sunrise";
        return t.Ut - lastRise.Value <= nextSet.ut - t.Ut ? $"by day, {Us(t.Ut - lastRise.Value)} after sunrise" : $"by day, {Us(nextSet.ut - t.Ut)} before sunset";

        double? Last(Direction dir)
        {
            double? last = null;
            var s = AE.SearchRiseSet(Body.Sun, obs, dir, from, 1.05);
            while (s != null && s.ut <= t.Ut) { last = s.ut; s = AE.SearchRiseSet(Body.Sun, obs, dir, s.AddDays(0.5), 1.05); }
            return last;
        }
    }

    /// <summary>The Sun is down at <paramref name="t"/> at the site (centre below −0.833°, airless).</summary>
    public static bool Night(SkyTime t, GeoLocation where)
    {
        var obs = where.ToObserver();
        var time = new AstroTime(t.Ut);
        var eq = AE.Equator(Body.Sun, time, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        return AE.Horizon(time, obs, eq.ra, eq.dec, Refraction.None).altitude < HistoricalEclipses.HorizonAltDeg;
    }

    /// <summary>Eclipse rows for the source span (the 223 months before the goal year's months) and their Saros recurrences.</summary>
    public static List<GoalYearEclipseRow> Eclipses(int goalSe, GeoLocation where, BabylonianCalendar cal, CancellationToken ct = default)
    {
        long n0 = BabylonianCalendar.NisannuLunation(goalSe), n1 = BabylonianCalendar.NisannuLunation(goalSe + 1);
        double Start(long k) => cal.MonthOf(k, ct)?.Sighting.SunEvent.Ut ?? MeanSyzygy(k, 0) + 1.5;
        double s0 = Start(n0 - SarosMonths), s1 = Start(n1 - SarosMonths), g0 = Start(n0), g1 = Start(n1);
        var srcEcl = HistoricalEclipses.Find(where, new SkyTime(s0 - 1), new SkyTime(s1 + 1), true, true, null, ct);
        var tgtEcl = HistoricalEclipses.Find(where, new SkyTime(g0 - 3), new SkyTime(g1 + 3), true, true, null, ct);
        var rows = new List<GoalYearEclipseRow>();
        var usedTargets = new HashSet<HistoricalEclipse>(ReferenceEqualityComparer.Instance);
        foreach (bool solar in new[] { false, true })
        {
            // Syzygies from 8 before the span to 8 after, for the nearest-the-node test at the ends.
            double phase = solar ? 0 : 180;
            var syz = new List<(SkyTime T, double Lat)>();
            var t = AE.SearchMoonPhase(phase, new AstroTime(s0 - 8 * 29.53), 40);
            while (t != null && t.ut < s1 + 8 * 29.53)
            {
                ct.ThrowIfCancellationRequested();
                syz.Add((SkyTime.FromAstro(t), AE.EclipticGeoMoon(t).lat));
                t = AE.SearchMoonPhase(phase, t.AddDays(25), 40);
            }
            int? lastScheme = null;
            for (int i = 1; i < syz.Count - 1; i++)
            {
                var (st, lat) = syz[i];
                bool scheme = Math.Abs(lat) <= Math.Abs(syz[i - 1].Lat) && Math.Abs(lat) < Math.Abs(syz[i + 1].Lat);
                int? after = scheme && lastScheme is { } ls ? i - ls : null;
                if (scheme) lastScheme = i;
                if (st.Ut < s0 || st.Ut >= s1) continue;
                var src = srcEcl.FirstOrDefault(e => e.IsSolar == solar && Math.Abs(e.Greatest.Ut - st.Ut) < 0.6);
                if (!scheme && src == null) continue;
                long kSrc = BabylonianCalendar.LunationOf(solar ? st.Ut : st.Ut - 14.77);

                var tt = AE.SearchMoonPhase(phase, new AstroTime(st.Ut + SarosDays - 3), 6);
                SkyTime? tSyz = tt == null ? null : SkyTime.FromAstro(tt);
                double? tLat = tt == null ? null : AE.EclipticGeoMoon(tt).lat;
                var tgt = tSyz is { } ts ? tgtEcl.FirstOrDefault(e => e.IsSolar == solar && Math.Abs(e.Greatest.Ut - ts.Ut) < 0.6) : null;
                if (tgt != null) usedTargets.Add(tgt);
                SkyTime? pred = src == null ? null : new SkyTime(Onset(src).Ut + SarosDays);
                rows.Add(new GoalYearEclipseRow(solar, kSrc, st, lat, src, src == null ? cal.DateOf(st, ct) : DateOfEclipse(src, where, cal, ct), after,
                    pred, pred is { } pt ? cal.DateOf(solar ? pt : FirstDark(pt, where), ct) : null, tSyz, tLat, tgt,
                    tgt != null ? DateOfEclipse(tgt, where, cal, ct) : null, scheme));
            }
        }
        // Goal-year eclipses that no source syzygy leads to (a Saros series beginning).
        foreach (var e in tgtEcl.Where(e => !usedTargets.Contains(e) && e.Greatest.Ut >= g0 && e.Greatest.Ut < g1))
        {
            rows.Add(new GoalYearEclipseRow(e.IsSolar, BabylonianCalendar.LunationOf(e.IsSolar ? e.Greatest.Ut : e.Greatest.Ut - 14.77) - SarosMonths,
                e.Greatest, 0, null, null, null, null, null, e.Greatest, AE.EclipticGeoMoon(e.Greatest.Astro).lat, e, DateOfEclipse(e, where, cal, ct), false));
        }
        rows.Sort((x, y) => (x.TargetSyzygy?.Ut ?? x.SourceSyzygy.Ut + SarosDays).CompareTo(y.TargetSyzygy?.Ut ?? y.SourceSyzygy.Ut + SarosDays));
        return rows;
    }

    /// <summary>
    /// The Babylonian day of an eclipse: a solar eclipse by its onset; a lunar eclipse by the night it is seen in, i.e. its
    /// onset or, if that falls by day (the Moon rises eclipsed), the sunset after it (LBAT 1285 dates the eclipse of
    /// SE 176 VI, which began before sunset, "night 14").
    /// </summary>
    public static BabylonianDate? DateOfEclipse(HistoricalEclipse e, GeoLocation where, BabylonianCalendar cal, CancellationToken ct = default) =>
        cal.DateOf(e.IsSolar ? Onset(e) : FirstDark(Onset(e), where), ct);

    /// <summary><paramref name="t"/> if the Sun is down then, else just after the next sunset.</summary>
    private static SkyTime FirstDark(SkyTime t, GeoLocation where)
    {
        if (Night(t, where)) return t;
        var set = AE.SearchRiseSet(Body.Sun, where.ToObserver(), Direction.Set, new AstroTime(t.Ut), 1.05);
        return set == null ? t : new SkyTime(set.ut + 0.01);
    }

    private static double MeanSyzygy(long k, double phase) => (k + phase / 360) * 29.530588861 + 2451550.09766 - 2451545.0;

    /// <summary>"total (19.3 fingers)", "7.4 fingers", "penumbral only", "not seen here".</summary>
    public static string EclipseText(HistoricalEclipse e)
    {
        double f = Fingers(e);
        string mag = e switch
        {
            HistoricalLunarEclipse { Kind: EclipseKind.Penumbral } l => $"penumbral only ({l.PenumbralMagnitude.ToString("F2", Inv)} of the penumbra)",
            HistoricalLunarEclipse { Kind: EclipseKind.Total } => $"total ({f.ToString("F1", Inv)} fingers)",
            HistoricalSolarEclipse { Nominal.Seen: SiteSolarType.Total } => "total here",
            HistoricalSolarEclipse { Nominal.Seen: SiteSolarType.Annular } => "annular here",
            HistoricalSolarEclipse { Nominal.Type: SiteSolarType.None } => "no eclipse here (seen elsewhere)",
            HistoricalSolarEclipse { Nominal.Seen: SiteSolarType.None } => $"{f.ToString("F1", Inv)} fingers with the Sun below the horizon",
            _ => $"{f.ToString("F1", Inv)} fingers",
        };
        if (e is HistoricalSolarEclipse { Nominal.Seen: SiteSolarType.None }) return mag;
        return Seen(e) ? mag : $"{mag}; not seen here";
    }
}
