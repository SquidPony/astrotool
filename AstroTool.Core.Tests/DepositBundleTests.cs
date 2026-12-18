using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Xunit;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// The deposit bundle (feature-gaps 2026-12 item 10): layout, sites matched by position (15 m), horizon files that the
/// app's own Stellarium and skyscapeR readers take back, a column dictionary that covers every CSV column the app writes,
/// checksums that verify, and metadata that states the reduction honestly.
/// </summary>
public class DepositBundleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 15, 0, 0, TimeSpan.Zero);
    private const double Ut = 9848.25; // 2026-12-18 18:00 UT

    // Two saved stones 100 m apart (0.0009° of latitude ≈ 100 m).
    private static readonly SavedSite StoneA = new()
    {
        Name = "Stone A", Latitude = 58.197, Longitude = -6.745, HeightM = 40, TimeZoneId = "Europe/London", Notes = "east, beside the cairn",
        Horizon = "0,0.5\n90,1.2\n180,0.8\n270,2.1", HorizonSource = "terrain model: test DEM", HorizontalAccuracyM = 4,
    };
    private static readonly SavedSite StoneB = new() { Name = "Stone B", Latitude = 58.1979, Longitude = -6.745, HeightM = 42 };

    /// <summary>A point <paramref name="north"/> and <paramref name="east"/> metres from Stone A.</summary>
    private static Measurement At(double north, double east, double az, string site = "Callanish", double ut = Ut)
    {
        double lat = StoneA.Latitude + north / 111_200.0, lon = StoneA.Longitude + east / (111_200.0 * Math.Cos(StoneA.Latitude * Math.PI / 180));
        var m = Measurements.Reduce(new SkyTime(ut), new GeoLocation(lat, lon, 41), site, az, 0.5, 1.0, 0.25, "manual");
        return m with { Method = SightlineMethods.ForTyped(SightlineMethods.Instrument, "prismatic compass", SightlineMethods.PositionGps, 3, "terrain model: test DEM", "1.23.0") };
    }

    private static DepositBundle.Input Input(IReadOnlyList<Measurement> list, IReadOnlyList<SavedSite>? sites = null, string? surveySet = null) => new(
        "Callanish test", surveySet != null ? "survey set" : "field log", list,
        new[]
        {
            new FieldBundle.DataFile("field-data.csv", Measurements.ToCsv(list, SightlinePhotos.CsvColumns, SightlinePhotos.CsvCells)),
            new FieldBundle.DataFile("field-data.geojson", "{}"),
        },
        MethodsParagraph.Write(list, "1.24.0", DeltaTModel.StephensonMorrisonHohenkerk),
        sites ?? new[] { StoneA, StoneB }, "1.24.0", DeltaTModel.StephensonMorrisonHohenkerk, Now, surveySet);

    private static (ZipArchive Zip, FieldBundle.Result Result, byte[] Bytes) Build(DepositBundle.Input input, IReadOnlyList<SightlinePhoto>? photos = null,
        Func<string, Stream?>? open = null)
    {
        var ms = new MemoryStream();
        var r = DepositBundle.Write(ms, input, photos ?? Array.Empty<SightlinePhoto>(), open ?? (_ => null));
        var bytes = ms.ToArray();
        return (new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read), r, bytes);
    }

    private static byte[] Bytes(ZipArchive zip, string name)
    {
        using var s = zip.GetEntry(name)!.Open();
        var copy = new MemoryStream();
        s.CopyTo(copy);
        return copy.ToArray();
    }

    private static string Text(ZipArchive zip, string name) => new UTF8Encoding(false, true).GetString(Bytes(zip, name));

    [Fact]
    public void Sightlines_go_to_the_nearest_saved_site_within_15_m_and_the_rest_are_grouped_by_position()
    {
        var list = new[]
        {
            At(5, 0, 90),                       // Stone A (5 m)
            At(88, 0, 100),                     // Stone B (12 m from it)
            At(0, 40, 110, "Outlier"),          // 40 m east of A: no saved site
            At(0, 43, 120, "Outlier"),          // 3 m from that one: same group
            At(0, 500, 130, ""),                // far away, no name
            At(-3, 2, 140),                     // Stone A again
        };
        var sites = DepositBundle.MatchSites(list, new[] { StoneB, StoneA });
        Assert.Equal(new[] { "Stone A", "Stone B", "Outlier", "Unnamed site" }, sites.Select(s => s.Name));
        Assert.Equal(new[] { 2, 1, 2, 1 }, sites.Select(s => s.Sightlines.Count));
        Assert.Same(StoneA, sites[0].Saved);
        Assert.Null(sites[2].Saved);
        Assert.Equal(list[2].LatitudeDeg, sites[2].LatitudeDeg);
        Assert.Equal(list[2].LongitudeDeg, sites[2].LongitudeDeg);
        Assert.Equal(3, sites[2].PositionAccuracyM); // the first sightline's GPS ±
        Assert.Equal(new[] { "sites/stone-a", "sites/stone-b", "sites/outlier", "sites/unnamed-site" }, sites.Select(s => s.Folder));
        Assert.Null(sites[2].Horizon);
        Assert.Contains("no saved site within 15 m", DepositBundle.HorizonText(sites[2]));
        Assert.Contains("no horizon profile", DepositBundle.HorizonText(sites[1]));
    }

    [Fact]
    public void Sites_with_the_same_name_get_their_own_folders()
    {
        var twin = StoneB with { Id = SavedSite.NewId(), Name = "Stone A" };
        var sites = DepositBundle.MatchSites(new[] { At(0, 0, 90), At(100, 0, 95) }, new[] { StoneA, twin });
        Assert.Equal(new[] { "sites/stone-a", "sites/stone-a-2" }, sites.Select(s => s.Folder));
    }

    [Fact]
    public void Bundle_layout_is_data_methods_sites_photos_then_readme_metadata_and_checksums()
    {
        var a = At(0, 0, 90);
        var photo = new SightlinePhoto { File = SightlinePhotos.Key(a) + "-01.jpg", Label = "looking along the line" };
        var gone = new SightlinePhoto { File = SightlinePhotos.Key(a) + "-02.jpg", Label = "looking back" };
        a = a with { Photos = new[] { photo, gone } };
        var list = new[] { a, At(0, 40, 100, "Outlier") };
        var (zip, r, _) = Build(Input(list), SightlinePhotos.All(list), f => f == photo.File ? new MemoryStream(new byte[] { 0xFF, 0xD8, 1, 2, 3 }) : null);
        Assert.Equal(1, r.Photos);
        Assert.Equal(new[] { gone.File }, r.Missing);
        Assert.Equal(new[]
        {
            "field-data.csv", "field-data.geojson", "methods.txt", "sites/sites.csv",
            "sites/stone-a/landscape.ini", "sites/stone-a/horizon.txt", "sites/stone-a/horizon-skyscaper.csv", "sites/stone-a/horizon-sources.csv",
            "photos/" + photo.File, "photos-missing.txt", "metadata.json", "README.md", "checksums.sha256",
        }, zip.Entries.Select(e => e.FullName));
        Assert.Equal(new byte[] { 0xFF, 0xD8, 1, 2, 3 }, Bytes(zip, "photos/" + photo.File));
    }

    [Fact]
    public void Methods_file_is_the_paragraph_for_exactly_the_bundled_sightlines()
    {
        var list = new[] { At(0, 0, 90), At(1, 0, 91) };
        var input = Input(list);
        var (zip, _, _) = Build(input);
        Assert.Equal(input.Methods.TrimEnd() + "\n", Text(zip, "methods.txt"));
        Assert.Contains("2 sightlines", Text(zip, "methods.txt"));
    }

    [Fact]
    public void Horizon_files_read_back_with_the_apps_own_Stellarium_and_skyscapeR_readers()
    {
        var (zip, _, bytes) = Build(Input(new[] { At(0, 0, 90) }));
        var saved = StoneA.Profile()!;

        var land = HorizonFiles.FromLandscape(Text(zip, "sites/stone-a/landscape.ini"), Text(zip, "sites/stone-a/horizon.txt"));
        Assert.Equal(saved.Points.Count, land.Profile.Points.Count);
        foreach (var (p, q) in saved.Points.Zip(land.Profile.Points))
        {
            Assert.Equal(p.Az, q.Az, 3); // + Stellarium's 0.00001° rotatez
            Assert.Equal(p.Alt, q.Alt, 4);
        }
        Assert.Equal("Stone A", land.Site!.Name);
        Assert.Equal(StoneA.Latitude, land.Site.LatitudeDeg!.Value, 6);
        Assert.Equal(StoneA.Longitude, land.Site.LongitudeDeg!.Value, 6);
        Assert.Equal(40.0, land.Site.HeightM);
        Assert.Equal("Europe/London", land.Site.TimeZoneId);

        // With one site the whole deposit ZIP is itself a Stellarium landscape the app's importer accepts.
        var whole = HorizonFiles.Read("deposit.zip", bytes);
        Assert.Equal(saved.Points.Count, whole.Profile.Points.Count);

        var csv = Text(zip, "sites/stone-a/horizon-skyscaper.csv");
        Assert.StartsWith("az,alt\n", csv);
        var sky = HorizonFiles.ReadText("horizon-skyscaper.csv", csv);
        Assert.Equal(saved.Points, sky.Profile.Points);
    }

    [Fact]
    public void Horizon_sources_list_each_azimuth_range_with_its_source_and_error()
    {
        var terrain = HorizonLayer.Create(HorizonSourceKind.Terrain, "terrain model: Copernicus GLO-30", new[]
            { new HorizonPoint(0, 0.5, 0.1), new HorizonPoint(120, 1.0, 0.3), new HorizonPoint(240, 0.7, 0.2) }, demErrorM: 4);
        var measured = HorizonLayer.Create(HorizonSourceKind.Measured, "measured with theodolite, Leica TS06", new[]
            { new HorizonPoint(80, 1.5), new HorizonPoint(110, 1.7) }, errDeg: 0.05, fromAz: 80, toAz: 110);
        var p = HorizonProfile.FromLayers(new[] { terrain, measured });
        var rows = SavedSites.CsvRows(DepositBundle.HorizonSourcesCsv(p));
        Assert.Equal(DepositBundle.HorizonSourcesCsvColumns, rows[0]);
        Assert.Equal(3, rows.Count); // header, the measured span, the terrain the rest of the way round
        var m = rows.Single(r => r[2] == "measured");
        Assert.Equal(new[] { "80", "110" }, m.Take(2));
        Assert.Equal("measured with theodolite, Leica TS06", m[3]);
        Assert.Equal("0.05", m[4]);
        Assert.Equal("0.05", m[5]);
        var t = rows.Single(r => r[2] == "terrain model");
        Assert.Equal(new[] { "110", "80" }, t.Take(2)); // passes north
        Assert.Equal("4", t[7]);
        Assert.Equal("3", t[8]);
        Assert.Contains("DEM", t[6]);
    }

    [Fact]
    public void Sites_csv_reads_back_as_saved_sites()
    {
        var (zip, _, _) = Build(Input(new[] { At(0, 0, 90), At(88, 0, 91), At(0, 40, 92, "Outlier") }));
        var csv = Text(zip, "sites/sites.csv");
        Assert.Equal(DepositBundle.SitesCsvColumns, CsvDictionary.Header(csv));
        var back = SavedSites.ParseCsv(csv);
        Assert.Empty(back.Problems);
        Assert.Equal(new[] { "Stone A", "Stone B", "Outlier" }, back.Sites.Select(s => s.Name));
        Assert.Equal(StoneA.Latitude, back.Sites[0].Latitude, 6);
        Assert.Equal("east, beside the cairn", back.Sites[0].Notes);
        Assert.Equal("Europe/London", back.Sites[0].TimeZoneId);
        var rows = SavedSites.CsvRows(csv);
        Assert.Equal("WGS84", rows[1][6]);
        Assert.Equal(new[] { "yes", "yes", "no" }, rows.Skip(1).Select(r => r[8]));
    }

    [Fact]
    public void Every_csv_column_the_app_writes_is_in_the_dictionary()
    {
        var arrays = Measurements.CsvBaseColumns.Concat(SightlineMethods.CsvColumns).Concat(SightlineMethods.CsvPointColumns)
            .Concat(SurveySetExport.CsvColumns).Concat(SightlinePhotos.CsvColumns).Concat(DepositBundle.SitesCsvColumns)
            .Concat(DepositBundle.HorizonSourcesCsvColumns).Concat(CsvDictionary.Header(HorizonFiles.ToSkyscapeRCsv(StoneA.Profile()!)));
        var missing = arrays.Where(c => CsvDictionary.Find(c) == null).ToList();
        Assert.Empty(missing);
        foreach (var e in CsvDictionary.Entries) Assert.False(string.IsNullOrWhiteSpace(e.Meaning), e.Column);
        Assert.Equal(CsvDictionary.Entries.Count, CsvDictionary.Entries.Select(e => e.Column).Distinct().Count());

        // The field log's header is exactly the column arrays (nothing written that the arrays do not name).
        var header = CsvDictionary.Header(Measurements.ToCsv(new[] { At(0, 0, 90) }, SightlinePhotos.CsvColumns, SightlinePhotos.CsvCells));
        Assert.Equal(Measurements.CsvBaseColumns.Concat(SightlineMethods.CsvColumns).Concat(SightlinePhotos.CsvColumns).Concat(SightlineMethods.CsvPointColumns), header);
    }

    [Fact]
    public void Every_column_of_every_csv_in_the_bundle_is_described_in_readme_and_metadata()
    {
        var list = new[] { At(0, 0, 90), At(0, 40, 92, "Outlier") };
        var (zip, _, _) = Build(Input(list));
        using var meta = JsonDocument.Parse(Text(zip, "metadata.json"));
        var cols = meta.RootElement.GetProperty("csvColumns");
        string readme = Text(zip, "README.md");
        foreach (var e in zip.Entries.Where(e => e.FullName.EndsWith(".csv", StringComparison.Ordinal)))
        {
            string key = e.FullName.StartsWith("sites/") && e.FullName != "sites/sites.csv" ? "sites/*/" + e.Name : e.FullName;
            var described = cols.GetProperty(key).EnumerateArray().ToList();
            var header = CsvDictionary.Header(Text(zip, e.FullName));
            Assert.Equal(header, described.Select(d => d.GetProperty("name").GetString()));
            Assert.All(described, d => Assert.NotEqual(CsvDictionary.NotDescribed, d.GetProperty("meaning").GetString()));
            Assert.Contains("### `" + key + "`", readme);
            foreach (var c in header) Assert.Contains("| `" + c + "` |", readme);
        }
        Assert.DoesNotContain(CsvDictionary.NotDescribed, readme);
    }

    [Fact]
    public void Checksums_cover_every_other_file_and_verify()
    {
        var a = At(0, 0, 90);
        var photo = new SightlinePhoto { File = SightlinePhotos.Key(a) + "-01.jpg", Label = "the feature" };
        a = a with { Photos = new[] { photo } };
        var jpeg = Enumerable.Range(0, 200_000).Select(i => (byte)(i * 7)).ToArray(); // more than one copy buffer
        var (zip, _, _) = Build(Input(new[] { a }), new[] { photo }, _ => new MemoryStream(jpeg));
        var lines = Text(zip, "checksums.sha256").TrimEnd('\n').Split('\n');
        var listed = lines.Select(l => (Hex: l[..64], Path: l[66..])).ToList();
        Assert.All(lines, l => Assert.Equal("  ", l.Substring(64, 2)));
        Assert.Equal(zip.Entries.Select(e => e.FullName).Where(n => n != "checksums.sha256"), listed.Select(x => x.Path));
        foreach (var (hex, path) in listed)
            Assert.Equal(hex, Convert.ToHexString(SHA256.HashData(Bytes(zip, path))).ToLowerInvariant());
    }

    [Fact]
    public void Metadata_states_the_app_reduction_conventions_and_leaves_the_licence_to_the_author()
    {
        var (zip, _, _) = Build(Input(new[] { At(0, 0, 90) }));
        using var meta = JsonDocument.Parse(Text(zip, "metadata.json"));
        var root = meta.RootElement;
        Assert.Equal(DepositBundle.Format, root.GetProperty("format").GetString());
        Assert.Equal("1.24.0", root.GetProperty("app").GetProperty("version").GetString());
        Assert.Equal("2026-12-18T15:00:00Z", root.GetProperty("exportedUtc").GetString());
        Assert.Equal("LICENCE: to be chosen by the author", root.GetProperty("licence").GetString());
        Assert.Contains("to be completed by the author", root.GetProperty("citation").GetString());
        Assert.Contains("DE441", root.GetProperty("ephemeris").GetString());
        Assert.Contains("true (geographic) north, clockwise", root.GetProperty("conventions").GetProperty("azimuth").GetString());
        Assert.Contains("apparent altitude", root.GetProperty("conventions").GetProperty("altitude").GetString());
        Assert.Contains("of date", root.GetProperty("conventions").GetProperty("declination").GetString());
        var dt = root.GetProperty("deltaT");
        Assert.Equal(DeltaT.Name(DeltaTModel.StephensonMorrisonHohenkerk), dt.GetProperty("modelInForceAtExport").GetString());
        var values = dt.GetProperty("values").EnumerateArray().ToList();
        Assert.Equal(Enum.GetValues<DeltaTModel>().Length, values.Count);
        Assert.InRange(values[0].GetProperty("atFirstSightlineSeconds").GetDouble(), 60, 80); // about 67 s in 2026
        // The models differ by several seconds even now (Espenak–Meeus extrapolates): nothing may claim they agree.
        Assert.Contains("does not enter the reduction", dt.GetProperty("use").GetString());
        Assert.DoesNotContain("agree", dt.GetProperty("use").GetString());
        Assert.DoesNotContain(root.GetProperty("files").EnumerateArray(), f => f.GetProperty("path").GetString() == "photos/"); // none packed
        Assert.Contains("Bennett", root.GetProperty("refraction").GetProperty("model").GetString());
        Assert.Equal(1010, root.GetProperty("refraction").GetProperty("atmospheres")[0].GetProperty("pressureHPa").GetDouble());
        Assert.Contains("maker and model", root.GetProperty("personalData").GetString());
        var site = root.GetProperty("sites")[0];
        Assert.Equal("WGS84", site.GetProperty("datum").GetString());
        Assert.Equal("Europe/London", site.GetProperty("timeZone").GetString());

        string readme = Text(zip, "README.md");
        Assert.Contains("LICENCE: to be chosen by the author", readme);
        Assert.Contains("## Personal data", readme);
        Assert.Contains("sha256sum -c checksums.sha256", readme);
        Assert.DoesNotContain(zip.Entries, e => e.FullName == "README.txt");
    }

    [Fact]
    public void A_survey_set_bundle_names_the_set()
    {
        var (zip, _, _) = Build(Input(new[] { At(0, 0, 90) }, surveySet: "Hut circles 2026"));
        using var meta = JsonDocument.Parse(Text(zip, "metadata.json"));
        Assert.Equal("survey set", meta.RootElement.GetProperty("kind").GetString());
        Assert.Equal("Hut circles 2026", meta.RootElement.GetProperty("surveySet").GetString());
        Assert.Contains("survey set \"Hut circles 2026\"", Text(zip, "README.md"));
    }

    [Fact]
    public void Text_files_have_no_byte_order_mark()
    {
        var (zip, _, _) = Build(Input(new[] { At(0, 0, 90) }));
        foreach (var e in zip.Entries)
        {
            var b = Bytes(zip, e.FullName);
            Assert.False(b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF, e.FullName);
        }
    }

    [Fact]
    public void Estimate_is_at_least_the_size_written()
    {
        var a = At(0, 0, 90);
        var photo = new SightlinePhoto { File = SightlinePhotos.Key(a) + "-01.jpg" };
        a = a with { Photos = new[] { photo } };
        var input = Input(new[] { a, At(0, 40, 91, "Outlier") });
        var jpeg = new byte[50_000];
        long est = DepositBundle.Estimate(input, new[] { photo }, new[] { (long)jpeg.Length });
        var (_, _, bytes) = Build(input, new[] { photo }, _ => new MemoryStream(jpeg));
        Assert.True(est >= bytes.Length, $"estimate {est} < written {bytes.Length}");
        Assert.Null(FieldBundle.Check(est));
    }
}
