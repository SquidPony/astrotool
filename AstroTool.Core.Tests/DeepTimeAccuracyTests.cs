using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Tests;

/// <summary>
/// Accuracy of Astronomy Engine across history, against JPL Horizons DE441 (fetched 2026-12-03), geocentric,
/// at the same Terrestrial Time. Splits the error into the ephemeris itself (astrometric J2000 / ICRF) and the
/// frame of date (apparent RA/Dec, which adds precession and nutation). These epochs were not used for fitting.
/// </summary>
public class DeepTimeAccuracyTests
{
    private readonly ITestOutputHelper _out;
    public DeepTimeAccuracyTests(ITestOutputHelper o) => _out = o;

    private static double Sep(double ra1, double dec1, double ra2, double dec2)
    {
        double dra = ((ra1 - ra2 + 540) % 360 - 180) * Math.Cos(dec2 * Math.PI / 180);
        return Math.Sqrt(dra * dra + (dec1 - dec2) * (dec1 - dec2)) * 60;
    }

    [Theory]
        [InlineData(2086308.0, "Sun", 302.445638328, -20.209174948, 287.677407055, -22.571809497)]
        [InlineData(2086308.0, "Moon", 209.235683413, -11.156793696, 196.126102992, -6.018713975)]
        [InlineData(2086308.0, "Venus", 336.799072219, -11.483098957, 323.321769703, -16.311846466)]
        [InlineData(2086308.0, "Jupiter", 285.455267456, -22.745406148, 270.306519969, -23.511080363)]
        [InlineData(1721058.0, "Sun", 309.271820378, -18.771456626, 279.817700075, -23.385929229)]
        [InlineData(1721058.0, "Moon", 9.737857604, 9.112356664, 344.226347542, -1.960385636)]
        [InlineData(1721058.0, "Venus", 267.245505477, -21.812300584, 237.804139822, -18.463481753)]
        [InlineData(1721058.0, "Jupiter", 187.731273665, -1.762721079, 162.122390307, 9.280126918)]
        [InlineData(1538432.0, "Sun", 311.599644335, -18.233608729, 274.759602738, -23.681253321)]
        [InlineData(1538432.0, "Moon", 271.645910313, -24.097705934, 234.320736688, -20.016422162)]
        [InlineData(1538432.0, "Venus", 306.065585655, -20.271227851, 268.669859987, -24.400195847)]
        [InlineData(1538432.0, "Jupiter", 128.873322644, 19.460902854, 91.709897686, 24.258196879)]
        [InlineData(1356001.0, "Sun", 143.274962794, 14.812257517, 99.995244801, 23.489578946)]
        [InlineData(1356001.0, "Moon", 220.858573554, -15.931259803, 181.634644667, -0.534492358)]
        [InlineData(1356001.0, "Venus", 108.465046385, 16.754806586, 65.258446069, 15.814795079)]
        [InlineData(1356001.0, "Jupiter", 97.888194964, 23.145455845, 53.331450777, 18.984221524)]
        [InlineData(991095.25, "Sun", 129.136913557, 19.055099499, 69.610717919, 22.580749179)]
        [InlineData(991095.25, "Moon", 251.563396361, -18.894650845, 197.299418359, -3.251283480)]
        [InlineData(991095.25, "Venus", 80.262297228, 20.307650915, 24.775485590, 6.936962416)]
        [InlineData(991095.25, "Jupiter", 14.190075912, 4.470505771, 322.440090651, -16.788793175)]
        [InlineData(625885.0, "Sun", 171.995465808, 3.654027075, 103.217499265, 23.455962692)]
        [InlineData(625885.0, "Moon", 227.473123899, -19.799913737, 162.307703486, 6.040581510)]
        [InlineData(625885.0, "Venus", 197.353192024, -6.252470212, 132.172628745, 19.490062897)]
        [InlineData(625885.0, "Jupiter", 241.490972309, -20.315738333, 175.241002705, 3.309756259)]
    public void Report(double jdTt, string name, double astRa, double astDec, double appRa, double appDec)
    {
        var body = Enum.Parse<Body>(name);
        var t = AstroTime.FromTerrestrialTime(jdTt - AstroCalendar.J2000);
        var geo = AE.GeoVector(body, t, Aberration.None);
        var ast = AE.EquatorFromVector(geo);
        var app = AE.EquatorFromVector(AE.RotateVector(AE.Rotation_EQJ_EQD(t), AE.GeoVector(body, t, Aberration.Corrected)));
        double e1 = Sep(ast.ra * 15, ast.dec, astRa, astDec);
        double e2 = Sep(app.ra * 15, app.dec, appRa, appDec);
        var d = AstroCalendar.FromJulianDay(jdTt);
        _out.WriteLine($"{AstroCalendar.YearText(d.Year),9} {name,-8} ephemeris {e1,7:F2}'   of-date {e2,7:F2}'   frame-only {e2 - e1,7:F2}'");
        // Measured with corrections (2026-12-03): Sun <= 0.1', Moon <= 2', Venus <= 0.35', Jupiter <= 3' to 3000 BCE.
        double limit = name switch { "Sun" => 0.3, "Moon" => 2.5, "Venus" => 0.6, _ => 3.5 };
        Assert.True(e2 < limit, $"{name} at {AstroCalendar.YearText(d.Year)}: {e2:F2}' (limit {limit}')");
    }
}
