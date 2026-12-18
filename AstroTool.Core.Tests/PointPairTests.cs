using System.Text.Json;
using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// Azimuth between two surveyed points with its ± (review 2026-12-18 item 12; feature-gaps 2026-12 §3 #10): Vincenty's
/// inverse against Karney (2013) Table 3 and GeodSolve (as in <see cref="GeodesyTests"/>), the ± formula
/// σ_az = atan(√(σA² + σB²)/d), the apparent altitude with curvature and refraction, and the method record.
/// </summary>
public class PointPairTests
{
    private readonly ITestOutputHelper _out;
    public PointPairTests(ITestOutputHelper o) => _out = o;

    private static SurveyPoint P(double lat, double lon, double err, double? h = null, double? herr = null, string? label = null) =>
        new() { LatDeg = lat, LonDeg = lon, HorizontalErrM = err, HeightM = h, HeightErrM = herr, Label = label };

    [Fact]
    public void Karney_short_line_gives_its_azimuth_distance_and_the_stated_error()
    {
        // Karney 2013 Table 3: α1 = 77.043 533 542 37°, s12 = 4.944 208 m. Two fixes 2 cm and 3 cm: atan(√13 cm / 4.944 m).
        var r = PointPair.Solve(P(-30.12345, 0, 0.02), P(-30.12344, 0.00005, 0.03))!;
        Assert.Equal(77.04353354237, r.AzimuthDeg, 1e-6);
        Assert.Equal(4.944208, r.DistanceM, 1e-6);
        Assert.Equal(Math.Atan(Math.Sqrt(0.02 * 0.02 + 0.03 * 0.03) / r.DistanceM) * 180 / Math.PI, r.AzimuthErrDeg, 1e-12);
        Assert.Equal(0.4178, r.AzimuthErrDeg, 1e-3);
        Assert.Null(r.ApparentAltitudeDeg); // no heights
        Assert.Null(r.Warning);
    }

    [Fact]
    public void GeodSolve_JFK_to_Changi_azimuth_and_a_tiny_error_over_a_long_line()
    {
        static double Dms(int d, int m, double s) => d + m / 60.0 + s / 3600.0;
        var r = PointPair.Solve(P(Dms(40, 38, 23), -Dms(73, 46, 44), 5), P(Dms(1, 21, 33), Dms(103, 59, 22), 5))!;
        Assert.Equal(Dms(3, 18, 29.9), r.AzimuthDeg, 0.06 / 3600);
        Assert.Equal(15347628, r.DistanceM, 0.6);
        Assert.True(r.AzimuthErrDeg < 1e-4);
    }

    [Fact]
    public void Constructed_errors_follow_the_formula_and_close_points_warn()
    {
        // 1 km due north along a meridian at 52°: the azimuth is 0, the distance the meridian arc.
        var a = P(52, -1, 3);
        double dLat = 1000 / PointPair.RadiusAlong(52, 0) * 180 / Math.PI;
        var r = PointPair.Solve(a, P(52 + dLat, -1, 4))!;
        Assert.Equal(0, r.AzimuthDeg, 1e-9);
        Assert.Equal(1000, r.DistanceM, 0.05);
        Assert.Equal(Math.Atan(5.0 / r.DistanceM) * 180 / Math.PI, r.AzimuthErrDeg, 1e-9); // 3-4-5: 0.2865°
        Assert.Equal(0.2865, r.AzimuthErrDeg, 1e-4);

        // Zero ±: zero azimuth error. Two phone fixes (±5 m) 50 m apart: ±8.0°, with a warning.
        Assert.Equal(0, PointPair.Solve(P(52, -1, 0), P(52.001, -1, 0))!.AzimuthErrDeg);
        var close = PointPair.Solve(P(52, -1, 5), P(52 + 50 / 111250.0, -1, 5))!;
        Assert.InRange(close.AzimuthErrDeg, 7.9, 8.2);
        Assert.NotNull(close.Warning);

        // The same point, a bad latitude, a negative ±: no answer.
        Assert.Null(PointPair.Solve(a, a));
        Assert.Null(PointPair.Solve(P(95, 0, 1), a));
        Assert.Null(PointPair.Solve(P(51, 0, -1), a));
    }

