using Xunit;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>Field of view of the sky view's instruments (DECISIONS 2026-12-10 "Sky view observing aids").</summary>
public class InstrumentTests
{
    [Fact]
    public void Binoculars_give_their_true_field_as_a_circle()
    {
        var b = new Instrument { Kind = Instrument.Binoculars, Name = "10×50", TrueFieldDeg = 6.5 };
        var f = b.Field()!.Value;
        Assert.Equal(6.5, f.Width, 9);
        Assert.Equal(0, f.Height);
        Assert.Equal("10×50 · 6.5°", b.Label());
    }

    [Fact]
    public void Telescope_field_is_apparent_field_over_magnification_or_the_field_stop()
    {
        var t = new Instrument { Kind = Instrument.Telescope, FocalLengthMm = 600, EyepieceMm = 25, ApparentFieldDeg = 52 };
        Assert.Equal(24, t.Magnification, 9);
        var f = t.Field()!.Value;
        Assert.Equal(2.17, f.Width, 2);          // 52 / 24 = 2.1667
        Assert.Equal(0, f.Height);
        Assert.Equal("telescope · 24× · 2.2°", t.Label());   // one decimal from 2° up

        // Field stop given: exact, field stop / focal length in radians (27 mm on 600 mm = 2.578°).
        t.FieldStopMm = 27;
        Assert.True(t.UsesFieldStop);
        Assert.Equal(27.0 / 600 * 180 / Math.PI, t.Field()!.Value.Width, 9);
        // The saved apparent field that a pre-field-stop build would use draws the same circle.
        var old = new Instrument { Kind = Instrument.Telescope, FocalLengthMm = 600, EyepieceMm = 25,
                                   ApparentFieldDeg = Instrument.ApparentFieldFromStop(27, 25) };
        Assert.Equal(t.Field()!.Value.Width, old.Field()!.Value.Width, 9);
    }

    [Fact]
    public void Camera_frame_is_two_atan_of_half_the_sensor_over_the_focal_length()
    {
        var c = new Instrument { Kind = Instrument.Camera, FocalLengthMm = 135, SensorWidthMm = 23.5, SensorHeightMm = 15.6 };
        var f = c.Field()!.Value;
        Assert.Equal(9.95, f.Width, 2);
        Assert.Equal(6.61, f.Height, 2);
        Assert.Equal("9.9° × 6.6°", c.FieldText());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Bad_inputs_give_no_field(double x)
    {
        Assert.Null(new Instrument { Kind = Instrument.Binoculars, TrueFieldDeg = x }.Field());
        Assert.Null(new Instrument { Kind = Instrument.Telescope, FocalLengthMm = x, EyepieceMm = 25, ApparentFieldDeg = 52 }.Field());
        Assert.Null(new Instrument { Kind = Instrument.Telescope, FocalLengthMm = 600, EyepieceMm = 25, ApparentFieldDeg = x }.Field());
        Assert.Null(new Instrument { Kind = Instrument.Camera, FocalLengthMm = x, SensorWidthMm = 23.5, SensorHeightMm = 15.6 }.Field());
        Assert.Null(new Instrument { Kind = Instrument.Camera, FocalLengthMm = 135, SensorWidthMm = 23.5, SensorHeightMm = x }.Field());
        Assert.Equal("no field", new Instrument { Kind = Instrument.Binoculars, TrueFieldDeg = x }.FieldText());
    }

    [Fact]
    public void Over_170_degrees_is_no_field_but_170_is()
    {
        Assert.NotNull(new Instrument { Kind = Instrument.Binoculars, TrueFieldDeg = 170 }.Field());
        Assert.Null(new Instrument { Kind = Instrument.Binoculars, TrueFieldDeg = 170.01 }.Field());
        Assert.Null(new Instrument { Kind = Instrument.Telescope, FocalLengthMm = 100, EyepieceMm = 40, ApparentFieldDeg = 450 }.Field()); // 180°
        Assert.Null(new Instrument { Kind = Instrument.Camera, FocalLengthMm = 1, SensorWidthMm = 36, SensorHeightMm = 24 }.Field());       // 173°
    }

    [Theory]
    [InlineData(49.0 / 60, "49′")]
    [InlineData(1.25, "1.25°")]
    [InlineData(6.5, "6.5°")]
    [InlineData(0.1, "6′")]
    [InlineData(0.15, "9′")]
    public void Angle_reads_arcminutes_under_a_degree(double deg, string text) => Assert.Equal(text, Instrument.Angle(deg));
}
