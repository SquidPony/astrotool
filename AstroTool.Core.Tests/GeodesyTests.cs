using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// Bearings to places (My lines; feature-gaps 2026-12 item 11): Vincenty's inverse solution on WGS84 against published
/// geodesics. Sources: C. F. F. Karney, "Algorithms for geodesics", J. Geodesy 87, 43–55 (2013), arXiv:1109.4448,
/// Tables 2–6 (WGS84, Table 1); GeographicLib's GeodSolve(1) manual page, EXAMPLES (JFK to Singapore Changi).
/// </summary>
public class GeodesyTests
{
    private readonly ITestOutputHelper _out;
    public GeodesyTests(ITestOutputHelper o) => _out = o;

    private static double Dms(int d, int m, double s) => d + m / 60.0 + s / 3600.0;

    [Fact]
    public void Karney_table_2_direct_example_inverted()
    {
        // Table 2: φ1 = 40°, α1 = 30°, s12 = 10 000 km gives φ2 = 41.793 310 205 06°, λ12 = 137.844 900 043 77°,
        // α2 = 149.090 169 318 07°. Solving the inverse problem between those points must give α1 and s12 back.
        var g = Geodesy.Inverse(40, 0, 41.79331020506, 137.84490004377)!.Value;
        _out.WriteLine($"{g.InitialBearingDeg:F11} {g.FinalBearingDeg:F11} {g.DistanceM:F6}");
        Assert.Equal(30, g.InitialBearingDeg, 1e-6);
        Assert.Equal(149.09016931807, g.FinalBearingDeg, 1e-6);
        Assert.Equal(10_000_000, g.DistanceM, 0.001); // Vincenty's series: well under a millimetre
    }

    [Fact]
    public void Karney_table_3_short_line()
    {
        // Table 3: φ1 = −30.123 45°, φ2 = −30.123 44°, λ12 = 0.000 05° gives α1 = 77.043 533 542 37°,
        // α2 = 77.043 508 449 13°, s12 = 4.944 208 m.
        var g = Geodesy.Inverse(-30.12345, 0, -30.12344, 0.00005)!.Value;
        _out.WriteLine($"{g.InitialBearingDeg:F11} {g.FinalBearingDeg:F11} {g.DistanceM:F7}");
        Assert.Equal(77.04353354237, g.InitialBearingDeg, 1e-6);
        Assert.Equal(77.04350844913, g.FinalBearingDeg, 1e-6);
        Assert.Equal(4.944208, g.DistanceM, 1e-6);
    }

    [Fact]
    public void GeodSolve_example_JFK_to_Changi()
    {
        // GeodSolve -i -: -p 0 with 40:38:23N 073:46:44W 01:21:33N 103:59:22E prints
        // 003:18:29.9 177:29:09.2 15347628 (azimuths to 0.1″, distance to 1 m).
        var g = Geodesy.Inverse(Dms(40, 38, 23), -Dms(73, 46, 44), Dms(1, 21, 33), Dms(103, 59, 22))!.Value;
        _out.WriteLine($"{g.InitialBearingDeg:F7} {g.FinalBearingDeg:F7} {g.DistanceM:F3}");
        Assert.Equal(Dms(3, 18, 29.9), g.InitialBearingDeg, 0.06 / 3600);
        Assert.Equal(Dms(177, 29, 9.2), g.FinalBearingDeg, 0.06 / 3600);
        Assert.Equal(15347628, g.DistanceM, 0.6);
        // As the app shows it: 0.01°.
        Assert.Equal("3.31", g.InitialBearingDeg.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Nearly_antipodal_points_give_no_bearing_rather_than_a_wrong_one()
    {
        // Karney Tables 4–6: φ1 = −30°, φ2 = 29.9°, λ12 = 179.8° (nearly antipodal) has α1 = 161.890 524 736 33°,
        // α2 = 18.090 737 245 74°, s12 = 19 989 832.827 610 m. Vincenty's iteration fails here; the answer must be
        // either absent or right.
        var g = Geodesy.Inverse(-30, 0, 29.9, 179.8);
        _out.WriteLine(g?.ToString() ?? "null");
        if (g is { } r)
        {
            Assert.Equal(161.89052473633, r.InitialBearingDeg, 1e-6);
            Assert.Equal(18.09073724574, r.FinalBearingDeg, 1e-6);
            Assert.Equal(19989832.827610, r.DistanceM, 0.001);
        }
    }

    [Fact]
    public void Same_place_and_bad_input_give_null()
    {
        Assert.Null(Geodesy.Inverse(51.5, -1.2, 51.5, -1.2));
        Assert.Null(Geodesy.Inverse(91, 0, 0, 0));
        Assert.Null(Geodesy.Inverse(double.NaN, 0, 0, 0));
    }
}
