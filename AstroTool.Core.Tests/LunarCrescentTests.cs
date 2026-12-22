using CosineKitty;
using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Tests;

/// <summary>Babylon 1990–2019 with the Schaefer model, and the months from March 568 BCE (VAT 4956): computed once.</summary>
public sealed class CrescentRuns
{
    public static readonly GeoLocation Babylon0 = new(32.55, 44.42, 0);
    public static readonly GeoLocation Babylon30 = new(32.55, 44.42, 30);
    public readonly List<Lunation> Modern;
    public readonly List<Lunation> Vat4956;
    public readonly List<MonthStart> Vat4956Starts;

    public CrescentRuns()
    {
        Modern = LunarCrescent.Find(Babylon0, LunarCrescentTests.Ut(1990, 1, 1), LunarCrescentTests.Ut(2020, 1, 1),
            new CrescentOptions { DeltaTVariants = false });
        var a = LunarCrescentTests.Ut(-567, 3, 1);
        Vat4956 = LunarCrescent.Find(Babylon30, a, a.AddDays(29.6 * 14), new CrescentOptions { Physical = false });
        Vat4956Starts = LunarCrescent.MonthStarts(Vat4956, CrescentCriterion.Yallop, true, true);
    }
}

/// <summary>
/// Crescent visibility, month starts and the Lunar Six (<see cref="LunarCrescent"/>). Published values: Yallop 1997 (NAO
/// TN 69) table 4; Brack-Bernsen's month of Huber's computed Lunar Six (GN 10767); VAT 4956 records. Other numbers are
/// the round-7 and round-8 harness values (DECISIONS.md, "Lunar crescent visibility, month starts and the Lunar Six
/// (Fable round 7)" and "Babylonian calendar, Lunar Six dip … (Opus round 8)").
/// </summary>
public class LunarCrescentTests : IClassFixture<CrescentRuns>
{
    private readonly ITestOutputHelper _out;
    private readonly CrescentRuns _runs;
    public LunarCrescentTests(ITestOutputHelper o, CrescentRuns r) { _out = o; _runs = r; }

    private static readonly GeoLocation Babylon30 = CrescentRuns.Babylon30;
    private const double Lon = 44.42;

    /// <summary>0h UT of a date (Julian before 1582, Gregorian after).</summary>
    internal static SkyTime Ut(int y, int m, int d, double h = 0) => new(AstroCalendar.UtDays(new CalendarDate(y, m, d, 0, 0, 0)) + h / 24);
    private static (int Y, int M, int D) Local(SkyTime t, double lon = Lon)
    {
        var c = AstroCalendar.FromUtDays(t.Ut + lon / 360);
        return (c.Year, c.Month, c.Day);
    }

    // ---------------------------------------------------------------- classes and rules

    [Fact]
    public void Yallop_classes_and_Odeh_zones_at_their_limits()
    {
        Assert.Equal('A', LunarCrescent.YallopClass(0.217));
        Assert.Equal('B', LunarCrescent.YallopClass(0.216));
        Assert.Equal('C', LunarCrescent.YallopClass(-0.014));
        Assert.Equal('D', LunarCrescent.YallopClass(-0.160));
        Assert.Equal('E', LunarCrescent.YallopClass(-0.232));
        Assert.Equal('F', LunarCrescent.YallopClass(-0.293));
        Assert.Equal('F', LunarCrescent.YallopClass(-0.5));
        Assert.Equal('A', LunarCrescent.OdehZone(5.65));
        Assert.Equal('B', LunarCrescent.OdehZone(5.64));
        Assert.Equal('B', LunarCrescent.OdehZone(2));
        Assert.Equal('C', LunarCrescent.OdehZone(1.99));
        Assert.Equal('C', LunarCrescent.OdehZone(-0.96));
        Assert.Equal('D', LunarCrescent.OdehZone(-0.97));
    }

    private static CrescentSighting Sighting(double arcv, double daz, double arcl = 10, double lag = 45) =>
        new(true, new SkyTime(0), new SkyTime(lag / 1440), lag, new SkyTime(0), 20, arcl, arcv, daz, 0.3, 58, arcl, arcv, daz, 0.3,
            5, -3, 0, 0, null);

