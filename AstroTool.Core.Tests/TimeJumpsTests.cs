using CosineKitty;
using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Tests;

/// <summary>The Time panel's steps and jumps (feature-gaps 2026-12 items 5 and 13; DECISIONS 2026-12-17 "Event-stepping time controls").</summary>
public class TimeJumpsTests
{
    private readonly ITestOutputHelper _out;
    public TimeJumpsTests(ITestOutputHelper o) => _out = o;

    private static SkyTime Ut(int y, int m, int d, int h = 0, int mi = 0, CalendarKind cal = CalendarKind.Auto) =>
        SkyTime.FromCalendar(new CalendarDate(y, m, d, h, mi, 0, cal));
    private static double JdeOf(SkyTime t) => t.Astro.tt + AstroCalendar.J2000;
    private static double Wrap180(double x) => ((x % 360) + 540) % 360 - 180;

    [Fact]
    public void Sun_longitude_matches_Meeus_example_25a_and_25b()
    {
        // Meeus, Astronomical Algorithms (2nd ed. 1998), Example 25.a: 1992 October 13.0 TD (JDE 2448908.5), apparent
        // λ☉ = 199.90895° by the low-accuracy method (good to 0.01°); Example 25.b, the same instant from VSOP87:
        // apparent λ☉ = 199°54′21.818″.
        var t = SkyTime.FromAstro(AstroTime.FromTerrestrialTime(2448908.5 - AstroCalendar.J2000));
        double lon = TimeJumps.SunLongitude(t);
        _out.WriteLine($"λ☉ {lon:F6}°");
        Assert.Equal(199.90895, lon, 0.01);
        Assert.Equal(199 + 54 / 60.0 + 21.818 / 3600, lon, 0.001);
    }

    [Fact]
    public void June_solstice_1962_matches_Meeus_example_27a()
    {
        // Meeus 1998, Example 27.a: the June solstice of 1962 at JDE 2437837.39245 (1962 June 21, 21h25m08s TD).
        var t = TimeJumps.Jump(TimeTarget.JuneSolstice, Ut(1962, 6, 1), true);
        _out.WriteLine($"{t} JDE {JdeOf(t):F5}");
        Assert.Equal(2437837.39245, JdeOf(t), 2.0 / 1440);
        // The same one going back from July, and through "go to the June solstice of 1962".
        Assert.Equal(t.Ut, TimeJumps.Jump(TimeTarget.JuneSolstice, Ut(1962, 7, 1), false).Ut, 1e-6);
        Assert.Equal(t.Ut, TimeJumps.Jump(TimeTarget.Solstice, Ut(1962, 3, 1), true).Ut, 1e-6);
        var clock = new ObserverClock(null, 0, CalendarKind.Auto, LocalClock.MeanSolar);
        var (inYear, ok) = TimeJumps.SunLongitudeInYear(1962, 90, clock);
        Assert.True(ok);
        Assert.Equal(t.Ut, inYear.Ut, 1e-6);
    }

    [Fact]
    public void Seasons_of_2000_match_the_USNO_table()
    {
        // USNO, "Earth's Seasons: Equinoxes, Solstices, Perihelion, and Aphelion, 2000–2020" (UT, to the minute):
        // equinox 20 Mar 07:35, solstice 21 Jun 01:48, equinox 22 Sep 17:27, solstice 21 Dec 13:37.
        var expected = new[] { Ut(2000, 3, 20, 7, 35), Ut(2000, 6, 21, 1, 48), Ut(2000, 9, 22, 17, 27), Ut(2000, 12, 21, 13, 37) };
        var targets = new[] { TimeTarget.MarchEquinox, TimeTarget.JuneSolstice, TimeTarget.SeptemberEquinox, TimeTarget.DecemberSolstice };
        var from = Ut(2000, 1, 1);
        for (int i = 0; i < 4; i++)
        {
            var t = TimeJumps.Jump(targets[i], from, true);
            _out.WriteLine($"{targets[i]} {t}");
            Assert.Equal(expected[i].Ut, t.Ut, 1.5 / 1440);
        }
        // Either equinox or solstice, in order.
        var eq = TimeJumps.Jump(TimeTarget.Equinox, Ut(2000, 4, 1), true);
        Assert.Equal(expected[2].Ut, eq.Ut, 1.5 / 1440);
        var sol = TimeJumps.Jump(TimeTarget.Solstice, Ut(2000, 9, 1), false);
        Assert.Equal(expected[1].Ut, sol.Ut, 1.5 / 1440);
    }

