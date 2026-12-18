using System.Numerics;
using AstroTool.Core.Sky;
using Xunit;

namespace AstroTool.Core.Tests;

/// <summary>
/// Field comparison, heading quality and sky calibration (DECISIONS.md 2026-12-17, "Compass trust pack").
/// Magnetic values are NOAA NCEI's official WMM2025 test values (WMM2025_TEST_VALUES.txt, released December 2024,
/// https://www.ncei.noaa.gov/sites/default/files/2025-02/WMM2025_TEST_VALUES.txt), epoch 2025.0, height 0 km.
/// </summary>
public class CompassTrustTests
{
    // Lat, lon, X (north), Y (east), Z (down), H, F (nT), inclination, declination (deg): NOAA WMM2025 test values.
    private static readonly (double Lat, double Lon, double X, double Y, double Z, double H, double F, double I, double D)[] Noaa =
    {
        (80, 0, 6521.6, 145.9, 54791.5, 6523.2, 55178.5, 83.21, 1.28),
        (0, 120, 39677.8, -109.6, -10580.2, 39677.9, 41064.3, -14.93, -0.16),
        (-80, 240, 6117.5, 15751.9, -52022.5, 16898.1, 54698.2, -72.00, 68.78),
    };

    private static MagneticExpectation Expect(int row) =>
        new(Noaa[row].F, Noaa[row].I, Noaa[row].D, Noaa[row].H, "WMM2025 test values");

    // Phone lying flat, top edge north: device x = east, y = north, z = up; the gravity sensor reads +g up.
    private static Vector3 FieldEnu(int row) => new((float)Noaa[row].Y, (float)Noaa[row].X, (float)-Noaa[row].Z);
    private static readonly Vector3 Up = new(0, 0, 9.81f);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Dip_and_strength_from_the_phone_vectors_match_NOAA(int row)
    {
        var b = FieldEnu(row);
        Assert.Equal(Noaa[row].F, MagneticCheck.Magnitude(b.X, b.Y, b.Z), 0); // within 0.5 nT (NOAA rounds to 0.1)
        var dip = MagneticCheck.InclinationDeg(b.X, b.Y, b.Z, Up.X, Up.Y, Up.Z)!.Value;
        Assert.InRange(dip - Noaa[row].I, -0.01, 0.01);
    }

    [Fact]
    public void Dip_does_not_depend_on_how_the_phone_is_held()
    {
        var q = Quaternion.CreateFromYawPitchRoll(0.7f, -1.1f, 0.4f); // any attitude: both vectors turn together
        var b = Vector3.Transform(FieldEnu(1), q);
        var g = Vector3.Transform(Up, q);
        var dip = MagneticCheck.InclinationDeg(b.X, b.Y, b.Z, g.X, g.Y, g.Z)!.Value;
        Assert.InRange(dip - Noaa[1].I, -0.01, 0.01);
        Assert.Null(MagneticCheck.InclinationDeg(0, 0, 0, g.X, g.Y, g.Z));
    }

    [Fact]
    public void The_field_the_model_expects_passes()
    {
        var e = Expect(1);
        var c = MagneticCheck.Compare(Noaa[1].F / 1000, Noaa[1].I, e);
        Assert.Equal(FieldLevel.Ok, c.Level);
        Assert.Null(c.Message);
        Assert.InRange(c.DisturbanceUt, 0, 1e-6);
    }

    [Fact]
    public void A_much_stronger_field_warns_and_names_the_likely_causes()
    {
        var c = MagneticCheck.Compare(Noaa[1].F / 1000 * 1.18, null, Expect(1));
        Assert.Equal(FieldLevel.Warning, c.Level);
        Assert.Contains("18% stronger than expected", c.Message);
        Assert.Contains("phone case", c.Message);
        // The smallest disturbance is the 18% difference; across a 39.7 µT horizontal field it can turn a compass ~10.7°.
        Assert.Equal(0.18 * Noaa[1].F / 1000, c.DisturbanceUt, 6);
        double expected = Math.Asin(0.18 * Noaa[1].F / Noaa[1].H) * 180 / Math.PI;
        Assert.Equal(expected, c.PossibleHeadingErrorDeg, 6);
    }

    [Fact]
    public void A_weaker_field_or_a_different_dip_is_a_caution_then_a_warning()
    {
        var e = Expect(1);
        var weak = MagneticCheck.Compare(Noaa[1].F / 1000 * 0.88, Noaa[1].I, e);
        Assert.Equal(FieldLevel.Caution, weak.Level);
        Assert.Contains("12% weaker", weak.Message);
        Assert.Equal(FieldLevel.Caution, MagneticCheck.Compare(Noaa[1].F / 1000, Noaa[1].I + 6, e).Level);
        var steep = MagneticCheck.Compare(Noaa[1].F / 1000, Noaa[1].I + 11, e);
        Assert.Equal(FieldLevel.Warning, steep.Level);
        Assert.Contains("dips 11° more steeply", steep.Message);
        // Same strength, direction 11° off: the disturbance is the chord 2F sin(5.5°).
        Assert.Equal(2 * Noaa[1].F / 1000 * Math.Sin(5.5 * Math.PI / 180), steep.DisturbanceUt, 6);
    }

