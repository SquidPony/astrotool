using CosineKitty;
using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Tests;

/// <summary>Goal year SE 194 (LBAT 1285) at Babylon, computed once for the class (a few seconds).</summary>
public sealed class GoalYear194
{
    public readonly BabylonianCalendar Cal = new();
    public readonly GoalYearMoonResult Moon;
    public GoalYear194() => Moon = GoalYear.Moon(194, BabylonianCalendar.Babylon, Cal);
}

/// <summary>
/// Goal-Year texts: planetary periods against Gray 2009, the Moon sections and the Goal-Year rules, comparing a text's
/// values. Sources and harness numbers: DECISIONS.md "Goal-Year Moon sections (Opus round 10)", "Babylonian zodiac,
/// Goal-Year texts (Opus round 9)" and "Babylonian Saros scheme; compare a text's values (Opus round 11)". LBAT 1285 as
/// transcribed by Brack-Bernsen 1999 table 1 is Fixtures/babylonian/lbat1285.txt.
/// </summary>
public class GoalYearTests : IClassFixture<GoalYear194>
{
    private readonly ITestOutputHelper _out;
    private readonly GoalYear194 _g;
    public GoalYearTests(ITestOutputHelper o, GoalYear194 g) { _out = o; _g = g; }

    private static readonly GeoLocation Babylon = BabylonianCalendar.Babylon;
    private const double Lon = 44.42;
    private static readonly PlanetPhenomenaOptions Arcus = new() { Rule = PlanetVisibilityRule.ArcusVisionis };

    private static CalendarDate LocalJulian(SkyTime t) => AstroCalendar.FromUtDays(t.Ut + Lon / 360, CalendarKind.Julian);

    // ---------------------------------------------------------------- the Goal-Year rules on numbers

    private static GoalYearSixValue V(double us, int? day = null) => new(us, day);

    [Fact]
    public void PredictMonth_su_and_na()
    {
        // ŠÚ 4, na 3: ⅓ of 7 = 2;20 < na → ŠÚ 6;20, na 0;40, same days.
        var src = new GoalYearMonthSix(0, null, null, V(4, 13), V(3, 14), null, null, null);
        var f = GoalYear.PredictMonth(src, null);
        Assert.Equal(6 + 20 / 60.0, f.Get("ŠÚ")!.Us, 1e-9);
        Assert.Equal(40 / 60.0, f.Get("na")!.Us, 1e-9);
        Assert.Equal((13, 14), (f.Get("ŠÚ")!.Day, f.Get("na")!.Day));
        Assert.False(f.Get("ŠÚ")!.Corrected);

        // ŠÚ 5, na 2 (sum still 7): the third (2;20) exceeds na → ŠÚ = 2;20 − 2 = 0;20, na = 7 − 0;20 = 6;40, both a day
        // later. (The TESTS-DEFERRED line said 8;40: an arithmetic slip, see DECISIONS "Tier 1 tests, Babylonian group".)
        f = GoalYear.PredictMonth(src with { Su = V(5, 13), Na = V(2, 14) }, null);
        Assert.Equal(20 / 60.0, f.Get("ŠÚ")!.Us, 1e-9);
        Assert.Equal(6 + 40 / 60.0, f.Get("na")!.Us, 1e-9);
        Assert.Equal((14, 15), (f.Get("ŠÚ")!.Day, f.Get("na")!.Day));
        Assert.True(f.Get("ŠÚ")!.Corrected);
        Assert.True(f.Get("na")!.Corrected);

        // na equal to the third (ŠÚ 4, na 2: sum 6, third 2) → both 0, "no ŠÚ or na".
        f = GoalYear.PredictMonth(new GoalYearMonthSix(0, null, null, V(4, 13), V(2, 14), null, null, null), null);
        Assert.Equal(0, f.Get("ŠÚ")!.Us);
        Assert.Equal(0, f.Get("na")!.Us);
        Assert.Contains("no ŠÚ or na", f.Get("na")!.Rule);
    }

