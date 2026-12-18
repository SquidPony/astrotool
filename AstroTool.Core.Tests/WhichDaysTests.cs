using CosineKitty;
using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>Sightline panel › "Which days?" (feature-gaps 2026-12 item 5; DECISIONS 2026-12-17 "My lines, bearings, which days").</summary>
public class WhichDaysTests
{
    private readonly ITestOutputHelper _out;
    public WhichDaysTests(ITestOutputHelper o) => _out = o;

    private static SkyTime Ut(int y, int m, int d, int h = 0, int mi = 0) => SkyTime.FromCalendar(new CalendarDate(y, m, d, h, mi, 0, CalendarKind.Auto));
    private static readonly ObserverClock Greenwich = new(null, 0, CalendarKind.Auto, LocalClock.MeanSolar);
    private static readonly GeoLocation Gw = new(51.4769, 0);

    [Fact]
    public void Sun_declination_matches_Meeus_example_25a()
    {
        // Meeus, Astronomical Algorithms (2nd ed. 1998) Example 25.a (24.a in the 1st ed.): 1992 Oct 13.0 TD,
        // apparent δ☉ = −7°47′06″ by the low-accuracy method (good to 0.01°).
        var t = SkyTime.FromAstro(AstroTime.FromTerrestrialTime(2448908.5 - AstroCalendar.J2000));
        double dec = WhichDays.SunDeclination(t);
        _out.WriteLine($"δ☉ {dec:F5}°");
        Assert.Equal(-(7 + 47 / 60.0 + 6 / 3600.0), dec, 0.01);
    }

    [Fact]
    public void Finds_Meeus_25a_date_from_its_declination()
    {
        var at = SkyTime.FromAstro(AstroTime.FromTerrestrialTime(2448908.5 - AstroCalendar.J2000));
        double dec = -(7 + 47 / 60.0 + 6 / 3600.0);
        var days = WhichDays.Sun(dec, dec, dec, 1992, Greenwich, Gw, rising: true);
        foreach (var d in days) _out.WriteLine($"{d.Crossing} inc {d.Increasing} event {d.Event} δ {d.SunDecDeg:F3} λ {d.SunLonDeg:F2}");
        Assert.Equal(2, days.Count); // late February and mid October
        var oct = days.Single(d => !d.Increasing);
        // 0.01° of declination is about 40 minutes of time in October (the Sun moves about 0.39° a day).
        Assert.Equal(at.Ut, oct.Crossing.Ut, 0.05);
        Assert.Equal(13, Greenwich.Local(oct.Event).Day);
        Assert.Equal(10, Greenwich.Local(oct.Event).Month);
    }

    [Fact]
    public void Equinox_declination_meets_the_USNO_equinoxes_of_2000()
    {
        // USNO, Earth's Seasons 2000–2020 (UT, to the minute): equinoxes 20 Mar 07:35 and 22 Sep 17:27. At the equinox
        // (λ☉ = 0° or 180°) the Sun's declination is zero to within its ecliptic latitude (under 1″, a few seconds of time).
        var days = WhichDays.Sun(0, -0.5, 0.5, 2000, Greenwich, Gw, rising: true);
        foreach (var d in days) _out.WriteLine($"{d.Crossing} event {d.Event} δ {d.SunDecDeg:F3} λ {d.SunLonDeg:F2} range {d.RangeFrom}–{d.RangeTo}");
        Assert.Equal(2, days.Count);
        Assert.Equal(Ut(2000, 3, 20, 7, 35).Ut, days[0].Crossing.Ut, 2.0 / 1440);
        Assert.Equal(Ut(2000, 9, 22, 17, 27).Ut, days[1].Crossing.Ut, 2.0 / 1440);
        foreach (var d in days)
        {
            Assert.True(d.HasEvent);
            Assert.True(Math.Abs(d.Event - d.Crossing) < 0.75);
            Assert.True(Math.Abs(d.SunDecDeg) <= 0.21); // the nearer of two sunrises: at most half a day's change (0.4°)
            Assert.False(d.TakesInSolstice);
            // The ± range: the sunrises with δ in −0.5…+0.5, each side of the equinox.
            Assert.NotNull(d.RangeFrom); Assert.NotNull(d.RangeTo);
            Assert.InRange(WhichDays.SunDeclination(d.RangeFrom!.Value), -0.5, 0.5);
            Assert.InRange(WhichDays.SunDeclination(d.RangeTo!.Value), -0.5, 0.5);
            // The same sunrise found searching forwards and backwards can differ by a fraction of a second.
            Assert.True(d.RangeFrom.Value.Ut - 1e-4 <= d.Event.Ut && d.Event.Ut <= d.RangeTo.Value.Ut + 1e-4);
            // ±0.5° at 0.395° a day is 2.5 days: two or three sunrises, one or two days apart.
            Assert.InRange(d.RangeTo.Value - d.RangeFrom.Value, 0.9, 2.1);
        }
        Assert.Equal(0, Math.Abs(((days[0].SunLonDeg + 180) % 360) - 180), 0.5);
        Assert.Equal(180, days[1].SunLonDeg, 0.5);
    }

