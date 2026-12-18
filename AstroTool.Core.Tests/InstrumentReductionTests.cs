using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// Sun-sight reduction of a theodolite or total-station set-up (feature-gaps 2026-12 item 7).
/// The Sun's azimuth the reduction rests on is checked against an independent computation from J. Meeus,
/// "Astronomical Algorithms", 2nd ed. (Willmann-Bell, 1998): the low-accuracy Sun of ch. 25 (checked here against its
/// Example 25.a, 1992 Oct 13.0 TD: apparent α = 198.380 83°, δ = −7.785 07°; the same values are in the R package oce's
/// tests and in PyMeeus's examples), mean sidereal time eq. (12.4) with the nutation in right ascension, and the
/// horizontal coordinates eq. (13.5). That Sun is good to about 0.01°, so azimuths are compared to 0.02°. The rest of
/// the reduction (orientation, limbs, scatter, targets) is checked on set-ups built from known orientations.
/// </summary>
public class InstrumentReductionTests
{
    private readonly ITestOutputHelper _out;
    public InstrumentReductionTests(ITestOutputHelper o) => _out = o;

    private const double D = Math.PI / 180;
    private static double Norm(double x) => ((x % 360) + 360) % 360;
    private static double Wrap(double x) => ((x % 360) + 540) % 360 - 180;

    // Meeus ch. 25, low accuracy: apparent right ascension and declination of the Sun (degrees) at JDE.
    private static (double Ra, double Dec, double DeltaPsiDeg, double Eps) MeeusSun(double jde)
    {
        double t = (jde - 2451545.0) / 36525;
        double l0 = 280.46646 + 36000.76983 * t + 0.0003032 * t * t;
        double m = 357.52911 + 35999.05029 * t - 0.0001537 * t * t;
        double c = (1.914602 - 0.004817 * t - 0.000014 * t * t) * Math.Sin(m * D) + (0.019993 - 0.000101 * t) * Math.Sin(2 * m * D)
                   + 0.000289 * Math.Sin(3 * m * D);
        double omega = 125.04 - 1934.136 * t;
        double lambda = l0 + c - 0.00569 - 0.00478 * Math.Sin(omega * D);
        double eps0 = 23 + 26 / 60.0 + 21.448 / 3600 - (46.8150 * t + 0.00059 * t * t - 0.001813 * t * t * t) / 3600; // eq. 22.2
        double eps = eps0 + 0.00256 * Math.Cos(omega * D);
        double ra = Norm(Math.Atan2(Math.Cos(eps * D) * Math.Sin(lambda * D), Math.Cos(lambda * D)) / D);
        double dec = Math.Asin(Math.Sin(eps * D) * Math.Sin(lambda * D)) / D;
        return (ra, dec, -0.00478 * Math.Sin(omega * D), eps);
    }

    // Meeus eqs. 12.4 and 13.5: azimuth from north (degrees) of the Sun for a place and a UT instant.
    private static double MeeusSunAzimuth(SkyTime t, GeoLocation where)
    {
        double jd = t.JulianDay, jde = jd + DeltaT.Seconds(t.Ut) / 86400;
        var (ra, dec, dpsi, eps) = MeeusSun(jde);
        double tu = (jd - 2451545.0) / 36525;
        double theta0 = 280.46061837 + 360.98564736629 * (jd - 2451545.0) + 0.000387933 * tu * tu - tu * tu * tu / 38710000;
        theta0 += dpsi * Math.Cos(eps * D); // apparent sidereal time
        double h = (theta0 + where.LongitudeDeg - ra) * D, phi = where.LatitudeDeg * D;
        double aSouth = Math.Atan2(Math.Sin(h), Math.Cos(h) * Math.Sin(phi) - Math.Tan(dec * D) * Math.Cos(phi)) / D;
        return Norm(aSouth + 180);
    }

    [Fact]
    public void Test_Sun_reproduces_Meeus_example_25a()
    {
        var (ra, dec, _, _) = MeeusSun(2448908.5);
        Assert.Equal(198.38083, ra, 0.0002);
        Assert.Equal(-7.78507, dec, 0.0002);
    }

