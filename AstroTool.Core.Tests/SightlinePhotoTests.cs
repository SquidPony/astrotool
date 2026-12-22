using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Xunit;
using AstroTool.Core.Services;
using AstroTool.Core.Sky;
using AstroTool.Services;

namespace AstroTool.Core.Tests;

/// <summary>
/// Photos on sightlines (2026-12-18): what a picture says about itself (EXIF time, GPS, size; synthetic JPEGs built
/// here), the record and its names, back-compatible saving, the store's rules (closed sets, deletion keeps photos as
/// orphans, imports bring none), the bundle's layout and size limit, and the photo folder's safe file handling.
/// </summary>
[Collection(FieldLogStoreCollection.Name)]
public sealed class SightlinePhotoTests : IDisposable
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly GeoLocation Site = new(52.0, -1.5, 100);
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 14, 3, 12, TimeSpan.Zero);
    private readonly string _root = Path.Combine(Path.GetTempPath(), "astrotool-phototest-" + Guid.NewGuid().ToString("N"));

    public void Dispose() { try { if (Directory.Exists(_root)) Directory.Delete(_root, true); } catch (IOException) { } }

    private static Measurement M(double az, double ut = 9473.25, string note = "") =>
        Measurements.Reduce(new SkyTime(ut), Site, "Hut circle", az, 0.5, 1.0, 0.25, "manual", note);

    // ------------------------------------------------------------------ synthetic JPEGs

    /// <summary>A JPEG's headers (no picture data is needed to read them): SOI, an EXIF APP1 block in the byte order
    /// given, a baseline SOF0 with the size, EOI.</summary>
    private static byte[] Jpeg(int width, int height, bool littleEndian = true, string? taken = null, string? offset = null,
        (double Lat, char LatRef, double Lon, char LonRef)? gps = null, int? orientation = null)
    {
        var tiff = Tiff(littleEndian, taken, offset, gps, orientation);
        var ms = new MemoryStream();
        ms.Write(new byte[] { 0xFF, 0xD8 });
        if (tiff != null)
        {
            int len = 2 + 6 + tiff.Length;
            ms.Write(new byte[] { 0xFF, 0xE1, (byte)(len >> 8), (byte)len });
            ms.Write("Exif\0\0"u8);
            ms.Write(tiff);
        }
        ms.Write(new byte[] { 0xFF, 0xDB, 0x00, 0x04, 0x00, 0x00 }); // a (truncated) quantisation table, skipped
        ms.Write(new byte[] { 0xFF, 0xC0, 0x00, 0x11, 0x08, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, 0x03,
            0x01, 0x22, 0x00, 0x02, 0x11, 0x01, 0x03, 0x11, 0x01 });
        ms.Write(new byte[] { 0xFF, 0xDA, 0x00, 0x02 });
        ms.Write(new byte[] { 0x12, 0x34, 0xFF, 0xD9 });
        return ms.ToArray();
    }

    private static byte[]? Tiff(bool le, string? taken, string? offset, (double Lat, char LatRef, double Lon, char LonRef)? gps, int? orientation)
    {
        if (taken == null && gps == null && orientation == null) return null;
        // Layout: header (8), IFD0, Exif IFD, GPS IFD, then the data area. Offsets from the TIFF start.
        var ifd0 = new List<(ushort Tag, ushort Type, uint Count, byte[] Data)>();
        var exif = new List<(ushort Tag, ushort Type, uint Count, byte[] Data)>();
        var gpsE = new List<(ushort Tag, ushort Type, uint Count, byte[] Data)>();
        byte[] Ascii(string s) => Encoding.ASCII.GetBytes(s + "\0");
        byte[] U16(int v) => le ? new[] { (byte)v, (byte)(v >> 8), (byte)0, (byte)0 } : new[] { (byte)(v >> 8), (byte)v, (byte)0, (byte)0 };
        byte[] U32(uint v) => le ? BitConverter.GetBytes(v) : BitConverter.GetBytes(v).Reverse().ToArray();
        byte[] Dms(double deg)
        {
            int d = (int)deg; double mf = (deg - d) * 60; int m = (int)mf; uint s100 = (uint)Math.Round((mf - m) * 60 * 100);
            return new[] { U32((uint)d), U32(1), U32((uint)m), U32(1), U32(s100), U32(100) }.SelectMany(x => x).ToArray();
        }
        if (orientation is { } o) ifd0.Add((0x0112, 3, 1, U16(o)));
        if (taken != null)
        {
            ifd0.Add((0x0132, 2, (uint)(taken.Length + 1), Ascii("1999:01:01 00:00:00"))); // DateTime (modified): not used when DateTimeOriginal is there
            exif.Add((0x9003, 2, (uint)(taken.Length + 1), Ascii(taken)));
            if (offset != null) exif.Add((0x9011, 2, (uint)(offset.Length + 1), Ascii(offset)));
        }
        if (gps is { } g)
        {
            gpsE.Add((1, 2, 2, Ascii(g.LatRef.ToString())));
            gpsE.Add((2, 5, 3, Dms(g.Lat)));
            gpsE.Add((3, 2, 2, Ascii(g.LonRef.ToString())));
            gpsE.Add((4, 5, 3, Dms(g.Lon)));
        }
        int IfdSize(int n) => 2 + 12 * n + 4;
        int nIfd0 = ifd0.Count + (exif.Count > 0 ? 1 : 0) + (gpsE.Count > 0 ? 1 : 0);
        int at0 = 8, atExif = at0 + IfdSize(nIfd0), atGps = atExif + (exif.Count > 0 ? IfdSize(exif.Count) : 0);
        int data = atGps + (gpsE.Count > 0 ? IfdSize(gpsE.Count) : 0);
        if (exif.Count > 0) ifd0.Add((0x8769, 4, 1, U32((uint)atExif)));
        if (gpsE.Count > 0) ifd0.Add((0x8825, 4, 1, U32((uint)atGps)));
        ifd0.Sort((a, b) => a.Tag.CompareTo(b.Tag));

        var body = new MemoryStream();
        var tail = new MemoryStream();
        void Ifd(List<(ushort Tag, ushort Type, uint Count, byte[] Data)> es)
        {
            body.Write(U16(es.Count).AsSpan(0, 2));
            foreach (var e in es)
            {
                body.Write(U16(e.Tag).AsSpan(0, 2));
                body.Write(U16(e.Type).AsSpan(0, 2));
                body.Write(U32(e.Count));
                if (e.Data.Length <= 4) { var d = new byte[4]; e.Data.CopyTo(d, 0); body.Write(d); }
                else { body.Write(U32((uint)(data + tail.Length))); tail.Write(e.Data); }
            }
            body.Write(U32(0));
        }
        body.Write(le ? "II"u8 : "MM"u8);
        body.Write(U16(42).AsSpan(0, 2));
        body.Write(U32(8));
        Ifd(ifd0);
        if (exif.Count > 0) Ifd(exif);
        if (gpsE.Count > 0) Ifd(gpsE);
        Assert.Equal(data, body.Length);
        body.Write(tail.ToArray());
        return body.ToArray();
    }

    // ------------------------------------------------------------------ reading pictures

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Reads_size_time_offset_gps_and_orientation_from_a_jpeg(bool littleEndian)
    {
        var f = ImageFactsReader.Read(Jpeg(2048, 1536, littleEndian, "2026:12:18 15:03:12", "+01:00", (58.1975, 'N', 6.7453, 'W'), 6));
        Assert.Equal("jpg", f.Extension);
        Assert.Equal(2048, f.Width);
        Assert.Equal(1536, f.Height);
        Assert.Equal(new DateTime(2026, 12, 18, 15, 3, 12), f.TakenLocal);
        Assert.Equal(TimeSpan.FromHours(1), f.TakenOffset);
        Assert.Equal(Now, f.TakenUtc);
        Assert.Equal(58.1975, f.LatitudeDeg!.Value, 4);
        Assert.Equal(-6.7453, f.LongitudeDeg!.Value, 4);
        Assert.Equal(6, f.Orientation);
    }

    [Fact]
    public void A_jpeg_without_exif_has_only_its_size_and_a_local_time_has_no_utc()
    {
        var plain = ImageFactsReader.Read(Jpeg(640, 480));
        Assert.Equal(("jpg", 640, 480), (plain.Extension, plain.Width, plain.Height));
        Assert.Null(plain.TakenLocal);
        Assert.Null(plain.LatitudeDeg);

        var local = ImageFactsReader.Read(Jpeg(640, 480, taken: "2026:12:18 15:03:12"));
        Assert.Equal(new DateTime(2026, 12, 18, 15, 3, 12), local.TakenLocal);
        Assert.Null(local.TakenUtc); // no offset written: the UTC time is not guessed
    }

    [Fact]
    public void Southern_and_eastern_gps_are_signed()
    {
        var f = ImageFactsReader.Read(Jpeg(10, 10, gps: (33.8568, 'S', 151.2153, 'E')));
        Assert.Equal(-33.8568, f.LatitudeDeg!.Value, 4);
        Assert.Equal(151.2153, f.LongitudeDeg!.Value, 4);
    }

    [Fact]
    public void Damaged_or_foreign_bytes_give_nothing_but_never_throw()
    {
        var good = Jpeg(800, 600, taken: "2026:12:18 15:03:12", offset: "+01:00", gps: (51, 'N', 1, 'W'));
        for (int cut = 3; cut < good.Length; cut += 7)
        {
            var f = ImageFactsReader.Read(good[..cut]);
            Assert.Equal("jpg", f.Extension);
        }
        // An EXIF block whose offsets point far outside it.
        var bad = (byte[])good.Clone();
        int exif = IndexOf(bad, "Exif\0\0"u8.ToArray()) + 6;
        bad[exif + 4] = 0xFF; bad[exif + 5] = 0xFF;
        Assert.Equal(800, ImageFactsReader.Read(bad).Width);

        Assert.Null(ImageFactsReader.Read(Encoding.ASCII.GetBytes("<html>not a picture</html>")).Extension);
        Assert.Null(ImageFactsReader.Read(Array.Empty<byte>()).Extension);
        Assert.Null(ImageFactsReader.Sniff(new byte[] { 0, 0, 0, 0x18, (byte)'f', (byte)'t', (byte)'y', (byte)'p', (byte)'h', (byte)'e', (byte)'i', (byte)'c' }));
    }

    [Fact]
    public void Png_and_webp_are_recognised_with_their_size()
    {
        var png = new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R',
            0, 0, 0x03, 0x20, 0, 0, 0x02, 0x58, 8, 2, 0, 0, 0 };
        Assert.Equal(("png", 800, 600), (ImageFactsReader.Read(png).Extension, ImageFactsReader.Read(png).Width, ImageFactsReader.Read(png).Height));

        var webp = new byte[30];
        "RIFF"u8.CopyTo(webp); "WEBP"u8.CopyTo(webp.AsSpan(8)); "VP8X"u8.CopyTo(webp.AsSpan(12));
        webp[24] = 0x1F; webp[25] = 0x03; // 800 − 1
        webp[27] = 0x57; webp[28] = 0x02; // 600 − 1
        var w = ImageFactsReader.Read(webp);
        Assert.Equal(("webp", 800, 600), (w.Extension, w.Width, w.Height));
    }

    private static int IndexOf(byte[] hay, byte[] needle)
    {
        for (int i = 0; i + needle.Length <= hay.Length; i++)
            if (hay.AsSpan(i, needle.Length).SequenceEqual(needle)) return i;
        return -1;
    }

    // ------------------------------------------------------------------ names and records

    [Fact]
    public void Names_come_from_the_sightline_and_are_never_reused()
    {
        var m = M(123.456);
        string key = SightlinePhotos.Key(m);
        Assert.Matches("^sl-[0-9]{8}t[0-9]{6}-a123456$", key);
        Assert.Equal(key, SightlinePhotos.Key(m with { Note = "edited" }));

        string first = SightlinePhotos.NewFileName(m, "jpg", Array.Empty<string>());
        Assert.Equal(key + "-01.jpg", first);
        Assert.True(SightlinePhotos.IsOwnFileName(first));
        // A kept file of a deleted sightline at the same sighting still holds number 1, and one on the record holds 3.
        var withPhoto = SightlinePhotos.Attach(m, new SightlinePhoto { File = key + "-03.png", Label = "x" });
        Assert.Equal(key + "-04.jpg", SightlinePhotos.NewFileName(withPhoto, "jpg", new[] { first, "other.jpg", "sl-x-a000001-09.jpg" }));
        Assert.Throws<ArgumentException>(() => SightlinePhotos.NewFileName(m, "exe", Array.Empty<string>()));

        // Deep-time and far-future sightlines still get a valid name.
        Assert.True(SightlinePhotos.IsOwnFileName(SightlinePhotos.NewFileName(M(10, ut: -1_500_000), "jpg", Array.Empty<string>())));
        Assert.True(SightlinePhotos.IsOwnFileName(SightlinePhotos.NewFileName(M(359.9999, ut: 3_000_000), "webp", Array.Empty<string>())));
    }

    [Theory]
    [InlineData("../sl-20261218t140312-a123456-01.jpg")]
    [InlineData("sl-20261218t140312-a123456-01.jpg/..")]
    [InlineData("C:\\sl-20261218t140312-a123456-01.jpg")]
    [InlineData("sl-20261218t140312-a123456-01.jpg.exe")]
    [InlineData("sl-20261218t140312-a123456-01.JPG")]
    [InlineData("measurements.json")]
    [InlineData("")]
    [InlineData(null)]
    public void Only_own_names_are_accepted(string? name)
    {
        Assert.False(SightlinePhotos.IsOwnFileName(name));
        Assert.Null(SightlinePhotos.OwnPath(Path.GetTempPath(), name ?? ""));
    }

    [Fact]
    public void A_camera_photo_without_exif_records_the_clock_and_the_site_a_picked_one_says_not_recorded()
    {
        var m = M(90);
        var facts = ImageFactsReader.Read(Jpeg(2048, 1536));
        var cam = SightlinePhotos.Describe("sl-x-a000001-01.jpg", "  looking\nalong  the line ", facts, 1234, fromCamera: true, Now, m);
        Assert.Equal("looking along the line", cam.Label);
        Assert.Equal(Now, cam.TakenUtc);
        Assert.Equal(SightlinePhotos.TimeCapture, cam.TimeSource);
        Assert.Equal((m.LatitudeDeg, m.LongitudeDeg), (cam.LatitudeDeg!.Value, cam.LongitudeDeg!.Value));
        Assert.Equal(SightlinePhotos.PositionSite, cam.PositionSource);
        Assert.Equal((2048, 1536, 1234L), (cam.Width!.Value, cam.Height!.Value, cam.Bytes));

        var picked = SightlinePhotos.Describe("sl-x-a000001-02.jpg", "", facts, 99, fromCamera: false, Now, m);
        Assert.Equal("photo", picked.Label);
        Assert.Null(picked.TakenUtc);
        Assert.Equal(SightlinePhotos.TimeUnknown, picked.TimeSource);
        Assert.Null(picked.LatitudeDeg);
        Assert.Equal(SightlinePhotos.PositionUnknown, picked.PositionSource);

        var exif = SightlinePhotos.Describe("sl-x-a000001-03.jpg", "the feature",
            ImageFactsReader.Read(Jpeg(10, 10, taken: "2026:12:18 15:03:12", offset: "+01:00", gps: (58, 'N', 6, 'W'))), 1, fromCamera: true, Now.AddHours(2), m);
        Assert.Equal(Now, exif.TakenUtc);
        Assert.Equal(SightlinePhotos.TimeExif, exif.TimeSource);
        Assert.Equal((58.0, -6.0), (exif.LatitudeDeg!.Value, exif.LongitudeDeg!.Value));
        Assert.Equal(SightlinePhotos.PositionExif, exif.PositionSource);
    }

    // ------------------------------------------------------------------ saving

    private const string OldLog = """
        [{"ut":9473.25,"latitudeDeg":58.197,"longitudeDeg":-6.745,"heightM":40,"site":"Callanish",
          "azimuthDeg":180.5,"apparentAltitudeDeg":0.62,"azimuthErrDeg":0.5,"altitudeErrDeg":0.1,
          "declinationDeg":-31.25,"declinationMinDeg":-31.5,"declinationMaxDeg":-31,"source":"compass","note":"east stone"}]
        """;

    [Fact]
    public void Old_log_loads_with_no_photos_and_saves_without_a_photos_field()
    {
        var list = JsonSerializer.Deserialize<List<Measurement>>(OldLog, Web)!;
        Assert.Null(list[0].Photos);
        Assert.DoesNotContain("photos", JsonSerializer.Serialize(list, Web), StringComparison.OrdinalIgnoreCase);
        // Taking the last photo off leaves "not recorded", saved as before.
        var m = SightlinePhotos.Detach(SightlinePhotos.Attach(list[0], new SightlinePhoto { File = "sl-a-a000000-01.jpg" }), "sl-a-a000000-01.jpg");
        Assert.Null(m.Photos);
        Assert.DoesNotContain("photos", JsonSerializer.Serialize(m, Web), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Photo_records_round_trip()
    {
        var m = SightlinePhotos.Attach(M(45), SightlinePhotos.Describe("sl-a-a045000-01.jpg", "looking back",
            ImageFactsReader.Read(Jpeg(100, 50)), 5, true, Now, M(45)));
        var back = JsonSerializer.Deserialize<Measurement>(JsonSerializer.Serialize(m, Web), Web)!;
        var p = Assert.Single(back.Photos!);
        Assert.Equal(m.Photos![0], p);
        Assert.Equal("looking back", p.Label);
    }

    private static MeasurementStore Store(string? log = null)
    {
        Preferences.Default.Set<string?>("measurements.v1", log);
        Preferences.Default.Set<string?>("surveysets.v1", null);
        Preferences.Default.Set<string?>("photoorphans.v1", null);
        return new MeasurementStore { Clock = () => Now };
    }

    private static SightlinePhoto P(Measurement m, int n, string label = "looking along the line") =>
        new() { File = SightlinePhotos.Key(m) + "-" + n.ToString("00") + ".jpg", Label = label, AddedUtc = Now };

    [Fact]
    public void Store_adds_photos_to_the_sightline_even_after_it_was_edited_and_keeps_them_through_edits()
    {
        var log = Store();
        log.Add(M(100));
        var recorded = log.Items[0];
        // The note is edited while the camera is open: the photo still finds its sightline.
        Assert.True(log.Replace(recorded, recorded with { Note = "edited" }));
        var saved = log.AddPhoto(recorded, P(recorded, 1));
        Assert.NotNull(saved);
        Assert.Equal("edited", saved!.Note);
        Assert.Single(log.Items[0].Photos!);
        // An edit begun before the photo was added does not drop it.
        Assert.True(log.Replace(log.Items[0], recorded with { Note = "again" }));
        Assert.Single(log.Items[0].Photos!);

        // Saved and loaded again.
        var again = new MeasurementStore();
        Assert.Equal(P(recorded, 1).File, Assert.Single(again.Items[0].Photos!).File);

        Assert.Null(log.AddPhoto(M(200), P(M(200), 1))); // not in the log
    }

    [Fact]
    public void Removing_a_photo_is_refused_in_a_closed_survey_set_adding_is_not()
    {
        var log = Store();
        var set = log.CreateSet("Roundhouses", new SurveyRules { Area = "valley" });
        log.Add(M(100));
        log.CloseSet(set.Id);
        var m = log.Items[0];
        Assert.NotNull(log.AddPhoto(m, P(m, 1)));
        Assert.NotNull(log.RemovePhoto(log.Items[0], P(m, 1).File, out var saved));
        Assert.Null(saved);
        Assert.Single(log.Items[0].Photos!);

        var log2 = Store();
        log2.Add(M(100));
        log2.AddPhoto(log2.Items[0], P(M(100), 1));
        Assert.Null(log2.RemovePhoto(log2.Items[0], P(M(100), 1).File, out var s2));
        Assert.Null(s2!.Photos);
        Assert.NotNull(log2.RemovePhoto(log2.Items[0], P(M(100), 1).File, out _)); // already gone
    }

    [Fact]
    public void Deleting_a_sightline_keeps_its_photos_as_orphans_until_cleared()
    {
        var log = Store();
        log.Add(M(100));
        log.Add(M(200));
        log.AddPhoto(log.Items[0], P(M(100), 1));
        log.AddPhoto(log.Items[0], P(M(100), 2, "looking back"));
        Assert.True(log.Remove(log.Items[0]));
        Assert.Equal(2, log.Orphans.Count);
        Assert.Contains("az 100.00", log.Orphans[0].FromSightline);
        Assert.Equal(Now, log.Orphans[0].OrphanedUtc);

        // Survives a restart; Clear keeps photos too; forgetting takes them off the list.
        log.AddPhoto(log.Items[0], P(M(200), 1));
        Assert.Equal(1, log.Clear());
        var again = new MeasurementStore();
        Assert.Equal(3, again.Orphans.Count);
        Assert.Equal(2, again.ForgetOrphans(new[] { P(M(100), 1).File, P(M(200), 1).File, "not-there.jpg" }));
        Assert.Equal("looking back", Assert.Single(new MeasurementStore().Orphans).Photo.Label);
    }

    [Fact]
    public void Imports_bring_no_photo_records()
    {
        var log = Store();
        var foreign = SightlinePhotos.Attach(M(150), P(M(150), 1));
        log.Merge(new[] { foreign });
        Assert.Null(Assert.Single(log.Items).Photos);
    }

    // ------------------------------------------------------------------ exports

    [Fact]
    public void Bundle_csv_and_geojson_name_the_photos_after_every_older_column()
    {
        var a = SightlinePhotos.Attach(SightlinePhotos.Attach(M(100), P(M(100), 1)), P(M(100), 2, "the feature; west"));
        var b = M(200);
        var csv = Measurements.ToCsv(new[] { a, b }, SightlinePhotos.CsvColumns, SightlinePhotos.CsvCells).Split('\n');
        // The photo columns follow every older column; only the two points' numbers (review 2 #7) come after them.
        string points = "," + string.Join(",", SightlineMethods.CsvPointColumns), none = new string(',', SightlineMethods.CsvPointColumns.Length);
        Assert.EndsWith(",photo_files,photo_labels" + points, csv[0].TrimEnd('\r'));
        Assert.StartsWith(Measurements.ToCsv(Array.Empty<Measurement>()).TrimEnd('\r', '\n')[..^points.Length], csv[0]);
        Assert.EndsWith($",photos/{P(a, 1).File}; photos/{P(a, 2).File},\"looking along the line; the feature, west\"" + none, csv[1].TrimEnd('\r'));
        Assert.EndsWith(",," + none, csv[2].TrimEnd('\r'));

        var gj = SightlinePhotos.AddToGeoJson(FieldData.ToGeoJson(new FieldSite("Hut", 52, -1.5, 100, null), new[] { a, b }, 1000), new[] { a, b });
        using var doc = JsonDocument.Parse(gj);
        var feats = doc.RootElement.GetProperty("features").EnumerateArray().Where(f => f.GetProperty("properties").GetProperty("kind").GetString() == "sightline").ToList();
        var pa = feats[0].GetProperty("properties");
        Assert.Equal($"photos/{P(a, 1).File}; photos/{P(a, 2).File}", pa.GetProperty("photoFiles").GetString());
        Assert.Equal("the feature; west", pa.GetProperty("photos")[1].GetProperty("label").GetString());
        Assert.Equal("photos", pa.EnumerateObject().Last().Name);
        Assert.Equal("", feats[1].GetProperty("properties").GetProperty("photoFiles").GetString());
        // It still imports back, as sightlines without photo records.
        var imp = FieldData.Parse(gj);
        Assert.Equal(2, imp.Measurements.Count);

        // A survey set's CSV: its own columns, then the photo columns.
        var log = Store();
        var set = log.CreateSet("Set", new SurveyRules());
        log.Add(M(100));
        log.AddPhoto(log.Items[0], P(M(100), 1));
        var header = SurveySetExport.ToCsv(log.View(log.Sets[0]), photoColumns: true).Split('\n')[0].TrimEnd('\r');
        Assert.EndsWith(",survey_set,survey_rules,survey_rules_written_utc,survey_rules_versions,survey_set_closed_utc,joined_utc,included,exclusion_reason,excluded_utc,photo_files,photo_labels,"
                        + string.Join(",", SightlineMethods.CsvPointColumns), header);
        Assert.DoesNotContain("photo_files", SurveySetExport.ToCsv(log.View(log.Sets[0])));
    }

    [Fact]
    public void Bundle_holds_the_data_the_photos_a_readme_and_lists_missing_ones()
    {
        var a = SightlinePhotos.Attach(SightlinePhotos.Attach(M(100), P(M(100), 1)), P(M(100), 2));
        var photos = SightlinePhotos.All(new[] { a, a });
        Assert.Equal(2, photos.Count);
        var jpeg = Jpeg(64, 48, taken: "2026:12:18 15:03:12", offset: "+01:00");
        var data = new[] { new FieldBundle.DataFile("field-data.csv", "a,b\n1,2\n"), new FieldBundle.DataFile("field-data.geojson", "{}") };
        var ms = new MemoryStream();
        var r = FieldBundle.Write(ms, data, photos, f => f == P(a, 1).File ? new MemoryStream(jpeg) : null, "Field data", Now);
        Assert.Equal(1, r.Photos);
        Assert.Equal(new[] { P(a, 2).File }, r.Missing);

        ms.Position = 0;
        using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
        var names = zip.Entries.Select(e => e.FullName).ToList();
        Assert.Equal(new[] { "field-data.csv", "field-data.geojson", "photos/" + P(a, 1).File, "README.txt", "photos-missing.txt" }, names);
        using (var s = zip.GetEntry("photos/" + P(a, 1).File)!.Open())
        {
            var copy = new MemoryStream(); s.CopyTo(copy);
            Assert.Equal(jpeg, copy.ToArray());
        }
        using (var s = new StreamReader(zip.GetEntry("photos-missing.txt")!.Open())) Assert.Contains("photos/" + P(a, 2).File, s.ReadToEnd());
        using (var s = new StreamReader(zip.GetEntry("field-data.csv")!.Open())) Assert.Equal("a,b\n1,2\n", s.ReadToEnd());
    }

    [Fact]
    public void Bundle_names_that_are_not_own_names_are_never_opened()
    {
        var bad = new[] { new SightlinePhoto { File = "../../secrets.txt" } };
        var opened = new List<string>();
        var r = FieldBundle.Write(new MemoryStream(), Array.Empty<FieldBundle.DataFile>(), bad, f => { opened.Add(f); return new MemoryStream(); }, "t", Now);
        Assert.Empty(opened);
        Assert.Equal(new[] { "../../secrets.txt" }, r.Missing);
    }

    [Fact]
    public void Bundle_size_is_checked_against_the_limit()
    {
        var data = new[] { new FieldBundle.DataFile("x.csv", new string('a', 1000)) };
        long est = FieldBundle.Estimate(data, new long[] { 100L * 1024 * 1024, 90L * 1024 * 1024 }, 2);
        Assert.True(est > 190L * 1024 * 1024);
        Assert.Null(FieldBundle.Check(est));
        long over = FieldBundle.Estimate(data, new long[] { 150L * 1024 * 1024, 60L * 1024 * 1024 }, 2);
        Assert.Contains("200 MB limit", FieldBundle.Check(over));
        Assert.NotNull(FieldBundle.Check(2000, maxBytes: 1000));
    }

    [Fact]
    public void Streamed_export_leaves_the_old_file_when_writing_fails()
    {
        string dir = Path.Combine(_root, "cache");
        Directory.CreateDirectory(dir);
        string path = ExportFiles.WriteStream(dir, "field-data-bundle", "zip", s => s.Write(new byte[] { 1, 2, 3 }));
        Assert.Equal("astrotool-export-field-data-bundle.zip", Path.GetFileName(path));
        Assert.Throws<InvalidOperationException>(() => ExportFiles.WriteStream(dir, "field-data-bundle", "zip", s =>
        {
            s.Write(new byte[] { 9, 9 });
            throw new InvalidOperationException("disk full");
        }));
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(path));
        Assert.Equal(new[] { path }, Directory.GetFiles(dir));
    }

    // ------------------------------------------------------------------ the photo folder

    [Fact]
    public void Saving_never_overwrites_and_deleting_touches_only_own_files_inside_the_folder()
    {
        string folder = Path.Combine(_root, "data", SightlinePhotos.Folder);
        string outside = Path.Combine(_root, "data", "sl-20261218t140312-a123456-01.jpg");
        Directory.CreateDirectory(folder);
        File.WriteAllText(outside, "not in the photo folder");
        File.WriteAllText(Path.Combine(folder, "notes.txt"), "someone else's");

        string name = "sl-20261218t140312-a123456-01.jpg";
        string path = SightlinePhotos.SaveNew(folder, name, new byte[] { 1, 2 });
        Assert.Equal(Path.Combine(folder, name), path);
        Assert.Throws<IOException>(() => SightlinePhotos.SaveNew(folder, name, new byte[] { 3 }));
        Assert.Equal(new byte[] { 1, 2 }, File.ReadAllBytes(path));
        Assert.Throws<ArgumentException>(() => SightlinePhotos.SaveNew(folder, "../x.jpg", new byte[] { 3 }));

        Assert.False(SightlinePhotos.DeleteOwnCopy(folder, "notes.txt"));
        Assert.False(SightlinePhotos.DeleteOwnCopy(folder, "../" + name));
        Assert.False(SightlinePhotos.DeleteOwnCopy(folder, "sl-20261218t140312-a123456-02.jpg")); // not there
        Assert.True(SightlinePhotos.DeleteOwnCopy(folder, name));
        Assert.False(File.Exists(path));
        Assert.True(File.Exists(outside));
        Assert.True(File.Exists(Path.Combine(folder, "notes.txt")));
        Assert.Empty(Directory.GetFiles(folder, "*.tmp"));
    }
}

/// <summary>
/// Tests that use the shared in-memory Preferences stand-in (the app's MeasurementStore, SkySettings) run one at a time:
/// SurveySetTests, SightlinePhotoTests, DecanLayerSaveCompatTests, SavedSitesTests. A test that clears or sets
/// Preferences belongs here; a private lock only guards against its own class.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class FieldLogStoreCollection
{
    public const string Name = "FieldLogStore";
}
