using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>Qibla presets in Layers › My lines (W34): the modern direction to the Kaaba and the historical conventions.</summary>
public class QiblaTests(ITestOutputHelper output)
{
    private readonly ITestOutputHelper _out = output;
    private const double Deg = Math.PI / 180;

    // Independent of the app: the textbook spherical formula, tan q = sin Δλ / (cos φ tan φM − sin φ cos Δλ).
    private static double Spherical(double lat, double lon)
    {
        double f = lat * Deg, fm = Qibla.KaabaLatDeg * Deg, dl = (Qibla.KaabaLonDeg - lon) * Deg;
        double q = Math.Atan2(Math.Sin(dl), Math.Cos(f) * Math.Tan(fm) - Math.Sin(f) * Math.Cos(dl)) / Deg;
        return (q + 360) % 360;
    }

    private static double Diff(double a, double b) => Math.Abs(((a - b) % 360 + 540) % 360 - 180);

    // Published qiblas (spherical, as the usual calculators give them): London 118.99°, New York 58.48°, Cairo 136.1°;
    // Córdoba (NaN: no published value to hand) only against the independent formula.
    [Theory]
    [InlineData("London", 51.5074, -0.1278, 118.99, 0.02)]
    [InlineData("New York", 40.7128, -74.0060, 58.48, 0.02)]
    [InlineData("Cairo", 30.0444, 31.2357, 136.1, 0.1)]
    [InlineData("Córdoba", 37.8882, -4.7794, double.NaN, 0)]
    public void Modern_qibla_matches_published_and_the_spherical_formula(string city, double lat, double lon, double published, double tol)
    {
        double sphere = Spherical(lat, lon);
        var q = Qibla.Compute(Qibla.GreatCircle, new GeoLocation(lat, lon, 0), null, new SkyTime(0))!;
        _out.WriteLine($"{city}: sphere {sphere:F3}°, WGS84 {q.AzimuthDeg:F3}°, {q.Detail}");
        if (!double.IsNaN(published)) Assert.True(Diff(sphere, published) <= tol, $"{city}: spherical {sphere:F3}° vs published {published}°");
        // The ellipsoidal geodesic differs from the sphere by a few tenths at most at these ranges.
        Assert.True(Diff(q.AzimuthDeg!.Value, sphere) < 0.3, $"{city}: geodesic {q.AzimuthDeg:F3}° vs sphere {sphere:F3}°");
        Assert.True(Diff(Qibla.SphericalBearing(lat, lon, Qibla.KaabaLatDeg, Qibla.KaabaLonDeg)!.Value, sphere) < 1e-9);
        Assert.Contains("km to the Kaaba", q.Detail);
    }

    [Fact]
    public void Rhumb_line_lies_on_the_equator_side_of_the_great_circle()
    {
        // From London the great circle leaves well north of the constant bearing (spherical Mercator: about 133.8°).
        double gc = Qibla.Compute(Qibla.GreatCircle, new GeoLocation(51.5074, -0.1278, 0), null, new SkyTime(0))!.AzimuthDeg!.Value;
        double rh = Qibla.RhumbBearing(51.5074, -0.1278)!.Value;
        double f1 = 51.5074 * Deg, f2 = Qibla.KaabaLatDeg * Deg;
        double mercator = Math.Atan2((Qibla.KaabaLonDeg + 0.1278) * Deg,
            Math.Log(Math.Tan(Math.PI / 4 + f2 / 2)) - Math.Log(Math.Tan(Math.PI / 4 + f1 / 2))) / Deg;
        _out.WriteLine($"London: great circle {gc:F2}°, rhumb {rh:F2}°, spherical Mercator {mercator:F2}°");
        Assert.InRange(rh - gc, 10, 20);
        Assert.True(Diff(rh, mercator) < 0.3);
        // New York: the great circle heads north-east (58°), the rhumb line a little south of east.
        double nyRh = Qibla.RhumbBearing(40.7128, -74.0060)!.Value;
        Assert.InRange(nyRh, 98, 104);
        // On the Kaaba's meridian both point due south.
        Assert.True(Diff(Qibla.RhumbBearing(45, Qibla.KaabaLonDeg)!.Value, 180) < 1e-9);
        Assert.Null(Qibla.RhumbBearing(Qibla.KaabaLatDeg, Qibla.KaabaLonDeg));
    }