    [Fact]
    public void Heading_error_from_a_disturbance_is_the_angle_it_can_turn_the_horizontal_field()
    {
        Assert.Equal(30, MagneticCheck.HeadingErrorFromDisturbanceDeg(10, 20), 9);
        Assert.Equal(90, MagneticCheck.HeadingErrorFromDisturbanceDeg(25, 20));
        Assert.Equal(3, MagneticCheck.MinDisturbance(53, 50, null), 9);
    }

    [Fact]
    public void NOAA_polar_zones_and_declination_error_grow_towards_the_magnetic_pole()
    {
        Assert.Null(MagneticCheck.PolarNote(Expect(0))); // H 6523 nT: just outside NOAA's caution zone
        Assert.Contains("caution zone", MagneticCheck.PolarNote(Expect(0) with { HorizontalNt = 5000 }));
        Assert.Contains("blackout zone", MagneticCheck.PolarNote(Expect(0) with { HorizontalNt = 1500 }));
        Assert.True(MagneticCheck.DeclinationSigmaDeg(Noaa[0].H) > MagneticCheck.DeclinationSigmaDeg(Noaa[1].H));
        Assert.InRange(MagneticCheck.DeclinationSigmaDeg(Noaa[1].H), 0.26, 0.5);
    }

    private static readonly long Now = new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();

    private static HeadingQualityInput Input(int? status = 3, double? rvDeg = null, CompassCalibration? cal = null,
        FieldCheck? field = null, double lat = 0, double lon = 120, double? fieldUt = 41.0643, long? now = null) =>
        new(rvDeg, status, field, Expect(1), cal, now ?? Now, lat, lon, fieldUt);

    private static CompassCalibration Cal(long at, double sight = 0.5) =>
        new(at, "star sight", "Arcturus", 3.2, -0.4, sight, 41.0643, 0, 120);

    [Fact]
    public void Uncalibrated_quality_follows_the_sensor_status_or_androids_own_estimate()
    {
        var high = HeadingQualityModel.Estimate(Input(status: 3));
        Assert.InRange(high.SigmaDeg, 5, 5.1);
        Assert.Equal(HeadingLevel.Fair, high.Level);
        Assert.Equal("compass ±5°", high.Label);
        Assert.Equal(HeadingLevel.Poor, HeadingQualityModel.Estimate(Input(status: 1)).Level);
        var rv = HeadingQualityModel.Estimate(Input(status: 1, rvDeg: 3));
        Assert.InRange(rv.SigmaDeg, 3, 3.1);
        Assert.Contains(rv.Notes, n => n.Contains("Not calibrated"));
    }

    [Fact]
    public void A_fresh_sight_tightens_the_estimate_and_its_weight_fades()
    {
        var fresh = HeadingQualityModel.Estimate(Input(cal: Cal(Now - 60_000)));
        Assert.Equal(HeadingLevel.Good, fresh.Level);
        Assert.InRange(fresh.SigmaDeg, 1.3, 1.4); // sqrt(0.5² + (0.25·5)²) ≈ 1.35
        var hourOld = HeadingQualityModel.Estimate(Input(cal: Cal(Now - 3_600_000)));
        Assert.True(hourOld.SigmaDeg > fresh.SigmaDeg);
        var spent = HeadingQualityModel.Estimate(Input(cal: Cal(Now - 3 * 3_600_000)));
        Assert.Equal(HeadingQualityModel.Estimate(Input()).SigmaDeg, spent.SigmaDeg, 9);
        Assert.Equal("compass ±0.6°", HeadingQualityModel.Label(0.6));
    }

    [Fact]
    public void A_calibration_stops_counting_elsewhere_later_or_in_a_changed_field()
    {
        var c = Cal(Now - 60_000);
        Assert.Null(HeadingQualityModel.StaleReason(c, Now, 0, 120, 41.0643));
        Assert.Contains("another place", HeadingQualityModel.StaleReason(c, Now, 0.02, 120, 41.0643)); // 2.2 km away
        Assert.Contains("changed by 6%", HeadingQualityModel.StaleReason(c, Now, 0, 120, 41.0643 * 1.06));
        Assert.Contains("13 h", HeadingQualityModel.StaleReason(Cal(Now - 13 * 3_600_000), Now, 0, 120, null));
        var q = HeadingQualityModel.Estimate(Input(cal: c, lat: 0.02));
        Assert.Contains(q.Notes, n => n.Contains("Calibration not counted"));
    }

    [Fact]
    public void A_field_anomaly_widens_the_estimate_to_what_the_disturbance_can_do()
    {
        var f = MagneticCheck.Compare(Noaa[1].F / 1000 * 1.18, null, Expect(1));
        var q = HeadingQualityModel.Estimate(Input(field: f));
        Assert.True(q.SigmaDeg >= f.PossibleHeadingErrorDeg);
        Assert.Equal(HeadingLevel.Poor, q.Level);
        Assert.Contains(q.Notes, n => n.Contains("18% stronger"));
    }

