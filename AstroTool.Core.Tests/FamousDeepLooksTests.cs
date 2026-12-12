using System.Globalization;
using AstroTool.Core.Services;
using AstroTool.Core.Sky;
using Xunit;

namespace AstroTool.Core.Tests;

/// <summary>
/// The "Famous deep looks" list (<see cref="FamousDeepLooks"/>): data sanity, positions against the values cited in
/// docs/research/famous-deep-looks.md (SIMBAD, the survey papers), the publishers' frames checked against what their
/// captions say is where, search and the details sheet.
/// </summary>
public class FamousDeepLooksTests
{
    private static readonly IReadOnlyList<DeepLook> All = FamousDeepLooks.All;

    // ---------- data sanity ----------

    [Fact]
    public void Twenty_entries_with_unique_ids_and_names()
    {
        Assert.InRange(All.Count, 18, 30);
        Assert.Equal(All.Count, All.Select(l => l.Id).Distinct().Count());
        Assert.Equal(All.Count, All.Select(l => l.Name).Distinct().Count());
        Assert.All(All, l => Assert.Matches("^look:[a-z0-9-]+$", l.Id));
        Assert.All(All, l => Assert.True(FamousDeepLooks.IsId(l.Id)));
        Assert.All(All, l => Assert.Same(l, FamousDeepLooks.Find(l.Id)));
        Assert.Null(FamousDeepLooks.Find("look:nothing"));
        Assert.Null(FamousDeepLooks.Find("M31"));
    }

    [Fact]
    public void Positions_and_sizes_are_in_range()
    {
        foreach (var l in All)
        {
            Assert.InRange(l.RaDeg, 0, 360 - 1e-9);
            Assert.InRange(l.DecDeg, -90, 90);
            Assert.True(l.WidthArcmin > 0 && l.HeightArcmin > 0, l.Id);
            Assert.True(l.WidthArcmin < 120 && l.HeightArcmin < 120, l.Id);
            Assert.InRange(l.PaDeg, 0, 360 - 1e-9);
            if (l.Shape == LookShape.Circle) { Assert.Equal(l.WidthArcmin, l.HeightArcmin); Assert.Equal(0, l.PaDeg); }
            Assert.InRange(l.Year, 1990, 2026);
        }
    }

    [Fact]
    public void Every_text_field_is_filled()
    {
        foreach (var l in All)
        {
            foreach (var s in new[] { l.Name, l.Telescope, l.Instrument, l.SizeNote, l.Facts, l.FactsSource, l.PositionSource,
                         l.Credit, l.Licence, l.LicenceUrl, l.PageUrl, l.Publisher.Name, l.Publisher.TermsUrl })
                Assert.False(string.IsNullOrWhiteSpace(s), l.Id);
            Assert.NotEmpty(l.Aliases);
            Assert.DoesNotContain("More Information", l.Credit); // a link on the publishers' pages, not part of the credit
            Assert.DoesNotContain("  ", l.Credit);
            Assert.True(l.Facts.Length < 400, l.Id + ": facts should be one or two sentences");
        }
    }

    [Fact]
    public void Every_picture_is_https_on_its_publishers_allowlisted_host_and_cc_by()
    {
        var src = new DeepLookImageSource(new HttpClient(), Path.Combine(Path.GetTempPath(), "astrotool-looks-unused"));
        foreach (var l in All)
        {
            var u = new Uri(l.ImageUrl);
            Assert.Equal("https", u.Scheme);
            Assert.Contains(u.Host, FamousDeepLooks.ImageHosts);
            Assert.Equal(l.Publisher.Host, u.Host);
            Assert.True(src.IsAllowed(l.ImageUrl), l.Id);
            Assert.Equal("jpg", src.KindOf(l.ImageUrl));
            Assert.StartsWith("https://", l.PageUrl);
            Assert.StartsWith("https://", l.Publisher.TermsUrl);
            Assert.Equal(FamousDeepLooks.CcBy4, l.Licence);
            Assert.Equal("https://creativecommons.org/licenses/by/4.0/", l.LicenceUrl);
            // A picture that would be refused for its size is no use: the list's pictures fit with room to spare.
            Assert.InRange(l.ImageBytes, 20_000, DeepLookImageSource.MaxResponseBytes * 0.8);
        }
        Assert.Equal(3, FamousDeepLooks.ImageHosts.Count);
        Assert.Equal(["cdn.esahubble.org", "cdn.esawebb.org", "cdn.eso.org"], FamousDeepLooks.ImageHosts.Order());
    }

