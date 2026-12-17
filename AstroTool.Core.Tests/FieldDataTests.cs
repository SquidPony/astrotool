using System.Globalization;
using System.Text.Json;
using System.Xml.Linq;
using Xunit;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// Field data export and import (Tier 0: the owner's sightlines leave the app and come back through these). KML and
/// GeoJSON must be well formed with the right coordinates, numbers must not follow the phone's language, a GeoJSON
/// export must read back to the very same records, and a merge must never lose a sightline already in the log.
/// </summary>
public class FieldDataTests
{
    private static readonly XNamespace Kml = FieldData.KmlNamespace;

    internal static List<Measurement> Sample() => new()
    {
        new(9473.25, 51.178844, -1.826189, 101.5, "Stonehenge", 49.7123456789, 0.5, 0.2, 0.05, 23.9, 23.8, 24.0, "sun",
            "Heel Stone, \"avenue\" axis; <b>bold</b> & ]]> end\nsecond line, ünïcödé", 1013.25, 12.5),
        new(-1000.5, 58.197, -6.745, 40, "Callanish, main", 180.5, 0.62, 0.5, 0.1, -31.25, -31.5, -31, "compass", ""),
        new(-912345.678, -37.95, 144.42, 0, "", 359.99, -0.3, 1, 0.5, -52.1, -53, -51.2, "theodolite", "BCE entry", 700, -20),
        new(100, 65.0, 179.99, 5, "Chukotka", 90, 1, 0.5, 0.2, 0.5, 0.2, 0.8, "compass", "crosses the antimeridian"),
    };

    private static readonly FieldSite Site = new("Stonehenge (own site)", 51.178844, -1.826189, 101.5, "0,1.2\n90,0.5\n180,0.8\n270,2.5");

    // ------------------------------------------------------------------ geodesy

    [Fact]
    public void Destination_matches_Vincentys_Flinders_Peak_example()
    {
        // Vincenty (1975) worked example as used by Geoscience Australia: Flinders Peak to Buninyong, 54 972.271 m.
        double Dms(int d, int m, double s) => Math.Sign(d) * (Math.Abs(d) + m / 60.0 + s / 3600.0);
        var (lat, lon) = FieldData.Destination(Dms(-37, 57, 3.72030), Dms(144, 25, 29.52440), Dms(306, 52, 5.37), 54972.271);
        Assert.Equal(Dms(-37, 39, 10.15610), lat, 6);
        Assert.Equal(Dms(143, 55, 35.38390), lon, 6);
    }

    [Theory]
    [InlineData(51.18, -1.83, 49.7)]
    [InlineData(58.2, -6.7, 140.0)]
    [InlineData(0, 30, 45)]
    [InlineData(-37.9, 144.4, 306.87)]
    public void Destination_leaves_at_the_given_azimuth_on_the_ellipsoid(double lat, double lon, double az)
    {
        // 1 m step: north and east offsets on the WGS84 ellipsoid (meridian radius M, prime vertical N).
        var (lat2, lon2) = FieldData.Destination(lat, lon, az, 1);
        double a = 6378137, f = 1 / 298.257223563, e2 = f * (2 - f), phi = lat * Math.PI / 180;
        double w = 1 - e2 * Math.Sin(phi) * Math.Sin(phi);
        double M = a * (1 - e2) / Math.Pow(w, 1.5), N = a / Math.Sqrt(w);
        double dn = (lat2 - lat) * Math.PI / 180 * M, de = (lon2 - lon) * Math.PI / 180 * N * Math.Cos(phi);
        double got = (Math.Atan2(de, dn) * 180 / Math.PI + 360) % 360;
        Assert.Equal(az, got, 4);
        Assert.Equal(1.0, Math.Sqrt(dn * dn + de * de), 4);
    }

    [Fact]
    public void Zero_length_stays_put_and_paths_start_at_the_observer()
    {
        var (lat, lon) = FieldData.Destination(51.178844, -1.826189, 49.7, 0);
        Assert.Equal(51.178844, lat, 9);
        Assert.Equal(-1.826189, lon, 9);
        var m = Sample()[0];
        var path = FieldData.SightlinePath(m, 5000);
        Assert.Equal((m.LatitudeDeg, m.LongitudeDeg), path[0]);
        Assert.Equal(11, path.Count); // 500 m steps
        Assert.Equal(200, FieldData.SightlinePath(m, 1_000_000).Count - 1);
    }