    [Fact]
    public void Arc_of_vision_and_lag_rules_at_their_limits()
    {
        Assert.False(Sighting(10.99, 0).Maunder);
        Assert.True(Sighting(11.01, 0).Maunder);
        Assert.False(Sighting(5.99, 20).Maunder);
        Assert.True(Sighting(6.01, 20).Maunder);
        Assert.False(Sighting(10.37, 0).Indian);
        Assert.True(Sighting(10.38, 0).Indian);
        Assert.False(Sighting(6.21, 20).Indian);
        Assert.True(Sighting(6.23, 20).Indian);
        // Bruin: W = 15′(1 − cos ARCL) = 0.5′.
        double arcl = Math.Acos(1 - 0.5 / 15) * 180 / Math.PI;
        Assert.False(Sighting(8.57, 0, arcl).Bruin);
        Assert.True(Sighting(8.59, 0, arcl).Bruin);
        Assert.True(Sighting(5, 0, lag: 48).Meets(CrescentCriterion.Lag48));
        Assert.False(Sighting(5, 0, lag: 47.99).Meets(CrescentCriterion.Lag48));
        Assert.True(Sighting(5, 0, lag: 40).Meets(CrescentCriterion.Lag40));
        Assert.False(Sighting(5, 0, lag: 39.99).Meets(CrescentCriterion.Lag40));
    }

    // ---------------------------------------------------------------- Yallop's table 4

    private CrescentSighting YallopRow(int y, int m, int d, double lat, double lon)
    {
        var site = new GeoLocation(lat, lon, 0);
        var lun = LunarCrescent.LunationBefore(site, Ut(y, m, d, 36 - lon / 15));
        var s = lun.Evenings.First(e => Local(e.SunEvent, lon).D == d);
        _out.WriteLine($"{y}-{m:00}-{d:00} ({lat}, {lon}): ARCL {s.ArclDeg:F2} ARCV {s.ArcvDeg:F2} DAZ {s.DazDeg:F2} age {s.AgeHours:F2} lag {s.LagMinutes:F2} π {s.ParallaxArcmin:F2} W {s.WidthArcmin:F3} q {s.Q:F4} V {s.OdehV:F2} {s.OdehZone}");
        return s;
    }

    [Fact]
    public void Yallop_table_4_No_86_Cape_Town()
    {
        // TN 69 table 4 No. 86 (Cape Town, evening 1913-11-28): ARCL 10.3, ARCV 10.3, DAZ 0.0, age 16.4 h, lag 53.1 min,
        // π 58.7′, W′ 0.26′, q −0.001. Published to 0.1 (so ± 0.1 in the angles), q ± 0.002.
        var s = YallopRow(1913, 11, 28, -33.9, 18.5);
        Assert.Equal(10.3, s.ArclDeg, 0.1);
        Assert.Equal(10.3, s.ArcvDeg, 0.1);
        Assert.Equal(0.0, s.DazDeg, 0.1);
        Assert.Equal(16.4, s.AgeHours, 0.1);
        Assert.Equal(53.1, s.LagMinutes, 0.1);
        Assert.Equal(58.7, s.ParallaxArcmin, 0.1);
        Assert.Equal(0.26, s.WidthArcmin, 0.01);
        Assert.Equal(-0.001, s.Q, 0.002);
        // Odeh's V (harness value; no published row was read): 3.41, zone B.
        Assert.Equal(3.41, s.OdehV, 0.02);
        Assert.Equal('B', s.OdehZone);
    }

    [Theory]
    [InlineData(159, 1979, 1, 28, 29.7, -82.4, 0.034, 46.9, 0.1, 3.68)]
    [InlineData(274, 1984, 10, 26, 15.6, 35.6, 2.409, 106.5, 16.7, 27.3)]
    [InlineData(266, 1984, 6, 1, 15.6, 35.6, 2.100, 111.5, 3.6, double.NaN)]
    [InlineData(270, 1984, 8, 28, 15.6, 35.6, 2.143, 96.0, 13.5, double.NaN)]
    [InlineData(71, 1879, 5, 23, 38.0, 23.7, 2.182, 138.2, 14.9, double.NaN)]
    [InlineData(72, 1879, 6, 22, 38.0, 23.7, 2.359, 120.7, 26.5, double.NaN)]
    [InlineData(75, 1879, 12, 15, 38.0, 23.7, 2.433, 139.9, 18.6, double.NaN)]
    public void Yallop_table_4_other_rows(int no, int y, int m, int d, double lat, double lon, double q, double lag, double daz, double odehV)
    {
        _out.WriteLine($"No. {no}");
        var s = YallopRow(y, m, d, lat, lon);
        Assert.Equal(q, s.Q, 0.002);
        Assert.Equal(lag, s.LagMinutes, 0.1);
        Assert.Equal(daz, Math.Abs(s.DazDeg), 0.1);
        if (!double.IsNaN(odehV))
        {
            Assert.Equal(odehV, s.OdehV, odehV > 10 ? 0.1 : 0.02);
            Assert.Equal(odehV >= 5.65 ? 'A' : 'B', s.OdehZone);
        }
    }