    [Fact]
    public void Credits_are_exactly_the_publishers_lines()
    {
        // Spot checks against the image pages (2026-12-12): the full credit, wording unaltered.
        Assert.Equal("NASA, ESA, and S. Beckwith (STScI) and the HUDF Team", Look("hudf").Credit);
        Assert.Equal("R. Williams (STScI), the Hubble Deep Field Team and NASA/ESA", Look("hdf").Credit);
        Assert.Equal("NASA, ESA, CSA, and STScI", Look("smacs0723").Credit);
        Assert.Equal("EHT Collaboration", Look("m87-eht").Credit);
        Assert.Equal("NASA, ESA, CSA, STScI; J. DePasquale, A. Koekemoer, A. Pagan (STScI).", Look("pillars-webb").Credit);
        Assert.StartsWith("NASA, ESA, the Hubble Heritage Team (STScI/AURA), A. Nota (ESA/STScI), and the Westerlund 2 Science Team. The original observations",
            Look("westerlund2").Credit);
        Assert.EndsWith("and Keith Noll (NASA/GSFC).", Look("westerlund2").Credit);
    }

    [Fact]
    public void Sky_list_matches_the_entries()
    {
        var sky = FamousDeepLooks.ForSky();
        Assert.Equal(All.Count, sky.Count);
        for (int i = 0; i < All.Count; i++)
        {
            Assert.Equal(All[i].Id, sky[i][0]);
            Assert.Equal(All[i].RaDeg, (double)sky[i][2], 6);
            Assert.Equal(All[i].DecDeg, (double)sky[i][3], 6);
            Assert.Equal(All[i].Shape == LookShape.Circle, (bool)sky[i][7]);
        }
    }

    [Theory]
    [InlineData("12 36 49.5", 12.613750)]
    [InlineData("00 14 18.28", 0.238411)]
    public void Parses_hours(string s, double h) => Assert.Equal(h, FamousDeepLooks.ParseHms(s), 6);

    [Theory]
    [InlineData("+62 12 58", 62.216111)]
    [InlineData("-27 47 29.01", -27.791392)]
    [InlineData("-01 34 36.59", -1.576831)]
    [InlineData("-00 30 00", -0.5)]
    public void Parses_degrees(string s, double d) => Assert.Equal(d, FamousDeepLooks.ParseDms(s), 6);

    [Theory]
    [InlineData(3_153_825, "~3.2 MB")]
    [InlineData(1_000_000, "~1.0 MB")]
    [InlineData(313_355, "~310 KB")]
    [InlineData(41_000, "~40 KB")]
    public void Download_size_text(long bytes, string text) => Assert.Equal(text, FamousDeepLooks.SizeText(bytes));

    // ---------- positions against the cited values ----------

    private static DeepLook Look(string key) => FamousDeepLooks.Find("look:" + key) ?? throw new KeyNotFoundException(key);

    private static double Ra(string hms) => FamousDeepLooks.ParseHms(hms) * 15;
    private static double Dec(string dms) => FamousDeepLooks.ParseDms(dms);

    /// <summary>Gnomonic offsets (east, north) in arcmin of a point from the picture's centre.</summary>
    private static (double E, double N) Offset(DeepLook l, double ra, double dec)
    {
        const double d = Math.PI / 180;
        double a0 = l.RaDeg * d, d0 = l.DecDeg * d, a = ra * d, dd = dec * d;
        double cosc = Math.Sin(d0) * Math.Sin(dd) + Math.Cos(d0) * Math.Cos(dd) * Math.Cos(a - a0);
        double xi = Math.Cos(dd) * Math.Sin(a - a0) / cosc;
        double eta = (Math.Cos(d0) * Math.Sin(dd) - Math.Sin(d0) * Math.Cos(dd) * Math.Cos(a - a0)) / cosc;
        return (xi / d * 60, eta / d * 60);
    }

    /// <summary>
    /// Where a point falls in the picture, arcmin: x to the right, y up (the picture's top at PA east of north, so
    /// "up" = east·sin PA + north·cos PA and "right" = −east·cos PA + north·sin PA for an unmirrored sky picture).
    /// </summary>
    private static (double X, double Y) InPicture(DeepLook l, double ra, double dec)
    {
        var (e, n) = Offset(l, ra, dec);
        double pa = l.PaDeg * Math.PI / 180;
        return (-e * Math.Cos(pa) + n * Math.Sin(pa), e * Math.Sin(pa) + n * Math.Cos(pa));
    }