    private static readonly GeoLocation Stonehenge = new(51.1789, -1.8262, 100);
    private static SkyTime Utc(int y, int mo, int d, int h, int mi, double s) =>
        SkyTime.FromUtc(new DateTime(y, mo, d, h, mi, 0, DateTimeKind.Utc)).AddSeconds(s);

    [Theory]
    [InlineData(2026, 6, 21, 4, 50, 0)]   // just after midsummer sunrise
    [InlineData(2026, 6, 21, 12, 0, 0)]
    [InlineData(2026, 12, 21, 13, 30, 0)]
    [InlineData(1992, 10, 13, 9, 15, 30)]
    public void Sun_azimuth_agrees_with_Meeus(int y, int mo, int d, int h, int mi, double s)
    {
        var t = Utc(y, mo, d, h, mi, s);
        var r = InstrumentReduction.Reduce(Stonehenge, new[] { new SunSight(t, 0) }, Array.Empty<CircleTarget>());
        double meeus = MeeusSunAzimuth(t, Stonehenge);
        _out.WriteLine($"{t}: engine {r.Sights[0].SunAzimuthDeg:F4}° Meeus {meeus:F4}°");
        Assert.Equal(0, Wrap(r.Sights[0].SunAzimuthDeg - meeus), 0.02);
        // A circle reading 0 on the Sun's centre: the orientation is the Sun's azimuth itself.
        Assert.Equal(r.Sights[0].SunAzimuthDeg, r.OrientationDeg, 1e-9);
    }

    [Fact]
    public void Recovers_a_known_orientation_from_three_sights_and_orients_the_targets()
    {
        const double z = 237.125; // circle orientation: true azimuth = reading + z
        var times = new[] { Utc(2026, 6, 21, 9, 0, 5), Utc(2026, 6, 21, 9, 4, 40.5), Utc(2026, 6, 21, 9, 9, 12) };
        var sun = SkyEngine.Bodies.First(b => b.Id == "sun");
        var sights = times.Select(t => new SunSight(t, Norm(SkyEngine.Place(sun, t, Stonehenge).AzimuthDeg - z))).ToList();
        var targets = new[] { new CircleTarget("axis", 300.0, 0.6), new CircleTarget("heel stone", 10.5) };
        var r = InstrumentReduction.Reduce(Stonehenge, sights, targets, pointingErrDeg: 0.005, timeErrSec: 0.5);
        Assert.Equal(z, r.OrientationDeg, 1e-9);
        Assert.Equal(0, r.ScatterDeg!.Value, 1e-9);
        Assert.All(r.Sights, s => Assert.Equal(0, s.ResidualDeg, 1e-9));
        Assert.Equal(Norm(300 + z), r.Targets[0].TrueAzimuthDeg, 1e-9);
        Assert.Equal(Norm(10.5 + z), r.Targets[1].TrueAzimuthDeg, 1e-9);
        Assert.Equal(0.6, r.Targets[0].ApparentAltitudeDeg);
        Assert.Null(r.Targets[1].ApparentAltitudeDeg);
        // No scatter: the ± comes from pointing and timing, sqrt(Σσ²)/n per sight, then the target's own pointing.
        double rate = r.Sights.Average(s => Math.Abs(s.AzimuthRateDegPerSec));
        Assert.InRange(rate, 0.001, 0.01); // mid-morning in June at 51° N: a few thousandths of a degree a second
        double perSight = r.Sights.Select(s => 0.005 * 0.005 + Math.Pow(s.AzimuthRateDegPerSec * 0.5, 2)).Sum();
        Assert.Equal(Math.Sqrt(perSight) / 3, r.OrientationErrDeg, 1e-12);
        Assert.Equal(Math.Sqrt(r.OrientationErrDeg * r.OrientationErrDeg + 0.005 * 0.005), r.Targets[0].ErrDeg, 1e-12);
    }

