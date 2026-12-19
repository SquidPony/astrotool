using AstroTool.Core.Sky;
using Xunit;

namespace AstroTool.Core.Tests;

/// <summary>On-target cue: offsets with wrap-around azimuth, the text, hysteresis and re-arming (DECISIONS.md 2026-12-18, "On-target cue (W33)").</summary>
public class OnTargetTests
{
    [Theory]
    [InlineData(359, 2, 3)]      // across north: 3° right, not 357° left
    [InlineData(2, 359, -3)]     // across north the other way: 3° left
    [InlineData(10, 200, -170)]  // just past the back: turn left
    [InlineData(10, 189, 179)]
    [InlineData(90, 90, 0)]
    public void Turn_wraps_around_north(double viewAz, double targetAz, double turn)
    {
        var o = OnTargetCue.Offset(viewAz, 0, targetAz, 0);
        Assert.Equal(turn, o.TurnDeg, 9);
        Assert.Equal(Math.Abs(turn), o.SeparationDeg, 6); // on the horizon the separation is the azimuth difference
    }

    [Fact]
    public void Separation_shrinks_with_altitude_and_tilt_counts()
    {
        // 2° of azimuth at altitude 60° is about 1° on the sky.
        var high = OnTargetCue.Offset(100, 60, 102, 60);
        Assert.InRange(high.SeparationDeg, 0.99, 1.01);
        Assert.Equal(2, high.TurnDeg, 9);
        // Pure altitude change.
        var up = OnTargetCue.Offset(100, 10, 100, 13);
        Assert.Equal(3, up.SeparationDeg, 6);
        Assert.Equal(3, up.TiltDeg, 9);
        // 3-4-5 on the horizon, small angles.
        var both = OnTargetCue.Offset(100, 0, 100.3, 0.4);
        Assert.Equal(0.5, both.SeparationDeg, 3);
    }

    [Theory]
    [InlineData(0, 5, 0)]     // straight up
    [InlineData(5, 0, 90)]    // right
    [InlineData(-5, 0, -90)]  // left
    [InlineData(0, -5, 180)]  // down
    [InlineData(5, 5, 45)]
    public void Arrow_points_from_screen_up_clockwise(double turn, double tilt, double arrow)
    {
        var o = OnTargetCue.Offset(200, 0, 200 + turn, tilt);
        // Tiny cos(altitude) factor at a 5° tilt: allow a degree.
        Assert.InRange(o.ArrowDeg, arrow - 1, arrow + 1);
    }

    [Fact]
    public void Offset_text_names_left_right_up_down()
    {
        Assert.Equal("3.2° left, 1.0° up", OnTargetCue.OffsetText(OnTargetCue.Offset(123.2, 1.0, 120.0, 2.0)));
        Assert.Equal("0.5° right", OnTargetCue.OffsetText(OnTargetCue.Offset(359.8, 5, 0.3, 5.02)));
        Assert.Equal("2.0° down", OnTargetCue.OffsetText(OnTargetCue.Offset(50, 3, 50, 1)));
        Assert.Equal("0.0°", OnTargetCue.OffsetText(OnTargetCue.Offset(50, 3, 50.01, 3.01)));
    }

    [Fact]
    public void Cue_fires_once_on_arrival_with_hysteresis()
    {
        var c = new OnTargetCue { ToleranceDeg = 1 };
        Assert.Equal(1.5, c.ExitDeg, 9);
        Assert.False(c.Update(3));
        Assert.True(c.Update(0.9));   // arrives: one cue
        Assert.True(c.IsOn);
        Assert.False(c.Update(0.5));  // still on: no second cue
        Assert.False(c.Update(1.2));  // past the tolerance but inside the exit radius: stays on, no chatter
        Assert.False(c.Update(0.95));
        Assert.True(c.IsOn);
        Assert.False(c.Update(1.6));  // left
        Assert.False(c.IsOn);
        Assert.False(c.Update(1.1));  // between the radii from outside: not yet on
        Assert.True(c.Update(1.0));   // re-armed: cues again
    }

    [Fact]
    public void Reset_rearms_and_tolerance_is_clamped()
    {
        var c = new OnTargetCue { ToleranceDeg = 0.5 };
        Assert.True(c.Update(0.4));
        c.Reset();
        Assert.False(c.IsOn);
        Assert.True(c.Update(0.4));
        c.ToleranceDeg = double.NaN;
        Assert.Equal(OnTargetCue.DefaultToleranceDeg, c.ToleranceDeg);
        c.ToleranceDeg = 0;
        Assert.Equal(0.05, c.ToleranceDeg);
        Assert.False(c.Update(double.NaN));
    }

    [Fact]
    public void Spoken_readout_is_short()
    {
        Assert.Equal("On target. Azimuth 123.4, altitude 2.1", OnTargetCue.Spoken(123.4, 2.1));
        Assert.Equal("On target. Azimuth 0.5, altitude minus 0.3", OnTargetCue.Spoken(360.5, -0.3));
        Assert.Equal("On target. Azimuth 10.0, altitude 0.0", OnTargetCue.Spoken(10, -0.02));
    }
}
