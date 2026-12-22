using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

public class StandstillHeliacalTests
{
    private readonly ITestOutputHelper _out;
    public StandstillHeliacalTests(ITestOutputHelper o) => _out = o;

    [Fact]
    public void Major_standstill_2024_25_and_minor_2015()
    {
        var site = new GeoLocation(51.1789, -1.8262, 100);
        var (n, s) = LunarExtremes.Envelope(LunarExtremes.Find(new CalendarDate(2024, 1, 1).ToSky(), new CalendarDate(2025, 12, 31).ToSky(), site));
        _out.WriteLine($"2024-25: north {n!.DeclinationDeg:F2} on {n.Time}, south {s!.DeclinationDeg:F2} on {s.Time}");
        Assert.InRange(n.DeclinationDeg, 28.4, 28.9);
        Assert.InRange(s.DeclinationDeg, -28.9, -28.4);
        Assert.InRange(n.RiseAzimuthDeg!.Value, 35, 45); // far north-east at Stonehenge's latitude

        var minor = LunarExtremes.Find(new CalendarDate(2015, 1, 1).ToSky(), new CalendarDate(2015, 12, 31).ToSky(), site);
        var (mn, _) = LunarExtremes.Envelope(minor);
        _out.WriteLine($"2015 north {mn!.DeclinationDeg:F2}");
        Assert.InRange(mn.DeclinationDeg, 18.0, 18.8);
        Assert.InRange(minor.Count, 24, 28); // two extremes per tropical month
    }

    [Fact]
    public void Sirius_heliacal_rising_in_Egypt_around_2000_BCE_is_in_July_Julian()
    {
        var memphis = new GeoLocation(29.85, 31.25, 20);
        var sirius = SkyCatalog.Star("hip:32349")!;
        var r = Heliacal.Find(sirius, new CalendarDate(-1999, 1, 1, 0, 0, 0, CalendarKind.Julian).ToSky(), memphis);
        Assert.NotNull(r.Rising);
        var d = AstroCalendar.FromUtDays(r.Rising!.Value.Ut, CalendarKind.Julian);
        _out.WriteLine($"Sirius heliacal rising {d.Day} {d.Month} {AstroCalendar.YearText(d.Year)} Julian; setting {r.Setting}");
        Assert.Equal(7, d.Month);
        Assert.InRange(d.Day, 8, 25);
    }
}

internal static class CalendarDateTestExtensions
{
    public static SkyTime ToSky(this CalendarDate d) => SkyTime.FromCalendar(d);
}
