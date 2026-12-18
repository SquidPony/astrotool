using System.IO.Compression;
using System.Text;
using Xunit;
using AstroTool.Core.Services;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// Horizon exchange: Stellarium polygonal landscapes (ZIP, list modes, rotation, [location]), PeakFinder's Stellarium
/// export, HeyWhatsThat's horizon CSV, and the exports (Stellarium ZIP, skyscapeR CSV) read back. The fixtures are
/// synthetic files in the documented formats (Fixtures/horizons/README.md says where each format is documented).
/// </summary>
public class HorizonFilesTests
{
    private static string Fx(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "horizons", name));
    private static readonly DateTime When = new(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc);

    private static byte[] Zip(params (string Name, string Text)[] entries)
    {
        var ms = new MemoryStream();
        using (var z = new ZipArchive(ms, ZipArchiveMode.Create, true))
            foreach (var (n, t) in entries)
            {
                using var s = z.CreateEntry(n).Open();
                var b = Encoding.UTF8.GetBytes(t);
                s.Write(b, 0, b.Length);
            }
        return ms.ToArray();
    }

    [Fact]
    public void Stellarium_landscape_zip_reads_list_rotation_location_and_states_its_source()
    {
        var bytes = Zip(("test-ridge/landscape.ini", Fx("stellarium-geneve-style/landscape.ini")),
                        ("test-ridge/horizon_test.txt", Fx("stellarium-geneve-style/horizon_test.txt")),
                        ("test-ridge/panorama.png", "not opened"));
        var r = HorizonFiles.Read("test-ridge.zip", bytes, When);
        Assert.Equal("Stellarium landscape", r.Format);
        // Compass azimuth = list azimuth + polygonal_angle_rotatez (2°), as Landscape.cpp places the points.
        Assert.Equal(new[] { 2.0, 92, 182, 272 }, r.Profile.Points.Select(p => p.Az));
        Assert.Equal(new[] { 1.0, 2.5, 0.5, 3.0 }, r.Profile.Points.Select(p => p.Alt));
        Assert.Equal(1.0, r.Profile.AltitudeAt(2), 9);
        Assert.Equal("Test Ridge site", r.Site!.Name);
        Assert.Equal(48 + 38 / 60.0 + 3.3 / 3600, r.Site.LatitudeDeg!.Value, 9);
        Assert.Equal(-(1 + 49 / 60.0 + 34 / 3600.0), r.Site.LongitudeDeg!.Value, 9);
        Assert.Equal(266, r.Site.HeightM);
        Assert.Equal("Europe/Vienna", r.Site.TimeZoneId);
        Assert.Contains(r.Warnings, w => w.Contains("rotatez"));
        Assert.Equal("Stellarium polygonal landscape \"Test Ridge\" by Synthetic fixture; horizon by nobody (horizon_test.txt, azDeg_altDeg, rotatez 2°), imported from test-ridge.zip 2026-12-17",
            r.Profile.Source);
    }

    [Fact]
    public void Gon_and_zenith_distance_mode_is_converted()
    {
        var bytes = Zip(("landscape.ini", Fx("stellarium-zd-grad.ini")), ("gon.txt", Fx("stellarium-zd-grad.txt")));
        var r = HorizonFiles.Read("gon.zip", bytes);
        // 100 gon = 90°; zenith distance 99 gon = altitude 1 gon = 0.9°.
        Assert.Equal(new[] { 0.0, 90, 180, 270 }, r.Profile.Points.Select(p => Math.Round(p.Az, 9)));
        Assert.Equal(new[] { 0.9, 1.8, 0, 2.7 }, r.Profile.Points.Select(p => Math.Round(p.Alt, 9)));
        Assert.Contains(r.Warnings, w => w.Contains("no site coordinates"));
    }

    [Theory]
    [InlineData("azRad_altRad", "1.5707963267948966 0.017453292519943295", 90, 1)]
    [InlineData("azRad_zdRad", "3.141592653589793 1.5533430342749532", 180, 1)]
    [InlineData("azDeg_zdDeg", "270 88.5", 270, 1.5)]
    [InlineData("azGrad_altGrad", "300 2", 270, 1.8)]
    public void Every_documented_list_mode(string mode, string line, double az, double alt)
    {
        var pts = HorizonFiles.ParseList(line + "\n0 0\n", mode, 0);
        Assert.Equal(az, pts[0].Az, 9);
        Assert.Equal(alt, pts[0].Alt, 9);
    }

    [Fact]
    public void An_unknown_mode_a_missing_list_or_an_ini_alone_is_refused_with_the_reason()
    {
        Assert.Throws<InvalidDataException>(() => HorizonFiles.ParseList("0 1\n90 2", "azFoo", 0));
        var noList = Zip(("x/landscape.ini", "[landscape]\nname = Pics\ntype = spherical\nmaptex = p.png\n"));
        Assert.Contains("only in pictures", Assert.Throws<InvalidDataException>(() => HorizonFiles.Read("x.zip", noList)).Message);
        var missing = Zip(("x/landscape.ini", "[landscape]\ntype = polygonal\npolygonal_horizon_list = h.txt\n"));
        Assert.Contains("h.txt", Assert.Throws<InvalidDataException>(() => HorizonFiles.Read("x.zip", missing)).Message);
        var escape = Zip(("x/landscape.ini", "[landscape]\npolygonal_horizon_list = ../../etc/h.txt\n"));
        Assert.Throws<InvalidDataException>(() => HorizonFiles.Read("x.zip", escape));
        var ini = Encoding.UTF8.GetBytes(Fx("stellarium-geneve-style/landscape.ini"));
        Assert.Contains("horizon_test.txt", Assert.Throws<InvalidDataException>(() => HorizonFiles.Read("landscape.ini", ini)).Message);
        Assert.Throws<InvalidDataException>(() => HorizonFiles.Read("x.txt", Encoding.UTF8.GetBytes("hello\nworld")));
    }

    [Fact]
    public void A_bare_horizon_list_reads_as_degrees()
    {
        var r = HorizonFiles.Read("horizon_test.txt", Encoding.UTF8.GetBytes(Fx("stellarium-geneve-style/horizon_test.txt")), When);
        Assert.Equal(new[] { 0.0, 90, 180, 270 }, r.Profile.Points.Select(p => p.Az)); // no ini, so no rotation
        Assert.Null(r.Site);
        Assert.StartsWith("horizon list (azimuth, altitude in degrees), imported from horizon_test.txt", r.Profile.Source);
    }

    [Fact]
    public void PeakFinder_export_is_named_and_its_zero_height_flagged()
    {
        var bytes = Zip(("PeakFinder/landscape.ini", Fx("peakfinder-landscape.ini")), ("PeakFinder/horizon.txt", Fx("peakfinder-horizon.txt")));
        var r = HorizonFiles.Read("peakfinder.zip", bytes, When);
        Assert.Equal("PeakFinder (Stellarium landscape)", r.Format);
        Assert.StartsWith("PeakFinder horizon, Stellarium polygonal landscape \"PeakFinder test\"", r.Profile.Source);
        Assert.Equal(46.5, r.Site!.LatitudeDeg);
        Assert.Equal(8.0, r.Site.LongitudeDeg);
        Assert.Contains(r.Warnings, w => w.Contains("0 m"));
        Assert.Equal(4.5, r.Profile.AltitudeAt(120), 9);
    }

    [Fact]
    public void HeyWhatsThat_csv_uses_each_skyline_points_azimuth_and_says_so()
    {
        var r = HorizonFiles.Read("horizon.csv", Encoding.UTF8.GetBytes(Fx("heywhatsthat-horizon.csv")), When);
        Assert.Equal("HeyWhatsThat CSV", r.Format);
        Assert.Equal(7, r.Profile.Points.Count);
        Assert.Equal(0.1012, r.Profile.Points[0].Az, 9); // HorizonProfile keeps azimuths to 0.0001°
        Assert.Equal(-0.182731, r.Profile.Points[0].Alt, 9);
        Assert.Equal(1.25, r.Profile.AltitudeAt(90.06), 9);
        Assert.Equal("HeyWhatsThat horizon.csv (SRTM terrain model with curvature and refraction, 0.125° bins, skyline to 121 km, no trees or buildings), imported from horizon.csv 2026-12-17",
            r.Profile.Source);
    }

    [Theory]
    [InlineData("+48d38'3.3\"", 48.634250)]
    [InlineData("-1.75d", -1.75)]
    [InlineData("15.634", 15.634)]
    [InlineData("48°38'3.3\"N", 48.634250)]
    [InlineData("1d30'W", -1.5)]
    [InlineData("-0d30'", -0.5)]
    public void Stellarium_angles(string text, double deg) => Assert.Equal(deg, HorizonFiles.ParseAngle(text)!.Value, 6);

    [Fact]
    public void Stellarium_export_reads_back_and_follows_the_guide()
    {
        var p = new HorizonProfile(new (double, double)[] { (0, 1.5), (90, 0.25), (180, -0.5), (270, 2) }).WithSource("typed or pasted profile");
        var zip = HorizonFiles.ToStellariumZip(p, "Brú na Bóinne", 53.694722, -6.475278, 61, "Europe/Dublin", "Brú na Bóinne");
        using (var a = new ZipArchive(new MemoryStream(zip)))
            Assert.Equal(new[] { "bru-na-boinne/landscape.ini", "bru-na-boinne/horizon.txt" }, a.Entries.Select(e => e.FullName));
        var ini = HorizonFiles.ToStellariumIni(p, "Brú na Bóinne", 53.694722, -6.475278, 61, "Europe/Dublin");
        Assert.Contains("type = polygonal\n", ini);
        Assert.Contains("polygonal_horizon_list = horizon.txt\n", ini);
        Assert.Contains("polygonal_angle_rotatez = 0.00001\n", ini);
        Assert.Contains("latitude = +53.694722d\n", ini);
        Assert.Contains("longitude = -6.475278d\n", ini);
        Assert.Contains("timezone = Europe/Dublin\n", ini);

        var r = HorizonFiles.Read("export.zip", zip);
        Assert.Equal("AstroTool", r.Profile.Source!.Split(' ')[0]);
        Assert.Equal(53.694722, r.Site!.LatitudeDeg!.Value, 9);
        Assert.Equal(-6.475278, r.Site.LongitudeDeg!.Value, 9);
        Assert.Equal(61, r.Site.HeightM);
        // The 0.00001° turn Stellarium is told to apply is applied on reading too: within 1e-5° of the original.
        foreach (var (az, alt) in p.Points) Assert.Equal(alt, r.Profile.AltitudeAt(az + 0.00001), 6);
        // The same horizon gives the same bytes (fixed entry times).
        Assert.Equal(zip, HorizonFiles.ToStellariumZip(p, "Brú na Bóinne", 53.694722, -6.475278, 61, "Europe/Dublin", "Brú na Bóinne"));
    }

    [Fact]
    public void SkyscapeR_csv_is_az_alt_with_no_comments_and_reads_back()
    {
        var p = new HorizonProfile(new (double, double)[] { (0, 1.5), (90.125, 0.25), (180, -0.5) });
        var csv = HorizonFiles.ToSkyscapeRCsv(p);
        Assert.Equal("az,alt\n0,1.5\n90.125,0.25\n180,-0.5\n", csv);
        Assert.Equal(p.Points, HorizonProfile.Parse(csv).Points);
    }

    [Fact]
    public void Export_files_take_named_stems_and_bytes_but_nothing_outside_the_rules()
    {
        var dir = Path.Combine(Path.GetTempPath(), "astrotool-hzexport-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = ExportFiles.WriteBytes(dir, "horizon-bru-na-boinne", "zip", new byte[] { 1, 2, 3 });
            Assert.Equal("astrotool-export-horizon-bru-na-boinne.zip", Path.GetFileName(path));
            Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(path));
            Assert.Equal("astrotool-export-sites.csv", Path.GetFileName(ExportFiles.Write(dir, "sites", "csv", "a")));
            foreach (var bad in new[] { "", "../x", "Sites", "-x", "a/b", "a.b", new string('a', 81) })
                Assert.Throws<ArgumentException>(() => ExportFiles.Write(dir, bad, "csv", "x"));
            Assert.Equal(2, Directory.GetFiles(dir).Length);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Slugs_are_safe_file_names()
    {
        Assert.Equal("bru-na-boinne", HorizonFiles.Slug("Brú na Bóinne"));
        Assert.Equal("site", HorizonFiles.Slug("../..//"));
        Assert.Equal("a-b", HorizonFiles.Slug("  A / B  "));
    }
}