    [Fact]
    public void Seasons_of_1000_BCE_match_Meeus_table_27A()
    {
        // Meeus 1998, Table 27.A (years −1000 to +1000), with Y = year/1000, here Y = −1 (astronomical year −1000):
        // June solstice JDE0 = 1721233.25401 + 365241.72562 Y − 0.05323 Y² + 0.00907 Y³ + 0.00025 Y⁴. Meeus' periodic
        // terms (Table 27.C) move JDE0 by at most about 0.03 day, so the mean value is checked to 0.05 day.
        const double y = -1;
        double jde0 = 1721233.25401 + 365241.72562 * y - 0.05323 * y * y + 0.00907 * y * y * y + 0.00025 * y * y * y * y;
        var t = TimeJumps.Jump(TimeTarget.JuneSolstice, SkyTime.FromAstro(AstroTime.FromTerrestrialTime(jde0 - AstroCalendar.J2000 - 30)), true);
        _out.WriteLine($"{t} JDE {JdeOf(t):F5} vs JDE0 {jde0:F5}");
        Assert.Equal(jde0, JdeOf(t), 0.05);
    }

    [Theory]
    [InlineData(-1999)]
    [InlineData(-8999)]
    public void Deep_time_solstice_is_at_90_degrees_and_the_declination_maximum(int year)
    {
        var clock = new ObserverClock(null, 0, CalendarKind.Julian, LocalClock.MeanSolar);
        var (t, inYear) = TimeJumps.SunLongitudeInYear(year, 90, clock);
        var d = clock.Local(t);
        _out.WriteLine($"{AstroCalendar.YearText(year)}: June solstice {AstroCalendar.DateText(d, true)} {d.Hour:00}:{d.Minute:00} LMT (in year {inYear})");
        Assert.True(inYear);
        Assert.Equal(year, d.Year);
        Assert.Equal(90, TimeJumps.SunLongitude(t), 1e-4);
        // The Sun's declination is greatest there (true equator of date): a day either side it is lower.
        static double Dec(SkyTime s) => AE.Equator(Body.Sun, s.Astro, new Observer(0, 0, 0), EquatorEpoch.OfDate, Aberration.Corrected).dec;
        Assert.True(Dec(t) > Dec(t.AddDays(-1)) && Dec(t) > Dec(t.AddDays(1)));
        // Stepping a tropical year comes back to 90° about 365.24 days later.
        var next = TimeJumps.Step(t, TimeStep.TropicalYear, +1);
        Assert.Equal(90, TimeJumps.SunLongitude(next), 1e-4);
        Assert.InRange(next - t, 365.22, 365.26);
    }

    [Fact]
    public void Cross_quarters_are_the_Sun_at_45_degree_points_in_order()
    {
        var t = Ut(-2499, 1, 1, 0, 0, CalendarKind.Julian);
        var seen = new List<double>();
        for (int i = 0; i < 5; i++)
        {
            t = TimeJumps.Jump(TimeTarget.CrossQuarter, t, true);
            seen.Add(TimeJumps.SunLongitude(t));
        }
        _out.WriteLine(string.Join(", ", seen.Select(x => x.ToString("F4"))));
        Assert.All(seen, l =>
        {
            double m = ((l - 45) % 90 + 90) % 90;
            Assert.True(Math.Min(m, 90 - m) < 1e-3, $"λ☉ {l}");
        });
        // Consecutive ones are 90° apart in longitude.
        for (int i = 1; i < seen.Count; i++) Assert.Equal(90, ((seen[i] - seen[i - 1]) % 360 + 360) % 360, 1e-3);
        // And back again lands on the one before.
        var back = TimeJumps.Jump(TimeTarget.CrossQuarter, t, false);
        Assert.Equal(((seen[3] % 360) + 360) % 360, TimeJumps.SunLongitude(back), 1e-3);
    }

