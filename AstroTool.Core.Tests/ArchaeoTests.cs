using Xunit;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

public class ArchaeoTests
{
    private static readonly GeoLocation Stonehenge = new(51.1789, -1.8262, 100);

    [Fact]
    public void Obliquity_matches_known_values()
    {
        Assert.Equal(23.4393, Archaeo.MeanObliquity(new SkyTime(0)), 3);                       // J2000
        double at2500Bce = Archaeo.MeanObliquity(SkyTime.FromCalendar(new CalendarDate(-2499, 6, 21)));
        Assert.InRange(at2500Bce, 23.95, 24.05);                                                 // ~24.0° in the Neolithic
    }

    [Fact]
    public void Declination_and_azimuth_are_inverse()
    {
        foreach (double dec in new[] { -28.6, -23.9, 0, 16.4, 24.0 })
        {
            var az = Archaeo.AzimuthAt(dec, 51.18, 0.5, rising: true)!.Value;
            Assert.Equal(dec, Archaeo.DeclinationOf(az, 0.5, 51.18), 9);
        }
        Assert.Equal(90, Archaeo.AzimuthAt(0, 51.18, 0, true)!.Value, 9);           // equinox rises due east on a flat horizon
        Assert.Null(Archaeo.AzimuthAt(60, 51.18, 0, true));                          // circumpolar
    }

    [Fact]
    public void Stonehenge_solstice_sunrise_sightline_matches_the_june_solstice()
    {
        // Avenue axis ~49.95°, horizon ~0.6° apparent: the classic midsummer sunrise line (epoch 2500 BCE).
        var t = SkyTime.FromCalendar(new CalendarDate(-2499, 7, 1, 4, 0, 0, CalendarKind.Julian));
        var r = Archaeo.Sightline(49.95, 0.6, 0.5, 0.2, Stonehenge, t);
        Assert.InRange(r.DeclinationDeg, 23.5, 24.7);
        Assert.Equal("sol-n", r.Matches[0].Id);
    }

    [Fact]
    public void Lines_cover_solstices_equinox_and_standstills_with_rise_labels()
    {
        var lines = Archaeo.Lines(new SkyTime(0), Stonehenge);
        Assert.Equal(9, lines.Count);
        var sol = lines.Single(l => l.Id == "sol-n");
        Assert.Equal(2, sol.Ticks.Count);
        Assert.Contains(lines, l => l.Id == "major-n" && l.Frame == "hor-moon");
    }
}

public class HorizonProfileTests
{
    [Fact]
    public void Parses_columns_and_interpolates_across_north()
    {
        var p = HorizonProfile.Parse("# az, alt\nazimuth,altitude\n350, 2.0\n10, 4.0\n90 1.0\n180;0.5\n270\t-0.2\n");
        Assert.Equal(5, p.Points.Count);
        Assert.Equal(3.0, p.AltitudeAt(0), 6);     // halfway between 350 (2.0) and 10 (4.0)
        Assert.Equal(0.75, p.AltitudeAt(135), 6);
    }

    [Fact]
    public void A_raised_horizon_moves_the_solstice_sunrise_south_and_flat_matches_the_formula()
    {
        double lat = 51.1789, dec = 24.0;
        var flat = Archaeo.RiseAzimuth(dec, lat, null, true, false)!.Value;
        // Flat horizon: apparent altitude 0 means true altitude about -0.57°.
        var formula = Archaeo.AzimuthAt(dec, lat, -0.57, true)!.Value;
        Assert.InRange(flat - formula, -0.1, 0.1);
        var hill = Archaeo.RiseAzimuth(dec, lat, HorizonProfile.Parse("0,2\n90,2\n180,2\n270,2"), true, false)!.Value;
        Assert.True(hill > flat + 1.5, $"hill {hill} flat {flat}");
    }
}

public class MeasurementTests
{
    [Fact]
    public void Sun_sight_gives_the_compass_correction_and_csv_round_trips_fields()
    {
        var site = new GeoLocation(51.1789, -1.8262, 100);
        var t = SkyTime.FromUtc(new DateTime(2026, 6, 21, 12, 0, 0, DateTimeKind.Utc));
        var sunAz = SkyEngine.Place(SkyEngine.Bodies.First(b => b.Id == "sun"), t, site).AzimuthDeg;
        Assert.Equal(2.5, Measurements.SunSightCorrection(t, site, sunAz - 2.5), 6);
        Assert.Equal(-1.0, Measurements.SunSightCorrection(t, site, sunAz + 1.0), 6);

        var m = Measurements.Reduce(t, site, "Stonehenge, \"Heel\" stone", 49.95, 0.6, 0.5, 0.2, "manual", "axis");
        var csv = Measurements.ToCsv(new[] { m });
        Assert.StartsWith("time_ut,jd_ut,site", csv);
        Assert.Contains("\"Stonehenge, \"\"Heel\"\" stone\"", csv);
        Assert.InRange(m.DeclinationDeg, 23, 25);
    }
}