    [Fact]
    public void Lines_crossing_180_degrees_are_split_there()
    {
        var path = FieldData.SightlinePath(Sample()[3], 5000); // east from 179.99°E at 65°N: 0.0106° per 500 m
        Assert.Contains(path, p => p.LonDeg < 0);
        var parts = FieldData.SplitAtAntimeridian(path);
        Assert.Equal(2, parts.Count);
        Assert.Equal(180, parts[0][^1].LonDeg);
        Assert.Equal(-180, parts[1][0].LonDeg);
        Assert.Equal(parts[0][^1].LatDeg, parts[1][0].LatDeg);
        Assert.All(parts[0], p => Assert.True(p.LonDeg > 179));
        Assert.All(parts[1], p => Assert.True(p.LonDeg < -179));
    }

    // ------------------------------------------------------------------ KML

    [Fact]
    public void Kml_is_well_formed_kml_2_2_with_a_placemark_and_line_per_sightline()
    {
        var list = Sample();
        var doc = XDocument.Parse(FieldData.ToKml(Site, list, 5000));
        Assert.Equal(Kml + "kml", doc.Root!.Name);
        var document = doc.Root.Element(Kml + "Document")!;
        var folders = document.Elements(Kml + "Folder").ToList();
        Assert.Equal(new[] { "Site", "Sightlines" }, folders.Select(f => f.Element(Kml + "name")!.Value));
        var sitePm = folders[0].Element(Kml + "Placemark")!;
        Assert.Equal("-1.826189,51.178844,101.5", sitePm.Element(Kml + "Point")!.Element(Kml + "coordinates")!.Value);

        var pms = folders[1].Elements(Kml + "Placemark").ToList();
        Assert.Equal(list.Count, pms.Count);
        for (int i = 0; i < list.Count; i++)
        {
            var m = list[i];
            var pm = pms[i];
            // KML schema order inside a Placemark: name, description, styleUrl, ExtendedData, geometry.
            Assert.Equal(new[] { "name", "description", "styleUrl", "ExtendedData", "MultiGeometry" }, pm.Elements().Select(e => e.Name.LocalName));
            var line = pm.Descendants(Kml + "LineString").Single();
            var coords = line.Element(Kml + "coordinates")!.Value.Split(' ');
            Assert.Equal(11, coords.Length);
            foreach (var c in coords)
            {
                var parts = c.Split(',');
                Assert.Equal(2, parts.Length);
                Assert.All(parts, s => double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture));
            }
            var first = coords[0].Split(',').Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray();
            Assert.Equal(m.LongitudeDeg, first[0], 7);
            Assert.Equal(m.LatitudeDeg, first[1], 7);
            // ExtendedData gives every saved number back exactly.
            var data = pm.Element(Kml + "ExtendedData")!.Elements(Kml + "Data")
                .ToDictionary(d => d.Attribute("name")!.Value, d => d.Element(Kml + "value")!.Value);
            Assert.Equal(m.AzimuthDeg, double.Parse(data["azimuthDeg"], CultureInfo.InvariantCulture));
            Assert.Equal(m.DeclinationDeg, double.Parse(data["declinationDeg"], CultureInfo.InvariantCulture));
            Assert.Equal(m.Ut, double.Parse(data["ut"], CultureInfo.InvariantCulture));
            Assert.Equal(m.Note, data["note"]);
            Assert.Equal(m.Site, data["site"]);
        }
    }

    [Fact]
    public void Kml_description_carries_declination_and_note_with_markup_escaped()
    {
        var m = Sample()[0];
        var doc = XDocument.Parse(FieldData.ToKml(null, new[] { m }, 2000));
        var pm = doc.Descendants(Kml + "Placemark").Single();
        Assert.DoesNotContain(doc.Root!.Element(Kml + "Document")!.Elements(Kml + "Folder"), f => f.Element(Kml + "name")!.Value == "Site");
        Assert.StartsWith("δ +23.90° · az 49.71°", pm.Element(Kml + "name")!.Value);
        string desc = pm.Element(Kml + "description")!.Value;
        Assert.Contains("Declination +23.90° (+23.80° to +24.00°)", desc);
        Assert.Contains("Note: Heel Stone, &quot;avenue&quot; axis; &lt;b&gt;bold&lt;/b&gt; &amp; ]]&gt; end<br/>second line, ünïcödé", desc);
        Assert.Contains("Line: 2 km along the true azimuth", desc);
        Assert.DoesNotContain("<b>", desc);
    }

    // ------------------------------------------------------------------ GeoJSON

    [Fact]
    public void GeoJson_is_a_valid_feature_collection_with_lon_lat_order()
    {
        var list = Sample();
        using var doc = JsonDocument.Parse(FieldData.ToGeoJson(Site, list, 5000, new DateTimeOffset(2026, 12, 11, 9, 0, 0, TimeSpan.Zero)));
        var root = doc.RootElement;
        Assert.Equal("FeatureCollection", root.GetProperty("type").GetString());
        Assert.Equal(FieldData.Format, root.GetProperty("astrotool").GetProperty("format").GetString());
        Assert.Equal("2026-12-11T09:00:00Z", root.GetProperty("astrotool").GetProperty("exportedUtc").GetString());
        var features = root.GetProperty("features").EnumerateArray().ToList();
        Assert.Equal(list.Count + 1, features.Count);

        var site = features[0];
        Assert.Equal("Point", site.GetProperty("geometry").GetProperty("type").GetString());
        var sc = site.GetProperty("geometry").GetProperty("coordinates").EnumerateArray().Select(e => e.GetDouble()).ToArray();
        Assert.Equal(new[] { -1.826189, 51.178844, 101.5 }, sc);
        Assert.Equal(Site.Horizon, site.GetProperty("properties").GetProperty("horizonProfile").GetString());

        for (int i = 0; i < list.Count; i++)
        {
            var f = features[i + 1];
            Assert.Equal("Feature", f.GetProperty("type").GetString());
            var g = f.GetProperty("geometry");
            string type = g.GetProperty("type").GetString()!;
            var lines = type == "LineString" ? new List<JsonElement> { g.GetProperty("coordinates") }
                : g.GetProperty("coordinates").EnumerateArray().ToList();
            Assert.Equal(list[i] == list[3] ? "MultiLineString" : "LineString", type);
            foreach (var line in lines)
            {
                Assert.True(line.GetArrayLength() >= 2);
                foreach (var pos in line.EnumerateArray())
                {
                    Assert.Equal(2, pos.GetArrayLength());
                    Assert.InRange(pos[0].GetDouble(), -180, 180);
                    Assert.InRange(pos[1].GetDouble(), -90, 90);
                }
            }
            var start = lines[0][0];
            Assert.Equal(list[i].LongitudeDeg, start[0].GetDouble(), 7);
            Assert.Equal(list[i].LatitudeDeg, start[1].GetDouble(), 7);
            var p = f.GetProperty("properties");
            Assert.Equal("sightline", p.GetProperty("kind").GetString());
            Assert.Equal(list[i].Note, p.GetProperty("note").GetString());
            Assert.Equal(list[i].DeclinationDeg, p.GetProperty("declinationDeg").GetDouble());
        }
    }

    [Fact]
    public void GeoJson_export_imports_back_to_the_same_records_and_site()
    {
        var list = Sample();
        var back = FieldData.Parse(FieldData.ToGeoJson(Site, list, 5000));
        Assert.Empty(back.Problems);
        Assert.Equal(list, back.Measurements);
        Assert.Equal(Site, back.Site);
    }

    [Fact]
    public void Export_text_does_not_depend_on_the_phone_language()
    {
        var list = Sample();
        var when = new DateTimeOffset(2026, 12, 11, 9, 0, 0, TimeSpan.Zero);
        string kmlInv, geoInv, csvInv;
        var saved = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            (kmlInv, geoInv, csvInv) = (FieldData.ToKml(Site, list, 5000), FieldData.ToGeoJson(Site, list, 5000, when), Measurements.ToCsv(list));
            foreach (var name in new[] { "de-DE", "fr-FR", "ar-SA" })
            {
                CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name);
                Assert.Equal(kmlInv, FieldData.ToKml(Site, list, 5000));
                Assert.Equal(geoInv, FieldData.ToGeoJson(Site, list, 5000, when));
                Assert.Equal(csvInv, Measurements.ToCsv(list));
                var back = FieldData.Parse(geoInv);
                Assert.Equal(list, back.Measurements);
            }
        }
        finally { (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = saved; }
        Assert.Contains("<coordinates>-1.826189,51.178844,101.5</coordinates>", kmlInv);
        Assert.Contains("Declination +23.90° (+23.80° to +24.00°)", kmlInv);
    }

    // ------------------------------------------------------------------ import

    [Fact]
    public void Plain_json_in_the_field_logs_own_format_imports_including_old_records()
    {
        // The saved format of measurements.v1, old records without pressure/temperature included.
        const string old = """
            [{"ut":9473.25,"latitudeDeg":58.197,"longitudeDeg":-6.745,"heightM":40,"site":"Callanish",
              "azimuthDeg":180.5,"apparentAltitudeDeg":0.62,"azimuthErrDeg":0.5,"altitudeErrDeg":0.1,
              "declinationDeg":-31.25,"declinationMinDeg":-31.5,"declinationMaxDeg":-31,"source":"compass","note":"old"}]
            """;
        var r = FieldData.Parse(old);
        Assert.Empty(r.Problems);
        var m = Assert.Single(r.Measurements);
        Assert.Equal(Archaeo.StandardPressureHPa, m.PressureHPa);
        Assert.Equal("old", m.Note);

        var list = Sample();
        Assert.Equal(list, FieldData.Parse(JsonSerializer.Serialize(list, FieldData.Json)).Measurements);
        Assert.Equal(list, FieldData.Parse(JsonSerializer.Serialize(new { measurements = list }, FieldData.Json)).Measurements);
    }

    [Theory]
    [InlineData("not json at all", "Not readable as JSON")]
    [InlineData("{\"type\":\"Topology\"}", "Not an AstroTool field-data file")]
    [InlineData("[{\"ut\":1,\"latitudeDeg\":10}]", "missing or not a number: longitudeDeg")]
    [InlineData("[{\"ut\":1,\"latitudeDeg\":91,\"longitudeDeg\":0,\"heightM\":0,\"azimuthDeg\":1,\"apparentAltitudeDeg\":0,\"azimuthErrDeg\":0,\"altitudeErrDeg\":0,\"declinationDeg\":0,\"declinationMinDeg\":0,\"declinationMaxDeg\":0}]", "latitude or longitude out of range")]
    [InlineData("[{\"ut\":1,\"latitudeDeg\":\"51,5\",\"longitudeDeg\":0,\"heightM\":0,\"azimuthDeg\":1,\"apparentAltitudeDeg\":0,\"azimuthErrDeg\":0,\"altitudeErrDeg\":0,\"declinationDeg\":0,\"declinationMinDeg\":0,\"declinationMaxDeg\":0}]", "not a number: latitudeDeg")]
    [InlineData("[{\"ut\":1,\"latitudeDeg\":0,\"longitudeDeg\":0,\"heightM\":0,\"azimuthDeg\":400,\"apparentAltitudeDeg\":0,\"azimuthErrDeg\":0,\"altitudeErrDeg\":0,\"declinationDeg\":0,\"declinationMinDeg\":0,\"declinationMaxDeg\":0}]", "azimuth out of range")]
    [InlineData("[{\"ut\":1,\"latitudeDeg\":0,\"longitudeDeg\":0,\"heightM\":0,\"azimuthDeg\":4,\"apparentAltitudeDeg\":0,\"azimuthErrDeg\":0,\"altitudeErrDeg\":0,\"declinationDeg\":0,\"declinationMinDeg\":1,\"declinationMaxDeg\":0}]", "declination range reversed")]
    [InlineData("[{\"ut\":1,\"latitudeDeg\":0,\"longitudeDeg\":0,\"heightM\":0,\"azimuthDeg\":4,\"apparentAltitudeDeg\":0,\"azimuthErrDeg\":0,\"altitudeErrDeg\":0,\"declinationDeg\":0,\"declinationMinDeg\":0,\"declinationMaxDeg\":0,\"site\":5}]", "unreadable")]
    public void Bad_input_is_reported_and_yields_nothing(string text, string problem)
    {
        var r = FieldData.Parse(text);
        Assert.Empty(r.Measurements);
        Assert.Contains(r.Problems, p => p.Contains(problem));
    }

    [Fact]
    public void Foreign_geojson_features_are_left_out_and_counted()
    {
        var good = FieldData.ToGeoJson(null, Sample().Take(1).ToList(), 1000);
        using var doc = JsonDocument.Parse(good);
        var feature = doc.RootElement.GetProperty("features")[0].GetRawText();
        string mixed = $$$"""
            {"type":"FeatureCollection","features":[
              {"type":"Feature","geometry":{"type":"Point","coordinates":[0,0]},"properties":{"name":"a well"}},
              {{{feature}}},
              {"type":"Feature","geometry":null,"properties":null},
              {"type":"Feature","geometry":null,"properties":{"kind":"sightline"}}]}
            """;
        var r = FieldData.Parse(mixed);
        Assert.Single(r.Measurements);
        Assert.Contains(r.Problems, p => p.Contains("2 other features"));
        Assert.Contains(r.Problems, p => p.StartsWith("Feature 4: a sightline without its saved record"));
    }

    // ------------------------------------------------------------------ merge

    [Fact]
    public void Merge_never_deletes_and_skips_duplicates_by_time_and_azimuth()
    {
        var existing = Sample();
        var copy = existing.ToList();
        var incoming = new List<Measurement>
        {
            existing[0] with { Note = "edited elsewhere", Site = "other name" },                  // same time and azimuth: duplicate
            existing[1] with { Ut = existing[1].Ut + 0.5 / 86400, AzimuthDeg = 180.5004 },        // within 1 s and 0.0005°: duplicate
            existing[2] with { AzimuthDeg = 0.00499 },                                              // 359.99 vs 0.00499: 0.015° apart: new
            existing[3] with { Ut = existing[3].Ut + 2.0 / 86400 },                                 // 2 s later: new
            existing[3] with { Ut = existing[3].Ut + 2.0 / 86400, Note = "twice in the file" },     // duplicate of the one before
        };
        var plan = FieldData.PlanMerge(existing, incoming);
        Assert.Equal(new[] { incoming[2], incoming[3] }, plan.ToAdd);
        Assert.Equal(new[] { incoming[0], incoming[1], incoming[4] }, plan.Duplicates);
        Assert.Equal(copy, existing); // planning reads only

        var merged = FieldData.Merge(existing, incoming);
        Assert.Equal(existing.Count + 2, merged.Count);
        for (int i = 0; i < existing.Count; i++) Assert.Same(existing[i], merged[i]);
        // Merging the same file again adds nothing.
        Assert.Equal(merged, FieldData.Merge(merged, incoming));
        Assert.Empty(FieldData.PlanMerge(merged, incoming).ToAdd);
    }

    [Fact]
    public void Merge_keeps_every_existing_sightline_for_random_logs()
    {
        var rnd = new Random(20261211);
        Measurement R() => new(Math.Round(rnd.NextDouble() * 20, 3), 50, 0, 0, "s", Math.Round(rnd.NextDouble() * 4, 3) * 90, 0, 0, 0, 0, 0, 0, "x", rnd.Next().ToString());
        for (int run = 0; run < 200; run++)
        {
            var existing = Enumerable.Range(0, rnd.Next(0, 12)).Select(_ => R()).ToList();
            var incoming = Enumerable.Range(0, rnd.Next(0, 12)).Select(_ => rnd.Next(3) == 0 && existing.Count > 0 ? existing[rnd.Next(existing.Count)] : R()).ToList();
            var merged = FieldData.Merge(existing, incoming);
            Assert.Equal(existing, merged.Take(existing.Count));
            Assert.All(incoming, m => Assert.Contains(merged, e => FieldData.SameSighting(e, m)));
            Assert.Equal(merged, FieldData.Merge(merged, incoming));
        }
    }
}