    private static bool Inside(DeepLook l, double ra, double dec)
    {
        var (x, y) = InPicture(l, ra, dec);
        return Math.Abs(x) <= l.WidthArcmin / 2 && Math.Abs(y) <= l.HeightArcmin / 2;
    }

    private static double SepArcmin(DeepLook l, double ra, double dec)
    {
        var (e, n) = Offset(l, ra, dec);
        return Math.Sqrt(e * e + n * n);
    }

    // id, reference RA, Dec (J2000/ICRS), tolerance in arcmin, what the reference is (docs/research/famous-deep-looks.md)
    [Theory]
    [InlineData("hdf", "12 36 49.4", "+62 12 58", 0.1, "Williams et al. 1996, AJ 112, 1335")]
    [InlineData("hdf", "12 36 49.5", "+62 12 58", 0.01, "SIMBAD NAME Hubble Deep Field")]
    [InlineData("hudf", "03 32 39.0", "-27 47 29.1", 0.1, "Beckwith et al. 2006 / SIMBAD NAME HUDF")]
    [InlineData("xdf", "03 32 39.0", "-27 47 29.1", 0.2, "inside the HUDF (Illingworth et al. 2013)")]
    [InlineData("hdf-s", "22 32 56.22", "-60 33 02.7", 0.6, "HDF-S WFPC2 field centre, Williams et al. 2000 / SIMBAD NAME HDF-S")]
    [InlineData("hlf", "03 32 28.0", "-27 48 30", 1.5, "SIMBAD NAME GOODS Southern Field")]
    [InlineData("smacs0723", "07 23 13.3", "-73 27 25", 0.7, "SIMBAD SMACS J0723.3-7327")]
    [InlineData("uncover", "00 14 20.03", "-30 23 17.8", 0.8, "SIMBAD ACO 2744")]
    [InlineData("abell2218", "16 35 54.0", "+66 13 00", 0.5, "SIMBAD ACO 2218")]
    [InlineData("abell370", "02 39 50.5", "-01 35 08", 0.9, "SIMBAD ACO 370")]
    [InlineData("cosmic-cliffs", "10 37 21.8", "-58 36 54", 4.5, "SIMBAD NGC 3324 (the cliffs are the cavity's edge)")]
    [InlineData("stephans-quintet", "22 35 57.5", "+33 57 36", 0.5, "SIMBAD HCG 92")]
    [InlineData("southern-ring", "10 07 01.766", "-40 26 11.13", 0.1, "SIMBAD NGC 3132")]
    [InlineData("westerlund2", "10 23 58.013", "-57 45 48.94", 1.3, "SIMBAD WR 20a, in the cluster's core")]
    [InlineData("mystic-mountain", "10 44 01.7", "-59 30 32", 0.2, "SIMBAD HH 902 (caption: near the centre)")]
    [InlineData("m87-eht", "12 30 49.42", "+12 23 28.04", 0.01, "ESO eso1907a image metadata / SIMBAD M 87")]
    [InlineData("sgra-eht", "17 45 40.04", "-29 00 28.24", 0.01, "ESO eso2208-eht-mwa image metadata / SIMBAD Sgr A*")]
    public void Centre_agrees_with_the_cited_position(string key, string ra, string dec, double tolArcmin, string source)
    {
        double sep = SepArcmin(Look(key), Ra(ra), Dec(dec));
        Assert.True(sep <= tolArcmin, $"{key}: {sep:F2}′ from {source}");
    }

