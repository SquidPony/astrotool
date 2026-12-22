using Xunit;
using AstroTool.Core.Sky;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Tests;

/// <summary>
/// Reference values from NASA JPL Horizons (fetched 2026-12-03), observer table, topocentric,
/// site 40.7128 N, 74.0060 W, 10 m; time 2026-12-03 06:43:12 UT (JD 2461377.78);
/// quantities 2 (apparent RA/Dec) and 4 (apparent az/el), APPARENT=AIRLESS (no refraction).
/// </summary>
public class SkyEngineJplTests
{
    private static readonly DateTime When = new(2026, 12, 3, 6, 43, 12, DateTimeKind.Utc);
    private static readonly GeoLocation Nyc = new(40.7128, -74.0060, 10);

    // 1 arcminute: the brief demands high accuracy; Astronomy Engine is specified to about this.
    private const double OneArcminDeg = 1.0 / 60.0;

    public static TheoryData<string, double, double, double, double> Horizons => new()
    {
        // id,       RA deg,     Dec deg,    Az deg,      El deg (airless)
        { "sun",     249.54031, -22.10649,   62.020880, -59.033930 },
        { "moon",    184.65683,  -6.00041,   97.316965,  -0.703332 },
        { "mercury", 233.37515, -17.86347,   73.411156, -44.864805 },
        { "venus",   207.90535,  -9.61222,   84.927229, -20.619939 },
        { "mars",    155.59835,  12.70154,  102.637965,  33.333599 },
        { "jupiter", 149.37151,  13.31864,  107.000951,  38.302788 },
        { "saturn",    8.35028,   0.79865,  270.970582,   0.096538 },
        { "uranus",   61.37131,  20.68326,  249.233639,  52.436922 },
        { "neptune",   2.05995,  -0.62984,  274.002238,  -5.599470 },
    };

    [Theory]
    [MemberData(nameof(Horizons))]
    public void Body_matches_JPL_within_one_arcminute(string id, double raDeg, double decDeg, double azDeg, double elDeg)
    {
        var body = SkyEngine.Bodies.Single(b => b.Id == id);
        var p = SkyEngine.Place(body, When, Nyc);

        AssertAngle(raDeg, p.RightAscensionHours * 15.0, OneArcminDeg * Math.Max(1, 1 / Math.Cos(decDeg * Math.PI / 180)), $"{id} RA");
        AssertAngle(decDeg, p.DeclinationDeg, OneArcminDeg, $"{id} Dec");
        AssertAngle(elDeg, p.AltitudeAirlessDeg, OneArcminDeg, $"{id} altitude");
        AssertAngle(azDeg, p.AzimuthDeg, OneArcminDeg / Math.Max(0.05, Math.Cos(elDeg * Math.PI / 180)), $"{id} azimuth");
    }

    [Fact]
    public void Io_matches_JPL_within_one_arcminute()
    {
        // Horizons target 501 (Io): RA 149.35705, Dec 13.32457, Az 107.007288, El 38.317232 (airless)
        var io = SkyEngine.PlaceGalileanMoons(When, Nyc).Single(m => m.Id == "io");
        AssertAngle(149.35705, io.RightAscensionHours * 15.0, OneArcminDeg, "Io RA");
        AssertAngle(13.32457, io.DeclinationDeg, OneArcminDeg, "Io Dec");
        AssertAngle(38.317232, io.AltitudeAirlessDeg, OneArcminDeg, "Io altitude");
        AssertAngle(107.007288, io.AzimuthDeg, OneArcminDeg, "Io azimuth");
    }

    [Fact]
    public void Io_offset_from_Jupiter_matches_JPL_to_a_few_arcseconds()
    {
        // The moon-vs-planet offset is what a zoomed view shows; it must be much tighter than 1'.
        var jupiter = SkyEngine.Place(SkyEngine.Bodies.Single(b => b.Id == "jupiter"), When, Nyc);
        var io = SkyEngine.PlaceGalileanMoons(When, Nyc).Single(m => m.Id == "io");
        double dRaArcsec = (io.RightAscensionHours - jupiter.RightAscensionHours) * 15 * 3600 * Math.Cos(jupiter.DeclinationDeg * Math.PI / 180);
        double dDecArcsec = (io.DeclinationDeg - jupiter.DeclinationDeg) * 3600;
        double jplDRa = (149.35705 - 149.37151) * 3600 * Math.Cos(13.31864 * Math.PI / 180);
        double jplDDec = (13.32457 - 13.31864) * 3600;
        Assert.InRange(dRaArcsec - jplDRa, -3, 3);
        Assert.InRange(dDecArcsec - jplDDec, -3, 3);
    }

