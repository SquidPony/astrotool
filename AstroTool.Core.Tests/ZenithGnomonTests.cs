using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// Zenith and nadir passages of the Sun, the horizon calendar and the gnomon (DECISIONS 2026-12-10 "Zenith/nadir
/// passages, horizon calendar, gnomon"). Dates are local mean solar dates at the site (the date of the transit).
/// </summary>
public class ZenithGnomonTests
{
    private readonly ITestOutputHelper _out;
    public ZenithGnomonTests(ITestOutputHelper o) => _out = o;

    private static readonly GeoLocation Teotihuacan = new(19.692, -98.844, 2300);

    private static PassageYear Year(int y, GeoLocation where) =>
        ZenithPassages.Find(SkyTime.FromCalendar(new CalendarDate(y, 1, 1)), SkyTime.FromCalendar(new CalendarDate(y + 1, 1, 1)), where);

    /// <summary>Local mean solar date (proleptic Gregorian from 1582, Julian before) of an instant at a longitude.</summary>
    private static (int Month, int Day) Lmt(SkyTime t, GeoLocation where)
    {
        var d = AstroCalendar.FromUtDays(t.Ut + where.LongitudeDeg / 360.0);
        return (d.Month, d.Day);
    }

    private static int Days(SolarPassage a, SolarPassage b, GeoLocation where) =>
        ZenithPassages.DayNumber(b.Day.Time, where) - ZenithPassages.DayNumber(a.Day.Time, where);

    [Fact]
    public void Teotihuacan_2025_zenith_18_May_and_24_July_nadir_22_January_and_19_November()
    {
        var y = Year(2025, Teotihuacan);
        foreach (var p in y.Zenith.Concat(y.Nadir))
            _out.WriteLine($"{(p.Zenith ? "zenith" : "nadir")} {Lmt(p.Day.Time, Teotihuacan)} offset {p.Day.OffsetDeg:F3}°");
        Assert.True(y.InTropics);
        Assert.Equal(2, y.Zenith.Count);
        Assert.Equal(2, y.Nadir.Count);
        Assert.Equal((5, 18), Lmt(y.Zenith[0].Day.Time, Teotihuacan));
        Assert.Equal((7, 24), Lmt(y.Zenith[1].Day.Time, Teotihuacan));
        Assert.Equal((1, 22), Lmt(y.Nadir[0].Day.Time, Teotihuacan));
        Assert.Equal((11, 19), Lmt(y.Nadir[1].Day.Time, Teotihuacan));
        Assert.Equal(67, Days(y.Zenith[0], y.Zenith[1], Teotihuacan));
        Assert.True(y.Zenith[0].Northward);
        Assert.False(y.Zenith[1].Northward);
        // The passage day is the noon nearest the crossing: its miss is under half a day's motion (≤ 0.2°).
        Assert.All(y.Zenith, p => Assert.InRange(Math.Abs(p.Day.OffsetDeg), 0, 0.2));
        Assert.All(y.Zenith, p => Assert.InRange(Math.Abs(p.Crossing.Ut - p.Day.Time.Ut), 0, 1.0));
    }

    [Fact]
    public void At_14_70_N_zenith_29_April_and_12_or_13_August_with_260_days_from_August_to_April()
    {
        var site = new GeoLocation(14.70, -89.0, 600);
        for (int year = 2023; year <= 2026; year++)
        {
            var y = Year(year, site);
            var a = Lmt(y.Zenith[0].Day.Time, site);
            var b = Lmt(y.Zenith[1].Day.Time, site);
            int aug2apr = Days(y.Zenith[1], y.NextZenith!, site);
            _out.WriteLine($"{year}: {a} {b}; Apr→Aug {Days(y.Zenith[0], y.Zenith[1], site)}, Aug→Apr {aug2apr}");
            Assert.Equal((4, 29), a);
            Assert.Equal(8, b.Month);
            Assert.InRange(b.Day, 12, 13);
            Assert.Equal(260, aug2apr);
            Assert.InRange(Days(y.Zenith[0], y.Zenith[1], site), 105, 106);     // the rest of the year (13 Aug gives 106)
        }
    }