    [Theory]
    [InlineData("jades", "03 32 19.905", "-27 51 20.28", "JADES-GS-z14-0 (SIMBAD), named in the caption")]
    [InlineData("hlf", "03 32 39.0", "-27 47 29.1", "the HUDF lies in the Legacy Field")]
    [InlineData("hlf", "03 32 21.57", "-27 51 52.42", "JADES's field centre lies in GOODS-South")]
    [InlineData("uncover", "00 14 20.03", "-30 23 17.8", "Abell 2744 (SIMBAD)")]
    [InlineData("smacs0723", "07 23 13.3", "-73 27 25", "SMACS J0723.3-7327 (SIMBAD)")]
    [InlineData("pillars-webb", "18 18 50.63", "-13 49 51.76", "Hubble's 1995 picture lies in Webb's")]
    [InlineData("westerlund2", "10 23 58.013", "-57 45 48.94", "WR 20a (SIMBAD)")]
    [InlineData("stephans-quintet", "22 35 51.868", "+33 56 41.76", "NGC 7317 (SIMBAD)")]
    [InlineData("stephans-quintet", "22 36 03.602", "+33 58 33.18", "NGC 7319 (SIMBAD)")]
    [InlineData("stephans-quintet", "22 36 03.406", "+33 56 53.62", "NGC 7320 (SIMBAD)")]
    [InlineData("phat", "00 42 44.330", "+41 16 07.50", "M31's nucleus (SIMBAD): the panorama runs from the bulge out along the disc")]
    public void Object_lies_inside_the_picture(string key, string ra, string dec, string what) =>
        Assert.True(Inside(Look(key), Ra(ra), Dec(dec)), $"{key}: {what} at {InPicture(Look(key), Ra(ra), Dec(dec))}");

    [Fact]
    public void Stephans_quintet_frame_has_NGC_7320_leftmost_and_NGC_7319_topmost_as_the_caption_says()
    {
        // ESA/Webb weic2208: "the topmost galaxy in the group – NGC 7319" and "NGC 7320, the leftmost". This fixes the
        // sign convention of the publishers' "North is X° right of vertical" (top of the picture at PA +X).
        var l = Look("stephans-quintet");
        var g = new Dictionary<string, (double X, double Y)>
        {
            ["7317"] = InPicture(l, Ra("22 35 51.868"), Dec("+33 56 41.76")),
            ["7318A"] = InPicture(l, Ra("22 35 56.704"), Dec("+33 57 55.77")),
            ["7318B"] = InPicture(l, Ra("22 35 58.390"), Dec("+33 57 57.83")),
            ["7319"] = InPicture(l, Ra("22 36 03.602"), Dec("+33 58 33.18")),
            ["7320"] = InPicture(l, Ra("22 36 03.406"), Dec("+33 56 53.62")),
        };
        Assert.Equal("7320", g.MinBy(p => p.Value.X).Key);
        Assert.Equal("7319", g.MaxBy(p => p.Value.Y).Key);
    }

    [Fact]
    public void Mystic_mountain_has_HH_901_at_the_top_and_HH_902_near_the_centre()
    {
        // ESA/Hubble heic1007: jets "from the pedestal at the top of the image" and "at another peak near the centre …
        // known as HH 901 and HH 902, respectively".
        var l = Look("mystic-mountain");
        var hh901 = InPicture(l, Ra("10 44 03.5"), Dec("-59 31 02"));
        var hh902 = InPicture(l, Ra("10 44 01.7"), Dec("-59 30 32"));
        Assert.True(hh901.Y > l.HeightArcmin / 4, $"HH 901 at {hh901}");
        Assert.True(Math.Abs(hh902.X) < l.WidthArcmin / 6 && Math.Abs(hh902.Y) < l.HeightArcmin / 6, $"HH 902 at {hh902}");
    }

    [Fact]
    public void Black_hole_rings_are_their_published_sizes()
    {
        Assert.Equal(42, Look("m87-eht").WidthArcmin * 60e6, 6);   // µas, EHT 2019 Paper I
        Assert.Equal(51.8, Look("sgra-eht").WidthArcmin * 60e6, 6); // µas, EHT 2022 Paper I
        Assert.Equal("42 µas across", Look("m87-eht").FieldText);
    }

    [Fact]
    public void Survey_comparison_frames_the_same_patch()
    {
        var hdf = Look("hdf").SurveyComparison();
        Assert.Equal(SurveyImageSource.Dss2Color, hdf.HipsId);
        Assert.Equal(Look("hdf").RaDeg, hdf.RaDeg, 9);
        Assert.Equal(SurveyImageSource.MinFovDeg, hdf.FovDeg, 9);             // 2.7′ × 1.6 → the 10′ minimum
        Assert.Equal(SurveyImageSource.MinFovDeg, Look("m87-eht").SurveyComparison().FovDeg, 9);
        var phat = Look("phat");
        Assert.Equal(phat.SpanArcmin * 1.6 / 60, phat.SurveyComparison().FovDeg, 9); // ~1.6°
        var hlf = Look("hlf");
        Assert.True(hlf.SurveyComparison().FovArcmin > Math.Max(hlf.WidthArcmin, hlf.HeightArcmin));
    }

    // ---------- search and the details sheet ----------

