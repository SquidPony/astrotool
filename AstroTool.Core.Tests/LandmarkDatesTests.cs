using CosineKitty;
using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>"When does the Sun (Moon) sit on that landmark?" (DECISIONS 2026-12-21 "Sun/Moon on a landmark (W41)").</summary>
public class LandmarkDatesTests
{
    private readonly ITestOutputHelper _out;
    public LandmarkDatesTests(ITestOutputHelper o) => _out = o;

    private static readonly GeoLocation Stonehenge = new(51.1789, -1.8262, 100);
    private static readonly ObserverClock StonehengeClock = new(null, Stonehenge.LongitudeDeg, CalendarKind.Auto, LocalClock.MeanSolar);
    private static readonly ObserverClock Greenwich = new(null, 0, CalendarKind.Auto, LocalClock.MeanSolar);
    private static readonly GeoLocation Gw = new(51.4769, 0);

    private void Show(LandmarkResult r)
    {
        _out.WriteLine(LandmarkDates.Summary(r));
        foreach (var w in r.Windows)
            _out.WriteLine($"  best {AstroCalendar.DateText(w.Best.Local, true)} {TimeText.Clock(w.Best.Local)} offset {w.Best.OffsetArcmin:F1}′ · core {LandmarkDates.DateRange(w.Core.First.Local, w.Core.Last.Local, true)} · ± {LandmarkDates.DateRange(w.RangeFirst.Local, w.RangeLast.Local, true)} · ΔT {LandmarkDates.DateRange(w.DeltaTFirst.Local, w.DeltaTLast.Local, true)}");
    }

    private static SkyTime Solstice(int year, double lon, ObserverClock clock)
    {
        var from = clock.FromLocal(new CalendarDate(year, 1, 1, 0, 0, 0, clock.Calendar));
        return SkyTime.FromAstro(Astronomy.SearchSunLongitude(lon, from.Astro, 370)!);
    }

    [Fact]
    public void Solstice_sunset_azimuth_gives_dates_round_the_June_solstice_in_2500_BCE()
    {
        const int year = -2499;
        var sol = Solstice(year, 90, StonehengeClock);
        double dec = WhichDays.SunDeclination(sol);
        double az = Archaeo.RiseAzimuth(dec, Stonehenge.LatitudeDeg, null, false, false, Archaeo.SunSemiDiameter)!.Value;
        var lm = new Landmark(az, 0.5, 0, 0.1, 0.5, "solstice notch");
        var r = LandmarkDates.Compute(lm, LandmarkBody.Sun, LimbChoice.UpperLimb, year, year, StonehengeClock, Stonehenge);
        Show(r);
        _out.WriteLine($"solstice {AstroCalendar.DateText(StonehengeClock.Local(sol), true)}, az {az:F3}°");
        var w = Assert.Single(r.Windows);
        Assert.True(Math.Abs(w.Best.Time - sol) < 3, "best date within 3 days of the solstice");
        Assert.True(w.Core.First.Time - sol > -15 && w.Core.Last.Time - sol < 15);
        Assert.True(w.Core.First.Time <= sol.AddDays(1) && w.Core.Last.Time >= sol.AddDays(-1), "the core takes in the solstice");
        Assert.True(Math.Abs(w.Best.OffsetArcmin) < 5);
        // Julian calendar: the solstice of 2500 BCE falls in mid July.
        Assert.Contains(TimeText.MonthName(StonehengeClock.Local(sol).Month), LandmarkDates.Summary(r));
    }

    private static Landmark Equinoctial(double azErr, double width = 0.3)
    {
        double az = Archaeo.RiseAzimuth(0, Gw.LatitudeDeg, null, true, false)!.Value;
        return new Landmark(az, azErr, 0, 0, width);
    }

    [Fact]
    public void Equinoctial_azimuth_gives_two_windows_in_March_and_September()
    {
        var r = LandmarkDates.Compute(Equinoctial(0.5), LandmarkBody.Sun, LimbChoice.Centre, 2000, 2000, Greenwich, Gw);
        Show(r);
        Assert.Equal(2, r.Windows.Count);
        Assert.Equal(3, r.Windows[0].Best.Local.Month);
        Assert.Equal(9, r.Windows[1].Best.Local.Month);
        foreach (var w in r.Windows) Assert.InRange(w.Best.Local.Day, 15, 27);
        Assert.Contains(" and ", LandmarkDates.Summary(r));
    }

