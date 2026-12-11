using CosineKitty;

namespace AstroTool.Core.Sky;

/// <summary>Which section of a Goal-Year Text: the Greek-letter phenomena or the passages by Normal Stars.</summary>
public enum GoalYearSection
{
    Phenomena,
    Passages,
}

/// <summary>Which date correction a prediction applies to the copied date.</summary>
public enum GoalYearCorrection
{
    /// <summary>The correction a procedure text states for the period; none where no text gives one in days.</summary>
    Texts,
    /// <summary>Gray's computed modal correction (Gray 2009, table 6.1).</summary>
    Computed,
    /// <summary>No correction: the same day, the given number of months later.</summary>
    None,
}

/// <summary>
/// One Goal-Year period. <paramref name="Months"/> and <paramref name="ComputedDays"/>: Gray 2009, table 6.1 (the
/// period in lunar months and the theoretical modal date correction, from Roughton's computed dates).
/// <paramref name="TextDays"/>: the correction in days a procedure text states for this period (Gray 2009, table 4.2,
/// after Steele), null where the texts give none in days.
/// </summary>
public sealed record GoalYearPeriod(Body Planet, GoalYearSection Section, int Years, int Months, int ComputedDays,
    int? TextDays, string TextSource)
{
    /// <summary>The correction to apply under <paramref name="c"/>.</summary>
    public int DaysFor(GoalYearCorrection c) => c switch
    {
        GoalYearCorrection.Texts => TextDays ?? 0,
        GoalYearCorrection.Computed => ComputedDays,
        _ => 0,
    };

    public string Title => $"{Planet}, {(Section == GoalYearSection.Phenomena ? "Greek-letter phenomena" : "Normal Star passages")}, {Years} years";
}

/// <summary>
/// One line of a Goal-Year comparison: an event of the source year (goal year − period), its date carried forward
/// by the period (<see cref="Predicted"/>), and the event of the same kind computed for the goal year.
/// Either side can be missing: a source event with nothing like it in the goal year, or a goal-year event that
/// no source event predicts.
/// </summary>
/// <param name="SameNameMonths">Months from the source month to the month of the same name in the goal year: when it
/// is not <see cref="GoalYearPeriod.Months"/> the texts' prediction needs a month shift (Gray 2009, ch. 6).</param>
/// <param name="DeltaDays">Computed goal-year day minus predicted day.</param>
public sealed record GoalYearRow(GoalYearPeriod Period, string Letter, string What,
    SkyTime? SourceTime, double? SourceLonDeg, BabylonianDate? SourceDate,
    BabylonianDate? Predicted, long? SameNameMonths,
    SkyTime? TargetTime, double? TargetLonDeg, BabylonianDate? TargetDate, int? DeltaDays,
    PlanetPhenomenon? SourcePhenomenon = null, PlanetPhenomenon? TargetPhenomenon = null,
    CloseApproach? SourcePassage = null, CloseApproach? TargetPassage = null)
{
    public bool MonthShift => SameNameMonths is { } m && m != Period.Months;
}