    [Fact]
    public void Near_the_solstice_two_dates_either_side_and_none_beyond_it()
    {
        // USNO: June solstice 2000 at 21 Jun 01:48 UT.
        var sol = Ut(2000, 6, 21, 1, 48);
        var days = WhichDays.Sun(23.0, 22.9, 23.1, 2000, Greenwich, Gw, rising: true);
        foreach (var d in days) _out.WriteLine($"{d.Crossing} inc {d.Increasing} λ {d.SunLonDeg:F2}");
        var pair = days.Where(d => Math.Abs(d.Crossing - sol) < 60).ToList();
        Assert.Equal(2, pair.Count);
        Assert.True(pair[0].Increasing && !pair[1].Increasing);
        Assert.Equal(sol - pair[0].Crossing, pair[1].Crossing - sol, 1.0);
        // Above the year's greatest declination: no date.
        Assert.Empty(WhichDays.Sun(23.5, 23.5, 23.5, 2000, Greenwich, Gw, rising: true).Where(d => Math.Abs(d.Crossing - sol) < 60));
        // A range that takes in the solstice is one stretch for both dates.
        var wide = WhichDays.Sun(23.4, 23.3, 23.6, 2000, Greenwich, Gw, rising: true).Where(d => Math.Abs(d.Crossing - sol) < 60).ToList();
        Assert.Equal(2, wide.Count);
        Assert.All(wide, d => Assert.True(d.TakesInSolstice));
        Assert.Equal(wide[0].RangeFrom!.Value.Ut, wide[1].RangeFrom!.Value.Ut, 1e-9);
    }

    [Fact]
    public void Greatest_declination_of_2000_is_the_obliquity()
    {
        // Mean obliquity at J2000: 23°26′21.448″ (Meeus 1998 eq. 22.2). The Sun's greatest apparent declination is the
        // true obliquity, which differs from the mean by the nutation in obliquity, |Δε| ≤ 9.2″ (0.0026°).
        var (min, max) = WhichDays.SunExtremes(2000, Greenwich);
        _out.WriteLine($"{min:F5} {max:F5}");
        double e0 = 23 + 26 / 60.0 + 21.448 / 3600;
        Assert.Equal(e0, max, 0.003);
        Assert.Equal(-e0, min, 0.003);
    }

    [Fact]
    public void Moon_reach_follows_the_standstill_limits()
    {
        var t = new SkyTime(0); // J2000: ε = 23.439°, so ε − i = 18.294°, ε + i = 28.584°
        double e = Archaeo.MeanObliquity(t);
        var every = WhichDays.Moon(-18.0, t);
        Assert.True(every.EveryMonth);
        var major = WhichDays.Moon(28.5, t);
        Assert.True(major.AtMajorOnly && !major.WobbleOnly);
        double expectYears = Math.Acos((28.5 - e) / Archaeo.LunarInclination) * 180 / Math.PI / 19.3413;
        Assert.Equal(expectYears, major.YearsEitherSide, 1e-9);
        Assert.True(major.YearsEitherSide is > 0.3 and < 0.8);
        Assert.True(WhichDays.Moon(e + Archaeo.LunarInclination + 0.1, t).WobbleOnly);
        Assert.True(WhichDays.Moon(29.0, t).Never);
        // Halfway between the standstills (cos Ω = 0) the extremes are ε: reached for a quarter cycle either side.
        Assert.Equal(18.6 / 4, WhichDays.Moon(e, t).YearsEitherSide, 0.05);
    }
}