    [Fact]
    public void Syene_in_240_BCE_has_no_zenith_passage_and_misses_by_22_arcminutes()
    {
        var syene = new GeoLocation(24.09, 32.89, 100);
        var y = Year(-239, syene);
        _out.WriteLine($"closest noon offset {y.ClosestNoon.OffsetDeg:F4}°, ε {y.ObliquityDeg:F3}°, semi-diameter {y.ClosestNoon.SemiDiameterDeg:F3}°");
        Assert.False(y.InTropics);
        Assert.Empty(y.Zenith);
        Assert.Empty(y.Nadir);
        Assert.InRange(y.ClosestNoon.OffsetDeg, -0.371, -0.367);
        // The disc's northern edge still falls short of the zenith (by about 6′).
        Assert.True(y.ClosestNoon.OffsetDeg + y.ClosestNoon.SemiDiameterDeg < 0);
    }

    [Fact]
    public void Lima_south_of_the_equator_zenith_16_February_and_24_October_with_north_positive_offsets()
    {
        var lima = new GeoLocation(-12.046, -77.043, 150);
        var y = Year(2025, lima);
        Assert.Equal(2, y.Zenith.Count);
        Assert.Equal((10, 24), Lmt(y.Zenith.Single(p => p.Day.Time.Ut > SkyTime.FromCalendar(new CalendarDate(2025, 7, 1)).Ut).Day.Time, lima));
        Assert.Equal((2, 16), Lmt(y.Zenith.Single(p => p.Day.Time.Ut < SkyTime.FromCalendar(new CalendarDate(2025, 7, 1)).Ut).Day.Time, lima));
        // Offset = δ − φ: a week before the February passage the Sun is further south (−) than −12°; a week after, north (+).
        var feb = y.Zenith.Single(p => p.Northward);
        Assert.True(feb.Around.First().OffsetDeg < 0);
        Assert.True(feb.Around.Last().OffsetDeg > 0);
        var oct = y.Zenith.Single(p => !p.Northward);
        Assert.True(oct.Around.First().OffsetDeg > 0);
        Assert.True(oct.Around.Last().OffsetDeg < 0);
    }

    [Fact]
    public void Teotihuacan_horizon_calendar_pairs_the_May_sunrise_with_July_and_the_opposite_sunset_with_the_nadir_days()
    {
        var y = Year(2025, Teotihuacan);
        Assert.Equal("level horizon at 0° apparent altitude", y.HorizonNote);
        var may = y.Zenith[0];
        var july = y.Zenith[1];
        var line = y.Horizon.Single(l => l.Passage == may && l.Rising);
        foreach (var m in line.Same) _out.WriteLine($"same az: {Lmt(m.Nearest.Time, Teotihuacan)} {m.Days} d, miss {m.MissDeg:F3}°");
        foreach (var m in line.Opposite) _out.WriteLine($"opposite az: {Lmt(m.Nearest.Time, Teotihuacan)} {m.Days} d, miss {m.MissDeg:F3}°");
        var same = Assert.Single(line.Same, m => m.Days > 0);
        Assert.InRange(ZenithPassages.DayNumber(same.Nearest.Time, Teotihuacan) - ZenithPassages.DayNumber(july.Day.Time, Teotihuacan), -1, 1);

        // Sunset at the opposite azimuth: the Sun at about minus the declination, i.e. near the nadir passages
        // (refraction lifts both ends, so a few days off).
        Assert.NotEmpty(line.Opposite);
        var nadirDays = y.Nadir.Concat(new[] { y.NextNadir! }).Select(n => ZenithPassages.DayNumber(n.Day.Time, Teotihuacan)).ToList();
        // The previous year's November nadir lies within half a year before 18 May too.
        nadirDays.Add(ZenithPassages.DayNumber(Year(2024, Teotihuacan).Nadir[^1].Day.Time, Teotihuacan));
        foreach (var m in line.Opposite)
        {
            int d = ZenithPassages.DayNumber(m.Nearest.Time, Teotihuacan);
            Assert.InRange(nadirDays.Min(n => Math.Abs(n - d)), 0, 4);
        }
    }

