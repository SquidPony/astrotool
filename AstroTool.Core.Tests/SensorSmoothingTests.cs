using System.Numerics;
using AstroTool.Core.Sky;
using Xunit;

namespace AstroTool.Core.Tests;

/// <summary>Live-sky steadiness (Settings › Live sky, 2026-12-18): the blend per setting and the steady dead band.</summary>
public class SensorSmoothingTests
{
    private static Vector3 AtAz(double azDeg)
    {
        double a = azDeg * Math.PI / 180;
        return new Vector3((float)Math.Sin(a), (float)Math.Cos(a), 0);
    }

    [Fact]
    public void Normal_is_the_old_fixed_blend_and_unknown_settings_fall_back_to_it()
    {
        Assert.Equal(new Steadiness(0.35f, 0), SensorSmoothing.For(SensorSmoothing.Normal));
        Assert.Equal(SensorSmoothing.For(SensorSmoothing.Normal), SensorSmoothing.For(null));
        Assert.Equal(SensorSmoothing.For(SensorSmoothing.Normal), SensorSmoothing.For("wobbly"));
        Assert.True(SensorSmoothing.For(SensorSmoothing.Responsive).K > 0.35f);
        Assert.True(SensorSmoothing.For(SensorSmoothing.Steady).K < 0.35f);
        Assert.Equal(0.3f, SensorSmoothing.For(SensorSmoothing.Steady).DeadBandDeg);
    }

    [Fact]
    public void First_reading_is_taken_as_it_is()
    {
        var r = AtAz(40);
        Assert.Equal(r, SensorSmoothing.Step(Vector3.Zero, r, SensorSmoothing.For(SensorSmoothing.Steady)));
    }

    [Fact]
    public void Normal_step_matches_the_old_lerp()
    {
        var a = AtAz(10); var b = AtAz(20);
        var expected = Vector3.Normalize(Vector3.Lerp(a, b, 0.35f));
        var got = SensorSmoothing.Step(a, b, SensorSmoothing.For(SensorSmoothing.Normal));
        Assert.True(Vector3.Distance(expected, got) < 1e-6f);
    }

    [Fact]
    public void Steady_ignores_jitter_inside_the_dead_band()
    {
        var s = SensorSmoothing.For(SensorSmoothing.Steady);
        var held = AtAz(100);
        var v = held;
        foreach (var jitter in new[] { 0.2, -0.25, 0.1, -0.15, 0.28 })
            v = SensorSmoothing.Step(v, AtAz(100 + jitter), s);
        Assert.Equal(held, v);
        // Normal follows the same jitter.
        var n = SensorSmoothing.Step(held, AtAz(100.2), SensorSmoothing.For(SensorSmoothing.Normal));
        Assert.NotEqual(held, n);
    }

    [Fact]
    public void Steady_follows_a_real_turn()
    {
        var s = SensorSmoothing.For(SensorSmoothing.Steady);
        var v = AtAz(0);
        for (int i = 0; i < 60; i++) v = SensorSmoothing.Step(v, AtAz(30), s);
        // Within the dead band of the new direction after enough readings.
        Assert.True(SensorSmoothing.AngleDeg(v, AtAz(30)) < 0.3 + 1e-3, $"left {SensorSmoothing.AngleDeg(v, AtAz(30)):0.000}°");
    }

    [Fact]
    public void Responsive_closes_more_of_the_gap_per_reading_than_steady()
    {
        var a = AtAz(0); var b = AtAz(10);
        double left(string setting) => SensorSmoothing.AngleDeg(SensorSmoothing.Step(a, b, SensorSmoothing.For(setting)), b);
        Assert.True(left(SensorSmoothing.Responsive) < left(SensorSmoothing.Normal));
        Assert.True(left(SensorSmoothing.Normal) < left(SensorSmoothing.Steady));
    }

    [Theory]
    [InlineData(0.1)]
    [InlineData(5)]
    [InlineData(90)]
    public void AngleDeg_measures_small_and_large_angles(double deg)
    {
        Assert.Equal(deg, SensorSmoothing.AngleDeg(AtAz(50), AtAz(50 + deg)), 3);
    }
}
