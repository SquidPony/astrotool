using CosineKitty;
using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// Greek-letter phenomena of the planets (<see cref="PlanetPhenomena"/>). Sources and harness values: DECISIONS.md,
/// "Babylonian calendar, Lunar Six dip, planetary Greek-letter phenomena (Opus round 8)", its "Modern check", and
/// "Source check 2" (NAOJ 2024–25 for oppositions and conjunctions; stations are in ecliptic longitude, which no
/// almanac lists, so those times are the harness's own and pin a regression only).
/// </summary>
public class PlanetPhenomenaTests
{
    private readonly ITestOutputHelper _out;
    public PlanetPhenomenaTests(ITestOutputHelper o) => _out = o;

    private static readonly GeoLocation London = new(51.48, 0, 0);
    private static readonly GeoLocation Babylon = BabylonianCalendar.Babylon;
    private static readonly PlanetPhenomenaOptions Arcus = new() { Rule = PlanetVisibilityRule.ArcusVisionis };

    private static SkyTime Gregorian(int y, int m, int d, int h = 0, int min = 0) =>
        new(AstroCalendar.UtDays(new CalendarDate(y, m, d, h, min, 0, CalendarKind.Gregorian)));
    private static SkyTime JulianNewYear(int y) => new(AstroCalendar.UtDays(new CalendarDate(y, 1, 1, 0, 0, 0, CalendarKind.Julian)));

    private void AssertNear(List<PlanetPhenomenon> list, PlanetPhase kind, SkyTime want, double minutes, string what)
    {
        var p = list.Where(x => x.Kind == kind).OrderBy(x => Math.Abs(x.Time.Ut - want.Ut)).FirstOrDefault();
        Assert.NotNull(p);
        double d = (p!.Time.Ut - want.Ut) * 1440;
        var c = AstroCalendar.FromUtDays(p.Time.Ut, CalendarKind.Gregorian);
        _out.WriteLine($"{what}: {c.Year}-{c.Month:00}-{c.Day:00} {c.Hour:00}:{c.Minute:00} UT, {d:+0.0;-0.0} min");
        Assert.InRange(d, -minutes, minutes);
    }

    [Fact]
    public void Oppositions_and_conjunctions_2024_25_match_NAOJ()
    {
        var a = Gregorian(2024, 6, 1);
        var b = Gregorian(2025, 6, 1);
        var mars = PlanetPhenomena.Find(Body.Mars, London, a, b, Arcus);
        var jup = PlanetPhenomena.Find(Body.Jupiter, London, a, b, Arcus);
        var sat = PlanetPhenomena.Find(Body.Saturn, London, a, b, Arcus);
        var ven = PlanetPhenomena.Find(Body.Venus, London, a, b, Arcus);
        // NAOJ Calendar and Ephemeris Office, "Celestial phenomena" 2024/2025 (UT); ours within 1–3 min in the harness.
        AssertNear(mars, PlanetPhase.Opposition, Gregorian(2025, 1, 16, 2, 39), 5, "Mars ☍");
        AssertNear(jup, PlanetPhase.Opposition, Gregorian(2024, 12, 7, 20, 58), 5, "Jupiter ☍");
        AssertNear(sat, PlanetPhase.Opposition, Gregorian(2024, 9, 8, 4, 35), 5, "Saturn ☍");
        AssertNear(ven, PlanetPhase.InferiorConjunction, Gregorian(2025, 3, 23, 1, 8), 5, "Venus inferior ☌");

        // Stations in apparent ecliptic longitude (harness values; almanacs list stations in right ascension).
        AssertNear(mars, PlanetPhase.FirstStation, Gregorian(2024, 12, 6, 23, 33), 10, "Mars Φ");
        AssertNear(mars, PlanetPhase.SecondStation, Gregorian(2025, 2, 24, 2, 1), 10, "Mars Ψ");
        AssertNear(jup, PlanetPhase.FirstStation, Gregorian(2024, 10, 9, 7, 4), 10, "Jupiter Φ");
        AssertNear(jup, PlanetPhase.SecondStation, Gregorian(2025, 2, 4, 9, 39), 10, "Jupiter Ψ");
        AssertNear(sat, PlanetPhase.FirstStation, Gregorian(2024, 6, 29, 19, 7), 10, "Saturn Φ");
        AssertNear(sat, PlanetPhase.SecondStation, Gregorian(2024, 11, 15, 14, 27), 10, "Saturn Ψ");
        AssertNear(ven, PlanetPhase.FirstStation, Gregorian(2025, 3, 2, 0, 31), 10, "Venus Φ");
        AssertNear(ven, PlanetPhase.SecondStation, Gregorian(2025, 4, 13, 1, 2), 10, "Venus Ψ");
    }

    [Fact]
    public void Saturn_and_Venus_first_appearances_at_Babylon()
    {
        var cal = new BabylonianCalendar();
        // Saturn Γ SE 126: record 22 XII (ideal 21; Gray 2009 appendix B); ours by Ptolemy's arcus visionis 21 XII.
        var sat = PlanetPhenomena.Find(Body.Saturn, Babylon, JulianNewYear(-185), JulianNewYear(-183), Arcus);
        var g = sat.Where(p => p.Kind == PlanetPhase.FirstMorning && !p.Missing)
            .Select(p => (p, d: cal.DateOf(p.Time))).First(x => x.d is { Year.SeYear: 126 });
        _out.WriteLine($"Saturn Γ {g.d!.Short}");
        Assert.Equal((21, 12, false), (g.d.Day, g.d.Month, g.d.Intercalary));

        // Venus Γ SE 192: record around 25 I; ours (arcus visionis 5°) 20 I.
        var ven = PlanetPhenomena.Find(Body.Venus, Babylon, JulianNewYear(-119), JulianNewYear(-117), Arcus);
        var v = ven.Where(p => p.Kind == PlanetPhase.FirstMorning && !p.Missing)
            .Select(p => (p, d: cal.DateOf(p.Time))).First(x => x.d is { Year.SeYear: 192, Month: 1 });
        _out.WriteLine($"Venus Γ {v.d!.Short}");
        Assert.InRange(v.d.Day, 20, 30);
        Assert.False(v.d.Intercalary);
    }