    [Theory]
    [InlineData(260, "260 (tzolk'in), 13 × 20, 20 × 13")]
    [InlineData(65, "5 × 13")]
    [InlineData(67, "")]
    [InlineData(-40, "2 × 20")]
    [InlineData(0, "")]
    public void Calendrical_names_multiples_of_13_20_and_260(int days, string text) =>
        Assert.Equal(text, ZenithPassages.Calendrical(days));

    [Fact]
    public void Tip_of_a_unit_gnomon_on_simple_planes()
    {
        // Sun 45° up in the south: the shadow on level ground is 1 long, due north (up the plane as seen facing south).
        var h = Gnomon.Tip(45, 180, 1, GnomonPlane.Horizontal)!.Value;
        Assert.Equal(0, h.Right, 9);
        Assert.Equal(1, h.Up, 9);
        Assert.Equal(0, Gnomon.DirectionAz(h, GnomonPlane.Horizontal)!.Value, 9);

        // A south-facing wall with a rod square to it: the shadow falls 1 below the foot.
        var wall = Gnomon.Tip(45, 180, 1, new GnomonPlane(90, 180, Perpendicular: true))!.Value;
        Assert.Equal(0, wall.Right, 9);
        Assert.Equal(-1, wall.Up, 9);

        // A plumb rod lies in a vertical wall's plane: no shadow point. Sun below the horizon or behind the wall: none.
        Assert.Null(Gnomon.Tip(45, 180, 1, new GnomonPlane(90, 180, Perpendicular: false)));
        Assert.Null(Gnomon.Tip(-1, 180, 1, GnomonPlane.Horizontal));
        Assert.Null(Gnomon.Tip(30, 0, 1, new GnomonPlane(90, 180, Perpendicular: true)));
    }

    [Theory]
    [InlineData(51.5, -45)]
    [InlineData(51.5, 30)]
    [InlineData(19.7, 60)]
    [InlineData(40, 0)]
    public void Equinox_shadow_on_a_level_dial_runs_along_y_equals_tan_latitude(double lat, double hourAngle)
    {
        // Equinox (δ 0), no refraction: the tip's shadow lies on the straight equinoctial line at h tan φ north of the
        // foot, at x = h tan H / cos φ (east in the afternoon).
        var (alt, az) = Archaeo.HorizonOf(0, hourAngle, lat);
        var p = Gnomon.Tip(alt, az, 1, GnomonPlane.Horizontal)!.Value;
        Assert.Equal(Math.Tan(lat * Math.PI / 180), p.Up, 5);
        Assert.Equal(Math.Tan(hourAngle * Math.PI / 180) / Math.Cos(lat * Math.PI / 180), p.Right, 5);
    }

    [Fact]
    public void Season_noon_shadows_are_h_cot_altitude_with_the_upper_limb_shorter()
    {
        var site = new GeoLocation(51.18, -1.83, 100);
        var list = Gnomon.Seasons(SkyTime.FromCalendar(new CalendarDate(2026, 1, 1)), site, 2.0, GnomonPlane.Horizontal);
        Assert.Equal(new[] { "March equinox", "June solstice", "September equinox", "December solstice" }, list.Select(n => n.Name));
        foreach (var n in list)
        {
            double len = n.Centre!.Value.Length;
            _out.WriteLine($"{n.Name}: alt {n.SunAltApparentDeg:F3}° shadow {len:F4} (upper {n.UpperLimb!.Value.Length:F4}, lower {n.LowerLimb!.Value.Length:F4})");
            Assert.Equal(2.0 / Math.Tan(n.SunAltApparentDeg * Math.PI / 180), len, 9);
            Assert.True(n.UpperLimb!.Value.Length < len);
            Assert.True(n.LowerLimb!.Value.Length > len);
            double az = n.DirectionAzDeg!.Value;
            Assert.InRange(Math.Min(az, 360 - az), 0, 0.05);           // noon: due north
        }
        Assert.InRange(list[1].DeclinationDeg, 23.42, 23.46);
        Assert.InRange(list[3].DeclinationDeg, -23.46, -23.42);
    }
}