    [Fact]
    public void Euler_radius_is_the_meridian_and_prime_vertical_radii_at_the_ends()
    {
        double e2 = Geodesy.WgsF * (2 - Geodesy.WgsF);
        Assert.Equal(Geodesy.WgsA * (1 - e2), PointPair.RadiusAlong(0, 0), 1e-6);    // M at the equator: 6 335 439.327 m
        Assert.Equal(Geodesy.WgsA, PointPair.RadiusAlong(0, 90), 1e-6);              // N at the equator
        Assert.Equal(6335439.327, PointPair.RadiusAlong(0, 180), 1e-3);
        double polar = Geodesy.WgsA / (1 - Geodesy.WgsF);                             // a²/b at the pole, any direction
        Assert.Equal(polar, PointPair.RadiusAlong(90, 37), 1e-3);
    }

    [Fact]
    public void Altitude_with_curvature_and_refraction()
    {
        const double R = 6_371_000;
        // Equal heights 10 km apart: the chord dips by half the central angle, and refraction lifts back k of it:
        // alt = −(1 − k)·d/(2R) exactly.
        double half = 10_000 / (2 * R) * 180 / Math.PI; // 0.04497°
        Assert.Equal(-half, PointPair.GeometricAltitude(0, 0, 10_000, R), 12);
        Assert.Equal(-(1 - 0.13) * half, PointPair.ApparentAltitude(0, 0, 10_000, R), 12);
        Assert.Equal(0.13 * half, PointPair.TerrestrialRefraction(10_000, R), 12);

        // 100 m up at 1 km: close to the plane-and-correction rule atan((Δh − (1 − k)d²/2R)/d).
        double plane = Math.Atan((100 - 0.87 * 1000.0 * 1000 / (2 * R)) / 1000) * 180 / Math.PI;
        Assert.Equal(plane, PointPair.ApparentAltitude(0, 100, 1000, R), 0.0002);

        // HeightFor inverts ApparentAltitude.
        foreach (double alt in new[] { -1.0, 0, 0.5, 3, 20 })
            foreach (double d in new[] { 30.0, 800, 25_000 })
                Assert.Equal(alt, PointPair.ApparentAltitude(0, PointPair.HeightFor(alt, d, R), d, R), 9);
    }

    [Fact]
    public void Heights_give_the_foresights_altitude_and_its_error()
    {
        // Observer's ground 120 m (±0.5), eye 1.6 m; foresight top 150 m (±0.5), 2 km north; ±3 m and ±4 m across.
        double dLat = 2000 / PointPair.RadiusAlong(52, 0) * 180 / Math.PI;
        var r = PointPair.Solve(P(52, -1, 3, 120, 0.5), P(52 + dLat, -1, 4, 150, 0.5), eyeHeightM: 1.6)!;
        double R = r.RadiusM;
        Assert.Equal(PointPair.ApparentAltitude(121.6, 150, r.DistanceM, R), r.ApparentAltitudeDeg!.Value, 12);
        Assert.Equal(PointPair.TerrestrialRefraction(r.DistanceM, R), r.RefractionDeg!.Value, 12);
        Assert.Equal(0.8135 - 0.0078, r.ApparentAltitudeDeg!.Value, 0.001); // atan(28.4/2000) less (1 − k)·d/2R
        _out.WriteLine($"alt {r.ApparentAltitudeDeg:F4} ± {r.AltitudeErrDeg:F4}, refraction {r.RefractionDeg:F5}, per 0.1 k {r.AltitudePerTenthKDeg:F5}");

        // ±: heights atan(√0.5/2000) = 0.0203°, distance ±5 m moves the 0.81° altitude by about 0.002°; in quadrature.
        double heightPart = Math.Atan(Math.Sqrt(0.5) / r.DistanceM) * 180 / Math.PI;
        double distPart = Math.Abs(PointPair.ApparentAltitude(121.6, 150, r.DistanceM + 5, R) - PointPair.ApparentAltitude(121.6, 150, r.DistanceM - 5, R)) / 2;
        Assert.Equal(Math.Sqrt(heightPart * heightPart + distPart * distPart), r.AltitudeErrDeg!.Value, 12);
        Assert.InRange(distPart, 0.0015, 0.0025);
        Assert.Equal(0.1 * r.DistanceM / (2 * R) * 180 / Math.PI, r.AltitudePerTenthKDeg, 12);

        // One height missing: no altitude.
        Assert.Null(PointPair.Solve(P(52, -1, 3, 120, 0.5), P(52 + dLat, -1, 4))!.ApparentAltitudeDeg);
    }