/// <summary>
/// The Babylonian Goal-Year Texts: for a goal year Y, the planetary data of earlier years that recur in Y.
/// <para><b>Periods</b> (Steele's review of Hunger, ADART VI, 2006, pp. ix–xiii, in Aestimatio 4 (2007) 144–147; Gray
/// 2009, table 2.6): Jupiter's Greek-letter phenomena from Y − 71, its Normal Star passages from Y − 83; Venus both from
/// Y − 8; Mercury both from Y − 46; Saturn both from Y − 59; Mars's phenomena from Y − 79 and its passages from Y − 47;
/// the Moon: the sums ŠÚ+na and ME+GE₆ of the last six months of Y − 19, eclipses and the Lunar Six of the 223 months before Y (see GoalYear.Moon.cs).</para>
/// <para><b>Months and computed corrections</b>: Gray 2009 table 6.1. Mercury 569 months − 1 day; Venus 99 months − 3
/// days (passages − 1); Mars 977 + 6 (phenomena), 581 + 14 (passages); Jupiter 878 + 1 (phenomena), 1027 − 7 (passages);
/// Saturn 730 − 6 (phenomena), − 15 (passages).</para>
/// <para><b>Corrections the procedure texts state</b> (Gray 2009 table 4.2, adapted from Steele): Venus 8 years − 4 days
/// (BM 45728, BM 34560 = LBAT 1515, BM 41004 = Atypical Text E); Mercury 46 years − 1 day (BM 41004); Mars 47 years
/// + 12 days (BM 45728) or + 4 days (BM 41004); Jupiter 83 years − 7 days (BM 34560, BM 41004); Saturn 59 years
/// − 6 days (BM 41004) or − 5 days (BM 34560). Jupiter 71 and Mars 79 years: no correction in days in the texts
/// (for Jupiter 71 years BM 34560 and the ACT give −5° or −6° in longitude).</para>
/// </summary>
public static partial class GoalYear
{
    public static readonly IReadOnlyList<GoalYearPeriod> Periods = new GoalYearPeriod[]
    {
        new(Body.Jupiter, GoalYearSection.Phenomena, 71, 878, +1, null, "no correction in days in the texts (BM 34560, ACT: −5° or −6° in longitude)"),
        new(Body.Jupiter, GoalYearSection.Passages, 83, 1027, -7, -7, "−7 days (BM 34560, BM 41004)"),
        new(Body.Venus, GoalYearSection.Phenomena, 8, 99, -3, -4, "−4 days (BM 45728, BM 34560, BM 41004)"),
        new(Body.Venus, GoalYearSection.Passages, 8, 99, -1, -4, "−4 days (BM 45728, BM 34560, BM 41004)"),
        new(Body.Mercury, GoalYearSection.Phenomena, 46, 569, -1, -1, "−1 day (BM 41004)"),
        new(Body.Mercury, GoalYearSection.Passages, 46, 569, -1, -1, "−1 day (BM 41004)"),
        new(Body.Saturn, GoalYearSection.Phenomena, 59, 730, -6, -6, "−6 days (BM 41004); −5 days (BM 34560)"),
        new(Body.Saturn, GoalYearSection.Passages, 59, 730, -15, -6, "−6 days (BM 41004); −5 days (BM 34560)"),
        new(Body.Mars, GoalYearSection.Phenomena, 79, 977, +6, null, "no correction in days in the texts"),
        new(Body.Mars, GoalYearSection.Passages, 47, 581, +14, +12, "+12 days (BM 45728); +4 days (BM 41004)"),
    };

    /// <summary>Lunar sections: (what, years before the goal year).</summary>
    public static readonly IReadOnlyList<(string What, int Years)> Lunar = new[]
    {
        ("Sums ŠÚ+na and ME+GE₆, the last six months of the year", 19),
        ("Eclipses of the Sun and Moon (observed and predicted)", 18),
        ("Lunar Six", 18),
    };

    /// <summary>Sunset that begins Nisannu 1 of SE year <paramref name="se"/> at the calendar's site.</summary>
    public static SkyTime? YearStart(BabylonianCalendar cal, int se, CancellationToken ct = default) =>
        cal.MonthOf(BabylonianCalendar.NisannuLunation(se), ct)?.Sighting.SunEvent;

    /// <summary>
    /// The prediction of a source-year date: the same day <see cref="GoalYearPeriod.Months"/> months later, moved by
    /// <paramref name="correctionDays"/>; and the months to the same-named month of the goal year.
    /// </summary>
    public static (BabylonianDate? Predicted, long SameNameMonths) Predict(BabylonianCalendar cal, BabylonianDate source,
        GoalYearPeriod period, int correctionDays, CancellationToken ct = default)
    {
        long sameName = BabylonianCalendar.MonthLunation(source.Year.SeYear + period.Years, source.Month, source.Intercalary) - source.Lunation;
        var month = cal.MonthOf(source.Lunation + period.Months, ct);
        if (month == null) return (null, sameName);
        // Day starts are sunsets: whole days after day 1 land within minutes of the right sunset; take the middle of the night.
        double ut = month.Sighting.SunEvent.Ut + (source.Day - 1) + correctionDays + 0.25;
        return (cal.DateOf(new SkyTime(ut), ct), sameName);
    }