    [Theory]
    [InlineData(2026)]
    [InlineData(-1999)]
    [InlineData(-9499)]
    public void Same_phase_step_returns_to_the_same_elongation(int year)
    {
        var t = Ut(year, 5, 3, 18, 0, year < 1582 ? CalendarKind.Julian : CalendarKind.Auto);
        double phase = AE.MoonPhase(t.Astro);
        var next = TimeJumps.Step(t, TimeStep.SamePhase, +1);
        var prev = TimeJumps.Step(t, TimeStep.SamePhase, -1);
        _out.WriteLine($"{year}: phase {phase:F2}°, next +{next - t:F3} d, previous −{t - prev:F3} d");
        Assert.Equal(0, Wrap180(AE.MoonPhase(next.Astro) - phase), 1e-3);
        Assert.Equal(0, Wrap180(AE.MoonPhase(prev.Astro) - phase), 1e-3);
        // Sanity bounds only, wider than any real synodic month (about 29.26 to 29.83 days).
        Assert.InRange(next - t, 29.2, 29.9);
        Assert.InRange(t - prev, 29.2, 29.9);
        Assert.Equal(TimeJumps.MeanSynodicMonth, TimeJumps.Step(t, TimeStep.SynodicMonthMean, +1) - t, 1e-9);
    }

    [Fact]
    public void New_and_full_moon_jumps_find_the_phases_either_way()
    {
        var t = Ut(-1199, 8, 10, 0, 0, CalendarKind.Julian);
        var nm = TimeJumps.Jump(TimeTarget.NewMoon, t, true);
        var fm = TimeJumps.Jump(TimeTarget.FullMoon, t, false);
        Assert.True(nm > t && nm - t < 29.9);
        Assert.True(fm < t && t - fm < 29.9);
        Assert.Equal(0, Wrap180(AE.MoonPhase(nm.Astro)), 1e-3);
        Assert.Equal(180, AE.MoonPhase(fm.Astro), 1e-3);
        // Pressing again moves on to the next one.
        var nm2 = TimeJumps.Jump(TimeTarget.NewMoon, nm, true);
        Assert.InRange(nm2 - nm, 29.2, 29.9);
    }

    [Theory]
    [InlineData(2026)]
    [InlineData(-8999)]
    public void Sidereal_day_brings_the_stars_back(int year)
    {
        // One stellar day in UT turns the Earth once against the stars: apparent sidereal time returns to within the
        // precession of the equinox in a day (about 0.008 s) and the change of nutation.
        var t = Ut(year, 2, 1, 21, 0, year < 1582 ? CalendarKind.Julian : CalendarKind.Auto);
        var n = TimeJumps.Step(t, TimeStep.SiderealDay, +1);
        double dh = AE.SiderealTime(n.Astro) - AE.SiderealTime(t.Astro);
        dh = ((dh % 24) + 36) % 24 - 12;
        _out.WriteLine($"{year}: Δ sidereal time {dh * 3600:F4} s");
        Assert.InRange(Math.Abs(dh) * 3600, 0, 0.1);
        Assert.Equal(-TimeJumps.StellarDayUt, TimeJumps.Step(t, TimeStep.SiderealDay, -1) - t, 1e-9);
    }

    [Fact]
    public void Major_standstill_of_2025_matches_the_lunar_extremes_test()
    {
        // LunarExtremesTests (ArchaeoAuditTests.cs): Callanish, 2025: northern extreme 28.72° on 7 March, southern
        // −28.73° on 22 March. The jump searches a year either side of the node's passage of the equinox (early 2025).
        var callanish = new GeoLocation(58.1975, -6.7453, 40);
        var r = TimeJumps.Standstill(true, Ut(2023, 1, 1), callanish, true);
        var nd = AstroCalendar.FromUtDays(r.North.Time.Ut);
        _out.WriteLine($"north {r.North.DeclinationDeg:F3} {r.North.Time}, south {r.South.DeclinationDeg:F3} {r.South.Time}");
        Assert.Equal(28.72, r.North.DeclinationDeg, 0.01);
        Assert.Equal(-28.73, r.South.DeclinationDeg, 0.01);
        Assert.Equal((2025, 3, 7), (nd.Year, nd.Month, nd.Day));
        // Going back from 2030 finds the same one; going on from it finds the next, about 18.6 years later.
        var back = TimeJumps.Standstill(true, Ut(2030, 1, 1), callanish, false);
        Assert.Equal(r.North.Time.Ut, back.North.Time.Ut, 2.0 / 1440); // the extreme is refined to a minute
        var next = TimeJumps.Standstill(true, r.North.Time, callanish, true);
        Assert.InRange((next.North.Time - r.North.Time) / 365.25, 17.6, 19.6);
    }

