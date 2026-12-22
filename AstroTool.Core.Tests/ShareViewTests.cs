using System.IO.Compression;
using System.Text;
using AstroTool.Core.Sky;
using Xunit;

namespace AstroTool.Core.Tests;

/// <summary>
/// "Share this view": the view link (built and read back, refused when wrong), the caption, and the PNG text chunks
/// (valid CRCs, read back by a separate chunk walk here and the picture's pixels unchanged).
/// </summary>
public class ShareViewTests
{
    // ---------- the view link ----------

    private static ViewLinkData Stonehenge => new()
    {
        Lat = 51.178882, Lon = -1.826215, HeightM = 102, Name = "Stonehenge & Avenue",
        Time = ViewLink.ParseTime("-2499-06-21T03:42:10Z", CalendarKind.Julian).Time,
        Az = 49.95, Alt = 0.6, Fov = 40, Layers = new[] { "archaeo", "ground", "refraction" }, Grid = "altaz",
        DeltaT = DeltaTModel.StephensonMorrisonHohenkerk,
    };

    [Fact]
    public void Link_round_trips_a_BCE_view_west_of_Greenwich()
    {
        var v = Stonehenge;
        string link = ViewLink.Build(v);
        Assert.StartsWith("astrotool://sky?v=1&", link);
        Assert.Contains("t=-2499-06-21T03%3A42%3A10Z", link);
        Assert.Contains("tcal=julian", link);
        Assert.Contains("lon=-1.826215", link);
        Assert.Contains("layers=archaeo,ground,refraction", link);
        Assert.DoesNotContain(" ", link);

        var r = ViewLink.Parse(link);
        Assert.True(r.Ok, r.Error);
        Assert.Empty(r.Notes);
        var b = r.View!;
        Assert.Equal(v.Lat!.Value, b.Lat!.Value, 6);
        Assert.Equal(v.Lon!.Value, b.Lon!.Value, 6);
        Assert.Equal(102, b.HeightM);
        Assert.Equal("Stonehenge & Avenue", b.Name);
        Assert.True(Math.Abs(v.Time!.Value.Ut - b.Time!.Value.Ut) * 86400 < 0.5);
        var d = AstroCalendar.FromUtDays(b.Time.Value.Ut);
        Assert.Equal((-2499, 6, 21, CalendarKind.Julian), (d.Year, d.Month, d.Day, d.Calendar));
        Assert.Equal(49.95, b.Az!.Value, 3);
        Assert.Equal(0.6, b.Alt!.Value, 3);
        Assert.Equal(40, b.Fov);
        Assert.Equal(v.Layers, b.Layers);
        Assert.Equal("altaz", b.Grid);
        Assert.Equal(DeltaTModel.StephensonMorrisonHohenkerk, b.DeltaT);
    }

    [Fact]
    public void Link_round_trips_a_modern_Gregorian_time_and_the_other_model()
    {
        var t = SkyTime.FromUtc(new DateTime(2026, 12, 18, 21, 4, 5, DateTimeKind.Utc));
        var link = ViewLink.Build(new ViewLinkData { Lat = -33.86, Lon = 151.21, Time = t, DeltaT = DeltaTModel.EspenakMeeus, Az = -10 });
        Assert.Contains("t=2026-12-18T21%3A04%3A05Z&tcal=gregorian", link);
        Assert.Contains("az=350", link); // azimuth written 0–360
        var b = ViewLink.Parse(link).View!;
        Assert.Equal(t.Ut, b.Time!.Value.Ut, 6);
        Assert.Equal(DeltaTModel.EspenakMeeus, b.DeltaT);
        Assert.Equal(350, b.Az);
    }

    [Fact]
    public void Link_is_found_inside_pasted_text_and_reads_a_Julian_Day()
    {
        var r = ViewLink.Parse("Figure 3. Sunrise … View link: astrotool://sky?lat=10&lon=20&t=JD1000000.5.\nmore text");
        Assert.True(r.Ok, r.Error);
        Assert.Equal(1000000.5, r.View!.Time!.Value.JulianDay, 6);
        Assert.Equal(10, r.View.Lat);
    }