    // ---------------------------------------------------------------- Babylon 1990–2019

    [Fact]
    public void Babylon_1990_2019_lunations_evenings_and_mornings()
    {
        var luns = _runs.Modern;
        Assert.Equal(371, luns.Count);
        foreach (var l in luns)
        {
            Assert.True(l.Evenings.Count >= 3 && l.Mornings.Count >= 3, $"{l.Conjunction}");
            for (int i = 1; i < l.Evenings.Count; i++) Assert.True(l.Evenings[i].SunEvent.Ut > l.Evenings[i - 1].SunEvent.Ut);
            for (int i = 1; i < l.Mornings.Count; i++) Assert.True(l.Mornings[i].SunEvent.Ut > l.Mornings[i - 1].SunEvent.Ut);
            Assert.All(l.Evenings, e => Assert.True(e.AgeHours > 0));
            Assert.All(l.Mornings, e => Assert.True(e.AgeHours < 0));
            Assert.Null(l.Minus);
        }
        var none = new List<string>();
        foreach (var l in luns)
            foreach (var c in Enum.GetValues<CrescentCriterion>())
                if (l.First(c) == null)
                {
                    none.Add($"{c} at {l.Conjunction}");
                    _out.WriteLine($"{c} none at {l.Conjunction}: " + string.Join(" | ", l.Evenings.Select(e => $"{AstroCalendar.FromUtDays(e.SunEvent.Ut)} age {e.AgeHours:F1} lag {e.LagMinutes:F1} q {e.Q:F3} V {e.OdehV:F2} phys {e.Physical?.Margin:F2}")));
                }
        Assert.Empty(none);
    }

    [Fact]
    public void Babylon_1990_2019_Schaefer_against_Yallop()
    {
        var luns = _runs.Modern;
        foreach (var l in luns)
        {
            foreach (var e in l.Evenings.Where(e => e.Q > 0.05)) Assert.True(e.Physical!.Margin >= 0, $"q {e.Q:F3} margin {e.Physical.Margin:F2}");
            foreach (var e in l.Evenings.Concat(l.Mornings).Where(e => e.Q < -0.232 && e.Physical != null))
                Assert.True(e.Physical!.Margin < 0, $"q {e.Q:F3} margin {e.Physical.Margin:F2}");
        }
        int same = 0, earlier = 0, later = 0;
        foreach (var l in luns)
        {
            int d = (int)Math.Round(l.First(CrescentCriterion.Schaefer)!.SunEvent.Ut - l.First(CrescentCriterion.Yallop)!.SunEvent.Ut);
            if (d == 0) same++; else if (d < 0) earlier++; else later++;
        }
        _out.WriteLine($"Schaefer against Yallop A–B: same {same}, earlier {earlier}, later {later}");
        Assert.InRange(same, 342, 352);
        Assert.InRange(earlier, 18, 28);
    }

    [Fact]
    public void Schaefer_margin_responds_to_extinction_age_and_skyline()
    {
        // A thin first crescent that passes on a level horizon (the first Schaefer evening with the smallest margin).
        var pick = _runs.Modern.Select(l => l.First(CrescentCriterion.Schaefer)!).Where(e => e.Physical!.Margin >= 0)
            .OrderBy(e => e.Physical!.Margin).First();
        CrescentSighting Again(VisibilityConditions c)
        {
            var l = LunarCrescent.LunationBefore(CrescentRuns.Babylon0, pick.SunEvent, new CrescentOptions { Conditions = c, DeltaTVariants = false, Mornings = false });
            return l.Evenings.Single(e => Math.Abs(e.SunEvent.Ut - pick.SunEvent.Ut) < 0.1);
        }
        double M(VisibilityConditions c) => Again(c).Physical!.Margin;
        double k2 = M(new() { ExtinctionV = 0.2 }), k4 = M(new() { ExtinctionV = 0.4 });
        double young = M(new() { ObserverAgeYears = 25 }), old = M(new() { ObserverAgeYears = 70 });
        var west = new HorizonProfile(new[] { (0.0, 0.0), (180.0, 0.0), (200.0, 5.0), (340.0, 5.0), (359.0, 0.0) });
        double level = M(new()), ridge = M(new() { Horizon = west });
        _out.WriteLine($"margin at {AstroCalendar.FromUtDays(pick.SunEvent.Ut)}: level {level:F2}, k 0.2 {k2:F2} / 0.4 {k4:F2}, age 25 {young:F2} / 70 {old:F2}, 5° skyline {ridge:F2}");
        Assert.True(k2 > k4);
        Assert.True(young > old);
        Assert.True(level >= 0);
        Assert.True(ridge < 0);
    }

