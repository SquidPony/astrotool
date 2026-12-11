using CosineKitty;
using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Tests;

/// <summary>
/// The Babylonian calendar (Parker and Dubberstein's intercalations, months from our own first crescent) and the
/// Babylonian sidereal zodiac. Expected values and their sources: DECISIONS.md, "Babylonian calendar, Lunar Six dip,
/// planetary Greek-letter phenomena (Opus round 8)" and "Babylonian zodiac, Goal-Year texts (Opus round 9)".
/// P&amp;D's table (via van Gent's converter) is in Fixtures/babylonian/pd-months.txt, used only to check.
/// </summary>
public class BabylonianCalendarTests
{
    private readonly ITestOutputHelper _out;
    public BabylonianCalendarTests(ITestOutputHelper o) => _out = o;

    private const long FirstTableLunation = -32464; // P&D's Nisannu of SE −314 (5 April 626 BCE)
    private const double BabylonLon = 44.42;

    /// <summary>One month of P&amp;D: SE year, month 1–12, intercalary flag, JDN of day 1 (their Julian date).</summary>
    internal sealed record PdMonth(int Se, int Month, bool Intercalary, long Jdn);

    private static List<PdMonth>? _pd;

    internal static List<PdMonth> ParkerDubberstein()
    {
        if (_pd != null) return _pd;
        var list = new List<PdMonth>();
        foreach (var raw in File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Fixtures", "babylonian", "pd-months.txt")))
        {
            if (raw.StartsWith('#') || raw.Trim().Length == 0) continue;
            var f = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(long.Parse).ToArray();
            int se = (int)f[0], x = (int)f[1];
            long jdn = f[2];
            var labels = new List<(int, bool)>();
            for (int m = 1; m <= 12; m++)
            {
                labels.Add((m, false));
                if (m == x) labels.Add((m, true));
            }
            for (int i = 0; i < labels.Count; i++)
            {
                list.Add(new PdMonth(se, labels[i].Item1, labels[i].Item2, jdn));
                if (i < labels.Count - 1) jdn += f[3 + i];
            }
        }
        return _pd = list;
    }

    private static SkyTime LocalJulian(int y, int m, int d, double hour) =>
        new(AstroCalendar.UtDays(new CalendarDate(y, m, d, 0, 0, 0, CalendarKind.Julian)) + hour / 24 - BabylonLon / 360);

    [Fact]
    public void Fixture_has_all_8670_months_of_the_table()
    {
        var pd = ParkerDubberstein();
        Assert.Equal(8670, pd.Count);
        Assert.Equal(1492871, pd[0].Jdn); // 5 April 626 BCE
        Assert.Equal((-314, 1), (pd[0].Se, pd[0].Month));
        Assert.Equal(386, pd[^1].Se);
    }

    [Fact]
    public void Label_gives_Parker_Dubbersteins_year_and_month_for_every_month()
    {
        var pd = ParkerDubberstein();
        int bad = 0;
        for (int i = 0; i < pd.Count; i++)
        {
            var (y, m, ic) = BabylonianCalendar.Label(FirstTableLunation + i);
            if (y.SeYear != pd[i].Se || m != pd[i].Month || ic != pd[i].Intercalary)
            {
                if (bad++ < 10) _out.WriteLine($"lunation {FirstTableLunation + i}: P&D SE {pd[i].Se} {pd[i].Month}{(pd[i].Intercalary ? "₂" : "")}, ours SE {y.SeYear} {m}{(ic ? "₂" : "")}");
            }
        }
        Assert.Equal(0, bad);
    }

    [Fact]
    public void Day_one_by_Schoch_agrees_with_Parker_Dubberstein()
    {
        // P&D's Julian date of day 1 is the day after the evening that begins it. Every 6th SE year (a sixth of the
        // table, to keep the test near 10 s): harness over all 8,670 months gave 93.6 % the same, 439 a day early,
        // 115 a day late, 2 by two days.
        var pd = ParkerDubberstein();
        var cal = new BabylonianCalendar();
        var hist = new SortedDictionary<int, int>();
        int n = 0;
        for (int i = 0; i < pd.Count; i++)
        {
            if (((pd[i].Se % 6) + 6) % 6 != 0) continue;
            var s = cal.MonthOf(FirstTableLunation + i);
            Assert.NotNull(s);
            long eveningJdn = (long)Math.Floor(s!.Sighting.SunEvent.Ut + BabylonLon / 360 + 2451545.0 + 0.5);
            int diff = (int)(eveningJdn + 1 - pd[i].Jdn);
            hist[diff] = hist.GetValueOrDefault(diff) + 1;
            n++;
        }
        _out.WriteLine($"{n} months; ours − P&D: " + string.Join(", ", hist.Select(kv => $"{kv.Key:+0;-0;0}: {kv.Value}")));
        Assert.True(hist.GetValueOrDefault(0) >= 0.93 * n, $"same day in {hist.GetValueOrDefault(0)} of {n}");
        Assert.All(hist.Keys, d => Assert.InRange(d, -2, 2));
    }

    [Fact]
    public void DateOf_random_instants_agrees_with_Parker_Dubberstein()
    {
        // Harness: 93.4 % of 3,000 random instants; here 250 (seeded), so allow a few per cent of sampling noise.
        var pd = ParkerDubberstein();
        var cal = new BabylonianCalendar();
        var obs = new Observer(32.55, BabylonLon, 0);
        var rnd = new Random(7);
        int same = 0, n = 0;
        for (int r = 0; r < 250; r++)
        {
            int i = rnd.Next(0, pd.Count - 1);
            double ut = pd[i].Jdn - 2451545.0 - 0.5 - BabylonLon / 360 + rnd.NextDouble() * (pd[i + 1].Jdn - pd[i].Jdn);
            var bd = cal.DateOf(new SkyTime(ut));
            Assert.NotNull(bd);
            // P&D's day: the local civil date, + 1 after that evening's sunset.
            long jdn = (long)Math.Floor(ut + 2451545.0 + BabylonLon / 360 + 0.5);
            var ss = AE.SearchRiseSet(Body.Sun, obs, Direction.Set, new AstroTime(jdn - 2451545.0 - 0.5 - BabylonLon / 360), 1)!;
            if (ut >= ss.ut) jdn++;
            int k = pd.FindLastIndex(p => p.Jdn <= jdn);
            int pdDay = (int)(jdn - pd[k].Jdn + 1);
            n++;
            if (bd!.Year.SeYear == pd[k].Se && bd.Month == pd[k].Month && bd.Intercalary == pd[k].Intercalary && bd.Day == pdDay) same++;
        }
        _out.WriteLine($"same as P&D: {same} of {n} ({100.0 * same / n:F1} %)");
        Assert.True(same >= 0.89 * n, $"{same} of {n}");
    }

    [Fact]
    public void A_day_begins_at_sunset()
    {
        var cal = new BabylonianCalendar();
        var obs = new Observer(32.55, BabylonLon, 0);
        var noon = LocalJulian(-567, 4, 28, 12);
        var set = AE.SearchRiseSet(Body.Sun, obs, Direction.Set, noon.Astro, 1)!;
        var before = cal.DateOf(new SkyTime(set.ut - 10.0 / 1440))!;
        var after = cal.DateOf(new SkyTime(set.ut + 10.0 / 1440))!;
        _out.WriteLine($"10 min before sunset {before.Short}, after {after.Short}");
        Assert.Equal(before.Day + 1, after.Day);
        Assert.Equal(before.Month, after.Month);
        Assert.Equal(set.ut, after.DayStart.Ut, 1e-4);
    }

    [Fact]
    public void DateOf_known_dates()
    {
        var cal = new BabylonianCalendar();
        // P&D: 23 April 568 BCE = 1 Nisannu, Nebuchadnezzar II year 37 (VAT 4956).
        var a = cal.DateOf(LocalJulian(-567, 4, 23, 12))!;
        _out.WriteLine(a.Long);
        Assert.Equal((1, 1, false), (a.Day, a.Month, a.Intercalary));
        Assert.Equal("Nebuchadnezzar II 37", a.Year.Reign);
        Assert.Equal(-256, a.Year.SeYear);

        // 3 April 311 BCE = 1 Nisannu SE 1.
        var b = cal.DateOf(LocalJulian(-310, 4, 3, 12))!;
        _out.WriteLine(b.Long);
        Assert.Equal((1, 1, false, 1), (b.Day, b.Month, b.Intercalary, b.Year.SeYear));

        // 20 Sept 331 BCE 22h (the lunar eclipse before Gaugamela): 14 Ulūlu, Darius III year 5 as P&D (the Diary says 13).
        var c = cal.DateOf(LocalJulian(-330, 9, 20, 22))!;
        _out.WriteLine(c.Long);
        Assert.Equal((14, 6, false), (c.Day, c.Month, c.Intercalary));
        Assert.Equal("Darius III 5", c.Year.Reign);
    }

    [Fact]
    public void YearInfo_follows_the_table_the_cycle_and_its_exceptions()
    {
        Assert.Equal(12, BabylonianCalendar.YearInfo(-134).IntercalaryAfter);
        Assert.Equal(12, BabylonianCalendar.YearInfo(-115).IntercalaryAfter);
        Assert.Equal(12, BabylonianCalendar.YearInfo(-73).IntercalaryAfter);
        Assert.Null(BabylonianCalendar.YearInfo(-72).IntercalaryAfter);
        // The cycle itself would put Ulūlu II in −134 and −115 (≡ 18 mod 19).
        Assert.Equal(6, BabylonianCalendar.CycleIntercalation(-134));
        Assert.Equal(BabylonianYearBasis.Cycle, BabylonianCalendar.YearInfo(387).Basis);
        Assert.Equal(BabylonianYearBasis.Table, BabylonianCalendar.YearInfo(386).Basis);
        Assert.Equal(BabylonianYearBasis.Table, BabylonianCalendar.YearInfo(-314).Basis);
        Assert.Equal(BabylonianYearBasis.Estimated, BabylonianCalendar.YearInfo(-315).Basis);
        Assert.Equal(12, BabylonianCalendar.CycleIntercalation(1));
        Assert.Equal(6, BabylonianCalendar.CycleIntercalation(18));
        Assert.Null(BabylonianCalendar.CycleIntercalation(2));
    }

    [Fact]
    public void Before_the_table_years_have_12_or_13_months_and_Nisannu_near_the_equinox()
    {
        for (int se = -700; se < BabylonianCalendar.FirstTableYear; se++)
        {
            long n0 = BabylonianCalendar.NisannuLunation(se), n1 = BabylonianCalendar.NisannuLunation(se + 1);
            if (se + 1 < BabylonianCalendar.FirstTableYear) Assert.InRange(n1 - n0, 12, 13);
            double meanConjTt = 5.09766 + 29.530588861 * n0;
            var from = new AstroTime(AstroCalendar.UtDays(new CalendarDate(se - 311, 2, 1, 0, 0, 0, CalendarKind.Julian)));
            double eqTt = AE.SearchSunLongitude(0, from, 120)!.tt;
            Assert.InRange(meanConjTt - eqTt, -8.4 - 1e-6, 21.1 + 0.05);
        }
    }

    [Fact]
    public void Months_run_on_across_626_BCE_without_a_gap_or_a_repeat()
    {
        (int Se, int Pos)? prev = null;
        int prevCount = 0;
        for (long k = FirstTableLunation - 40; k <= FirstTableLunation + 40; k++)
        {
            var (y, m, ic) = BabylonianCalendar.Label(k);
            int pos = m + ((ic || (y.IntercalaryAfter is { } x && m > x)) ? 1 : 0); // 1-based place in the year
            if (prev is { } p)
            {
                if (y.SeYear == p.Se) Assert.True(pos == p.Pos + 1, $"lunation {k}: SE {y.SeYear} place {pos} after {p.Pos}");
                else
                {
                    Assert.Equal(p.Se + 1, y.SeYear);
                    Assert.Equal(1, pos);
                    Assert.True(p.Pos >= 12 || p.Se == BabylonianCalendar.FirstTableYear - 1, $"year SE {p.Se} ended after {p.Pos} months");
                }
            }
            prev = (y.SeYear, pos);
            prevCount++;
        }
        Assert.Equal(81, prevCount);
        Assert.Equal((-314, 1, false), (BabylonianCalendar.Label(FirstTableLunation).Year.SeYear, BabylonianCalendar.Label(FirstTableLunation).Month, BabylonianCalendar.Label(FirstTableLunation).Intercalary));
    }

    [Fact]
    public void MonthLunation_and_the_lunation_of_a_date()
    {
        Assert.Equal(BabylonianCalendar.NisannuLunation(1), BabylonianCalendar.MonthLunation(1, 1, false));
        // SE 1 has Addaru II (1 mod 19): XII₂ is the lunation after XII.
        Assert.Equal(12, BabylonianCalendar.YearInfo(1).IntercalaryAfter);
        Assert.Equal(BabylonianCalendar.MonthLunation(1, 12, false) + 1, BabylonianCalendar.MonthLunation(1, 12, true));
        Assert.Equal(BabylonianCalendar.NisannuLunation(2), BabylonianCalendar.MonthLunation(1, 12, true) + 1);
        // SE 2 has no second month: VI₂ is taken as VI.
        Assert.Null(BabylonianCalendar.YearInfo(2).IntercalaryAfter);
        Assert.Equal(BabylonianCalendar.MonthLunation(2, 6, false), BabylonianCalendar.MonthLunation(2, 6, true));

        var cal = new BabylonianCalendar();
        var d = cal.DateOf(LocalJulian(-567, 5, 3, 22))!;
        var start = cal.MonthOf(d.Lunation)!;
        Assert.Equal(start.Sighting.SunEvent.Ut, d.MonthStart.Ut, 1e-9);
        var (y, m, ic) = BabylonianCalendar.Label(d.Lunation);
        Assert.Equal((d.Year.SeYear, d.Month, d.Intercalary), (y.SeYear, m, ic));
    }

    // ---------------------------------------------------------------- zodiac

    private static SkyTime JulianNewYear(int y) => new(AstroCalendar.UtDays(new CalendarDate(y, 1, 1, 0, 0, 0, CalendarKind.Julian)));

    [Fact]
    public void Spica_in_the_Babylonian_zodiac()
    {
        // Swiss Ephemeris documentation (astro.com, read 2026-12-10): Spica at −100 Britton 29°15′02″, Huber 29°07′59″ of
        // ABSIN; at year 0 Britton 29°14′58″. Tolerance 0.2′ (our star place against theirs).
        var spica = SkyCatalog.Star("hip:65474")!;
        foreach (var (year, norm, want) in new[]
                 {
                     (-100, ZodiacNorm.Britton2010, 29 + 15 / 60.0 + 2 / 3600.0),
                     (-100, ZodiacNorm.Huber1958, 29 + 7 / 60.0 + 59 / 3600.0),
                     (0, ZodiacNorm.Britton2010, 29 + 14 / 60.0 + 58 / 3600.0),
                 })
        {
            var t = JulianNewYear(year);
            var (lon, _) = CloseApproaches.EclipticOfDate(spica, t);
            var p = BabylonianZodiac.Place(lon, t.Ut, norm);
            _out.WriteLine($"{year} {norm}: {p.Degree:F4}° {p.Logogram} (want {want:F4})");
            Assert.Equal(5, p.Sign); // ABSIN
            Assert.Equal("ABSIN", p.Logogram);
            Assert.InRange((p.Degree - want) * 60, -0.2, 0.2);
        }
    }

    [Fact]
    public void Zodiac_offset_and_wrap()
    {
        Assert.Equal(3.20, BabylonianZodiac.OffsetDeg(JulianNewYear(0).Ut), 0.002);
        Assert.Equal(4.58, BabylonianZodiac.OffsetDeg(JulianNewYear(-100).Ut), 0.005);
        Assert.Equal(3.084, BabylonianZodiac.OffsetDeg(JulianNewYear(0).Ut, ZodiacNorm.Huber1958), 0.002);
        Assert.Equal(4 + 28 / 60.0, BabylonianZodiac.OffsetDeg(JulianNewYear(-100).Ut, ZodiacNorm.Huber1958), 0.002);

        double ut = JulianNewYear(0).Ut;
        var p = BabylonianZodiac.Place(359.9, ut);
        Assert.Equal(0, p.Sign);
        Assert.Equal("ḪUN", p.Logogram);
        Assert.Equal(359.9 + 3.20 - 360, p.Degree, 0.01);
        for (double l = 0; l < 360; l += 7.3)
        {
            var q = BabylonianZodiac.Place(l, ut);
            Assert.InRange(q.Sign, 0, 11);
            Assert.InRange(q.Degree, 0, 30);
        }
    }
}