    /// <summary>
    /// Greek-letter phenomena of <paramref name="period"/>'s planet for goal year <paramref name="goalSe"/>: those of
    /// the source year with their dates carried forward, beside those computed for the goal year. The Babylonian dates
    /// are at the calendar's site (Babylon); the phenomena at <paramref name="where"/>. CPU-bound.
    /// </summary>
    public static List<GoalYearRow> Phenomena(GoalYearPeriod period, int goalSe, GeoLocation where, BabylonianCalendar cal,
        PlanetPhenomenaOptions options, GoalYearCorrection correction, CancellationToken ct = default)
    {
        options = options with { Conjunctions = false };
        int srcSe = goalSe - period.Years;
        var (s0, s1) = Span(cal, srcSe, ct);
        var (g0, g1) = Span(cal, goalSe, ct);
        var source = PlanetPhenomena.Find(period.Planet, where, new SkyTime(s0), new SkyTime(s1), options, null, ct)
            .Where(p => p.Kind != PlanetPhase.Opposition && !p.Missing).ToList();
        // Goal year with a margin, so that an event that slips over the year's end is still matched.
        var goal = PlanetPhenomena.Find(period.Planet, where, new SkyTime(g0 - 45), new SkyTime(g1 + 45), options, null, ct)
            .Where(p => p.Kind != PlanetPhase.Opposition && !p.Missing).ToList();
        int corr = period.DaysFor(correction);

        var rows = new List<GoalYearRow>();
        var used = new HashSet<PlanetPhenomenon>(ReferenceEqualityComparer.Instance);
        foreach (var p in source)
        {
            ct.ThrowIfCancellationRequested();
            var sd = cal.DateOf(p.Time, ct);
            BabylonianDate? pred = null;
            long? same = null;
            if (sd != null) { var r = Predict(cal, sd, period, corr, ct); (pred, same) = (r.Predicted, r.SameNameMonths); }
            double aim = pred?.DayStart.Ut + 0.5 ?? p.Time.Ut + period.Months * 29.530589 + corr;
            var match = goal.Where(g => g.Kind == p.Kind && !used.Contains(g) && Math.Abs(g.Time.Ut - aim) < 45)
                .OrderBy(g => Math.Abs(g.Time.Ut - aim)).FirstOrDefault();
            BabylonianDate? td = null;
            if (match != null) { used.Add(match); td = cal.DateOf(match.Time, ct); }
            rows.Add(new GoalYearRow(period, p.Letter, p.Name, p.Time, p.LongitudeDeg, sd, pred, same,
                match?.Time, match?.LongitudeDeg, td, DayDiff(td, pred), p, match));
        }
        foreach (var g in goal.Where(g => !used.Contains(g) && g.Time.Ut >= g0 && g.Time.Ut < g1))
        {
            rows.Add(new GoalYearRow(period, g.Letter, g.Name, null, null, null, null, null, g.Time, g.LongitudeDeg,
                cal.DateOf(g.Time, ct), null, null, g));
        }
        return rows.OrderBy(r => r.TargetTime?.Ut ?? (r.Predicted?.DayStart.Ut ?? r.SourceTime!.Value.Ut + period.Months * 29.530589)).ToList();
    }

