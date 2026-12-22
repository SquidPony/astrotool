using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// Grid convergence for typed grid bearings (feature-gaps 2026-12 item 8): the Transverse Mercator forward projection
/// against published worked examples.
/// Sources: Ordnance Survey, "A guide to coordinate systems in Great Britain", section "Converting between grid
/// eastings and northings and ellipsoidal latitude and longitude" (docs.os.uk, read 2026-12-17), worked example
/// φ 52°39′27.2531″ N, λ 1°43′04.5177″ E (Airy 1830, National Grid) → E 651 409.903 m, N 313 177.270 m.
/// Geoscience Australia's GeodePy, geodepy/tests/test_convert.py, test_geo2grid (read 2026-12-17): GRS80, MGA zone 55,
/// φ −37°48′26.67598″, λ 144°58′16.44114″ → E 321 405.5592, N 5 813 614.1613, point scale factor 0.999 992 87,
/// grid convergence −1.243 981 133 1° (GA's sign: grid bearing = azimuth + grid convergence, so true azimuth = grid
/// bearing + 1.244°).
/// </summary>
public class TransverseMercatorTests
{
    private readonly ITestOutputHelper _out;
    public TransverseMercatorTests(ITestOutputHelper o) => _out = o;

    private static double Dms(int d, int m, double s) => d + m / 60.0 + s / 3600.0;

    [Fact]
    public void Ordnance_Survey_worked_example()
    {
        var p = TransverseMercator.Forward(TransverseMercator.NationalGrid, Dms(52, 39, 27.2531), Dms(1, 43, 4.5177))!.Value;
        _out.WriteLine($"E {p.EastingM:F4} N {p.NorthingM:F4} γ {p.ConvergenceDeg:F6} k {p.ScaleFactor:F8}");
        Assert.Equal(651409.903, p.EastingM, 0.002);
        Assert.Equal(313177.270, p.NorthingM, 0.002);
        // East of the central meridian (2° W) in the north: grid north lies east of true north.
        Assert.True(p.ConvergenceDeg > 0);
    }

    [Fact]
    public void Geoscience_Australia_geodepy_example()
    {
        var mga55 = new TmGrid("mga55", "MGA zone 55", Geodesy.WgsA, 1 / TransverseMercator.Grs80InvF, 0, 147, 0.9996, 500000, 10_000_000);
        var p = TransverseMercator.Forward(mga55, -Dms(37, 48, 26.67598), Dms(144, 58, 16.44114))!.Value;
        _out.WriteLine($"E {p.EastingM:F4} N {p.NorthingM:F4} γ {p.ConvergenceDeg:F10} k {p.ScaleFactor:F8}");
        Assert.Equal(321405.5592, p.EastingM, 0.001);
        Assert.Equal(5813614.1613, p.NorthingM, 0.001);
        Assert.Equal(0.99999287, p.ScaleFactor, 1e-8);
        Assert.Equal(1.2439811331, p.ConvergenceDeg, 1e-8);
    }

    [Fact]
    public void Utm_helper_matches_the_explicit_grid_and_zones_are_standard()
    {
        Assert.Equal(31, TransverseMercator.UtmZone(51.5, 0.5));
        Assert.Equal(30, TransverseMercator.UtmZone(51.18, -1.83)); // Stonehenge
        Assert.Equal(32, TransverseMercator.UtmZone(60.4, 5.3));    // Bergen: the widened zone 32
        Assert.Equal(33, TransverseMercator.UtmZone(78.2, 15.6));   // Longyearbyen: Svalbard's zone 33
        Assert.Equal(15, TransverseMercator.UtmZone(38.66, -90.06)); // Cahokia (zone 15 runs 96° W to 90° W)
        // On the central meridian there is no convergence.
        Assert.Equal(0, TransverseMercator.Convergence(TransverseMercator.Utm(30, false), 51, -3)!.Value, 1e-12);
        // Convergence is odd in longitude about the central meridian and in latitude about the equator.
        var g = TransverseMercator.Utm(15, false);
        double c1 = TransverseMercator.Convergence(g, 38.66, -90.06)!.Value, c2 = TransverseMercator.Convergence(g, 38.66, -95.94)!.Value;
        Assert.Equal(-c1, c2, 1e-12);
        Assert.Equal(-c1, TransverseMercator.Convergence(TransverseMercator.Utm(15, true), -38.66, -90.06)!.Value, 1e-12);
        // Near the edge of a zone at mid latitudes it is close to Δλ·sin φ (the spherical first term): about 2° here.
        Assert.Equal(2.94 * Math.Sin(38.66 * Math.PI / 180), c1, 0.01);
    }

    [Fact]
    public void Refuses_far_from_the_central_meridian()
    {
        Assert.Null(TransverseMercator.Forward(TransverseMercator.NationalGrid, 40, 100));
        Assert.Null(TransverseMercator.Forward(TransverseMercator.NationalGrid, double.NaN, 0));
    }
}