    [Fact]
    public void Minor_standstill_of_2015_matches_the_standstill_test()
    {
        // StandstillHeliacalTests: the northern extremes of 2015 reach only 18.0°–18.8° (Stonehenge).
        var site = new GeoLocation(51.1789, -1.8262, 100);
        var r = TimeJumps.Standstill(false, Ut(2014, 1, 1), site, true);
        _out.WriteLine($"minor: north {r.North.DeclinationDeg:F3} {r.North.Time}, south {r.South.DeclinationDeg:F3} {r.South.Time}");
        Assert.InRange(r.North.DeclinationDeg, 18.0, 18.8);
        Assert.InRange(r.South.DeclinationDeg, -18.8, -18.0);
        Assert.InRange(r.North.Time.Year, 2014.5, 2016.9);
    }

    [Fact]
    public void Deep_time_major_standstill_lies_on_the_mean_limit()
    {
        // Archaeo's mean major limit ε + i; the monthly extremes swing about ±0.15° about it (its own note), so the
        // largest of the standstill lies within 0.3° of it.
        var site = new GeoLocation(51.1789, -1.8262, 100);
        var t = Ut(-2499, 1, 1, 0, 0, CalendarKind.Julian);
        var r = TimeJumps.Standstill(true, t, site, true);
        double limit = Archaeo.MeanObliquity(r.North.Time) + Archaeo.LunarInclination;
        _out.WriteLine($"2500 BCE on: north {r.North.DeclinationDeg:F3} at {r.North.Time}; ε + i = {limit:F3}");
        Assert.True(r.North.Time > t && r.North.Time - t < 19 * 365.25);
        Assert.InRange(r.North.DeclinationDeg - limit, -0.3, 0.3);
        Assert.InRange(-r.South.DeclinationDeg - limit, -0.3, 0.3);
    }

    [Fact]
    public void Risings_of_a_star_are_a_stellar_day_apart_and_bracket_the_time()
    {
        var memphis = new GeoLocation(29.85, 31.25, 20);
        var t = Ut(-1999, 7, 1, 12, 0, CalendarKind.Julian);
        var next = TimeJumps.Rising("hip:32349", t, memphis, true);
        var prev = TimeJumps.Rising("hip:32349", t, memphis, false);
        Assert.NotNull(next); Assert.NotNull(prev);
        Assert.True(prev < t && t < next);
        Assert.Equal(TimeJumps.StellarDayUt, next!.Value - prev!.Value, 0.002);
        // The Moon and Sun too; an unknown id gives nothing.
        var moon = TimeJumps.Rising("moon", t, memphis, true);
        Assert.NotNull(moon);
        Assert.InRange(moon!.Value - t, 0, 1.1);
        Assert.Null(TimeJumps.Rising("no-such-thing", t, memphis, true));
    }

    [Fact]
    public void Heliacal_rising_repeats_year_after_year()
    {
        // StandstillHeliacalTests: Sirius at Memphis rises heliacally on 8–25 July (Julian) in 2000 BCE.
        var memphis = new GeoLocation(29.85, 31.25, 20);
        var sirius = SkyCatalog.Star("hip:32349")!;
        var first = TimeJumps.HeliacalRising(sirius, Ut(-1999, 1, 1, 0, 0, CalendarKind.Julian), memphis, true)!.Value;
        var d = AstroCalendar.FromUtDays(first.Ut, CalendarKind.Julian);
        Assert.Equal((-1999, 7), (d.Year, d.Month));
        var next = TimeJumps.HeliacalRising(sirius, first, memphis, true)!.Value;
        var back = TimeJumps.HeliacalRising(sirius, next, memphis, false)!.Value;
        _out.WriteLine($"{first} → {next} → back {back}");
        Assert.InRange(next - first, 362, 368);
        Assert.Equal(first.Ut, back.Ut, 1e-6);
    }

    [Theory]
    [InlineData(90.0, "at the June solstice")]
    [InlineData(109.62, "19.6° after the June solstice")]
    [InlineData(355.0, "5.0° before the March equinox")]
    [InlineData(45.0, "45.0° after the March equinox")]
    [InlineData(135.0, "45.0° after the June solstice")]
    [InlineData(314.0, "44.0° after the December solstice")]
    [InlineData(316.0, "44.0° before the March equinox")]
    public void Season_text(double lon, string expected) => Assert.Equal(expected, TimeJumps.SeasonText(lon));
}