    [Fact]
    public void Approximate_formula_gives_King_s_113_degrees_at_Cordoba()
    {
        // King 2019: at Córdoba the qibla "derived by an approximate formula" was 113°. On modern coordinates the formula
        // gives about 112°: medieval coordinates differ a little.
        double a = Qibla.ApproximateBearing(37.8882, -4.7794)!.Value;
        _out.WriteLine($"Córdoba approximate {a:F2}°, exact {Spherical(37.8882, -4.7794):F2}°");
        Assert.InRange(a, 111, 114);
        Assert.True(Diff(Qibla.ApproximateBearing(45, Qibla.KaabaLonDeg)!.Value, 180) < 1e-9);
        Assert.True(Diff(Qibla.ApproximateBearing(Qibla.KaabaLatDeg, 0)!.Value, 90) < 1e-9);
    }

    [Fact]
    public void Canopus_rises_in_the_south_east_at_Cairo_in_1000_CE()
    {
        var cairo = new GeoLocation(30.0444, 31.2357, 23);
        var t = SkyTime.FromCalendar(new CalendarDate(1000, 1, 1));
        var rise = Qibla.Compute(Qibla.CanopusRise, cairo, null, t)!;
        var set = Qibla.Compute(Qibla.CanopusSet, cairo, null, t)!;
        _out.WriteLine($"Canopus 1000 CE at Cairo: rises {rise.AzimuthDeg:F2}°, sets {set.AzimuthDeg:F2}° ({rise.Detail})");
        Assert.InRange(rise.AzimuthDeg!.Value, 135, 180);
        Assert.InRange(rise.AzimuthDeg!.Value, 150, 162); // King's 156° for the Cairo suburbs
        Assert.True(Math.Abs(rise.AzimuthDeg.Value + set.AzimuthDeg!.Value - 360) < 0.5); // symmetric on a level horizon
        // Not seen from London.
        Assert.Null(Qibla.Compute(Qibla.CanopusRise, new GeoLocation(51.5, 0, 0), null, t)!.AzimuthDeg);
    }

    [Fact]
    public void Solstitial_and_cardinal_qiblas_at_Cairo()
    {
        var cairo = new GeoLocation(30.0444, 31.2357, 23);
        var t = SkyTime.FromCalendar(new CalendarDate(641, 1, 1)); // the mosque of ʿAmr at Fusṭāṭ
        double ws = Qibla.Compute(Qibla.WinterSunrise, cairo, null, t)!.AzimuthDeg!.Value;
        double wset = Qibla.Compute(Qibla.WinterSunset, cairo, null, t)!.AzimuthDeg!.Value;
        double ss = Qibla.Compute(Qibla.SummerSunset, cairo, null, t)!.AzimuthDeg!.Value;
        _out.WriteLine($"Cairo 641: winter sunrise {ws:F2}°, winter sunset {wset:F2}°, summer sunset {ss:F2}°");
        Assert.InRange(ws, 116, 119); // King: 117°
        Assert.InRange(wset, 241, 244);
        Assert.InRange(ss, 296, 299);
        Assert.Equal(180, Qibla.Compute(Qibla.South, cairo, null, t)!.AzimuthDeg);
        Assert.Equal(270, Qibla.Compute(Qibla.West, cairo, null, t)!.AzimuthDeg);
        Assert.Equal(Qibla.Conventions.Count, Qibla.All(cairo, null, t).Count);
    }

    [Fact]
    public void Qibla_lines_draw_as_azimuth_lines_and_round_trip()
    {
        var site = new GeoLocation(51.5074, -0.1278, 0);
        var lines = new List<SkyLine>
        {
            new() { Kind = SkyLine.QiblaLine, Convention = Qibla.GreatCircle },
            new() { Kind = SkyLine.QiblaLine, Convention = Qibla.CanopusRise }, // never rises in London: not drawn
            new() { Kind = SkyLine.QiblaLine, Convention = Qibla.WinterSunrise, Label = "Mihrab?" },
        };
        var built = SkyLines.Build(lines, site, null, new SkyTime(0));
        Assert.Equal(2, built.Count);
        Assert.StartsWith("Qibla, great circle 118.9°", built[0].Ticks[0].Label);
        Assert.StartsWith("Mihrab? ", built[1].Ticks[0].Label);
        Assert.Equal("Winter sunrise", lines[2].Summary());
        var json = System.Text.Json.JsonSerializer.Serialize(lines, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
        Assert.Contains("\"convention\":\"winter-sunrise\"", json);
        Assert.NotEqual(SkyLines.Signature(lines), SkyLines.Signature([lines[0], lines[1], new SkyLine { Kind = SkyLine.QiblaLine, Convention = Qibla.WinterSunset, Label = "Mihrab?" }]));
    }
}
