using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Tests;

/// <summary>
/// Deep-time check against JPL Horizons (DE441), fetched 2026-12-03: Stonehenge (51.1789 N, 1.8262 W, 100 m),
/// 21 June 2000 BCE (Julian) 18:00 TT = JD 991095.25 TT, airless apparent topocentric RA/Dec of date.
/// Comparing at the same TT isolates the ephemeris and 4,000 years of precession from the ΔT model
/// (Horizons: TDB−UT = 46064.6 s for this instant). Without the long-term corrections in Vendor/AstronomyEngine the
/// engine was off by Sun 4.4', Moon 53', Venus 14', Mars 4.7', Jupiter 21' here.
/// Only the Moon depends on the ΔT model, through its diurnal parallax (the observer's position follows UT):
/// 0.50' with Stephenson-Morrison-Hohenkerk (ΔT 45,962 s), 0.62' with Espenak-Meeus (46,642 s); both pass.
/// Run the suite under the other model with ASTROTOOL_DELTAT=EspenakMeeus.
/// </summary>
public class AncientSkyJplTests
{
    private readonly ITestOutputHelper _out;
    public AncientSkyJplTests(ITestOutputHelper output) => _out = output;

    private const double JdTt = 991095.25;
    private static readonly Observer Stonehenge = new(51.1789, -1.8262, 100);

    [Theory]
    [InlineData("Sun", 69.612312701, 22.578890456, 0.3)]
    [InlineData("Moon", 196.861940175, -3.942646539, 1.5)]
    [InlineData("Venus", 24.777355249, 6.934419469, 0.5)]
    [InlineData("Mars", 17.753124228, 6.839384201, 1.5)]
    [InlineData("Jupiter", 322.440112257, -16.789293761, 2.5)]
    public void Ra_dec_of_date_match_DE441_at_2000_BCE(string name, double raDeg, double decDeg, double toleranceArcmin)
    {
        var body = Enum.Parse<Body>(name);
        var t = AstroTime.FromTerrestrialTime(JdTt - AstroCalendar.J2000);
        var eq = AE.Equator(body, t, Stonehenge, EquatorEpoch.OfDate, Aberration.Corrected);
        double dRa = ((eq.ra * 15 - raDeg + 540) % 360 - 180) * Math.Cos(decDeg * Math.PI / 180) * 60;
        double dDec = (eq.dec - decDeg) * 60;
        double sep = Math.Sqrt(dRa * dRa + dDec * dDec);
        _out.WriteLine($"{name}: ΔRA·cosδ {dRa:F2}′  ΔDec {dDec:F2}′  sep {sep:F2}′  (engine ΔT {(t.tt - t.ut) * 86400:F0} s vs JPL 46065 s)");
        Assert.True(sep < toleranceArcmin, $"{name} off by {sep:F2} arcmin");
    }

    [Fact]
    public void Calendar_date_of_the_fixture_is_21_June_2000_BCE_Julian()
    {
        var d = AstroCalendar.FromJulianDay(JdTt);
        Assert.Equal((-1999, 6, 21, 18, CalendarKind.Julian), (d.Year, d.Month, d.Day, d.Hour, d.Calendar));
        Assert.Equal("21 Jun 2000 BCE (Julian)", AstroCalendar.DateText(d, true));
    }
}