    [Fact]
    public void PredictMonth_nan_kur_and_the_month_before()
    {
        var back6 = new GoalYearMonthSix(-6, null, null, V(5), V(4), V(6), V(6), null); // ŠÚ+na 9, ME+GE₆ 12
        // NAN 12 − 9/3 = 9 < 10 → NAN 12 + 6 = 18, a day later: every other day one less.
        var src = new GoalYearMonthSix(0, 29, V(12, 1), V(4, 14), V(3, 15), null, null, null);
        var f = GoalYear.PredictMonth(src, back6);
        Assert.True(f.NanAddition);
        Assert.Equal(18, f.Get("NAN")!.Us, 1e-9);
        Assert.Equal((13, 14), (f.Get("ŠÚ")!.Day, f.Get("na")!.Day));
        // NAN 14 → 11, days kept.
        f = GoalYear.PredictMonth(src with { Nan = V(14, 1) }, back6);
        Assert.False(f.NanAddition);
        Assert.Equal(11, f.Get("NAN")!.Us, 1e-9);
        Assert.Equal((14, 15), (f.Get("ŠÚ")!.Day, f.Get("na")!.Day));

        // KUR 15 + 12/3 = 19, normal (19 − 12 < 10); KUR 25 → 29 − 12 = 17 ≥ 10: corrected to 17, a day later.
        var k = GoalYear.PredictMonth(new GoalYearMonthSix(0, null, V(14, 1), null, null, null, null, V(15, 27)), back6).Get("KUR")!;
        Assert.Equal((19.0, 27, false), (Math.Round(k.Us, 9), k.Day, k.Corrected));
        k = GoalYear.PredictMonth(new GoalYearMonthSix(0, null, V(14, 1), null, null, null, null, V(25, 27)), back6).Get("KUR")!;
        Assert.Equal((17.0, 28, true), (Math.Round(k.Us, 9), k.Day, k.Corrected));

        // Month before: old length + this month's addition − the previous month's: 29 + 1 − 0 = 30.
        var prevSrc = new GoalYearMonthSix(-1, null, V(20, 1), null, null, null, null, null);
        var prevBack = back6 with { Lunation = -7 };
        f = GoalYear.PredictMonth(src, back6, prevSrc, prevBack);
        Assert.Equal(30, f.PreviousMonthDays);
    }

    [Fact]
    public void ParseSexagesimal()
    {
        Assert.Equal(4 + 10 / 60.0, GoalYear.ParseSexagesimal("4;10")!.Value, 1e-9);
        Assert.Equal(80, GoalYear.ParseSexagesimal("1,20")!.Value, 1e-9);
        Assert.Equal(80.5, GoalYear.ParseSexagesimal("1,20;30")!.Value, 1e-9);
        Assert.Equal(4.17, GoalYear.ParseSexagesimal("4.17")!.Value, 1e-9);
        Assert.Equal(0.5, GoalYear.ParseSexagesimal("½")!.Value, 1e-9);
        Assert.Equal(-2.5, GoalYear.ParseSexagesimal("-2;30")!.Value, 1e-9);
        Assert.Null(GoalYear.ParseSexagesimal("4;1x"));
    }

    [Fact]
    public void FindNormalStar_by_name_number_and_Babylonian_name()
    {
        Assert.Equal(12, GoalYear.FindNormalStar("β Gem")!.Number);
        Assert.Equal(12, GoalYear.FindNormalStar("beta Geminorum")!.Number);
        Assert.Equal(4, GoalYear.FindNormalStar("η Tauri")!.Number);
        Assert.Equal(12, GoalYear.FindNormalStar("#12")!.Number);
        Assert.Equal(18, GoalYear.FindNormalStar("LUGAL")!.Number);
        Assert.Equal(23, GoalYear.FindNormalStar("bright star of the Furrow")!.Number);
        Assert.Equal(22, GoalYear.FindNormalStar("Furrow")!.Number); // the first name that contains it
        Assert.Null(GoalYear.FindNormalStar("Betelgeuse"));
    }

    // ---------------------------------------------------------------- goal year SE 194 (LBAT 1285)

    [Fact]
    public void Moon_194_months_and_sources()
    {
        var res = _g.Moon;
        Assert.Equal(13, res.Rows.Count);
        Assert.Equal("I SE 194", res.Rows[0].Label);
        Assert.Equal("XII₂ SE 194", res.Rows[^1].Label);
        // Sources 223 months earlier: XII₂ SE 175, then I–XII SE 176 (as LBAT 1285).
        Assert.Equal("XII₂ SE 175", res.Rows[0].Source!.Label);
        Assert.Equal("I SE 176", res.Rows[1].Source!.Label);
        Assert.Equal("XII SE 176", res.Rows[^1].Source!.Label);
        Assert.Equal(new[] { "VII SE 175", "VIII SE 175", "IX SE 175", "X SE 175", "XI SE 175", "XII SE 175" }, res.Sums.Select(s => s.Label));
    }