    /// <summary>
    /// Passages of <paramref name="period"/>'s planet by <paramref name="stars"/> (ecliptic longitude): those of the
    /// source year carried forward, beside those of the goal year, matched by star and direction of motion.
    /// </summary>
    public static List<GoalYearRow> Passages(GoalYearPeriod period, int goalSe, GeoLocation where, BabylonianCalendar cal,
        IReadOnlyList<ApproachTarget> stars, GoalYearCorrection correction, CancellationToken ct = default)
    {
        var mover = CloseApproaches.Movers.First(m => m.Body == period.Planet);
        var options = new ApproachOptions(ApproachMode.EclipticLongitude, false, 15, -6);
        int srcSe = goalSe - period.Years;
        var (s0, s1) = Span(cal, srcSe, ct);
        var (g0, g1) = Span(cal, goalSe, ct);
        var source = CloseApproaches.Find(mover, stars, where, new SkyTime(s0), new SkyTime(s1), options, null, ct);
        var goal = CloseApproaches.Find(mover, stars, where, new SkyTime(g0 - 45), new SkyTime(g1 + 45), options, null, ct);
        int corr = period.DaysFor(correction);

        var rows = new List<GoalYearRow>();
        var used = new HashSet<CloseApproach>(ReferenceEqualityComparer.Instance);
        foreach (var p in source)
        {
            ct.ThrowIfCancellationRequested();
            var sd = cal.DateOf(p.Time, ct);
            BabylonianDate? pred = null;
            long? same = null;
            if (sd != null) { var r = Predict(cal, sd, period, corr, ct); (pred, same) = (r.Predicted, r.SameNameMonths); }
            double aim = pred?.DayStart.Ut + 0.5 ?? p.Time.Ut + period.Months * 29.530589 + corr;
            var match = goal.Where(g => g.Target.Id == p.Target.Id && g.Eastward == p.Eastward && !used.Contains(g) && Math.Abs(g.Time.Ut - aim) < 60)
                .OrderBy(g => Math.Abs(g.Time.Ut - aim)).FirstOrDefault();
            BabylonianDate? td = null;
            if (match != null) { used.Add(match); td = cal.DateOf(match.Time, ct); }
            rows.Add(new GoalYearRow(period, p.Eastward ? "→" : "←", PassageText(p), p.Time, p.MoverLonDeg, sd, pred, same,
                match?.Time, match?.MoverLonDeg, td, DayDiff(td, pred), SourcePassage: p, TargetPassage: match));
        }
        foreach (var g in goal.Where(g => !used.Contains(g) && g.Time.Ut >= g0 && g.Time.Ut < g1))
        {
            rows.Add(new GoalYearRow(period, g.Eastward ? "→" : "←", PassageText(g), null, null, null, null, null, g.Time,
                g.MoverLonDeg, cal.DateOf(g.Time, ct), null, TargetPassage: g));
        }
        return rows.OrderBy(r => r.TargetTime?.Ut ?? (r.Predicted?.DayStart.Ut ?? r.SourceTime!.Value.Ut + period.Months * 29.530589)).ToList();
    }

    private static string PassageText(CloseApproach e) =>
        $"{e.Target.Name} {(e.DLatDeg >= 0 ? "above" : "below")} {Math.Abs(e.DLatDeg).ToString("F1", System.Globalization.CultureInfo.InvariantCulture)}°{(e.Eastward ? "" : " (retrograde)")}";

    private static int? DayDiff(BabylonianDate? computed, BabylonianDate? predicted) =>
        computed == null || predicted == null ? null : (int)Math.Round(computed.DayStart.Ut - predicted.DayStart.Ut);

    /// <summary>UT of the sunsets that begin Nisannu 1 of SE <paramref name="se"/> and of the next year (estimated if missing).</summary>
    private static (double From, double To) Span(BabylonianCalendar cal, int se, CancellationToken ct)
    {
        double a = YearStart(cal, se, ct)?.Ut ?? (se - 311 - 2000) * 365.25 + 100;
        double b = YearStart(cal, se + 1, ct)?.Ut ?? a + 365;
        return (a, b);
    }
}