    [Fact]
    public void The_method_record_round_trips_and_is_described()
    {
        var rec = new PointPairRecord
        {
            From = P(52, -1, 3, 120, 0.5, "saved site Stone A"), To = P(52.01, -1, 4, null, null, "typed"),
            DistanceM = 1112.3, AltitudeFromHeights = false,
        };
        var m = SightlineMethods.ForTyped(SightlineMethods.TwoPoints, "Emlid Reach RS2", SightlineMethods.PositionTyped, null, null, "1.25.0") with { PointPair = rec };
        Assert.Null(SightlineMethods.Check(m));
        var web = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var back = JsonSerializer.Deserialize<SightlineMethod>(JsonSerializer.Serialize(m, web), web)!;
        Assert.Equal(1112.3, back.PointPair!.DistanceM);
        Assert.Equal("saved site Stone A", back.PointPair.From!.Label);
        Assert.Null(back.PointPair.To!.HeightM);
        Assert.Equal("Two GNSS or surveyed points", SightlineMethods.Label(SightlineMethods.TwoPoints));
        Assert.Contains(SightlineMethods.TwoPoints, SightlineMethods.Kinds);
        string summary = SightlineMethods.Summary(m);
        _out.WriteLine(summary);
        Assert.Contains("from 52.000000, −1.000000 ±3 m, h 120.0 ±0.5 m (saved site Stone A) to 52.010000, −1.000000 ±4 m (typed), 1112.3 m", summary);

        // A record without it saves exactly as before.
        Assert.DoesNotContain("pointPair", JsonSerializer.Serialize(m with { PointPair = null }, web));
        Assert.Equal("method: two-point positions out of range",
            SightlineMethods.Check(m with { PointPair = rec with { From = P(91, 0, 1) } }));
    }

    [Fact]
    public void The_methods_paragraph_states_how_and_the_error_formula()
    {
        double dLat = 2000 / PointPair.RadiusAlong(52, 0) * 180 / Math.PI;
        var a = P(52, -1, 3, 120, 0.5, "saved site Stone A");
        var b = P(52 + dLat, -1, 4, 150, 0.5, "typed");
        var r = PointPair.Solve(a, b, 1.6)!;
        var rec = new PointPairRecord { From = a, To = b, DistanceM = r.DistanceM, AltitudeFromHeights = true, RefractionK = 0.13, EyeHeightM = 1.6 };
        var method = SightlineMethods.ForTyped(SightlineMethods.TwoPoints, "Emlid Reach RS2", SightlineMethods.PositionTyped, null, null, "1.25.0") with { PointPair = rec };
        var m = Measurements.Reduce(new SkyTime(9000), new GeoLocation(52, -1, 120), "Stone A", r.AzimuthDeg, r.ApparentAltitudeDeg!.Value,
            r.AzimuthErrDeg, r.AltitudeErrDeg!.Value, "manual", "", null, null, method);
        string p = MethodsParagraph.Write(new[] { m }, "1.25.0", DeltaTModel.EspenakMeeus);
        _out.WriteLine(p);
        Assert.Contains("computed from the positions of two surveyed points", p);
        Assert.Contains("(positions from Emlid Reach RS2; WGS84)", p);
        Assert.Contains("Vincenty's (1975) inverse method", p);
        Assert.Contains("σ_az = atan(√(σA² + σB²)/d)", p);
        Assert.Contains("The points were 2000 m apart.", p);
        Assert.Contains("k = 0.13", p);
        Assert.Contains("observer's eye 1.6 m above the ground", p);
    }
}
