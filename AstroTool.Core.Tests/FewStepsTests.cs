using Xunit;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// "A few steps away" (review 2026-12-18 item 13; feature-gaps 2026-12 §3 #6, Zotti et al.): how a near foresight's
/// azimuth, altitude and declination change when the observer stands a few metres to the side, back or forward.
/// </summary>
public class FewStepsTests
{
    private const double Flat = 1e15; // a radius so large the ground is a plane: the textbook geometry, exactly
    private static double Atan(double y, double x) => Math.Atan2(y, x) * 180 / Math.PI;

    [Fact]
    public void Side_steps_turn_the_azimuth_by_atan_N_over_D()
    {
        // Foresight 100 m away at azimuth 90°, 5° up (no refraction or curvature, k = 0). 10 m right (south): the
        // stone is now 5.71° further left (north); 10 m left: 5.71° right.
        var right = Archaeo.StepAway(90, 5, 100, 10, 0, 52, k: 0, radiusM: Flat);
        var left = Archaeo.StepAway(90, 5, 100, -10, 0, 52, k: 0, radiusM: Flat);
        Assert.Equal(90 - Atan(10, 100), right.AzimuthDeg, 9);
        Assert.Equal(90 + Atan(10, 100), left.AzimuthDeg, 9);
        Assert.Equal(Math.Sqrt(100 * 100 + 10 * 10), right.DistanceM, 9);
        // The stone's height above the eye (100·tan 5° = 8.749 m) seen from √10100 m.
        double h = 100 * Math.Tan(5 * Math.PI / 180);
        Assert.Equal(Atan(h, Math.Sqrt(10100)), right.ApparentAltitudeDeg, 9);
        Assert.True(right.Valid && left.Valid);
        // Facing east at 52° N, a stone further north means a more northerly (larger) declination.
        var here = Archaeo.StepAway(90, 5, 100, 0, 0, 52, k: 0, radiusM: Flat);
        Assert.True(right.DeclinationDeg > here.DeclinationDeg + 3);
        Assert.True(left.DeclinationDeg < here.DeclinationDeg - 3);
    }

    [Fact]
    public void Steps_along_the_line_change_only_the_altitude()
    {
        double h = 100 * Math.Tan(5 * Math.PI / 180);
        var fwd = Archaeo.StepAway(200, 5, 100, 0, 10, 52, k: 0, radiusM: Flat);
        var back = Archaeo.StepAway(200, 5, 100, 0, -10, 52, k: 0, radiusM: Flat);
        Assert.Equal(200, fwd.AzimuthDeg, 9);
        Assert.Equal(Atan(h, 90), fwd.ApparentAltitudeDeg, 9);   // 5.552°
        Assert.Equal(Atan(h, 110), back.ApparentAltitudeDeg, 9);  // 4.548°
        Assert.Equal(5.5523, fwd.ApparentAltitudeDeg, 4);
        // At or past the foresight: no answer.
        Assert.False(Archaeo.StepAway(200, 5, 100, 0, 100, 52).Valid);
        Assert.False(Archaeo.StepAway(200, 5, 100, 0, 150, 52).Valid);
    }

    [Fact]
    public void The_unmoved_sightline_is_the_panels_declination_and_far_foresights_barely_move()
    {
        // No step: the same δ as the Sightline panel's reduction (Bennett refraction removed).
        var (here, rows) = Archaeo.FewSteps(120, 0.6, 800, new[] { 10.0, 2, 2 }, 55, 990, 5);
        Assert.Equal(Curvigram.SightlineDeclination(120, 0.6, 55, 990, 5), here.DeclinationDeg, 9);
        Assert.Equal(0.6, here.ApparentAltitudeDeg, 9);
        Assert.Equal(new[] { 2.0, 10 }, rows.Select(r => r.StepM));
        Assert.Equal(-2, rows[0].Left.AcrossM);
        Assert.Equal(2, rows[0].Forward.AlongM);

        // A skyline 10 km away: 2 m to the side moves δ by under 0.01°; a stone 50 m away: by about a degree.
        var (farHere, far) = Archaeo.FewSteps(120, 0.6, 10_000, new[] { 2.0 }, 55);
        Assert.True(Math.Abs(far[0].Right.DeclinationDeg - farHere.DeclinationDeg) < 0.01);
        var (nearHere, near) = Archaeo.FewSteps(120, 0.6, 50, new[] { 2.0 }, 55);
        Assert.InRange(Math.Abs(near[0].Right.DeclinationDeg - nearHere.DeclinationDeg), 1.0, 2.5);
    }

    [Fact]
    public void Curvature_and_refraction_are_kept_through_the_step()
    {
        // On the real Earth, a level skyline 5 km off: stepping back 10 m changes the altitude by the curvature
        // difference only, (1 − k)(d2² − d1²)/(2R) over d, tiny but of the right sign (lower when further).
        var back = Archaeo.StepAway(0, 0, 5000, 0, -10, 52);
        Assert.True(back.ApparentAltitudeDeg < 0.001 && back.ApparentAltitudeDeg > -0.01);
        double r = PointPair.RadiusAlong(52, 0);
        double h = PointPair.HeightFor(0, 5000, r);
        Assert.Equal(PointPair.ApparentAltitude(0, h, 5010, r), back.ApparentAltitudeDeg, 12);
        // The step moves the latitude: 10 m back from a northward line is 10 m south.
        var here = Archaeo.StepAway(0, 0, 5000, 0, 0, 52);
        Assert.NotEqual(here.DeclinationDeg, back.DeclinationDeg);
    }
}