    [Fact]
    public void A_larger_plus_minus_widens_the_windows_monotonically()
    {
        LandmarkWindow? prevM = null, prevS = null;
        int prevCount = -1;
        foreach (double err in new[] { 0, 0.25, 0.5, 1.0, 2.0 })
        {
            var r = LandmarkDates.Compute(Equinoctial(err, 0), LandmarkBody.Sun, LimbChoice.Centre, 2000, 2000, Greenwich, Gw);
            Show(r);
            Assert.Equal(2, r.Windows.Count);
            var (m, s) = (r.Windows[0], r.Windows[1]);
            int count = r.Events.Count(e => e.InRange);
            Assert.True(count >= prevCount);
            if (prevM != null)
            {
                // (The same sunrise found from another start differs by a fraction of a second: compare to 0.01 day.)
                Assert.True(m.RangeFirst.Time - prevM.RangeFirst.Time < 0.01 && prevM.RangeLast.Time - m.RangeLast.Time < 0.01);
                Assert.True(s.RangeFirst.Time - prevS!.RangeFirst.Time < 0.01 && prevS.RangeLast.Time - s.RangeLast.Time < 0.01);
            }
            if (err >= 1) Assert.True(m.RangeDays.Before >= 1 && m.RangeDays.After >= 1, "±1° of azimuth is more than a day at the equinox");
            prevM = m; prevS = s; prevCount = count;
        }
    }

    [Fact]
    public void Agrees_with_WhichDays_for_a_point_landmark()
    {
        // A raised skyline point: the dates of the sunrise with the Sun's centre there are WhichDays' dates.
        var t = Solstice(2026, 0, Greenwich);
        foreach (var (az, alt) in new[] { (70.0, 1.0), (100.0, 0.4) })
        {
            var s = Archaeo.Sightline(az, alt, 0, 0, Gw, t);
            Assert.Equal(s.Sun.CentreDeg, LandmarkDates.NeededDeclination(LandmarkBody.Sun, LimbChoice.Centre, az, alt, Gw.LatitudeDeg), 1e-9);
            Assert.Equal(s.Moon.UpperLimbDeg, LandmarkDates.NeededDeclination(LandmarkBody.Moon, LimbChoice.UpperLimb, az, alt, Gw.LatitudeDeg), 1e-9);
            var days = WhichDays.Sun(s.Sun.CentreDeg, s.Sun.CentreDeg, s.Sun.CentreDeg, 2026, Greenwich, Gw, rising: true);
            var r = LandmarkDates.Compute(new Landmark(az, 0, alt, 0), LandmarkBody.Sun, LimbChoice.Centre, 2026, 2026, Greenwich, Gw);
            Show(r);
            Assert.Equal(days.Count, r.Windows.Count);
            for (int k = 0; k < days.Count; k++)
            {
                _out.WriteLine($"WhichDays {AstroCalendar.DateText(Greenwich.Local(days[k].Event), false)}");
                Assert.True(Math.Abs(r.Windows[k].Best.Time - days[k].Event) < 1.5, "same date within a day");
                Assert.True(Math.Abs(r.Windows[k].Best.OffsetArcmin) < 40, "the nearest day is within half a day's move");
            }
        }
    }

