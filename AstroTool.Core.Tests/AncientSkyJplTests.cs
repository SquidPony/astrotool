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
/// The Moon depends on ΔT through its diurnal parallax (the observer's position follows UT): through the engine's own
/// UT it was 0.50' off with Stephenson-Morrison-Hohenkerk and 0.62' with Espenak-Meeus (2026-12-03); with the lunar
/// ΔT term since (engine ΔT 46,280 s and 46,960 s against JPL's 46,065 s) 0.42' and 1.50', the second at the old
/// 1.5' limit. So since 2026-12-11 the observer is put where Horizons had it (UT from JPL's own TDB−UT), which leaves
/// the ephemeris and the frame of date only, under either ΔT model; <see cref="Same_path_as_the_engine_with_its_own_UT"/>
/// checks that this is the engine's Equator() but for the observer's clock.
/// </summary>
public class AncientSkyJplTests
{
    private readonly ITestOutputHelper _out;
    public AncientSkyJplTests(ITestOutputHelper output) => _out = output;

    private const double JdTt = 991095.25;
    private const double JplTdbMinusUt = 46064.6;
    private static readonly Observer Stonehenge = new(51.1789, -1.8262, 100);

    /// <summary>Astronomy.Equator(body, t, observer, OfDate, Corrected), with the observer placed at <paramref name="observerClock"/>'s UT.</summary>
    private static Equatorial Topocentric(Body body, AstroTime t, AstroTime observerClock)
    {
        var gc = AE.GeoVector(body, t, Aberration.Corrected);
        var obs = AE.ObserverVector(observerClock, Stonehenge, EquatorEpoch.J2000);
        return AE.EquatorFromVector(AE.RotateVector(AE.Rotation_EQJ_EQD(t), new AstroVector(gc.x - obs.x, gc.y - obs.y, gc.z - obs.z, t)));
    }

    // Measured 2026-12-11 (refit of 2026-12-10): Sun 0.04', Moon 0.11' (either ΔT model), Venus 0.01', Mars 0.08', Jupiter 0.24'.
    // Limits were 0.3', 1.5', 0.5', 1.5', 2.5' (2026-12-03 fit, Moon through the engine's own ΔT).
    [Theory]
    [InlineData("Sun", 69.612312701, 22.578890456, 0.1)]
    [InlineData("Moon", 196.861940175, -3.942646539, 0.3)]
    [InlineData("Venus", 24.777355249, 6.934419469, 0.1)]
    [InlineData("Mars", 17.753124228, 6.839384201, 0.2)]
    [InlineData("Jupiter", 322.440112257, -16.789293761, 0.4)]
    public void Ra_dec_of_date_match_DE441_at_2000_BCE(string name, double raDeg, double decDeg, double toleranceArcmin)
    {
        var body = Enum.Parse<Body>(name);
        var t = AstroTime.FromTerrestrialTime(JdTt - AstroCalendar.J2000);
        var eq = Topocentric(body, t, new AstroTime(JdTt - AstroCalendar.J2000 - JplTdbMinusUt / 86400));
        double dRa = ((eq.ra * 15 - raDeg + 540) % 360 - 180) * Math.Cos(decDeg * Math.PI / 180) * 60;
        double dDec = (eq.dec - decDeg) * 60;
        double sep = Math.Sqrt(dRa * dRa + dDec * dDec);
        _out.WriteLine($"{name}: ΔRA·cosδ {dRa:F2}′  ΔDec {dDec:F2}′  sep {sep:F2}′  (observer at JPL's UT; engine ΔT {(t.tt - t.ut) * 86400:F0} s)");
        Assert.True(sep < toleranceArcmin, $"{name} off by {sep:F2} arcmin");
    }

    [Theory]
    [InlineData("Moon")]
    [InlineData("Jupiter")]
    public void Same_path_as_the_engine_with_its_own_UT(string name)
    {
        var body = Enum.Parse<Body>(name);
        var t = AstroTime.FromTerrestrialTime(JdTt - AstroCalendar.J2000);
        var mine = Topocentric(body, t, t);
        var engine = AE.Equator(body, t, Stonehenge, EquatorEpoch.OfDate, Aberration.Corrected);
        Assert.Equal(engine.ra, mine.ra, 1e-10);
        Assert.Equal(engine.dec, mine.dec, 1e-9);
    }

    [Fact]
    public void Calendar_date_of_the_fixture_is_21_June_2000_BCE_Julian()
    {
        var d = AstroCalendar.FromJulianDay(JdTt);
        Assert.Equal((-1999, 6, 21, 18, CalendarKind.Julian), (d.Year, d.Month, d.Day, d.Hour, d.Calendar));
        Assert.Equal("21 Jun 2000 BCE (Julian)", AstroCalendar.DateText(d, true));
    }
}