    private static readonly GeoLocation Stonehenge = new(51.1789, -1.8262, 100);

    [Fact]
    public void A_Sun_sight_gives_the_same_correction_as_before()
    {
        var t = SkyTime.FromUtc(new DateTime(2026, 6, 21, 12, 0, 0, DateTimeKind.Utc));
        var sun = SkyEngine.Place(SkyEngine.Bodies.First(b => b.Id == "sun"), t, Stonehenge);
        var c = SkyCalibration.Candidates(t, Stonehenge, sun.AzimuthDeg + 6, sun.AltitudeDeg - 1);
        Assert.Equal("sun", c[0].Id);
        Assert.DoesNotContain(c, x => x.Kind == SkyObjectKind.Star); // daytime: no stars offered
        double raw = sun.AzimuthDeg - 2.5;
        var o = SkyCalibration.Offsets(c[0], raw, sun.AltitudeDeg + 0.4, 0, 0.5);
        Assert.Null(o.Refusal);
        Assert.Equal(Measurements.SunSightCorrection(t, Stonehenge, raw), o.HeadingDeg, 9);
        Assert.Equal(-0.4, o.TiltDeg, 9);
        Assert.True(o.TiltUsed);
    }

    [Fact]
    public void At_night_the_nearest_bright_star_is_offered_first()
    {
        var t = SkyTime.FromUtc(new DateTime(2026, 6, 21, 22, 0, 0, DateTimeKind.Utc));
        var arcturus = SkyCatalog.BrightStars.First(s => s.ProperName == "Arcturus");
        var p = new SkyEngine.StarProjector(t, Stonehenge).Project(arcturus);
        Assert.InRange(p.AltDeg, 5, 70); // guard: the case needs Arcturus well placed
        var c = SkyCalibration.Candidates(t, Stonehenge, p.AzDeg + 2, p.AltDeg);
        Assert.Equal("Arcturus", c[0].Name);
        Assert.InRange(c[0].SeparationDeg, 0.5, 2);
        Assert.All(c, x => Assert.True(x.SeparationDeg <= SkyCalibration.SearchRadiusDeg));
        var o = SkyCalibration.Offsets(c[0], p.AzDeg - 3.2, p.AltDeg + 0.4, 0, 0.5);
        Assert.Equal(3.2, o.HeadingDeg, 9);
        Assert.Equal(-0.4, o.TiltDeg, 9);
        Assert.Equal(0.5 / Math.Cos(p.AltDeg * Math.PI / 180), o.SigmaDeg, 9);
    }

    // Review 2026-12-18 #4: a sight too low to set the tilt hands the current tilt back; the tilt's origin (a horizon
    // match) must stay, not be relabelled as the sight.
    [Fact]
    public void A_low_sight_keeps_the_tilt_and_its_origin()
    {
        var low = new CalibrationTarget("sun", "Sun", SkyObjectKind.Sun, 120, 2, -26.7, 1);
        double tilt = -1.3, roll = 0.4;
        var o = SkyCalibration.Offsets(low, 118, 2.5, tilt, 0.5);
        Assert.False(o.TiltUsed);
        Assert.False(SkyCalibration.TiltOriginChanges(tilt, roll, o.TiltDeg, roll));
        var high = new CalibrationTarget("sun", "Sun", SkyObjectKind.Sun, 120, 12, -26.7, 1);
        var o2 = SkyCalibration.Offsets(high, 118, 12.5, tilt, 0.5);
        Assert.True(o2.TiltUsed);
        Assert.True(SkyCalibration.TiltOriginChanges(tilt, roll, o2.TiltDeg, roll));
        Assert.True(SkyCalibration.TiltOriginChanges(tilt, roll, tilt, 0.1)); // a horizon match that moves only the roll
        Assert.True(SkyCalibration.TiltOriginChanges(0, 0, 0, 0)); // reset: no origin
    }

    [Fact]
    public void Sights_too_high_too_far_off_or_too_low_for_tilt_are_handled()
    {
        var high = new CalibrationTarget("hip:1", "Vega", SkyObjectKind.Star, 100, 80, 0, 1);
        Assert.Contains("too near the zenith", SkyCalibration.Offsets(high, 100, 80, 0, 0.5).Refusal);
        var low = new CalibrationTarget("sun", "Sun", SkyObjectKind.Sun, 359, 1, -26.7, 1);
        var o = SkyCalibration.Offsets(low, 1, 2, -0.3, 0.5); // across north: 359 − 1 = −2
        Assert.Equal(-2, o.HeadingDeg, 9);
        Assert.False(o.TiltUsed);
        Assert.Equal(-0.3, o.TiltDeg);
        Assert.Contains("centre it", SkyCalibration.Offsets(low, 60, 1, 0, 0.5).Refusal);
        Assert.Equal(90, SkyCalibration.SeparationDeg(0, 0, 90, 0), 9);
    }
}