    [Fact]
    public void Refraction_lifts_objects_near_the_horizon()
    {
        var saturn = SkyEngine.Place(SkyEngine.Bodies.Single(b => b.Id == "saturn"), When, Nyc);
        // ~0.1 deg geometric altitude: standard refraction adds roughly half a degree.
        Assert.InRange(saturn.AltitudeDeg - saturn.AltitudeAirlessDeg, 0.3, 0.7);
    }

    [Theory]
    // name, RA J2000 h, Dec J2000 deg, pmRA* mas/yr, pmDec mas/yr  (Hipparcos new reduction)
    [InlineData("Sirius", 6.752481, -16.716116, -546.01, -1223.07)]
    [InlineData("Altair", 19.846389, 8.868321, 536.23, 385.29)]
    [InlineData("Vega", 18.615649, 38.783692, 200.94, 286.23)]
    [InlineData("Polaris", 2.530301, 89.264109, 44.48, -11.85)]
    public void Star_projection_agrees_with_Astronomy_Engine_star_path(string name, double ra, double dec, double pmRa, double pmDec)
    {
        var proj = new SkyEngine.StarProjector(When, Nyc);
        var mine = proj.Project(ra, dec, pmRa, pmDec);

        // Independent path inside the library: a user-defined star at the proper-motion-corrected position.
        double years = new AstroTime(When).tt / 365.25;
        double decNow = dec + pmDec * years / 3.6e6;
        double raNow = ra + pmRa * years / 3.6e6 / Math.Cos(dec * Math.PI / 180) / 15.0;
        AE.DefineStar(Body.Star7, raNow, decNow, 1000);   // own slot: Star1 belongs to the app code under StarSlot.Gate
        var time = new AstroTime(When);
        var obs = new Observer(Nyc.LatitudeDeg, Nyc.LongitudeDeg, Nyc.HeightM);
        var eq = AE.Equator(Body.Star7, time, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        var hor = AE.Horizon(time, obs, eq.ra, eq.dec, Refraction.None);

        AssertAngle(hor.altitude, mine.AltAirlessDeg, OneArcminDeg, $"{name} altitude");
        AssertAngle(eq.dec, mine.DecDeg, OneArcminDeg, $"{name} Dec");
    }

    [Fact]
    public void Regression_old_engine_put_Altair_high_in_the_sky_it_is_below_the_horizon()
    {
        var altair = new SkyEngine.StarProjector(When, Nyc).Project(19.846389, 8.868321, 536.23, 385.29);
        Assert.True(altair.AltDeg < -20, $"Altair altitude {altair.AltDeg:F1}");
        Assert.Equal("Aquila", altair.Constellation);
    }

    private static void AssertAngle(double expectedDeg, double actualDeg, double tolDeg, string what)
    {
        double diff = ((actualDeg - expectedDeg) % 360 + 540) % 360 - 180;
        Assert.True(Math.Abs(diff) <= tolDeg,
            $"{what}: expected {expectedDeg:F5}, got {actualDeg:F5} (off by {diff * 60:F2}')");
    }
}

public class GalileanMagnitudeTests
{
    [Fact]
    public void Galilean_moons_have_plausible_magnitudes()
    {
        // Near the 2026-12-03 geometry (Jupiter ~5 AU from Earth) all four are about mag 5-6.
        var moons = SkyEngine.PlaceGalileanMoons(new DateTime(2026, 12, 3, 6, 43, 12, DateTimeKind.Utc), new GeoLocation(40.7128, -74.006, 10)).ToList();
        Assert.Equal(4, moons.Count);
        Assert.All(moons, m => Assert.InRange(m.Magnitude!.Value, 4.3, 6.3));
        Assert.True(moons.Single(m => m.Id == "ganymede").Magnitude < moons.Single(m => m.Id == "callisto").Magnitude);
    }
}