    // ---------------------------------------------------------------- ΔT variants

    [Fact]
    public void DeltaT_variants_only_where_DeltaT_is_uncertain()
    {
        Assert.Null(LunarCrescent.LunationBefore(Babylon30, Ut(2000, 6, 10)).Minus);
        foreach (int y in new[] { -499, -1999 })
        {
            var l = LunarCrescent.LunationBefore(Babylon30, Ut(y, 6, 10));
            Assert.NotNull(l.Minus);
            Assert.NotNull(l.Plus);
            Assert.Equal(l.Evenings.Count, l.Minus!.Evenings.Count);
            Assert.Equal(l.Evenings.Count, l.Plus!.Evenings.Count);
        }
        // The month beginning 23 June 2001 BCE at Babylon: ΔT + σ (62 min) puts the first evening a day earlier.
        var lun = LunarCrescent.LunationBefore(Babylon30, Ut(-2000, 6, 24, 12));
        var first = lun.First(CrescentCriterion.Yallop)!;
        _out.WriteLine($"first evening {Local(first.SunEvent)}, shift {lun.FirstEveningShift(CrescentCriterion.Yallop)}");
        Assert.Equal((-2000, 6, 23), Local(first.SunEvent));
        Assert.Equal((0, -1), lun.FirstEveningShift(CrescentCriterion.Yallop));
        // Most months do not move.
        var some = LunarCrescent.Find(Babylon30, Ut(-2000, 1, 1), Ut(-2000, 6, 1), new CrescentOptions { Physical = false });
        Assert.True(some.Count(l => l.FirstEveningShift(CrescentCriterion.Yallop) == (0, 0)) >= some.Count - 1);
    }

    // ---------------------------------------------------------------- month starts, 568/567 BCE

    [Fact]
    public void Month_starts_568_BCE_dates_lengths_and_names()
    {
        var starts = _runs.Vat4956Starts;
        foreach (var s in starts) _out.WriteLine($"{Local(s.Sighting.SunEvent)} len {s.LengthDays} {s.BabylonianName}{(s.Forced ? " forced" : "")}");
        var named = starts.SkipWhile(s => Local(s.Sighting.SunEvent) != (-567, 4, 22)).ToList();
        var want = new[] { (-567, 4, 22), (-567, 5, 22), (-567, 6, 20), (-567, 7, 19), (-567, 8, 18), (-567, 9, 16), (-567, 10, 16),
            (-567, 11, 15), (-567, 12, 15), (-566, 1, 14), (-566, 2, 12), (-566, 3, 14), (-566, 4, 12) };
        Assert.Equal(want, named.Take(13).Select(s => Local(s.Sighting.SunEvent)));
        Assert.Equal(new int?[] { 30, 29, 29, 30, 29, 30, 30, 30, 30, 29, 30, 29 }, named.Take(12).Select(s => s.LengthDays));
        Assert.Equal(Enumerable.Range(1, 12).Select(i => (int?)i), named.Take(12).Select(s => s.Number));
        Assert.Equal("I Nisannu", named[0].BabylonianName);
        Assert.Equal("XII Addaru", named[11].BabylonianName);
        Assert.Equal(1, named[12].Number);
        // The month before the equinox (24 March 568 BCE) is not named.
        var march = starts.Single(s => Local(s.Sighting.SunEvent) == (-567, 3, 24));
        Assert.Null(march.Number);
    }

    [Fact]
    public void A_thirteen_month_year_marks_its_13th_month()
    {
        var luns = LunarCrescent.Find(Babylon30, Ut(-567, 3, 1), Ut(-564, 6, 1), new CrescentOptions { Physical = false, DeltaTVariants = false });
        var starts = LunarCrescent.MonthStarts(luns, CrescentCriterion.Yallop, true, true);
        var thirteenth = starts.Where(s => s.Number == 13).ToList();
        foreach (var s in thirteenth) _out.WriteLine($"13th: {Local(s.Sighting.SunEvent)} {s.BabylonianName}");
        Assert.NotEmpty(thirteenth);
        Assert.All(thirteenth, s => Assert.StartsWith("13th month", s.BabylonianName));
        int i = starts.IndexOf(thirteenth[0]);
        Assert.Equal(12, starts[i - 1].Number);
        Assert.Equal(1, starts[i + 1].Number);
    }