    [Fact]
    public void Scatter_is_the_sample_standard_deviation_and_sets_the_error()
    {
        const double z = 12.0;
        var t0 = Utc(2026, 9, 1, 15, 0, 0);
        var sun = SkyEngine.Bodies.First(b => b.Id == "sun");
        double[] offsets = { 0.02, -0.01, -0.01 }; // pointing errors put into the readings: mean 0
        var sights = offsets.Select((o, i) =>
        {
            var t = t0.AddSeconds(120 * i);
            return new SunSight(t, Norm(SkyEngine.Place(sun, t, Stonehenge).AzimuthDeg - z - o));
        }).ToList();
        var r = InstrumentReduction.Reduce(Stonehenge, sights, new[] { new CircleTarget("x", 0) }, pointingErrDeg: 0.001, timeErrSec: 0.1);
        double sd = Math.Sqrt((0.02 * 0.02 + 0.01 * 0.01 + 0.01 * 0.01) / 2);
        Assert.Equal(z, r.OrientationDeg, 1e-6);
        Assert.Equal(sd, r.ScatterDeg!.Value, 1e-6);
        Assert.Equal(sd / Math.Sqrt(3), r.OrientationErrDeg, 1e-6);
        Assert.Equal(0.02, r.Sights[0].ResidualDeg, 1e-6);
    }

    [Fact]
    public void Limbs_are_offset_by_the_semi_diameter_over_cos_altitude()
    {
        const double z = 100;
        var t = Utc(2026, 12, 21, 11, 0, 0);
        var p = SkyEngine.Place(SkyEngine.Bodies.First(b => b.Id == "sun"), t, Stonehenge);
        double semi = p.AngularDiameterArcsec / 7200;
        double off = Math.Asin(Math.Sin(semi * D) / Math.Cos(p.AltitudeDeg * D)) / D;
        // 959.63″ at 1 AU (Meeus ch. 55) over the distance: the semi-diameter agrees with the engine's to under 1″.
        Assert.Equal(959.63 / 3600 / p.DistanceAu, semi, 1.0 / 3600);
        var left = new SunSight(t, Norm(p.AzimuthDeg - off - z), SightedLimb.LeftLimb);
        var right = new SunSight(t, Norm(p.AzimuthDeg + off - z), SightedLimb.RightLimb);
        var r = InstrumentReduction.Reduce(Stonehenge, new[] { left, right }, Array.Empty<CircleTarget>());
        Assert.Equal(z, r.OrientationDeg, 1e-9);
        Assert.Equal(-off, r.Sights[0].LimbOffsetDeg, 1e-12);
        Assert.Equal(off, r.Sights[1].LimbOffsetDeg, 1e-12);
        Assert.InRange(off, semi, semi / Math.Cos(20 * D)); // the midwinter Sun is low: up to 15° high at Stonehenge
        _out.WriteLine($"alt {p.AltitudeDeg:F2}° semi-diameter {semi * 60:F2}′ limb offset {off * 60:F2}′");
    }

    [Fact]
    public void Orientation_mean_wraps_through_north()
    {
        Assert.Equal(0.5, Wrap(InstrumentReduction.CircularMeanDeg(new[] { 359.5, 1.5 })), 1e-9);
    }

    [Fact]
    public void Vertical_readings_give_apparent_altitudes_and_a_check()
    {
        var t = Utc(2026, 6, 21, 10, 0, 0);
        var p = SkyEngine.Place(SkyEngine.Bodies.First(b => b.Id == "sun"), t, Stonehenge);
        var sight = new SunSight(t, 0, VerticalDeg: 90 - p.AltitudeDeg + 0.01); // zenith angle read 0.01° too large
        var r = InstrumentReduction.Reduce(Stonehenge, new[] { sight }, new[] { new CircleTarget("ridge", 45, 89.2) }, vertical: VerticalCircle.ZenithAngle);
        Assert.Equal(0.01, r.VerticalIndexDeg!.Value, 1e-9);
        Assert.Equal(0.8, r.Targets[0].ApparentAltitudeDeg!.Value, 1e-9);
    }

