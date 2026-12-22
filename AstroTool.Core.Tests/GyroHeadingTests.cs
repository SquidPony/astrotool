using System.Numerics;
using AstroTool.Core.Sky;
using Xunit;

namespace AstroTool.Core.Tests;

/// <summary>Gyro heading: frame offsets, the drift model, hand-over, bearings and the method record (DECISIONS.md 2026-12-17, "Gyro heading").</summary>
public class GyroHeadingTests
{
    private const long T0 = 1_797_500_000_000; // 2026-12-17-ish, Unix ms
    private static Quaternion Yaw(double azimuthTurnDeg) =>
        // A turn that adds azimuthTurnDeg to every azimuth (clockwise from above = negative about +z).
        Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)(-azimuthTurnDeg * Math.PI / 180));

    private static double AzOf(Quaternion q, Vector3 device) => GyroHeading.AzimuthDeg(Vector3.Transform(device, q));

    [Theory]
    [InlineData(30)]
    [InlineData(-75)]
    [InlineData(170)]
    public void YawChange_is_the_azimuth_change_of_any_device_vector(double turn)
    {
        // Phone held up, pitched and rolled a little, under some starting attitude.
        var start = Quaternion.Normalize(Quaternion.CreateFromYawPitchRoll(0.3f, 1.2f, 0.1f));
        var after = Quaternion.Normalize(Yaw(turn) * start);
        var camera = new Vector3(0, 0, -1);
        double before = AzOf(start, camera), now = AzOf(after, camera);
        Assert.Equal(turn, GyroHeading.Wrap180(now - before), 3);
        Assert.Equal(turn, GyroHeading.YawChangeDeg(start, after), 3);
    }

    [Fact]
    public void YawChange_gives_the_offset_between_two_frames_that_share_gravity()
    {
        // The magnetic frame is the game frame turned by 237° about the vertical: one offset, whatever the pose.
        foreach (var pose in new[] { Quaternion.Identity, Quaternion.CreateFromYawPitchRoll(1f, 0.5f, -0.4f), Quaternion.CreateFromAxisAngle(Vector3.UnitX, 1.5f) })
        {
            var game = Quaternion.Normalize(pose);
            var mag = Quaternion.Normalize(Yaw(237) * game);
            double offset = GyroHeading.Normalize360(GyroHeading.YawChangeDeg(game, mag));
            Assert.Equal(237, offset, 3);
            var top = new Vector3(0, 1, 0);
            Assert.Equal(AzOf(mag, top), GyroHeading.Apply(AzOf(game, top), offset), 2);
        }
    }

    [Fact]
    public void Offset_and_apply_round_trip_across_north()
    {
        double off = GyroHeading.OffsetDeg(trueAzimuthDeg: 5, frameAzimuthDeg: 350);
        Assert.Equal(15, off, 9);
        Assert.Equal(5, GyroHeading.Apply(350, off), 9);
        Assert.Equal(355, GyroHeading.Apply(10, GyroHeading.OffsetDeg(355, 10)), 9);
    }

    [Fact]
    public void Sigma_grows_with_time_and_turn_from_the_anchor_sigma()
    {
        var a = new GyroAnchor(T0, "star sight", "Arcturus", 100, 0.6);
        Assert.Equal(0.6, GyroHeading.SigmaDeg(a, T0, 0, GyroHeading.DriftDegPerMinute), 9);
        // 4 minutes, 90° turned: sqrt(0.6² + 4² + 0.9²)
        double s = GyroHeading.SigmaDeg(a, T0 + 240_000, -90, GyroHeading.DriftDegPerMinute);
        Assert.Equal(Math.Sqrt(0.36 + 16 + 0.81), s, 9);
        Assert.True(GyroHeading.SigmaDeg(a, T0 + 600_000, -90, 1) > s);
    }

    [Fact]
    public void Measured_drift_only_widens_the_rate()
    {
        Assert.Equal(GyroHeading.DriftDegPerMinute, GyroHeading.RateDegPerMinute(null));
        Assert.Equal(GyroHeading.DriftDegPerMinute, GyroHeading.RateDegPerMinute(new MeasuredDrift(0.2, 5)));
        Assert.Equal(3.0, GyroHeading.RateDegPerMinute(new MeasuredDrift(-15, 5)), 9);
    }

    [Fact]
    public void Drift_between_two_independent_anchors()
    {
        var a = new GyroAnchor(T0, "star sight", "Vega", 359, 0.5);
        var b = new GyroAnchor(T0 + 300_000, GyroHeading.KnownBearing, "a landmark at 123.4°", 2, 0.7);
        var d = GyroHeading.Drift(a, b)!;
        Assert.Equal(3, d.ChangeDeg, 9); // across north
        Assert.Equal(5, d.Minutes, 9);
        Assert.Equal(0.6, d.DegPerMinute, 9);
        Assert.Null(GyroHeading.Drift(a, b with { UnixMs = T0 + 60_000 }));                // too soon
        Assert.Null(GyroHeading.Drift(a with { Method = GyroHeading.CompassHandOver }, b)); // not independent
        Assert.Null(GyroHeading.Drift(null, b));
    }

    [Fact]
    public void Hand_over_takes_a_sample_from_before_the_field_changed()
    {
        var samples = new List<HandOverSample>();
        for (int i = 0; i <= 60; i++) samples.Add(new HandOverSample(T0 + i * 1000, 10 + i * 0.01, 3));
        // Field fine: the newest sample.
        Assert.Equal(T0 + 60_000, GyroHeading.PickHandOver(samples, null, T0 + 60_500)!.UnixMs);
        // Field left "as expected" at +50 s: the newest sample at least 5 s before that.
        Assert.Equal(T0 + 45_000, GyroHeading.PickHandOver(samples, T0 + 50_000, T0 + 60_500)!.UnixMs);
        // Too long ago.
        Assert.Null(GyroHeading.PickHandOver(samples, T0 + 50_000, T0 + 45_000 + GyroHeading.HandOverMaxAgeMs + 1));
        // Field fine but the samples stopped long ago (no compass readings): nothing.
        Assert.Null(GyroHeading.PickHandOver(samples, null, T0 + 90_000));
        Assert.Null(GyroHeading.PickHandOver(Array.Empty<HandOverSample>(), null, T0));
    }

    [Theory]
    [InlineData("123.4", 123.4)]
    [InlineData(" 123,4 ", 123.4)]
    [InlineData("123.4°", 123.4)]
    [InlineData("123° 24′", 123.4)]
    [InlineData("123 24 36", 123.41)]
    [InlineData("0", 0)]
    public void Bearings_parse(string text, double expected) => Assert.Equal(expected, GyroHeading.ParseBearing(text)!.Value, 9);

    [Theory]
    [InlineData("")]
    [InlineData("360")]
    [InlineData("-5")]
    [InlineData("12 75")]
    [InlineData("north")]
    [InlineData("1 2 3 4")]
    public void Bad_bearings_are_refused(string text) => Assert.Null(GyroHeading.ParseBearing(text));

    [Fact]
    public void Bearing_anchor_sigma_combines_the_bearing_and_the_aim()
    {
        Assert.Equal(Math.Sqrt(0.25 + 1), GyroHeading.BearingAnchorSigmaDeg(0.5, 1.0, 0), 9);
        Assert.Equal(Math.Sqrt(0.25 + 4), GyroHeading.BearingAnchorSigmaDeg(0.5, 1.0, 60), 6);
    }

    [Fact]
    public void Label_and_quality_say_how_long_since_the_anchor()
    {
        var a = new GyroAnchor(T0, "star sight", "Arcturus", 100, 0.6);
        var q = GyroHeading.Estimate(a, T0 + 4 * 60_000 + 5_000, 30, null);
        Assert.Equal("gyro ±4°, 4 min since Arcturus", q.Label);
        Assert.Equal(HeadingLevel.Fair, q.Level);
        Assert.Contains(q.Notes, n => n.Contains("no magnetometer"));
        Assert.Contains(q.Notes, n => n.Contains("assumed 1.0° a minute"));
        Assert.Equal("gyro ±0.6°, <1 min since landmark",
            GyroHeading.Estimate(a with { Method = GyroHeading.KnownBearing, Target = "a landmark at 12.0°" }, T0 + 1000, 0, null).Label);
        var poor = GyroHeading.Estimate(a, T0 + 30 * 60_000, 0, new MeasuredDrift(20, 5));
        Assert.Equal(HeadingLevel.Poor, poor.Level);
        Assert.Contains(poor.Notes, n => n.Contains("the estimate uses it"));
        Assert.Equal(HeadingLevel.Unknown, GyroHeading.NotAnchored().Level);
    }

    [Fact]
    public void Method_record_for_a_gyro_sightline()
    {
        var a = new GyroAnchor(T0, "star sight", "Arcturus", 100, 0.6);
        string text = GyroHeading.MethodText(a, T0 + 4 * 60_000, -95, null);
        Assert.StartsWith("gyro heading anchored on Arcturus (star sight, ±0.6°) at ", text);
        Assert.Contains("4.0 min before; drift assumed 1.0°/min plus 1% of 95° turned", text);

        var m = SightlineMethods.ForPhone("Google Pixel 8", "World Magnetic Model", 1.5, 2.0, "Sun sight, x", 0.3, "horizon match, y",
            SightlineMethods.PositionGps, 4, SightlineMethods.NoHorizon, "1.24.0", gyroHeading: text);
        Assert.Equal(SightlineMethods.PhoneGyro, m.Kind);
        Assert.True(SightlineMethods.IsPhone(m.Kind));
        Assert.Contains(SightlineMethods.PhoneGyro, SightlineMethods.Kinds);
        Assert.Null(m.MagneticModel);
        Assert.Null(m.MagneticDeclinationDeg);
        Assert.Null(m.HeadingCorrectionDeg);
        Assert.Equal("heading: " + text + "; tilt: horizon match, y", m.CorrectionSource);
        Assert.Null(SightlineMethods.Check(m));
        Assert.Equal((7.5, 0.5), SightlineMethods.Errors(m, 7.5, 9));
        Assert.StartsWith("Phone, gyro heading (no compass) (Google Pixel 8)", SightlineMethods.Summary(m));

        // Without the gyro text nothing changes.
        var compass = SightlineMethods.ForPhone("Google Pixel 8", "World Magnetic Model", 1.5, 2.0, "Sun sight, x", 0, null,
            SightlineMethods.PositionGps, 4, SightlineMethods.NoHorizon, "1.24.0");
        Assert.Equal(SightlineMethods.PhoneSunCalibrated, compass.Kind);
        Assert.Equal(1.5, compass.MagneticDeclinationDeg);
    }

    [Fact]
    public void Candidates_at_altitude_ignore_the_azimuth()
    {
        var where = new GeoLocation(51.1789, -1.8262, 100);
        var t = SkyTime.FromUtc(new DateTime(2026, 1, 15, 22, 0, 0, DateTimeKind.Utc));
        var all = SkyCalibration.CandidatesAtAltitude(t, where, 30, toleranceDeg: 90, max: 100);
        Assert.NotEmpty(all);
        var pick = all.First(c => c.AltitudeDeg is > 10 and < 60);
        var near = SkyCalibration.CandidatesAtAltitude(t, where, pick.AltitudeDeg + 0.5);
        Assert.Contains(near, c => c.Id == pick.Id);
        Assert.All(near, c => Assert.True(Math.Abs(c.AltitudeDeg - (pick.AltitudeDeg + 0.5)) <= 4));
        Assert.True(near.Count <= 4);
        // The ordinary search still finds it from its own direction.
        Assert.Contains(SkyCalibration.Candidates(t, where, pick.AzimuthDeg + 1, pick.AltitudeDeg), c => c.Id == pick.Id);
    }
    // Review 2026-12-18 #8: the σ grows without bound (3 h at 1°/min is 180°); it is capped for display and recording,
    // a sightline is refused above 25°, and an old row with a larger σ still imports.
    [Fact]
    public void A_drifted_gyro_is_capped_refuses_to_record_and_old_rows_still_import()
    {
        var a = new GyroAnchor(T0, "star sight", "Arcturus", 100, 0.6);
        var fresh = GyroHeading.Estimate(a, T0 + 5 * 60_000, 30, null);
        Assert.Null(GyroHeading.RecordRefusal(fresh.SigmaDeg));
        var late = GyroHeading.Estimate(a, T0 + 30 * 60_000, 30, null);
        Assert.InRange(late.SigmaDeg, 25, 31);
        Assert.Contains("re-anchor", late.Label);
        Assert.StartsWith("Not recorded: the gyro heading has drifted to about ±30°", GyroHeading.RecordRefusal(late.SigmaDeg));
        var hours = GyroHeading.Estimate(a, T0 + 5 * 3_600_000, 720, new MeasuredDrift(40, 4));
        Assert.Equal(GyroHeading.MaxSigmaDeg, hours.SigmaDeg);
        Assert.NotNull(GyroHeading.RecordRefusal(double.NaN));

        // A row recorded before the cap, with σ > 180°, still passes the import check.
        var old = Measurements.Reduce(new SkyTime(9473.25), new GeoLocation(58.197, -6.745, 40), "Callanish", 100, 1, 250, 0.5, "phone gyro", "");
        Assert.Null(FieldData.Check(old));
        Assert.Equal("uncertainty out of range", FieldData.Check(old with { AzimuthErrDeg = -1 }));
    }
}