    [Fact]
    public void Moon_at_the_major_standstill_azimuth_clusters_round_the_standstill()
    {
        // Northern major standstill moonrise at a level horizon, 2016–2034: the mean node passes 0° at the end of 2024.
        var mid = SkyTime.FromCalendar(new CalendarDate(2025, 1, 1, 0, 0, 0, CalendarKind.Auto));
        double dec = Archaeo.MeanObliquity(mid) + Archaeo.LunarInclination;
        double az = Archaeo.RiseAzimuth(dec, Stonehenge.LatitudeDeg, null, true, true)!.Value;
        var lm = new Landmark(az, 0.2, 0, 0, 1.0, "major standstill");
        var r = LandmarkDates.Compute(lm, LandmarkBody.Moon, LimbChoice.Centre, 2016, 2034, StonehengeClock, Stonehenge);
        Show(r);
        _out.WriteLine($"az {az:F3}°, {r.Events.Count} risings searched, {r.Windows.Count} windows");
        Assert.True(r.Windows.Count >= 3);
        foreach (var w in r.Windows)
        {
            Assert.True(Math.Abs(w.Best.YearsFromMajorStandstill) < 2.5, $"{AstroCalendar.DateText(w.Best.Local, false)}: {w.Best.YearsFromMajorStandstill:F2} y");
            Assert.InRange(w.Best.Local.Year, 2022, 2027);
        }
        Assert.True(r.Windows.Count(w => w.Best.NearMajorStandstill) * 2 > r.Windows.Count, "most within a year of it");
        Assert.Contains("major standstill", LandmarkDates.Summary(r));
        // The Moon's ΔT ± was searched for the dates that matter (σ is a fraction of a second now, so it changes nothing).
        Assert.All(r.Windows, w => Assert.NotNull(w.Best.MinusOffsetDeg));
    }

    [Fact]
    public void Moon_in_deep_time_carries_a_DeltaT_spread()
    {
        // 2500 BCE: ΔT's σ is many minutes, enough to move the Moon a few arcminutes at its rising.
        var mid = SkyTime.FromCalendar(new CalendarDate(-2499, 7, 1, 0, 0, 0, CalendarKind.Auto));
        double dec = Archaeo.MeanObliquity(mid) + Archaeo.LunarInclination;
        double az = Archaeo.RiseAzimuth(dec, Stonehenge.LatitudeDeg, null, true, true)!.Value;
        var r = LandmarkDates.Compute(new Landmark(az, 0, 0, 0, 1.0), LandmarkBody.Moon, LimbChoice.UpperLimb, -2508, -2490, StonehengeClock, Stonehenge);
        Show(r);
        Assert.True(r.DeltaTSigmaSeconds > 60);
        Assert.NotEmpty(r.Windows);
        var e = r.Windows[0].Best;
        Assert.NotNull(e.MinusOffsetDeg); Assert.NotNull(e.PlusOffsetDeg);
        // At its northern limit the Moon's declination hardly changes, so ΔT moves the moment (the Moon's right ascension,
        // ~0.5° an hour against the stars) far more than the azimuth.
        _out.WriteLine($"ΔT −σ: {e.MinusShiftSeconds:F0} s, {(e.MinusOffsetDeg!.Value - e.OffsetDeg) * 60:F2}′; +σ: {e.PlusShiftSeconds:F0} s, {(e.PlusOffsetDeg!.Value - e.OffsetDeg) * 60:F2}′");
        Assert.True(Math.Abs(e.MinusShiftSeconds!.Value) > 60 && Math.Abs(e.PlusShiftSeconds!.Value) > 60, "ΔT ± σ moves the moonrise by minutes");
        Assert.True(Math.Sign(e.MinusShiftSeconds.Value) != Math.Sign(e.PlusShiftSeconds.Value));
        Assert.InRange(e.SemiDiameterDeg * 60, 14.5, 17);
        var csv = LandmarkDates.ToCsv(r, "Stonehenge", StonehengeClock);
        Assert.Contains("dt_minus_offset_arcmin", csv);
        _out.WriteLine(string.Join("\n", csv.Split('\n').Take(16)));
    }

    [Fact]
    public void A_landmark_beyond_the_solstice_is_never_reached()
    {
        double az = Archaeo.RiseAzimuth(30, Gw.LatitudeDeg, null, true, false)!.Value;
        var r = LandmarkDates.Compute(new Landmark(az, 0.5, 0, 0, 1), LandmarkBody.Sun, LimbChoice.Centre, 2026, 2026, Greenwich, Gw);
        Show(r);
        Assert.Empty(r.Windows);
        Assert.NotNull(r.Unreachable);
        Assert.Contains("never", LandmarkDates.Summary(r));
    }

    [Fact]
    public void Width_from_distance_and_size()
    {
        Assert.Equal(0.5730, Landmark.AngleOf(10, 1000), 4);
        Assert.Equal(0, Landmark.AngleOf(10, 0));
        Assert.True(new Landmark(90, 0, 0, 0).Rising);
        Assert.False(new Landmark(-60, 0, 0, 0).Rising);
    }
}