    [Fact]
    public void Moon_194_sums_of_SE_175()
    {
        // Computed = LBAT 1285 − (text − computed) of DECISIONS (± 0.05 UŠ).
        double[] suNa = { 16.97, 16.63, 16.18, 13.02, 10.15, 7.07 };
        double[] meGe = { 7.86, 9.18, 11.01, 14.20, 14.36, 13.75 };
        var s = _g.Moon.Sums;
        for (int i = 0; i < 6; i++)
        {
            _out.WriteLine($"{s[i].Label}: ŠÚ+na {s[i].SuNa:F2}, ME+GE₆ {s[i].MeGe6:F2}");
            Assert.Equal(suNa[i], s[i].SuNa!.Value, 0.05);
            Assert.Equal(meGe[i], s[i].MeGe6!.Value, 0.05);
        }
    }

    [Fact]
    public void Moon_194_source_month_I_SE_176()
    {
        var m = _g.Moon.Rows[1].Source!;
        var d = LocalJulian(m.MonthStart!.Value);
        _out.WriteLine($"I SE 176 begins {d.Year} {d.Month}/{d.Day} {d.Hour}h LMT; NAN {m.Nan?.Us:F2} ŠÚ {m.Su?.Day}:{m.Su?.Us:F2} na {m.Na?.Day}:{m.Na?.Us:F2} ME {m.Me?.Day}:{m.Me?.Us:F2} GE₆ {m.Ge6?.Day}:{m.Ge6?.Us:F2} KUR {m.Kur?.Day}:{m.Kur?.Us:F2}");
        Assert.Equal((-135, 4, 16), (d.Year, d.Month, d.Day));
        Assert.InRange(d.Hour, 17, 19);
        void Check(GoalYearSixValue? v, int day, double us)
        {
            Assert.NotNull(v);
            Assert.Equal(day, v!.Day);
            Assert.Equal(us, v.Us, 0.05);
        }
        Assert.Equal(23.2, m.Nan!.Us, 0.05);
        Check(m.Su, 14, 4.95);
        Check(m.Na, 15, 2.68);
        Check(m.Me, 14, 14.37);
        Check(m.Ge6, 15, 0.26);
        Check(m.Kur, 27, 15.69);
    }

    [Fact]
    public void Moon_194_eclipses_and_their_Saros_recurrence()
    {
        var withSource = _g.Moon.Eclipses.Where(e => e.Source != null).ToList();
        foreach (var e in withSource)
            _out.WriteLine($"{(e.Solar ? "Sun" : "Moon")} {e.SourceDate?.Short} {GoalYear.EclipseText(e.Source!)} → {e.TargetDate?.Short}");
        // Lunar 14 XII₂ SE 175, 8.7 fingers.
        var a = withSource.Single(e => !e.Solar && e.SourceDate is { Month: 12, Intercalary: true, Year.SeYear: 175 });
        Assert.Equal(14, a.SourceDate!.Day);
        Assert.Equal(8.7, GoalYear.Fingers(a.Source!), 0.1);
        // Solar 28 XII₂ SE 175, total at Babylon, 15 April 136 BCE.
        var b = withSource.Single(e => e.Solar && e.SourceDate is { Month: 12, Intercalary: true, Year.SeYear: 175 });
        Assert.Equal(28, b.SourceDate!.Day);
        Assert.Equal(SiteSolarType.Total, ((HistoricalSolarEclipse)b.Source!).Nominal.Seen);
        var bd = LocalJulian(GoalYear.Onset(b.Source!));
        Assert.Equal((-135, 4, 15), (bd.Year, bd.Month, bd.Day));
        // Lunar 14 VI SE 176, 9.9 fingers, begins before sunset: dated by the night.
        var c = withSource.Single(e => !e.Solar && e.SourceDate is { Month: 6, Intercalary: false, Year.SeYear: 176 });
        Assert.Equal(14, c.SourceDate!.Day);
        Assert.Equal(9.9, GoalYear.Fingers(c.Source!), 0.1);
        Assert.False(GoalYear.Night(GoalYear.Onset(c.Source!), Babylon));

        // Each recurs 223 lunations later, in I, I and VII SE 194.
        foreach (var (e, month) in new[] { (a, 1), (b, 1), (c, 7) })
        {
            Assert.NotNull(e.Target);
            Assert.Equal((194, month, false), (e.TargetDate!.Year.SeYear, e.TargetDate.Month, e.TargetDate.Intercalary));
            long kSrc = BabylonianCalendar.LunationOf(e.Solar ? e.SourceSyzygy.Ut : e.SourceSyzygy.Ut - 14.77);
            long kTgt = BabylonianCalendar.LunationOf(e.Solar ? e.TargetSyzygy!.Value.Ut : e.TargetSyzygy!.Value.Ut - 14.77);
            Assert.Equal(223, kTgt - kSrc);
        }
    }