    [Theory]
    [InlineData("Hubble Deep Field", "look:hdf")]
    [InlineData("HDF", "look:hdf")]
    [InlineData("HUDF", "look:hudf")]
    [InlineData("Ultra Deep", "look:hudf")]
    [InlineData("XDF", "look:xdf")]
    [InlineData("SMACS 0723", "look:smacs0723")]
    [InlineData("smacs", "look:smacs0723")]
    [InlineData("Pillars of Creation", "look:pillars-hubble")]
    [InlineData("JADES", "look:jades")]
    [InlineData("Pandora", "look:uncover")]
    [InlineData("Stephan's Quintet", "look:stephans-quintet")]
    [InlineData("Sgr A*", "look:sgra-eht")]
    public void Search_finds_the_entry(string query, string id)
    {
        var svc = new AstronomyService();
        var hits = svc.Search(query);
        Assert.Contains(hits, h => h.Id == id);
        Assert.Equal(id, hits.First(h => FamousDeepLooks.IsId(h.Id)).Id);
    }

    [Fact]
    public void Search_finds_both_pillars_and_keeps_messier_first()
    {
        var svc = new AstronomyService();
        var ids = svc.Search("Pillars of Creation").Select(h => h.Id).ToList();
        Assert.Contains("look:pillars-hubble", ids);
        Assert.Contains("look:pillars-webb", ids);
        Assert.Equal("M16", svc.Search("M16")[0].Id);
        Assert.Equal("M87", svc.Search("M87")[0].Id);
    }

    [Fact]
    public void Details_sheet_describes_a_look()
    {
        var where = new GeoLocation(51.48, 0, 0);
        var t = SkyTime.Parse("2026-01-15T22:00:00Z");
        var info = ObjectDescriber.Describe("look:hudf", t, where, new ObserverClock(TimeZoneInfo.Utc, 0));
        Assert.NotNull(info);
        Assert.Equal(ObjectDescriber.LookKind, info!.Kind);
        Assert.Equal("Hubble Ultra Deep Field", info.Name);
        Assert.Equal(Look("hudf").RaDeg, info.RaJ2000Deg, 9);
        var rows = info.Sections.SelectMany(s => s.Rows).ToDictionary(r => r.Label, r => r.Value);
        Assert.Equal("2004", rows["Year"]);
        Assert.Equal("Hubble Space Telescope", rows["Telescope"]);
        Assert.Contains("3.1′ × 3.1′", rows["Field"]);
        Assert.Contains("313.5°", rows["Field"]);
        Assert.Contains("Fornax", info.Subtitle);
        Assert.Null(ObjectDescriber.Describe("look:none", t, where, new ObserverClock(TimeZoneInfo.Utc, 0)));
    }

    [Fact]
    public void Constellations_match_the_publishers()
    {
        // The publishers' pages name these constellations; the sheet works them out from the position.
        var where = new GeoLocation(0, 0, 0);
        var t = SkyTime.Parse("2026-01-15T22:00:00Z");
        string Con(string key) => ObjectDescriber.Describe("look:" + key, t, where, new ObserverClock(TimeZoneInfo.Utc, 0))!.Subtitle;
        Assert.Contains("Ursa Major", Con("hdf"));
        Assert.Contains("Tucana", Con("hdf-s"));
        Assert.Contains("Fornax", Con("xdf"));
        Assert.Contains("Volans", Con("smacs0723"));
        Assert.Contains("Sculptor", Con("uncover"));
        Assert.Contains("Draco", Con("abell2218"));
        Assert.Contains("Pegasus", Con("stephans-quintet"));
        Assert.Contains("Vela", Con("southern-ring"));
        Assert.Contains("Serpens", Con("pillars-hubble"));
        Assert.Contains("Carina", Con("westerlund2"));
        Assert.Contains("Andromeda", Con("phat"));
        Assert.Contains("Virgo", Con("m87-eht"));
        Assert.Contains("Sagittarius", Con("sgra-eht"));
    }

    [Fact]
    public void Field_text_reads_naturally()
    {
        Assert.Equal("2.7′ across", Look("hdf").FieldText);
        Assert.Equal("6.34′ × 6.08′, top of the picture at position angle 62°", Look("stephans-quintet").FieldText);
        Assert.Equal(string.Create(CultureInfo.InvariantCulture, $"{Math.Sqrt(3.1 * 3.1 * 2):0.###}"),
            Look("hudf").SpanArcmin.ToString("0.###", CultureInfo.InvariantCulture));
    }
}