    [Fact]
    public void Clock_times_parse()
    {
        Assert.Equal(10 * 3600 + 3 * 60 + 12.5, InstrumentReduction.ParseClock("10:03:12.5"));
        Assert.Equal(10 * 3600 + 3 * 60 + 12, InstrumentReduction.ParseClock("10h03m12s"));
        Assert.Equal(9 * 3600 + 5 * 60, InstrumentReduction.ParseClock("9:05"));
        Assert.Null(InstrumentReduction.ParseClock("10:61:00"));
        Assert.Null(InstrumentReduction.ParseClock("ten past"));
        Assert.Null(InstrumentReduction.ParseClock(""));
    }

    [Fact]
    public void Circle_readings_parse_in_degrees_dms_and_gon()
    {
        Assert.Equal(123.4567, InstrumentReduction.ParseAngle("123.4567"));
        Assert.Equal(123.4567, InstrumentReduction.ParseAngle("123,4567"));
        Assert.Equal(123 + 27 / 60.0 + 24.1 / 3600, InstrumentReduction.ParseAngle("123 27 24.1")!.Value, 1e-12);
        Assert.Equal(123 + 27 / 60.0 + 24.1 / 3600, InstrumentReduction.ParseAngle("123°27′24.1″")!.Value, 1e-12);
        Assert.Equal(123 + 27 / 60.0 + 24 / 3600.0, InstrumentReduction.ParseAngle("123d27'24\"")!.Value, 1e-12);
        Assert.Equal(-(5 + 30 / 60.0), InstrumentReduction.ParseAngle("-5 30")!.Value, 1e-12);
        Assert.Equal(90, InstrumentReduction.ParseAngle("100.0000", gon: true)!.Value, 1e-12);
        Assert.Equal(360, InstrumentReduction.ParseAngle("400 gon", gon: true)!.Value, 1e-12);
        Assert.Null(InstrumentReduction.ParseAngle("123 61 00"));
        Assert.Null(InstrumentReduction.ParseAngle("12.5 30"));
        Assert.Null(InstrumentReduction.ParseAngle("north"));
    }

    [Fact]
    public void Saved_record_lists_the_sights()
    {
        var t = Utc(2026, 6, 21, 9, 0, 5);
        var r = InstrumentReduction.Reduce(Stonehenge, new[] { new SunSight(t, 10, SightedLimb.LeftLimb, 30) }, new[] { new CircleTarget("axis", 20) });
        var rec = InstrumentReduction.Record(r, r.Targets[0]);
        Assert.Equal(1, rec.SunSights);
        Assert.Null(rec.ScatterDeg);
        Assert.Equal(20, rec.CircleReadingDeg);
        Assert.Contains("09:00:05.0 UT · circle 10.0000° · left limb", rec.Sights);
        var method = SightlineMethods.ForTyped(SightlineMethods.Instrument, "Leica TS06", SightlineMethods.PositionTyped, null, null, null) with { Reduction = rec };
        Assert.Null(SightlineMethods.Check(method));
        Assert.Contains("Sun-sight reduction: 1 Sun sight", SightlineMethods.Summary(method));
    }