    [Fact]
    public void Missing_fields_are_taken_from_the_view_on_screen()
    {
        var current = new ViewLinkData
        {
            Lat = 1, Lon = 2, HeightM = 3, Name = "Home", Time = new SkyTime(100), Az = 180, Alt = 35, Fov = 110,
            Layers = new[] { "ground" }, Grid = "none", DeltaT = DeltaTModel.EspenakMeeus,
        };
        var only = ViewLink.Parse("astrotool://sky?az=90&fov=20").View!;
        Assert.False(only.HasPlace);
        Assert.Null(only.Time);
        var full = only.WithDefaults(current);
        Assert.Equal((1.0, 2.0, 3.0, "Home"), (full.Lat!.Value, full.Lon!.Value, full.HeightM!.Value, full.Name));
        Assert.Equal(100, full.Time!.Value.Ut);
        Assert.Equal((90.0, 35.0, 20.0), (full.Az!.Value, full.Alt!.Value, full.Fov!.Value));
        Assert.Equal(current.Layers, full.Layers);
        Assert.Equal(DeltaTModel.EspenakMeeus, full.DeltaT);

        // A place without a height is at sea level, not at the height of the place on screen; and without a name.
        var place = ViewLink.Parse("astrotool://sky/?lat=5&lon=6").View!.WithDefaults(current);
        Assert.Equal((5.0, 6.0, 0.0, null), (place.Lat!.Value, place.Lon!.Value, place.HeightM!.Value, place.Name));
    }