    [Fact]
    public void HorizonTime_and_DateOfEclipse()
    {
        var withSource = _g.Moon.Eclipses.Where(e => e.Source != null).ToList();
        var a = withSource.Single(e => !e.Solar && e.SourceDate is { Month: 12, Intercalary: true, Year.SeYear: 175 });
        string text = GoalYear.HorizonTime(GoalYear.Onset(a.Source!), Babylon);
        _out.WriteLine(text);
        Assert.Equal("64 UŠ before sunrise", text);

        // A daytime instant: local noon of the solar eclipse day.
        var obs = new Observer(32.55, 44.42, 0);
        var rise = AE.SearchRiseSet(Body.Sun, obs, Direction.Rise, new AstroTime(_g.Moon.Rows[1].Source!.MonthStart!.Value.Ut + 2), 1)!;
        string day = GoalYear.HorizonTime(new SkyTime(rise.ut + 2.0 / 24), Babylon);
        _out.WriteLine(day);
        Assert.Equal("by day, 30 UŠ after sunrise", day);

        // The lunar eclipse of VI SE 176 begins by day: dated by the day that begins at the next sunset.
        var c = withSource.Single(e => !e.Solar && e.SourceDate is { Month: 6, Intercalary: false, Year.SeYear: 176 });
        var onset = GoalYear.Onset(c.Source!);
        var set = AE.SearchRiseSet(Body.Sun, obs, Direction.Set, new AstroTime(onset.Ut), 1)!;
        var date = GoalYear.DateOfEclipse(c.Source!, Babylon, _g.Cal)!;
        Assert.Equal(set.ut, date.DayStart.Ut, 1e-3);
        Assert.Equal(_g.Cal.DateOf(onset)!.Day + 1, date.Day);
    }