    [Theory]
    [InlineData(Body.Mars)]
    [InlineData(Body.Jupiter)]
    [InlineData(Body.Saturn)]
    public void Outer_planet_synodic_cycle_runs_in_order(Body planet)
    {
        var list = PlanetPhenomena.Find(planet, Babylon, JulianNewYear(-300), JulianNewYear(planet == Body.Mars ? -294 : -296), Arcus);
        var order = new[] { PlanetPhase.LastEvening, PlanetPhase.Conjunction, PlanetPhase.FirstMorning, PlanetPhase.FirstStation,
            PlanetPhase.AcronychalRising, PlanetPhase.Opposition, PlanetPhase.SecondStation };
        var seq = list.Where(p => !p.Missing).Select(p => p.Kind).ToList();
        _out.WriteLine(string.Join(" ", list.Select(p => p.Letter)));
        Assert.DoesNotContain(list, p => p.Missing);
        int start = seq.IndexOf(PlanetPhase.LastEvening);
        Assert.True(start >= 0);
        int cycles = 0;
        for (int i = start; i + order.Length <= seq.Count; i += order.Length)
        {
            Assert.Equal(order, seq.Skip(i).Take(order.Length));
            cycles++;
        }
        Assert.True(cycles >= 2, $"{cycles} whole cycles");
        // What precedes the first Ω is the tail of a cycle, also in order.
        var head = seq.Take(start).ToList();
        Assert.Equal(order.Skip(order.Length - head.Count), head);
    }

    [Fact]
    public void Mercury_apparition_without_a_visible_day_gives_a_not_seen_row()
    {
        // Physical rule at London: some of Mercury's apparitions there are never seen.
        var list = PlanetPhenomena.Find(Body.Mercury, London, Gregorian(2024, 1, 1), Gregorian(2026, 1, 1),
            new PlanetPhenomenaOptions { Rule = PlanetVisibilityRule.Physical });
        var missing = list.Where(p => p.Missing).ToList();
        foreach (var m in missing) _out.WriteLine($"{m.Letter} {AstroCalendar.FromUtDays(m.Time.Ut)}: {m.Note}");
        Assert.NotEmpty(missing);
        Assert.All(missing, m =>
        {
            Assert.True(m.IsVisibility);
            Assert.Contains("not seen", m.Note);
            Assert.Contains("apparition without a visible day", m.Note);
            Assert.Null(m.SunAltDeg);
            Assert.Null(m.MarginMag);
        });
        // Every apparition still has a row of each kind: seen or "not seen".
        foreach (var k in new[] { PlanetPhase.FirstEvening, PlanetPhase.LastEvening, PlanetPhase.FirstMorning, PlanetPhase.LastMorning })
            Assert.True(list.Count(p => p.Kind == k) >= 5, $"{k}");
    }

    private (int Vis, int Moved, int Lost) DeltaTRun(int y0, int years)
    {
        var opts = Arcus with { Conjunctions = false };
        var a = JulianNewYear(y0);
        var b = JulianNewYear(y0 + years);
        double sigma = DeltaT.CautiousSigmaSeconds((a.Ut + b.Ut) / 2);
        int vis = 0, moved = 0, lost = 0;
        foreach (var pl in PlanetPhenomena.Planets)
        {
            var found = PlanetPhenomena.Find(pl, Babylon, a, b, opts);
            var sh = PlanetPhenomena.DeltaTDayShifts(pl, Babylon, a, b, found, sigma, opts);
            vis += sh.Count;
            moved += sh.Values.Count(v => v.Minus is not null and not 0 || v.Plus is not null and not 0);
            lost += sh.Values.Count(v => v.Minus == null || v.Plus == null);
        }
        _out.WriteLine($"{y0}..{y0 + years}: σ {sigma:F0} s, {vis} visibilities, {moved} move a day, {lost} lost");
        return (vis, moved, lost);
    }

    // Harness (all five planets, 20 years each): −300 σ 119 s, none of 445 visibilities moves; −1500 σ 1,869 s, 3–5 %
    // move by a day, none lost. Seven years each here, to keep each test near 10 s.
    [Fact]
    public void DeltaT_sigma_moves_no_visibility_at_300_BCE()
    {
        var r = DeltaTRun(-300, 7);
        Assert.True(r.Vis > 100);
        Assert.Equal(0, r.Moved);
        Assert.Equal(0, r.Lost);
    }

    [Fact]
    public void DeltaT_sigma_moves_a_few_visibilities_a_day_at_1500_BCE()
    {
        var r = DeltaTRun(-1500, 7);
        Assert.True(r.Vis > 100);
        Assert.Equal(0, r.Lost);
        Assert.InRange(r.Moved, 1, (int)Math.Ceiling(0.08 * r.Vis));
    }
}
