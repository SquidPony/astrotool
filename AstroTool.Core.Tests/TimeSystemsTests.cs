using AstroTool.Core.Sky;
using Xunit;
using Xunit.Abstractions;

namespace AstroTool.Core.Tests;

public class TimeSystemsTests(ITestOutputHelper output)
{
    private static SkyTime Utc(int y, int mo, int d, double h = 0) =>
        SkyTime.FromUtc(new DateTime(y, mo, d, 0, 0, 0, DateTimeKind.Utc)).AddHours(h);

    private static readonly GeoLocation Greenwich = new(51.4779, 0);
    private static readonly GeoLocation London = new(51.5072, -0.1276);

    /// <summary>Meeus, Astronomical Algorithms (2nd ed.), example 12.a: 1987 April 10, 0h UT.</summary>
    [Fact]
    public void SiderealTimeMatchesMeeus12a()
    {
        var t = Utc(1987, 4, 10);
        double gmst = TimeSystems.GmstHours(t) * 3600, gast = TimeSystems.GastHours(t) * 3600;
        double meeusGmst = 13 * 3600 + 10 * 60 + 46.3668, meeusGast = 13 * 3600 + 10 * 60 + 46.1351;
        output.WriteLine($"GMST {gmst - meeusGmst:+0.0000;-0.0000} s, GAST {gast - meeusGast:+0.0000;-0.0000} s from Meeus");
        Assert.Equal(meeusGmst, gmst, 0.02);
        Assert.Equal(meeusGast, gast, 0.05);
    }

    /// <summary>The equation of the equinoxes (GAST − GMST) stays within its ±1.2 s range at any epoch.</summary>
    [Theory]
    [InlineData(-2000)]
    [InlineData(-500)]
    [InlineData(1000)]
    [InlineData(2026)]
    [InlineData(3000)]
    public void ApparentMinusMeanSiderealIsTheNutationTerm(int year)
    {
        var t = SkyTime.FromCalendar(new CalendarDate(year, 3, 1, 6, 0, 0));
        for (int i = 0; i < 20; i++, t = t.AddDays(347.3))
        {
            double d = (TimeSystems.GastHours(t) - TimeSystems.GmstHours(t)) * 3600;
            if (d > 43200) d -= 86400; else if (d < -43200) d += 86400;
            Assert.InRange(d, -1.25, 1.25);
        }
    }

    /// <summary>Meeus example 28.b: 1992 October 13.0 TD, equation of time +13m 42.6s.</summary>
    [Fact]
    public void EquationOfTimeMatchesMeeus28b()
    {
        var tt = Utc(1992, 10, 13);
        var t = tt.AddSeconds(-AstroCalendar.DeltaTSeconds(tt.Ut));
        double e = TimeSystems.EquationOfTimeMinutes(t, Greenwich);
        output.WriteLine($"EoT {e:F3} min (Meeus 13.710)");
        Assert.Equal(13 + 42.6 / 60, e, 0.02);
    }

    /// <summary>The equation of time's yearly extremes: about +16.4 min early November, −14.2 min mid February.</summary>
    [Fact]
    public void EquationOfTimeExtremes()
    {
        double max = Enumerable.Range(0, 20).Max(i => TimeSystems.EquationOfTimeMinutes(Utc(2026, 10, 25).AddDays(i), Greenwich));
        double min = Enumerable.Range(0, 20).Min(i => TimeSystems.EquationOfTimeMinutes(Utc(2026, 2, 1).AddDays(i), Greenwich));
        output.WriteLine($"max {max:F2} min, min {min:F2} min");
        Assert.InRange(max, 16.3, 16.6);
        Assert.InRange(min, -14.35, -14.05);
    }

    /// <summary>At the transit sundial time is 12:00; the Sun is highest within a minute of it, and no lower.</summary>
    [Theory]
    [InlineData(2026, 3, 20, 51.5, -0.13)]
    [InlineData(2026, 6, 21, 36.06, -107.96)]
    [InlineData(2026, 12, 21, -33.9, 151.2)]
    [InlineData(2026, 9, 23, 0.0, 30.0)]
    public void NoonIsTheTransitAndTheSunIsHighestNearIt(int y, int m, int d, double lat, double lon)
    {
        var where = new GeoLocation(lat, lon);
        var day = TimeSystems.Day(Utc(y, m, d, 12 - lon / 15), where);
        double atNoon = TimeSystems.ApparentSolarHours(day.Noon, where);
        double gapS = (day.Highest - day.Noon) * 86400;
        output.WriteLine($"{y}-{m}-{d} {lat},{lon}: LAT at transit {atNoon:F6} h, highest {gapS:+0.0;-0.0} s from transit at {day.HighestAltitudeDeg:F3}°");
        Assert.Equal(12, atNoon, 1.0 / 3600);
        Assert.InRange(Math.Abs(gapS), 0, 60);
        Assert.True(day.Covers(Utc(y, m, d, 12 - lon / 15)));
        Assert.True(day.Rise < day.Noon && day.Noon < day.Set);
        Assert.True(day.PrevSet < day.Rise && day.Set < day.NextRise && day.PrevRise < day.PrevSet);
    }

    /// <summary>London at midsummer: about 16 h 38 min of daylight, so a seasonal day hour is about 83 minutes.</summary>
    [Fact]
    public void SeasonalHoursInLondonAtMidsummer()
    {
        var t = Utc(2026, 6, 21, 9); // 10:00 BST
        var day = TimeSystems.Day(t, London);
        var h = TimeSystems.SeasonalHour(t, day)!.Value;
        output.WriteLine($"rise {day.Rise} set {day.Set}: day hour {h.Hour}, {h.LengthMinutes:F1} min");
        Assert.True(h.Day);
        Assert.InRange(h.LengthMinutes, 82.5, 84);
        Assert.Equal(4, h.Hour); // sunrise 04:43 BST: 10:00 is 5.3 h later = 3.8 seasonal hours, the 4th hour
        var night = TimeSystems.SeasonalHour(Utc(2026, 6, 21, 23), day)!.Value;
        Assert.False(night.Day);
        Assert.InRange(night.LengthMinutes, 36, 38);
    }

    [Fact]
    public void PolarDayHasNoSeasonalHours()
    {
        var where = new GeoLocation(78.2, 15.6); // Longyearbyen
        var t = Utc(2026, 6, 21, 11);
        var day = TimeSystems.Day(t, where);
        Assert.Null(day.Rise);
        Assert.Null(TimeSystems.SeasonalHour(t, day));
    }

    [Theory]
    [InlineData(12.0, 6, true)]   // 午正: noon
    [InlineData(11.5, 6, false)]  // 午初
    [InlineData(23.5, 0, false)]  // 子初
    [InlineData(0.5, 0, true)]    // 子正
    [InlineData(22.9, 11, true)]  // 亥正
    public void Shichen(double hours, int index, bool second)
    {
        Assert.Equal((index, second), TimeSystems.ShichenAt(hours));
    }
}