    [Fact]
    public void The_29_or_30_day_rule()
    {
        // With the rule no month is shorter than 29 or longer than 30 days (strict Odeh A, 568–556 BCE).
        var luns = LunarCrescent.Find(Babylon30, Ut(-567, 3, 1), Ut(-555, 3, 1), new CrescentOptions { Physical = false, DeltaTVariants = false });
        var strict = LunarCrescent.MonthStarts(luns, CrescentCriterion.Odeh, true);
        Assert.All(strict.Where(s => s.LengthDays != null), s => Assert.InRange(s.LengthDays!.Value, 29, 30));
        // Without it a 31-day month can occur. At Babylon that is rare: none by Odeh A in 568–556 BCE or 1990–2019, one by
        // the 48-minute lag in 1990–2019 (DECISIONS "Tier 1 tests, Babylonian group"). With the rule that month has 30
        // days and the next start is marked as moved (Forced).
        var free = LunarCrescent.MonthStarts(_runs.Modern, CrescentCriterion.Lag48, false);
        foreach (var c in Enum.GetValues<CrescentCriterion>())
            _out.WriteLine($"1990–2019 {c}, no rule: " + string.Join(" ", LunarCrescent.MonthStarts(_runs.Modern, c, false).GroupBy(f => f.LengthDays).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}")));
        int i31 = free.FindIndex(s => s.LengthDays == 31);
        Assert.True(i31 >= 0);
        var ruled = LunarCrescent.MonthStarts(_runs.Modern, CrescentCriterion.Lag48, true);
        Assert.All(ruled.Where(s => s.LengthDays != null), s => Assert.InRange(s.LengthDays!.Value, 29, 30));
        var moved = ruled.Single(s => Math.Abs(s.Sighting.SunEvent.Ut - (free[i31 + 1].Sighting.SunEvent.Ut - 1)) < 0.5);
        Assert.True(moved.Forced);
        Assert.False(moved.Sighting.Meets(CrescentCriterion.Lag48));
    }

    // ---------------------------------------------------------------- Lunar Six

    private static LunarSixSet SixOf(SkyTime firstEvening, LunarSixOptions? o = null, CrescentCriterion c = CrescentCriterion.Yallop) =>
        LunarCrescent.LunarSix(Babylon30, firstEvening.AddDays(1), c, o).Nominal;

    private SkyTime Start(int y, int m, int d) => _runs.Vat4956Starts.Single(s => Local(s.Sighting.SunEvent) == (y, m, d)).Sighting.SunEvent;

    private void Log(string what, LunarSixSet n) =>
        _out.WriteLine($"{what}: " + string.Join("  ", n.All.Select(v => v == null ? "—" : $"{v.Name} d{v.Day} {v.Us:F2}")) + $" len {n.LengthDays}");

    private static void Six(LunarSixValue? v, int day, double us, double tol = 0.05)
    {
        Assert.NotNull(v);
        Assert.Equal(day, v!.Day);
        Assert.Equal(us, v.Us, tol);
    }

    [Fact]
    public void Lunar_Six_month_of_22_April_568_BCE()
    {
        var n = SixOf(Start(-567, 4, 22));
        Log("defaults", n);
        Six(n.NewCrescent, 1, 15.92);
        Six(n.Su, 13, 3.60);
        Six(n.Na, 14, 3.76);
        Six(n.Me, 14, 9.91);
        Six(n.Ge6, 15, 3.58);
        Six(n.Kur, 27, 14.02);
        Assert.Equal(30, n.LengthDays);
    }

    [Fact]
    public void Lunar_Six_VAT_4956_records()
    {
        // Recorded → computed (harness): III 1 NA 20° → 22.82, III 15 na 7°30′ → 8.25; XI 1 NA 14°30′ → 17.15; XII 12 na 1°30′ → 0.57.
        var iii = SixOf(Start(-567, 6, 20));
        Log("20 Jun 568", iii);
        Six(iii.NewCrescent, 1, 22.82);
        Six(iii.Na, 15, 8.25);
        var xi = SixOf(Start(-566, 2, 12));
        Log("12 Feb 567", xi);
        Six(xi.NewCrescent, 1, 17.15);
        var xii = SixOf(Start(-566, 3, 14));
        Log("14 Mar 567", xii);
        Six(xii.Na, 12, 0.57);
    }

    [Fact]
    public void Lunar_Six_centres_instead_of_upper_limbs()
    {
        var up = SixOf(Start(-567, 4, 22));
        var mid = SixOf(Start(-567, 4, 22), new LunarSixOptions { UpperLimb = false });
        Log("centres", mid);
        Assert.InRange(Math.Abs(mid.NewCrescent!.Us - up.NewCrescent!.Us), 0, 0.05);
        Assert.InRange(Math.Abs(mid.Kur!.Us - up.Kur!.Us), 0, 0.05);
        Assert.InRange(mid.Su!.Us - up.Su!.Us, 0.6, 0.8);
        Assert.InRange(mid.Ge6!.Us - up.Ge6!.Us, 0.6, 0.8);
        Assert.InRange(up.Na!.Us - mid.Na!.Us, 0.6, 0.8);
        Assert.InRange(up.Me!.Us - mid.Me!.Us, 0.6, 0.8);
        // Month of 14 March 567 BCE: with centres the change-over moves a day (ŠÚ 0.06 on day 12, na 7.79 on day 13).
        var m = SixOf(Start(-566, 3, 14), new LunarSixOptions { UpperLimb = false });
        Log("14 Mar 567 centres", m);
        Six(m.Su, 12, 0.06);
        Six(m.Na, 13, 7.79);
    }

    [Fact]
    public void Lunar_Six_with_a_skyline()
    {
        var t = Start(-567, 4, 22);
        var all2 = new HorizonProfile(new[] { (0.0, 2.0), (180.0, 2.0) });
        var a = LunarCrescent.LunarSix(Babylon30, t.AddDays(1), CrescentCriterion.Yallop, new LunarSixOptions { Horizon = all2 },
            new CrescentOptions { Conditions = new VisibilityConditions { Horizon = all2 } }).Nominal;
        Log("2° all round", a);
        Six(a.NewCrescent, 1, 15.77);
        Six(a.Su, 14, 1.87);
        Six(a.Na, 15, 5.88);
        Six(a.Me, 14, 4.25);
        Six(a.Ge6, 15, 9.31);
        var west3 = new HorizonProfile(new[] { (0.0, 0.0), (180.0, 0.0), (240.0, 3.0), (300.0, 3.0), (359.0, 0.0) });
        var b = LunarCrescent.LunarSix(Babylon30, t.AddDays(1), CrescentCriterion.Yallop, new LunarSixOptions { Horizon = west3 },
            new CrescentOptions { Conditions = new VisibilityConditions { Horizon = west3 } }).Nominal;
        Log("3° west", b);
        Six(b.NewCrescent, 1, 15.70);
        Six(b.Su, 14, 0.38);
        Six(b.Na, 15, 7.34);
        // A skyline no body crosses within 4 hours: every time falls back to the level horizon.
        var wall = new HorizonProfile(new[] { (0.0, 80.0), (180.0, 80.0) });
        var c = LunarCrescent.LunarSix(Babylon30, t.AddDays(1), CrescentCriterion.Yallop, new LunarSixOptions { Horizon = wall }).Nominal;
        var level = SixOf(t);
        foreach (var (x, y) in c.All.Zip(level.All))
        {
            Assert.Equal(y!.Day, x!.Day);
            Assert.Equal(y.Us, x.Us, 0.01);
        }
    }

    [Fact]
    public void Lunar_Six_refraction_on_a_hot_day()
    {
        var t = Start(-567, 4, 22);
        var std = SixOf(t);
        var hot = SixOf(t, new LunarSixOptions { TemperatureC = 35, PressureHPa = 1000 });
        Log("35 °C 1000 hPa", hot);
        Assert.InRange(Math.Abs(hot.NewCrescent!.Us - std.NewCrescent!.Us), 0, 0.02);
        foreach (var (h, s) in new[] { (hot.Su, std.Su), (hot.Na, std.Na), (hot.Me, std.Me), (hot.Ge6, std.Ge6) })
            Assert.InRange(Math.Abs(h!.Us - s!.Us), 0.11, 0.14);
    }

    [Fact]
    public void Lunar_Six_DeltaT_spread()
    {
        var m568 = LunarCrescent.LunarSix(Babylon30, Start(-567, 4, 22).AddDays(1), CrescentCriterion.Yallop);
        Assert.NotNull(m568.Minus);
        foreach (var set in new[] { m568.Minus!, m568.Plus! })
            foreach (var (v, n) in set.All.Zip(m568.Nominal.All))
            {
                Assert.Equal(n!.Day, v!.Day);
                Assert.InRange(Math.Abs(v.Us - n.Us), 0, 0.05);
            }
        Assert.Null(LunarCrescent.LunarSix(Babylon30, Ut(2020, 5, 25), CrescentCriterion.Yallop).Minus);
        // 2000 BCE (σ about an hour): larger spreads, and some month where the day of an interval moves.
        double biggest = 0;
        bool anotherDay = false;
        var luns = LunarCrescent.Find(Babylon30, Ut(-1999, 1, 1), Ut(-1999, 7, 1), new CrescentOptions { Physical = false, DeltaTVariants = false });
        foreach (var l in luns)
        {
            var m = LunarCrescent.LunarSix(Babylon30, l.Conjunction.AddDays(2), CrescentCriterion.Yallop, null, new CrescentOptions { Physical = false });
            Assert.NotNull(m.Minus);
            foreach (var set in new[] { m.Minus!, m.Plus! })
                foreach (var (v, n) in set.All.Zip(m.Nominal.All))
                {
                    if (v == null || n == null) continue;
                    if (v.Day != n.Day) anotherDay = true;
                    else biggest = Math.Max(biggest, Math.Abs(v.Us - n.Us));
                }
        }
        _out.WriteLine($"2000 BCE: largest same-day spread {biggest:F2} UŠ, another day {anotherDay}");
        Assert.True(biggest > 0.5);
        Assert.True(anotherDay);
    }

    [Fact]
    public void Lunar_Six_sums_and_days_through_568_567_BCE()
    {
        foreach (var s in _runs.Vat4956Starts.Where(s => s.Number != null))
        {
            var n = SixOf(s.Sighting.SunEvent);
            Assert.All(n.All, v => Assert.True(v == null || v.Us > 0));
            Assert.InRange(n.Su!.Us + n.Na!.Us, 5, 25);
            Assert.InRange(n.Me!.Us + n.Ge6!.Us, 5, 25);
            Assert.Equal(n.Su.Day + 1, n.Na.Day);
            Assert.Equal(n.Me.Day + 1, n.Ge6.Day);
        }
    }

    // ---------------------------------------------------------------- Huber's month GN 10767, eye height

    private LunarSixSet Gn10767(LunarSixOptions? o, out LunarSixSet previous)
    {
        var conj = AE.SearchMoonPhase(0, new AstroTime(Ut(-130, 7, 10).Ut), 20)!;
        Assert.Equal((-130, 7, 18), Local(new SkyTime(conj.ut), 0));
        previous = LunarCrescent.LunarSix(Babylon30, new SkyTime(conj.ut - 27), CrescentCriterion.Yallop, o).Nominal;
        return LunarCrescent.LunarSix(Babylon30, new SkyTime(conj.ut + 2), CrescentCriterion.Yallop, o).Nominal;
    }

    [Fact]
    public void Huber_GN_10767()
    {
        // Brack-Bernsen quoting Huber's Creslong.dat: month before 29 days, NA 12.8, ŠÚ 13.1 day 12, na 2.2 day 13, ME 8.0
        // day 13, GE₆ 1.3 day 14, month 30 days. Days exact, values ± 0.3 UŠ (harness: 12.8, 13.3, 2.0, 7.9, 1.4).
        var n = Gn10767(null, out var prev);
        Log("GN 10767", n);
        Assert.Equal(29, prev.LengthDays);
        Assert.Equal(30, n.LengthDays);
        Six(n.NewCrescent, 1, 12.8, 0.3);
        Six(n.Su, 12, 13.1, 0.3);
        Six(n.Na, 13, 2.2, 0.3);
        Six(n.Me, 13, 8.0, 0.3);
        Six(n.Ge6, 14, 1.3, 0.3);
    }

    [Fact]
    public void Observer_height_lowers_the_horizon()
    {
        var zero = Gn10767(new LunarSixOptions { ObserverHeightM = 0 }, out _);
        var plain = Gn10767(null, out _);
        foreach (var (a, b) in zero.All.Zip(plain.All)) Assert.Equal(b!.Us, a!.Us, 1e-9);
        Six(zero.Su, 12, 13.31);
        Six(zero.Na, 13, 1.96);
        Six(zero.Me, 13, 7.90);
        Six(zero.Ge6, 14, 1.36);
        var h30 = Gn10767(new LunarSixOptions { ObserverHeightM = 30 }, out _);
        Log("30 m", h30);
        Six(h30.Su, 12, 12.78);
        Six(h30.Na, 13, 2.47);
        Six(h30.Me, 13, 8.42);
        Six(h30.Ge6, 14, 0.85);
        Assert.InRange(Math.Abs(h30.NewCrescent!.Us - zero.NewCrescent!.Us), 0, 0.02);
        Assert.InRange(Math.Abs(h30.Kur!.Us - zero.Kur!.Us), 0, 0.02);
        // A measured skyline is already seen from the eye: the height is not applied.
        var sky = new HorizonProfile(new[] { (0.0, 1.0), (180.0, 1.0) });
        var s0 = Gn10767(new LunarSixOptions { Horizon = sky }, out _);
        var s30 = Gn10767(new LunarSixOptions { Horizon = sky, ObserverHeightM = 30 }, out _);
        foreach (var (a, b) in s30.All.Zip(s0.All)) Assert.Equal(b!.Us, a!.Us, 1e-9);
    }

    [Fact]
    public void Dip_of_the_horizon()
    {
        Assert.Equal(5.6, LunarCrescent.DipDeg(10) * 60, 0.05);
        Assert.Equal(9.6, LunarCrescent.DipDeg(30) * 60, 0.05);
        Assert.Equal(0, LunarCrescent.DipDeg(0));
        Assert.Equal(0, LunarCrescent.DipDeg(-5));
        Assert.Equal(0, LunarCrescent.DipDeg(double.NaN));
    }

    // ---------------------------------------------------------------- awkward places, cancel

    [Fact]
    public void High_and_southern_latitudes_do_not_throw()
    {
        var north = new GeoLocation(65, 20, 0);
        var luns = LunarCrescent.Find(north, Ut(2000, 1, 1), Ut(2005, 1, 1), new CrescentOptions { Physical = false, DeltaTVariants = false });
        int fewest = luns.Min(l => l.Evenings.Count);
        _out.WriteLine($"65° N: {luns.Count} lunations, fewest evenings {fewest}, none {luns.Count(l => l.Evenings.Count == 0)}");
        Assert.True(luns.Count > 60);
        var starts = LunarCrescent.MonthStarts(luns, CrescentCriterion.Yallop);
        Assert.Equal(luns.Count(l => l.Evenings.Count > 0), starts.Count);
        foreach (var l in luns.Where((_, i) => i % 6 == 0))
            LunarCrescent.LunarSix(north, l.Conjunction.AddDays(2), CrescentCriterion.Yallop, null, new CrescentOptions { Physical = false });
        // Midsummer: no sunset at all, so a lunation can have no evening.
        var midsummer = LunarCrescent.Find(new GeoLocation(70, 20, 0), Ut(2001, 5, 25), Ut(2001, 7, 20), new CrescentOptions { Physical = false, DeltaTVariants = false });
        Assert.Contains(midsummer, l => l.Evenings.Count < 3);
        Assert.True(LunarCrescent.MonthStarts(midsummer, CrescentCriterion.Yallop).Count <= midsummer.Count(l => l.Evenings.Count > 0));

        var south = new GeoLocation(-45, 170, 0);
        var sl = LunarCrescent.Find(south, Ut(-3000, 1, 1), Ut(-2999, 1, 1), new CrescentOptions { Physical = false });
        Assert.True(sl.Count >= 12);
        LunarCrescent.LunarSix(south, sl[3].Conjunction.AddDays(2), CrescentCriterion.Yallop);
    }

    [Fact]
    public void Find_can_be_cancelled_and_reports_progress()
    {
        var seen = new List<double>();
        LunarCrescent.Find(CrescentRuns.Babylon0, Ut(2020, 1, 1), Ut(2020, 6, 1), new CrescentOptions { Physical = false }, p => seen.Add(p));
        Assert.Equal(1, seen[^1]);
        Assert.True(seen.Zip(seen.Skip(1)).All(p => p.Second >= p.First));

        using var cts = new CancellationTokenSource();
        Assert.ThrowsAny<OperationCanceledException>(() =>
            LunarCrescent.Find(CrescentRuns.Babylon0, Ut(2020, 1, 1), Ut(2030, 1, 1), new CrescentOptions { Physical = false },
                p => { if (p > 0.2) cts.Cancel(); }, cts.Token));
    }
}