    [Theory]
    [InlineData("https://example.com/sky?lat=1&lon=2", "No astrotool")]
    [InlineData("astrotool://tools?lat=1&lon=2", "Not a sky view")]
    [InlineData("astrotool://sky?lat=91&lon=0", "Latitude")]
    [InlineData("astrotool://sky?lat=10&lon=-180.5", "Longitude")]
    [InlineData("astrotool://sky?lat=10", "both lat and lon")]
    [InlineData("astrotool://sky?lon=10&h=5", "both lat and lon")]
    [InlineData("astrotool://sky?h=5", "needs lat and lon")]
    [InlineData("astrotool://sky?name=Home", "needs lat and lon")]
    [InlineData("astrotool://sky?lat=NaN&lon=0", "not a number")]
    [InlineData("astrotool://sky?lat=Infinity&lon=0", "not a number")]
    [InlineData("astrotool://sky?lat=0x10&lon=0", "not a number")]
    [InlineData("astrotool://sky?lat=1,5&lon=0", "not a number")]
    [InlineData("astrotool://sky?lat=1&lat=2&lon=0", "given twice")]
    [InlineData("astrotool://sky?alt=95", "Altitude")]
    [InlineData("astrotool://sky?fov=0", "Field width")]
    [InlineData("astrotool://sky?fov=500", "Field width")]
    [InlineData("astrotool://sky?lat=0&lon=0&h=20000", "Height")]
    [InlineData("astrotool://sky?t=yesterday", "not an ISO date")]
    [InlineData("astrotool://sky?t=2026-13-01T00:00:00Z", "does not exist")]
    [InlineData("astrotool://sky?t=2026-02-29T00:00:00Z", "does not exist")]
    [InlineData("astrotool://sky?t=2026-01-01T24:00:00Z", "does not exist")]
    [InlineData("astrotool://sky?t=-20000-01-01T00:00:00Z", "outside")]
    [InlineData("astrotool://sky?t=JD99999999", "outside")]
    [InlineData("astrotool://sky?t=2026-01-01&tcal=hebrew", "not julian or gregorian")]
    [InlineData("astrotool://sky?tcal=julian", "needs a time")]
    [InlineData("astrotool://sky?v=x", "version")]
    public void Wrong_links_are_refused_whole(string link, string why)
    {
        var r = ViewLink.Parse(link);
        Assert.False(r.Ok);
        Assert.Contains(why, r.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Julian_leap_day_is_accepted_where_the_Julian_calendar_has_one()
    {
        // 1500 is a leap year in the Julian calendar (not in the Gregorian).
        Assert.NotNull(ViewLink.ParseTime("1500-02-29T12:00:00Z", CalendarKind.Julian).Time);
        Assert.Null(ViewLink.ParseTime("1500-02-29T12:00:00Z", CalendarKind.Gregorian).Time);
    }

    [Fact]
    public void Unknown_parts_are_left_out_with_a_note()
    {
        var r = ViewLink.Parse("astrotool://sky?v=2&az=10&layers=Ground,unicorns,GROUND&grid=polar&dt=xyz&zoom=3");
        Assert.True(r.Ok, r.Error);
        Assert.Equal(new[] { "ground" }, r.View!.Layers);
        Assert.Null(r.View.Grid);
        Assert.Null(r.View.DeltaT);
        Assert.Equal(5, r.Notes.Count); // newer version, unicorns, polar, xyz, zoom
    }

    [Fact]
    public void Place_names_lose_control_characters_and_are_cut_to_length()
    {
        Assert.Equal("Göbekli Tepe", ViewLink.CleanName("  Göbekli\u0000\u202E   Tepe\n"));
        Assert.Equal(ViewLink.MaxNameLength, ViewLink.CleanName(new string('a', 300)).Length);
        var r = ViewLink.Parse("astrotool://sky?lat=1&lon=2&name=%E1%BC%88%CE%B8%E1%BF%86%CE%BD%CE%B1%CE%B9");
        Assert.Equal("Ἀθῆναι", r.View!.Name);
    }

    // ---------- the caption ----------

    private static ViewCaptionInput Caption(SkyTime t, CalendarKind cal = CalendarKind.Auto) => new()
    {
        PlaceName = "Stonehenge", Lat = 51.178882, Lon = -1.826215, HeightM = 102, Time = t,
        Clock = new ObserverClock(null, -1.826215, cal), Az = 49.95, Alt = 0.6, Fov = 40,
        DeltaT = DeltaTModel.StephensonMorrisonHohenkerk, Refraction = true, HorizonSource = "measured with theodolite",
        HasHorizon = true, AppVersion = "1.26.0", Link = "astrotool://sky?v=1&lat=51.178882",
    };

    [Fact]
    public void Caption_names_place_both_year_forms_UT_direction_deltaT_refraction_horizon_and_version()
    {
        var t = ViewLink.ParseTime("-2499-06-21T04:00:00Z", CalendarKind.Julian).Time!.Value;
        var lines = ViewCaption.Lines(Caption(t));
        string all = string.Join("\n", lines);
        Assert.StartsWith("Stonehenge · 51.17888° N, 1.8262", lines[0]);
        Assert.EndsWith("° W · 102 m", lines[0]);
        Assert.Contains("2500 BCE (astronomical year −2499), Julian calendar", all);
        Assert.Contains("LMT = 04:00:00 UT", all); // local mean time 7.3 min before UT at 1.8° W
        Assert.Contains("03:52:4", all);
        Assert.Contains("Julian before 15 Oct 1582", all);
        Assert.Contains("az 50.0°, alt 0.6°, field 40° wide", all);
        Assert.Matches(@"ΔT [\d,]+ s ± [\d,]+ s \(SMH 2016/2020\)", all);
        Assert.Contains("Saemundsson", all);
        Assert.Contains("horizon: measured with theodolite", all);
        Assert.Contains("AstroTool 1.26.0", all);

        string text = ViewCaption.Text(Caption(t));
        Assert.EndsWith("View link: astrotool://sky?v=1&lat=51.178882\n", text);

        var modern = ViewCaption.Lines(Caption(SkyTime.FromUtc(new DateTime(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc))) with { });
        Assert.Contains("18 Dec 2026, Gregorian calendar", modern[1]);
        Assert.DoesNotContain("astronomical year", modern[1]);
    }

    [Fact]
    public void Caption_says_when_there_is_no_refraction_or_skyline()
    {
        var c = Caption(new SkyTime(0)) with { Refraction = false, HasHorizon = false };
        string all = string.Join("\n", ViewCaption.Lines(c));
        Assert.Contains("Refraction: none (geometric altitudes)", all);
        Assert.Contains("horizon: level (no skyline)", all);
        Assert.Contains("source not stated", string.Join("\n", ViewCaption.Lines(c with { HasHorizon = true, HorizonSource = null })));
    }

    [Fact]
    public void Caption_pairs_are_valid_PNG_keywords_with_plain_values()
    {
        var t = ViewLink.ParseTime("-2499-06-21T04:00:00Z", CalendarKind.Julian).Time!.Value;
        var pairs = ViewCaption.Pairs(Caption(t));
        Assert.All(pairs, p => Assert.True(PngText.IsValidKey(p.Key), p.Key));
        var d = pairs.ToDictionary(p => p.Key, p => p.Value);
        Assert.Equal("-2499-06-21T04:00:00Z", d["AstroTool.ut"]);
        Assert.Equal("julian", d["AstroTool.ut_calendar"]);
        Assert.Equal("-1.826215", d["AstroTool.lon_deg"]);
        Assert.Equal(t.JulianDay, double.Parse(d["AstroTool.jd_ut"], System.Globalization.CultureInfo.InvariantCulture), 5);
        Assert.Equal("astrotool://sky?v=1&lat=51.178882", d["AstroTool.link"]);
        Assert.True(double.Parse(d["AstroTool.delta_t_s"], System.Globalization.CultureInfo.InvariantCulture) > 50000);
    }

    // ---------- PNG text chunks ----------

    [Fact]
    public void Crc32_matches_the_standard_check_values()
    {
        Assert.Equal(0xCBF43926u, Crc32.Of(Encoding.ASCII.GetBytes("123456789")));
        Assert.Equal(0xAE426082u, Crc32.Of(Encoding.ASCII.GetBytes("IEND"))); // the CRC every PNG ends with
    }

    /// <summary>A real 3×2 RGB PNG built here (zlib-compressed scanlines), so the test does not lean on the code under test.</summary>
    private static (byte[] Png, byte[] Raw) TinyPng()
    {
        var raw = new byte[] { 0, 255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 10, 20, 30, 40, 50, 60, 70, 80, 90 };
        var z = new MemoryStream();
        using (var zs = new ZLibStream(z, CompressionLevel.Optimal, leaveOpen: true)) zs.Write(raw);
        var ms = new MemoryStream();
        ms.Write(PngText.Signature);
        void Chunk(string type, byte[] data)
        {
            var len = new byte[] { (byte)(data.Length >> 24), (byte)(data.Length >> 16), (byte)(data.Length >> 8), (byte)data.Length };
            ms.Write(len);
            var td = Encoding.ASCII.GetBytes(type).Concat(data).ToArray();
            ms.Write(td);
            uint c = Crc32.Of(td);
            ms.Write(new[] { (byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c });
        }
        Chunk("IHDR", new byte[] { 0, 0, 0, 3, 0, 0, 0, 2, 8, 2, 0, 0, 0 });
        Chunk("IDAT", z.ToArray());
        Chunk("IEND", Array.Empty<byte>());
        return (ms.ToArray(), raw);
    }

    /// <summary>An independent chunk walk: (type, data), asserting each CRC on the way.</summary>
    private static List<(string Type, byte[] Data)> Walk(byte[] png)
    {
        Assert.Equal(PngText.Signature, png[..8]);
        var list = new List<(string, byte[])>();
        int at = 8;
        while (at < png.Length)
        {
            int len = png[at] << 24 | png[at + 1] << 16 | png[at + 2] << 8 | png[at + 3];
            var typeAndData = png[(at + 4)..(at + 8 + len)];
            uint stored = (uint)(png[at + 8 + len] << 24 | png[at + 9 + len] << 16 | png[at + 10 + len] << 8 | png[at + 11 + len]);
            Assert.Equal(Crc32.Of(typeAndData), stored);
            list.Add((Encoding.ASCII.GetString(typeAndData, 0, 4), typeAndData[4..]));
            at += 12 + len;
        }
        Assert.Equal(png.Length, at);
        return list;
    }

    [Fact]
    public void Text_chunks_go_after_the_header_with_valid_CRCs_and_the_picture_unchanged()
    {
        var (png, raw) = TinyPng();
        var pairs = new List<KeyValuePair<string, string>>
        {
            new("Title", "Sky from Stonehenge"),
            new("AstroTool.lat_deg", "51.178882"),
            new("Comment", "alt 0.6°, field ±40"), // Latin-1: tEXt
            new("AstroTool.delta_t", "ΔT 61,000 s − 2500 BCE, Ἀθῆναι"), // not Latin-1: iTXt, UTF-8
        };
        var outPng = PngText.Add(png, pairs);

        var chunks = Walk(outPng);
        Assert.Equal(new[] { "IHDR", "tEXt", "tEXt", "tEXt", "iTXt", "IDAT", "IEND" }, chunks.Select(c => c.Type));
        Assert.Equal("Title\0Sky from Stonehenge", Encoding.Latin1.GetString(chunks[1].Data));
        Assert.Equal("Comment\0alt 0.6°, field ±40", Encoding.Latin1.GetString(chunks[3].Data));
        var it = chunks[4].Data;
        Assert.Equal("AstroTool.delta_t\0\0\0\0\0", Encoding.Latin1.GetString(it, 0, 22));
        Assert.Equal("ΔT 61,000 s − 2500 BCE, Ἀθῆναι", Encoding.UTF8.GetString(it, 22, it.Length - 22));

        // The image data decodes to the same pixels.
        using var zs = new ZLibStream(new MemoryStream(chunks.Single(c => c.Type == "IDAT").Data), CompressionMode.Decompress);
        var back = new MemoryStream();
        zs.CopyTo(back);
        Assert.Equal(raw, back.ToArray());

        // And the app's own reader gives the pairs back in order.
        Assert.Equal(pairs, PngText.Read(outPng));
        Assert.All(PngText.Chunks(outPng), c => Assert.True(c.CrcOk));
    }

    [Fact]
    public void Reader_skips_a_chunk_whose_CRC_fails()
    {
        var (png, _) = TinyPng();
        var outPng = PngText.Add(png, new[] { new KeyValuePair<string, string>("Title", "x"), new("Author", "y") });
        outPng[33 + 8] ^= 0x01; // a byte of the first tEXt's keyword
        var read = PngText.Read(outPng);
        Assert.Equal(new[] { new KeyValuePair<string, string>("Author", "y") }, read);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" Title")]
    [InlineData("Title ")]
    [InlineData("Two  spaces")]
    [InlineData("Δelta")]
    [InlineData("tab\there")]
    public void Bad_keywords_are_refused(string key)
    {
        var (png, _) = TinyPng();
        Assert.False(PngText.IsValidKey(key));
        Assert.Throws<ArgumentException>(() => PngText.Add(png, new[] { new KeyValuePair<string, string>(key, "v") }));
        Assert.False(PngText.IsValidKey(new string('k', 80)));
    }

    [Fact]
    public void Not_a_PNG_is_refused()
    {
        Assert.Throws<InvalidDataException>(() => PngText.Add(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0, 0, 0 }, Array.Empty<KeyValuePair<string, string>>()));
        Assert.Throws<InvalidDataException>(() => PngText.Add(PngText.Signature, Array.Empty<KeyValuePair<string, string>>()));
    }
}
