using System.Text.Json;
using Xunit;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>Layers › My lines (feature-gaps 2026-12 item 11): saving and drawing the user's own lines.</summary>
public class SkyLinesTests
{
    // As SkySettings saves the sky options (System.Text.Json, Web defaults).
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly GeoLocation Site = new(51.1789, -1.8262, 100);

    private static List<SkyLine> Sample() =>
    [
        new() { Kind = SkyLine.Declination, Label = "Claimed target", Color = SkyLine.Palette[1], ValueDeg = 24.1 },
        new() { Kind = SkyLine.Azimuth, Label = "Avenue", ValueDeg = 49.95, Shown = false },
        new() { Kind = SkyLine.Altitude, Label = "", Color = SkyLine.Palette[3], ValueDeg = 1.5 },
        new() { Kind = SkyLine.Bearing, Label = "Hill fort", Color = SkyLine.Palette[2], LatDeg = 51.2453, LonDeg = -1.7202 },
    ];

    [Fact]
    public void Lines_round_trip_through_the_saved_json()
    {
        var lines = Sample();
        string json = JsonSerializer.Serialize(lines, Web);
        Assert.Contains("\"kind\":\"bearing\"", json);
        Assert.Contains("\"valueDeg\":24.1", json);
        var back = JsonSerializer.Deserialize<List<SkyLine>>(json, Web)!;
        Assert.Equal(lines.Count, back.Count);
        for (int i = 0; i < lines.Count; i++)
        {
            Assert.Equal(lines[i].Kind, back[i].Kind);
            Assert.Equal(lines[i].Label, back[i].Label);
            Assert.Equal(lines[i].Color, back[i].Color);
            Assert.Equal(lines[i].ValueDeg, back[i].ValueDeg);
            Assert.Equal(lines[i].LatDeg, back[i].LatDeg);
            Assert.Equal(lines[i].LonDeg, back[i].LonDeg);
            Assert.Equal(lines[i].Shown, back[i].Shown);
        }
        Assert.Equal(SkyLines.Signature(lines), SkyLines.Signature(back));
    }

    [Fact]
    public void A_line_saved_without_later_fields_loads_with_defaults()
    {
        var back = JsonSerializer.Deserialize<List<SkyLine>>("""[{"kind":"az","valueDeg":120}]""", Web)!;
        Assert.True(back[0].Shown);
        Assert.Equal("", back[0].Label);
        Assert.Equal(SkyLine.Palette[0], back[0].Color);
    }

    [Fact]
    public void Built_lines_lie_where_they_should()
    {
        var built = SkyLines.Build(Sample(), Site, null);
        Assert.Equal(3, built.Count); // the hidden azimuth line is left out
        // Declination circle: every point has the declination (geometric altitude, no parallax).
        var dec = built.Single(b => b.Kind == SkyLine.Declination);
        for (int i = 0; i < dec.Pts.Length; i += 2)
            Assert.Equal(24.1, Archaeo.DeclinationOf(dec.Pts[i], dec.Pts[i + 1], Site.LatitudeDeg), 0.002);
        Assert.Equal(2, dec.Ticks.Count); // rising and setting
        Assert.Contains("Claimed target δ +24.10°", dec.Ticks[0].Label);
        // Altitude circle: drawn at the true altitude under the apparent 1.5°.
        var alt = built.Single(b => b.Kind == SkyLine.Altitude);
        Assert.Equal(1.5 - Archaeo.RefractionFromApparent(1.5), alt.Pts[1], 1e-3);
        // Bearing: a vertical line at the geodesic's initial bearing, labelled with it and the distance.
        var g = Geodesy.Inverse(Site.LatitudeDeg, Site.LongitudeDeg, 51.2453, -1.7202)!.Value;
        var brg = built.Single(b => b.Kind == SkyLine.Bearing);
        for (int i = 0; i < brg.Pts.Length; i += 2) Assert.Equal(g.InitialBearingDeg, brg.Pts[i], 1e-4);
        Assert.Contains(g.InitialBearingDeg.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "°", brg.Ticks[0].Label);
        Assert.Contains(SkyLines.DistanceText(g.DistanceM), brg.Ticks[0].Label);
    }

    [Fact]
    public void A_circumpolar_declination_is_labelled_at_culmination()
    {
        var built = SkyLines.Build([new SkyLine { Kind = SkyLine.Declination, ValueDeg = 60 }], Site, null);
        var t = Assert.Single(built[0].Ticks);
        Assert.Equal(90, t.I); // hour angle 0
    }
}
