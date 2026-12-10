using System.Globalization;

namespace AstroTool.Core.Sky;

/// <summary>
/// An observing instrument, for the field-of-view outline in the sky view. Three kinds:
/// <list type="bullet">
/// <item><c>binoculars</c>: the true field is given (<see cref="TrueFieldDeg"/>, e.g. 6.5° for a 10×50).</item>
/// <item><c>telescope</c>: true field = eyepiece apparent field / magnification, magnification = telescope focal
///   length / eyepiece focal length (the usual approximation; a field stop would be exact).</item>
/// <item><c>camera</c>: a rectangle, each side 2 atan(sensor side / (2 × focal length)).</item>
/// </list>
/// Lengths in millimetres, angles in degrees. Plain settable properties so it is saved as JSON with the settings.
/// </summary>
public sealed class Instrument
{
    public const string Binoculars = "binoculars", Telescope = "telescope", Camera = "camera";

    public string Name { get; set; } = "";
    public string Kind { get; set; } = Binoculars;
    /// <summary>Binoculars: true field of view.</summary>
    public double TrueFieldDeg { get; set; }
    /// <summary>Telescope or camera lens focal length.</summary>
    public double FocalLengthMm { get; set; }
    /// <summary>Telescope: eyepiece focal length.</summary>
    public double EyepieceMm { get; set; }
    /// <summary>Telescope: eyepiece apparent field (52° for a Plössl).</summary>
    public double ApparentFieldDeg { get; set; }
    /// <summary>Camera: sensor width and height.</summary>
    public double SensorWidthMm { get; set; }
    public double SensorHeightMm { get; set; }
    /// <summary>Camera: the frame's turn from level (long side along the horizon), anticlockwise on the sky.</summary>
    public double RotationDeg { get; set; }

    /// <summary>Telescope magnification (0 when not a telescope or not fully given).</summary>
    public double Magnification =>
        Kind == Telescope && Good(FocalLengthMm) && Good(EyepieceMm) ? FocalLengthMm / EyepieceMm : 0;

    /// <summary>
    /// The field on the sky: a circle (<c>Height</c> 0) <c>Width</c> degrees across, or a camera frame
    /// <c>Width</c> × <c>Height</c> degrees. Null when the numbers given do not make a field between 0 and 170°.
    /// </summary>
    public (double Width, double Height)? Field()
    {
        double w = 0, h = 0;
        switch (Kind)
        {
            case Binoculars:
                w = TrueFieldDeg;
                break;
            case Telescope:
                if (Magnification > 0 && Good(ApparentFieldDeg)) w = ApparentFieldDeg / Magnification;
                break;
            case Camera:
                if (Good(FocalLengthMm) && Good(SensorWidthMm) && Good(SensorHeightMm))
                {
                    w = 2 * Math.Atan(SensorWidthMm / (2 * FocalLengthMm)) * 180 / Math.PI;
                    h = 2 * Math.Atan(SensorHeightMm / (2 * FocalLengthMm)) * 180 / Math.PI;
                }
                break;
        }
        return Good(w) && w <= 170 && h >= 0 && h <= 170 && (Kind != Camera || h > 0) ? (w, h) : null;
    }

    /// <summary>The field in words: "6.5°", "49′", "1.2° × 48′"; "no field" when <see cref="Field"/> is null.</summary>
    public string FieldText()
    {
        if (Field() is not { } f) return "no field";
        return f.Height > 0 ? $"{Angle(f.Width)} × {Angle(f.Height)}" : Angle(f.Width);
    }

    /// <summary>What the sky view writes beside the outline: the name, the magnification of a telescope, the field.</summary>
    public string Label()
    {
        string name = string.IsNullOrWhiteSpace(Name) ? Kind : Name.Trim();
        string mag = Magnification > 0 ? " · " + Magnification.ToString(Magnification < 100 ? "0.#" : "0", CultureInfo.InvariantCulture) + "×" : "";
        return $"{name}{mag} · {FieldText()}";
    }

    /// <summary>Degrees with one decimal from 2° up, two below, arcminutes under 1°.</summary>
    public static string Angle(double deg) =>
        deg >= 2 ? deg.ToString("0.#", CultureInfo.InvariantCulture) + "°"
        : deg >= 1 ? deg.ToString("0.##", CultureInfo.InvariantCulture) + "°"
        : (deg * 60).ToString(deg * 60 >= 10 ? "0" : "0.#", CultureInfo.InvariantCulture) + "′";

    private static bool Good(double x) => double.IsFinite(x) && x > 0;
}