    [Fact]
    public void Methods_paragraph_describes_north_conversions_and_reductions()
    {
        var t = Utc(2026, 6, 21, 9, 0, 5);
        var r = InstrumentReduction.Reduce(Stonehenge, new[] { new SunSight(t, 10), new SunSight(t.AddSeconds(90), 10.3) }, new[] { new CircleTarget("axis", 20, 0.4) });
        var reduced = SightlineMethods.ForTyped(SightlineMethods.Instrument, "Leica TS06", SightlineMethods.PositionTyped, null, null, "1.23.0")
            with { Reduction = InstrumentReduction.Record(r, r.Targets[0]) };
        var mag = NorthTypes.Convert(NorthTypes.Magnetic, 50, Stonehenge, new DateTime(1923, 5, 1), statedDeclinationDeg: -14.5);
        var grid = NorthTypes.Convert(NorthTypes.Osgb, 50, Stonehenge);
        var list = new[]
        {
            Measurements.Reduce(t, Stonehenge, "Stonehenge", r.Targets[0].TrueAzimuthDeg, 0.4, r.Targets[0].ErrDeg, 0.02, "instrument", "", null, null, reduced),
            Measurements.Reduce(t, Stonehenge, "Stonehenge", mag.TrueAzimuthDeg, 0.4, 0.5, 0.1, "manual", "", null, null,
                SightlineMethods.ForTyped(SightlineMethods.Instrument, "prismatic compass", SightlineMethods.PositionTyped, null, null, "1.23.0") with { North = mag.Reference }),
            Measurements.Reduce(t, Stonehenge, "Stonehenge", grid.TrueAzimuthDeg, 0.4, 0.5, 0.1, "manual", "", null, null,
                SightlineMethods.ForTyped(SightlineMethods.Map, "OS 1:2500 plan", SightlineMethods.PositionTyped, null, null, "1.23.0") with { North = grid.Reference }),
        };
        string p = MethodsParagraph.Write(list, "1.23.0", DeltaTModel.StephensonMorrisonHohenkerk);
        _out.WriteLine(p);
        Assert.DoesNotContain("as true azimuths", p);
        Assert.Contains("read against magnetic north were turned to true with a magnetic declination of −14.50° (declination as stated for the survey, typed in; ±0.5°)", p);
        Assert.Contains("given against British National Grid north were turned to true by adding the grid convergence at the site", p);
        Assert.Contains("One sightline was reduced from one instrument set-up oriented by Sun sights (2 sights per set-up)", p);
        Assert.Contains("(scatter, one standard deviation, ", p);
    }
    // Review 2026-12-18 #3: a target without a vertical reading takes the profile's own ± at its true azimuth and names the
    // source (the methods paragraph counts it), not a fixed ±0.2°.
    [Fact]
    public void A_target_without_a_vertical_reading_takes_the_profile_source_and_its_error()
    {
        var dem = HorizonLayer.Create(HorizonSourceKind.Terrain, "terrain model: test DEM",
            new[] { new HorizonPoint(0, 1, 0.8), new HorizonPoint(120, 1, 0.8), new HorizonPoint(240, 1, 0.8) });
        var survey = HorizonLayer.Create(HorizonSourceKind.Measured, "measured with theodolite",
            new[] { new HorizonPoint(80, 2), new HorizonPoint(100, 2) }, 0.0204, autoRange: true);
        var hp = HorizonProfile.FromLayers(new[] { dem, survey });

        var inDem = InstrumentReduction.AltitudeFromProfile(hp, 200);
        Assert.Equal(1, inDem.Alt, 9);
        Assert.Equal(0.8, inDem.Err, 9);
        Assert.Equal(HorizonSources.FromProfileNote + ": terrain model: test DEM", inDem.Note);

        var inSurvey = InstrumentReduction.AltitudeFromProfile(hp, 90);
        Assert.Equal(2, inSurvey.Alt, 9);
        Assert.Equal(0.021, inSurvey.Err, 9); // rounded up, never below the stated ±
        Assert.EndsWith("measured with theodolite", inSurvey.Note);

        var plain = HorizonProfile.Parse("0,1\n180,1").WithSource("typed or pasted profile");
        var unstated = InstrumentReduction.AltitudeFromProfile(plain, 45);
        Assert.Equal(InstrumentReduction.UnstatedProfileErrDeg, unstated.Err);
        Assert.Equal(HorizonSources.FromProfileNote + ": typed or pasted profile (± not stated there; 0.2° assumed)", unstated.Note);

        // The methods paragraph counts it among the altitudes read from the profile.
        var t = Utc(2026, 6, 21, 9, 0, 5);
        var m = Measurements.Reduce(t, Stonehenge, "Stonehenge", 200, inDem.Alt, 0.01, inDem.Err, "instrument, Sun-sight reduction", "axis (" + inDem.Note + ")",
            method: SightlineMethods.ForTyped(SightlineMethods.Instrument, "Leica TS06", SightlineMethods.PositionTyped, null, hp.Source, "1.24.0"));
        Assert.Contains("the apparent altitude was read from that profile", MethodsParagraph.Write(new[] { m }, "1.24.0", DeltaTModel.EspenakMeeus));
    }
}
