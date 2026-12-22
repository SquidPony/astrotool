using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>Tools › Rising and setting azimuth through the year (DECISIONS 2026-12-18 "Rise azimuth through the year (W36)").</summary>
public class RiseAzimuthYearTests
{
    private readonly ITestOutputHelper _out;
    public RiseAzimuthYearTests(ITestOutputHelper o) => _out = o;

    private static readonly ObserverClock Greenwich = new(null, 0, CalendarKind.Auto, LocalClock.MeanSolar);
    private static readonly GeoLocation Gw = new(51.4769, 0);

    private static readonly Lazy<RiseAzimuthYearResult> Level2026 = new(() => RiseAzimuthYear.Compute(2026, Greenwich, Gw, null));

    [Fact]
    public void Series_matches_RiseAzimuth_and_the_Sun_at_sunrise_on_sampled_days()
    {
        var y = Level2026.Value;
        Assert.Equal(365, y.Days.Count);
        var sun = EphemerisTarget.Resolve("sun")!;
        for (int k = 5; k < y.Days.Count; k += 30)
        {
            var d = y.Days[k];
            Assert.NotNull(d.RiseTime);
            Assert.Equal(Archaeo.RiseAzimuth(d.RiseDecDeg, Gw.LatitudeDeg, null, true, false, Archaeo.SunSemiDiameter), d.RiseAzDeg);
            Assert.Equal(Archaeo.RiseAzimuth(d.SetDecDeg, Gw.LatitudeDeg, null, false, false, Archaeo.SunSemiDiameter), d.SetAzDeg);
            // Independent check: the Sun's own azimuth at the almanac sunrise and sunset.
            double atRise = sun.At(d.RiseTime!.Value, Gw).AzimuthDeg, atSet = sun.At(d.SetTime!.Value, Gw).AzimuthDeg;
            _out.WriteLine($"{RiseAzimuthYear.DateText(d.Date)} rise {d.RiseAzDeg:F3} (Sun {atRise:F3}) set {d.SetAzDeg:F3} (Sun {atSet:F3})");
            Assert.Equal(atRise, d.RiseAzDeg!.Value, 0.1);
            Assert.Equal(atSet, d.SetAzDeg!.Value, 0.1);
        }
    }

    [Fact]
    public void Over_a_skyline_matches_the_altitude_graphs_clearing_moment()
    {
        var sky = new HorizonProfile(new[] { (0.0, 3.0), (90.0, 3.0), (180.0, 3.0), (270.0, 3.0) });
        var y = RiseAzimuthYear.Compute(2026, Greenwich, Gw, sky);
        Assert.True(y.HasSkyline);
        var sun = EphemerisTarget.Resolve("sun")!;
        foreach (int k in new[] { 20, 110, 200, 290 })
        {
            var d = y.Days[k];
            var g = AltitudeGraph.Compute(sun, Gw, d.Midnight, d.Midnight.AddDays(1), sky, new AltitudeGraphOptions { DeltaTShifts = false });
            var clears = g.Events.First(e => e.Kind == GraphEventKind.ClearsSkyline);
            _out.WriteLine($"{RiseAzimuthYear.DateText(d.Date)} series {d.RiseAzDeg:F3} graph {clears.Point.AzimuthDeg:F3}");
            Assert.Equal(clears.Point.AzimuthDeg, d.RiseAzDeg!.Value, 0.1);
            // A raised skyline moves the rise towards the south (later, further round) in the northern hemisphere.
            Assert.True(d.RiseAzDeg > Level2026.Value.Days[k].RiseAzDeg);
        }
    }

    [Fact]
    public void Rising_azimuth_extremes_fall_at_the_solstices()
    {
        var y = Level2026.Value;
        var june = y.Markers.Single(m => m.LongitudeDeg == 90);
        var dec = y.Markers.Single(m => m.LongitudeDeg == 270);
        Assert.Equal((6, 21), (june.Local.Month, june.Local.Day));
        Assert.Equal((12, 21), (dec.Local.Month, dec.Local.Day));
        var (min, max) = y.Extremes(rising: true);
        _out.WriteLine($"northernmost rise {RiseAzimuthYear.DateText(min!.Date)} {min.RiseAzDeg:F3}; southernmost {RiseAzimuthYear.DateText(max!.Date)} {max.RiseAzDeg:F3}");
        Assert.InRange(min.Index - june.Index, -3, 3);
        Assert.InRange(max.Index - dec.Index, -3, 3);
        var (smin, smax) = y.Extremes(rising: false);
        Assert.InRange(smax!.Index - june.Index, -3, 3);
        Assert.InRange(smin!.Index - dec.Index, -3, 3);
        // At Greenwich the solstice sunrise is near 49.5° and 128.5° (upper limb, level horizon).
        Assert.InRange(min.RiseAzDeg!.Value, 48.5, 50.5);
        Assert.InRange(max.RiseAzDeg!.Value, 127.5, 129.5);
    }

    [Fact]
    public void Rise_and_set_are_symmetric_about_south_on_a_level_horizon()
    {
        foreach (var d in Level2026.Value.Days)
        {
            // Half a day's change of declination (up to 0.2° near the equinoxes) is the only asymmetry.
            Assert.InRange(d.RiseAzDeg!.Value + d.SetAzDeg!.Value - 360, -0.5, 0.5);
        }
    }