    [Fact]
    public void CompareText_on_LBAT_1285()
    {
        string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "babylonian", "lbat1285.txt"));
        var rows = GoalYear.CompareText(text, Babylon, _g.Cal, Arcus);
        foreach (var r in rows)
            _out.WriteLine($"{r.Line,3} {r.Kind,-14} {r.What,-26} text {r.TextValue,-18} comp {r.Computed,-36} Δ {r.Delta?.ToString("+0.00;-0.00"),6} Δday {r.DayDelta} {r.Note}");
        Assert.Equal(85, rows.Count);
        Assert.DoesNotContain(rows, r => r.Kind == "?");

        // Sums, text − computed (DECISIONS: −1.97 … +1.60 and +0.14 … +0.75).
        double[] suNa = { -1.97, -1.63, -1.35, +0.98, -0.65, +1.60 };
        double[] meGe = { +0.14, +0.49, +1.16, -1.20, -0.86, +0.75 };
        var sums = rows.Where(r => r.Kind == "Sums").ToList();
        Assert.Equal(12, sums.Count);
        for (int i = 0; i < 6; i++)
        {
            Assert.Equal(suNa[i], sums[2 * i].Delta!.Value, 0.03);
            Assert.Equal(meGe[i], sums[2 * i + 1].Delta!.Value, 0.03);
        }
        // Lunar Six: same day 43 of 57 (harness); eclipse days 15/14, 29/28, 14/14.
        var six = rows.Where(r => r.Kind == "Lunar Six" && r.DayDelta != null).ToList();
        _out.WriteLine($"Lunar Six same day {six.Count(r => r.DayDelta == 0)}/{six.Count}");
        Assert.Equal(57, six.Count);
        Assert.Equal(43, six.Count(r => r.DayDelta == 0));
        var ecl = rows.Where(r => r.Kind == "Eclipse day").Select(r => r.DayDelta).ToList();
        Assert.Equal(new int?[] { 1, 1, 0 }, ecl);
    }

    [Fact]
    public void CompareText_reads_capital_NA_as_the_first_crescent()
    {
        var rows = GoalYear.CompareText("XII2 175 NA 11\nXII2 175 NAN 11\nXII2 175 na 15 3\nXII2 175 Na 15 3", Babylon, _g.Cal, Arcus);
        Assert.Equal(4, rows.Count);
        Assert.EndsWith("NAN", rows[0].What);
        Assert.Equal(rows[1].What, rows[0].What);
        Assert.Equal(rows[1].Computed, rows[0].Computed);
        Assert.EndsWith(" na", rows[2].What);
        Assert.EndsWith(" na", rows[3].What);
    }

    [Fact]
    public void CompareText_round_trip_of_computed_SE_176()
    {
        // Lines written from the computation itself come back with Δ 0 and day Δ 0 (harness mode "roundtrip").
        var cal = _g.Cal;
        int se = 176;
        double a = GoalYear.YearStart(cal, se)!.Value.Ut, b = GoalYear.YearStart(cal, se + 1)!.Value.Ut;
        var lines = new List<string>();
        string Mo(BabylonianDate d) => $"{BabylonianCalendar.Numeral(d.Month, d.Intercalary).Replace("₂", "2")} {d.Year.SeYear} {d.Day}";
        foreach (var pl in new[] { Body.Jupiter, Body.Venus, Body.Saturn })
            foreach (var p in PlanetPhenomena.Find(pl, Babylon, new SkyTime(a), new SkyTime(b), Arcus with { Conjunctions = false })
                         .Where(p => !p.Missing && p.Kind != PlanetPhase.Opposition).Take(3))
                if (cal.DateOf(p.Time) is { } d) lines.Add($"{Mo(d)} {pl} {p.Letter}");
        var stars = NormalStars.SachsHunger.Select(ApproachTarget.For).Where(t => t != null).Select(t => t!).ToList();
        var cubit = CubitMeasure.Empirical;
        foreach (var pl in new[] { Body.Venus, Body.Mars })
        {
            var mover = CloseApproaches.Movers.First(m => m.Body == pl);
            foreach (var e in CloseApproaches.Find(mover, stars, Babylon, new SkyTime(a), new SkyTime(b), new ApproachOptions(ApproachMode.EclipticLongitude, false, 15, -6)).Take(4))
                if (cal.DateOf(e.Time) is { } d)
                {
                    var n = e.Target.Normal!;
                    lines.Add($"{Mo(d)} {pl} {(e.DLatDeg >= 0 ? "above" : "below")} {n.Identification} {Math.Abs(e.DLatDeg) / cubit.DegreesPerFinger:F2} fingers");
                    lines.Add($"{Mo(d)} {pl} {(e.DLatDeg >= 0 ? "above" : "below")} #{n.Number}");
                }
        }
        var rows = GoalYear.CompareText(string.Join("\n", lines), Babylon, cal, Arcus);
        foreach (var r in rows) _out.WriteLine($"{r.Input} → {r.Kind} Δ {r.Delta:F3} Δday {r.DayDelta} {r.Note}");
        Assert.True(rows.Count >= 20, $"{rows.Count} lines");
        Assert.All(rows, r =>
        {
            Assert.NotEqual("?", r.Kind);
            Assert.Equal(0, r.DayDelta);
            if (r.Delta is { } dd) Assert.InRange(dd, -0.01, 0.01);
        });
    }

    // ---------------------------------------------------------------- ComputeMonth at a polar site (round 14)

    [Fact]
    public void ComputeMonth_far_north_gives_a_missing_NAN_never_NaN()
    {
        var north = new GeoLocation(68, 20, 0);
        var cal = new BabylonianCalendar(site: north);
        int months = 0, missing = 0;
        long k0 = BabylonianCalendar.LunationOf(AstroCalendar.UtDays(new CalendarDate(2001, 4, 25, 0, 0, 0, CalendarKind.Gregorian)));
        for (long k = k0; k < k0 + 4; k++)
        {
            var m = GoalYear.ComputeMonth(k, north, cal);
            if (m == null) continue;
            months++;
            if (m.Nan == null) missing++;
            foreach (var v in new[] { m.Nan, m.Su, m.Na, m.Me, m.Ge6, m.Kur })
                if (v != null) Assert.True(double.IsFinite(v.Us), $"lunation {k}: NaN value");
            _out.WriteLine($"{m.Label}: NAN {(m.Nan == null ? "none" : m.Nan.Us.ToString("F1"))}");
        }
        Assert.True(months > 0);
        Assert.True(missing > 0, "no evening without a moonset in these months");
    }

    // ---------------------------------------------------------------- planetary periods against Gray 2009

    private record PeriodStats(int Mode, double MonthShiftPct, int Matched, int N);

    private PeriodStats PeriodRun(Body planet, GoalYearSection section, int from, int to, int step)
    {
        var cal = _g.Cal;
        var per = GoalYear.Periods.Single(p => p.Planet == planet && p.Section == section);
        var stars = NormalStars.SachsHunger.Select(ApproachTarget.For).Where(x => x != null).Select(x => x!).ToList();
        var d = new List<int>();
        int shifts = 0, n = 0;
        for (int se = from; se <= to; se += step)
        {
            var rows = section == GoalYearSection.Phenomena
                ? GoalYear.Phenomena(per, se, Babylon, cal, Arcus, GoalYearCorrection.None)
                : GoalYear.Passages(per, se, Babylon, cal, stars, GoalYearCorrection.None);
            foreach (var r in rows.Where(r => r.SourceTime != null))
            {
                n++;
                if (r.MonthShift) shifts++;
                if (r.DeltaDays is { } x) d.Add(x);
            }
        }
        var hist = d.GroupBy(x => x).OrderBy(g => g.Key).ToList();
        int mode = hist.OrderByDescending(g => g.Count()).First().Key;
        var st = new PeriodStats(mode, 100.0 * shifts / n, d.Count, n);
        _out.WriteLine($"{per.Planet} {per.Section} {per.Years} y: n {n}, matched {d.Count}, mode {mode:+0;-0;0} (Gray {per.ComputedDays:+0;-0;0}), month shift {st.MonthShiftPct:F0} %");
        _out.WriteLine("  Δ: " + string.Join(" ", hist.Select(g => $"{g.Key:+0;-0;0}:{g.Count()}")));
        return st;
    }

    // Harness, goal years SE 60–120 (every one): modal Δ Jupiter 0, Venus −4, Mercury −1, Saturn −6, Mars +6 (Gray 2009
    // table 6.1: +1, −3, −1, −6, +6); month shift Venus/Mercury 5 %, Jupiter 71 y 15 %, Saturn 29 % (Gray ch. 6: 6, 17,
    // 28 %). A sample of the goal years here (every 3rd; Venus, whose 8-year period beats with a 3-year step, every 2nd;
    // Mercury, the slowest, every 4th), to keep each planet near 10 s. Mars's Δ is broad (82 % within a day of the mode)
    // and its mode sits between +5 and +6, so a sample may give either: within a day of the harness's +6.
    [Theory]
    [InlineData(Body.Jupiter, 3, 0, 0, 8, 24)]
    [InlineData(Body.Venus, 2, -4, 0, 1, 10)]
    [InlineData(Body.Mercury, 4, -1, 0, 1, 10)]
    [InlineData(Body.Saturn, 3, -6, 0, 20, 38)]
    [InlineData(Body.Mars, 3, 6, 1, 0, 100)]
    public void Phenomena_modal_date_shift_and_month_shift_against_Gray(Body planet, int step, int mode, int modeSlack, double shiftLo, double shiftHi)
    {
        var st = PeriodRun(planet, GoalYearSection.Phenomena, 60, 120, step);
        Assert.InRange(st.Mode, mode - modeSlack, mode + modeSlack);
        Assert.InRange(st.MonthShiftPct, shiftLo, shiftHi);
    }

    // Harness, goal years SE 60–100: modal Δ Jupiter (83 y) −8, Venus −2, Mercury −1, Saturn −13, Mars (47 y) +13
    // (Gray: −7, −1, −1, −15, +14); Jupiter 83 y month shift 41 % (Gray 44 %). Every 2nd goal year here.
    [Theory]
    [InlineData(Body.Jupiter, -8, 32, 52)]
    [InlineData(Body.Venus, -2, 0, 100)]
    [InlineData(Body.Mercury, -1, 0, 100)]
    [InlineData(Body.Saturn, -13, 0, 100)]
    [InlineData(Body.Mars, 13, 0, 100)]
    public void Passages_modal_date_shift_against_Gray(Body planet, int mode, double shiftLo, double shiftHi)
    {
        var st = PeriodRun(planet, GoalYearSection.Passages, 60, 100, 2);
        Assert.Equal(mode, st.Mode);
        Assert.InRange(st.MonthShiftPct, shiftLo, shiftHi);
    }

    [Fact]
    public void Stats_over_goal_years_the_rules_against_our_own_months()
    {
        // Harness, goal years SE 100–140 (507 months): day 1 as predicted in 444 (88 %); there ŠÚ/na days 96 %, ME/GE₆ 97 %,
        // KUR 87 %; same-day median |Δ| ŠÚ 0.29, na 0.36, ME 0.41, GE₆ 0.43, NAN 0.62, KUR 0.62 UŠ. SE 100–104 here.
        var all = new List<GoalYearMoonRow>();
        for (int y = 100; y <= 104; y++) all.AddRange(GoalYear.Moon(y, Babylon, _g.Cal).Rows);
        var same = all.Where(r => r.Source?.MonthStart is { } s && r.Computed?.MonthStart is { } c && r.Forecast?.NanAddition is { } add
            && Math.Round(c.Ut - s.Ut) == 6585 + (add ? 1 : 0)).ToList();
        _out.WriteLine($"day 1 where predicted: {same.Count}/{all.Count}");
        Assert.InRange(100.0 * same.Count / all.Count, 75, 100);
        var stats = GoalYear.Stats(same).ToDictionary(s => s.Name);
        foreach (var st in stats.Values)
            _out.WriteLine($"{st.Name,-4} n {st.Count} same day {st.SameDay}/{st.DayCount} rms {st.RmsUs:F2}");
        double Pct(params string[] names) => 100.0 * names.Sum(n => stats[n].SameDay) / names.Sum(n => stats[n].DayCount);
        Assert.InRange(Pct("ŠÚ", "na"), 88, 100);
        Assert.InRange(Pct("ME", "GE₆"), 88, 100);
        Assert.InRange(Pct("KUR"), 72, 100);
        foreach (var name in GoalYear.SixNames)
        {
            var ab = same.Where(r => r.Forecast!.Get(name) is { } p && r.Computed!.Get(name) is { } c && p.Day == c.Day)
                .Select(r => Math.Abs(r.Computed!.Get(name)!.Us - r.Forecast!.Get(name)!.Us)).OrderBy(x => x).ToList();
            double median = ab[ab.Count / 2];
            _out.WriteLine($"{name}: same-day median |Δ| {median:F2} UŠ (n {ab.Count})");
            if (name is "NAN" or "KUR") Assert.InRange(median, 0.3, 0.9);
            else Assert.InRange(median, 0.2, 0.6);
        }
    }

    [Fact]
    public void Lunar_Six_days_of_the_month_begun_17_March_136_BCE()
    {
        // Round 7 checked this month (Yallop A–B, Babylon at 30 m) against the Goal-Year text SE 194's "SE 176 month I": it
        // is XII₂ SE 175 (round 10), but its days stand: ŠÚ 14, na 15, ME 15, GE₆ 16.
        var site = new GeoLocation(32.55, Lon, 30);
        var eq = AE.SearchSunLongitude(0, new AstroTime(AstroCalendar.UtDays(new CalendarDate(-135, 3, 1, 0, 0, 0, CalendarKind.Julian))), 60)!;
        var conj = AE.SearchMoonPhase(0, eq.AddDays(-12), 40)!;
        var six = LunarCrescent.LunarSix(site, new SkyTime(conj.ut + 2), CrescentCriterion.Yallop).Nominal;
        var first = LocalJulian(six.FirstSunset!.Value);
        _out.WriteLine($"first sunset {first.Year} {first.Month}/{first.Day}; " + string.Join("  ", six.All.Select(v => v == null ? "—" : $"{v.Name} d{v.Day} {v.Us:F1}")));
        Assert.Equal((-135, 3, 17), (first.Year, first.Month, first.Day));
        Assert.Equal(14, six.Su!.Day);
        Assert.Equal(15, six.Na!.Day);
        Assert.Equal(15, six.Me!.Day);
        Assert.Equal(16, six.Ge6!.Day);
        Assert.Equal(4.1, six.Su.Us, 0.15);
        Assert.Equal(2.2, six.Na.Us, 0.15);
        Assert.Equal(6.0, six.Me.Us, 0.15);
        Assert.Equal(7.7, six.Ge6.Us, 0.15);
    }
}