    [Fact]
    public void Polar_day_and_night_are_gaps_not_junk()
    {
        var where = new GeoLocation(78.22, 15.65); // Longyearbyen
        var clock = new ObserverClock(null, 15.65, CalendarKind.Auto, LocalClock.MeanSolar);
        var y = RiseAzimuthYear.Compute(2026, clock, where, null);
        var june = y.Days.Single(d => d.Date.Month == 6 && d.Date.Day == 21);
        var dec = y.Days.Single(d => d.Date.Month == 12 && d.Date.Day == 21);
        Assert.Null(june.RiseAzDeg); Assert.Null(june.SetAzDeg);
        Assert.Null(dec.RiseAzDeg); Assert.Null(dec.SetAzDeg);
        int gaps = y.Days.Count(d => d.RiseAzDeg == null);
        _out.WriteLine($"{gaps} days without a sunrise");
        Assert.InRange(gaps, 210, 270); // about four months of midnight sun (Apr-Aug) and three and a half of polar night (Oct-Feb)
        foreach (var d in y.Days)
        {
            if (d.RiseAzDeg is { } r) Assert.InRange(r, 0, 180);
            if (d.SetAzDeg is { } s) Assert.InRange(s, 180, 360);
        }
        // A crossing is never drawn across a gap: due north (0°) is not "passed" between the last sunrise and the next.
        Assert.All(RiseAzimuthYear.Crossings(y, 1, true), c => Assert.True(y.Days[(int)c.Index].RiseAzDeg != null));
    }

    [Fact]
    public void Days_follow_the_apps_calendar_with_Julian_dates_before_1582()
    {
        var y1582 = RiseAzimuthYear.Compute(1582, Greenwich, Gw, null);
        Assert.Equal(355, y1582.Days.Count); // 4 October (Julian) was followed by 15 October (Gregorian)
        var old = RiseAzimuthYear.Compute(-2999, Greenwich, Gw, null);
        Assert.Equal(365, old.Days.Count);
        var june = old.Markers.Single(m => m.LongitudeDeg == 90);
        Assert.Equal("J", EphemerisTable.DateTimeText(june.Time, 0, CalendarKind.Auto).Calendar);
        _out.WriteLine($"3000 BCE June solstice on Julian {june.Local.Day} {TimeText.MonthName(june.Local.Month)}");
        Assert.Equal(7, june.Local.Month); // the Julian calendar drifts: the solstice fell in mid-July
        // The obliquity was larger, so the solstice sunrise was further north than today.
        var (min, _) = old.Extremes(true);
        Assert.True(min!.RiseAzDeg < Level2026.Value.Extremes(true).Min!.RiseAzDeg);
    }

    [Fact]
    public void Lines_become_azimuth_marks_and_crossing_dates()
    {
        var y = Level2026.Value;
        var dec = new SkyLine { Kind = SkyLine.Declination, ValueDeg = 0, Label = "equator" };
        var marks = RiseAzimuthYear.MarksOf(dec, Gw, null, new SkyTime(9500));
        Assert.Equal(2, marks.Count);
        Assert.True(marks[0].Rising); Assert.False(marks[1].Rising);
        var cs = RiseAzimuthYear.Crossings(y, marks[0].AzDeg, true);
        foreach (var c in cs) _out.WriteLine($"rises at {marks[0].AzDeg:F2}° on {RiseAzimuthYear.DateText(c.Local)}");
        Assert.Equal(2, cs.Count);
        Assert.Equal(3, cs[0].Local.Month); Assert.InRange(cs[0].Local.Day, 18, 22);
        Assert.Equal(9, cs[1].Local.Month); Assert.InRange(cs[1].Local.Day, 21, 25);
        Assert.Single(RiseAzimuthYear.MarksOf(new SkyLine { Kind = SkyLine.Azimuth, ValueDeg = 300 }, Gw, null, new SkyTime(0)));
        Assert.Empty(RiseAzimuthYear.MarksOf(new SkyLine { Kind = SkyLine.Altitude, ValueDeg = 5 }, Gw, null, new SkyTime(0)));
        Assert.Empty(RiseAzimuthYear.MarksOf(new SkyLine { Kind = SkyLine.Azimuth, ValueDeg = 300, Shown = false }, Gw, null, new SkyTime(0)));
    }

    [Fact]
    public void Moon_bands_lie_outside_the_Suns_range_at_the_major_standstill()
    {
        var y = Level2026.Value;
        var major = y.MoonBands.Single(b => b.Id == "major-n");
        var minor = y.MoonBands.Single(b => b.Id == "minor-n");
        var (min, _) = y.Extremes(true);
        Assert.True(major.RiseHiDeg < min!.RiseAzDeg);
        Assert.True(minor.RiseLoDeg > min.RiseAzDeg);
        Assert.True(major.RiseLoDeg < major.RiseHiDeg);
    }

    [Fact]
    public void Csv_has_a_documented_header_and_one_row_per_day()
    {
        var y = Level2026.Value;
        var marks = new[] { new AzimuthMark("test, line", 90, true, "My line", "#fff") };
        string csv = RiseAzimuthYear.ToCsv(y, "Greenwich", Greenwich, marks, "1.2.3");
        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.StartsWith("# AstroTool sunrise and sunset azimuth", lines[0]);
        Assert.Contains(lines, l => l.StartsWith("# Line: test; line"));
        Assert.Contains(lines, l => l.StartsWith("# Marker: June solstice"));
        int header = Array.FindIndex(lines, l => !l.StartsWith("#"));
        Assert.Equal(string.Join(",", RiseAzimuthYear.Columns), lines[header]);
        Assert.Equal(365, lines.Length - header - 1);
        Assert.All(lines.Skip(header + 1), l => Assert.Equal(RiseAzimuthYear.Columns.Count, l.Split(',').Length));
        Assert.StartsWith("1,2026-01-01,G,", lines[header + 1]);
    }
}
