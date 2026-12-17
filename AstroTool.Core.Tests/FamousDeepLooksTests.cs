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
    public void Twenty_six_entries_with_unique_ids_and_names()
    {
        Assert.Equal(26, All.Count); // 20 from Hubble, Webb and the EHT, 6 of Roman's first images
        Assert.Equal(6, All.Count(l => l.Key.StartsWith("roman-", StringComparison.Ordinal)));
        Assert.Equal(All.Count, All.Select(l => l.ImageUrl).Distinct().Count());
        Assert.Equal(All.Count, All.Select(l => l.PageUrl).Distinct().Count());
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
            // Up to 4 degrees: Roman's Milky Way core mosaic is 2.98 x 3.29 degrees; nothing else passes 2 degrees.
            Assert.True(l.WidthArcmin < 240 && l.HeightArcmin < 240, l.Id);
            if (l.Key != "roman-galactic-centre") Assert.True(l.WidthArcmin < 120 && l.HeightArcmin < 120, l.Id);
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
    public void Every_picture_is_https_on_its_publishers_allowlisted_host_with_its_licence()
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
            if (l.Publisher == FamousDeepLooks.NasaStsci)
            {
                // Roman: STScI's Content Use Policy (no copyright claimed, credit requested), which is also the terms page.
                Assert.StartsWith("roman-", l.Key);
                Assert.Equal("Public domain (credit requested)", l.Licence);
                Assert.Equal("https://www.stsci.edu/copyright", l.LicenceUrl);
                Assert.Equal(l.LicenceUrl, l.Publisher.TermsUrl);
                Assert.Matches("^https://stsci-opo\\.org/STScI-[0-9A-Z]{26}\\.jpg$", l.ImageUrl);
                Assert.Matches("^https://www\\.stsci\\.edu/contents/media/images/[0-9A-Z]{26}$", l.PageUrl);
            }
            else
            {
                Assert.DoesNotContain("roman", l.Key);
                Assert.Equal(FamousDeepLooks.CcBy4, l.Licence);
                Assert.Equal("https://creativecommons.org/licenses/by/4.0/", l.LicenceUrl);
            }
            // A picture that would be refused for its size is no use: the list's pictures fit with room to spare.
            Assert.InRange(l.ImageBytes, 20_000, DeepLookImageSource.MaxResponseBytes * 0.8);
        }
        Assert.Equal(4, FamousDeepLooks.ImageHosts.Count);
        Assert.Equal(["cdn.esahubble.org", "cdn.esawebb.org", "cdn.eso.org", "stsci-opo.org"], FamousDeepLooks.ImageHosts.Order());
        // The whole list fits in the cache with room to spare.
        Assert.True(All.Sum(l => l.ImageBytes) < DeepLookImageSource.DefaultCacheCapBytes * 0.6, All.Sum(l => l.ImageBytes).ToString());
    }

    [Fact]
    public void Roman_entries_say_what_they_are_and_credit_nasa_stsci_and_ipac()
    {
        var roman = All.Where(l => l.Publisher == FamousDeepLooks.NasaStsci).ToList();
        Assert.Equal(["roman-abell3128", "roman-carina", "roman-fornax-a", "roman-galactic-centre", "roman-lmc", "roman-orion"],
            roman.Select(l => l.Key).Order());
        foreach (var l in roman)
        {
            Assert.Equal(2026, l.Year);
            Assert.Equal("Nancy Grace Roman Space Telescope", l.Telescope);
            Assert.StartsWith("WFI", l.Instrument);
            Assert.Equal(LookShape.Rectangle, l.Shape);
            Assert.StartsWith("Roman: ", l.Name); // so "Orion Nebula" finds M42 first
            // First images from the commissioning period, not survey science data: the text must say so.
            Assert.Contains("Roman's first images (released 7 December 2026)", l.Facts);
            Assert.Contains("commissioning", l.Facts);
            Assert.DoesNotContain("raw", l.Facts);
            // The credit block of the STScI image page: the three institutions, then the image processors.
            Assert.Matches("^NASA, (STScI, Caltech/IPAC|Caltech/IPAC, STScI); Image Processing: ", l.Credit);
            Assert.Contains("Joseph DePasquale (STScI)", l.Credit);
            Assert.Contains("Robert L. Hurt (Caltech/IPAC)", l.Credit);
            Assert.EndsWith(")", l.Credit);
            Assert.Contains(l.Aliases, a => a.StartsWith("Roman ", StringComparison.Ordinal));
        }
        Assert.Equal("NASA, STScI, Caltech/IPAC; Image Processing: Joseph DePasquale (STScI), Robert L. Hurt (Caltech/IPAC), Alyssa Pagan (STScI), Dario Fadda (STScI), Maxime Rizzo (NASA-GSFC)",
            Look("roman-orion").Credit);
        Assert.StartsWith("NASA, Caltech/IPAC, STScI; Image Processing: Robert L. Hurt (Caltech/IPAC),", Look("roman-abell3128").Credit);
        Assert.EndsWith("Rachel Akeson (Caltech/IPAC), Andrea Bellini (STScI)", Look("roman-lmc").Credit);
        Assert.Equal("https://stsci-opo.org/STScI-01M8YHP1KXHR8VGPNA6DAGXQP4.jpg", Look("roman-galactic-centre").ImageUrl);
        Assert.Equal("~6.0 MB", Look("roman-galactic-centre").DownloadSizeText);
    }

    /// <summary>
    /// The Roman frames against the pictures' own world coordinates (AVM metadata in STScI's full-frame JPEGs, read
    /// 2026-12-16; docs/research/famous-deep-looks.md): reference value (RA, Dec, degrees), reference pixel (FITS
    /// convention: 1-based, y up), full-resolution size in pixels, scale (degrees per pixel, x then y) and rotation
    /// (CROTA2). The entry's centre must be the frame's middle pixel, its size the pixel count times the scale, and
    /// its position angle the direction of the picture's top at the centre.
    /// </summary>
    [Theory]
    [InlineData("roman-carina", 159.372494353, -58.2054963096, 35343.0, 13271.0, 45680, 28406, -3.055555555556e-05, 3.055555555556e-05, -79.873535)]
    [InlineData("roman-abell3128", 52.649679092104215, -52.591604721498385, 15501.92392665285, 10499.362564832925, 31000, 21000, -3.0211405771072354e-05, 3.020555569838125e-05, 75.48144740963062)]
    [InlineData("roman-fornax-a", 50.6476631048, -37.1624376742, 13275.0, 12243.0, 30237, 19976, -3.055555555556e-05, 3.055555555556e-05, 57.005550)]
    [InlineData("roman-lmc", 80.1214985384, -69.4588501401, 27988.0, 13338.0, 52205, 31171, -3.055555555556e-05, 3.055555555556e-05, -82.345232)]
    [InlineData("roman-galactic-centre", 269.012781144, -28.4497401326, 91817.0, 95802.0, 97501, 107819, -3.055555555556e-05, 3.055555555556e-05, -119.563515)]
    [InlineData("roman-orion", 83.1479857731, -5.75880723219, 42026.0, 7729.0, 55320, 57844, -3.055555555556e-05, 3.055555555556e-05, -29.957295)]
    public void Roman_frame_is_the_pictures_own_wcs(string key, double ra0, double dec0, double x0, double y0, int w, int h,
        double sx, double sy, double rotation)
    {
        const double d = Math.PI / 180;
        double r = rotation * d;
        // FITS CROTA2 form: CD = [[sx cos r, -sy sin r], [sx sin r, sy cos r]] (reproduces the files' Spatial.CDMatrix).
        (double Ra, double Dec) Sky(double x, double y)
        {
            double xi = (sx * Math.Cos(r) * (x - x0) - sy * Math.Sin(r) * (y - y0)) * d;
            double eta = (sx * Math.Sin(r) * (x - x0) + sy * Math.Cos(r) * (y - y0)) * d;
            double den = Math.Cos(dec0 * d) - eta * Math.Sin(dec0 * d);
            double ra = ra0 + Math.Atan2(xi, den) / d;
            double dec = Math.Atan2(Math.Sin(dec0 * d) + eta * Math.Cos(dec0 * d), Math.Sqrt(xi * xi + den * den)) / d;
            return (((ra % 360) + 360) % 360, dec);
        }
        var l = Look(key);
        double cx = (w + 1) / 2.0, cy = (h + 1) / 2.0;
        var c = Sky(cx, cy);
        Assert.True(SepArcmin(l, c.Ra, c.Dec) < 0.02, $"{key}: centre {SepArcmin(l, c.Ra, c.Dec):F3}′ from the WCS centre");
        Assert.Equal(w * Math.Abs(sx) * 60, l.WidthArcmin, 2);
        Assert.Equal(h * Math.Abs(sy) * 60, l.HeightArcmin, 2);
        // Direction of the picture's top (+y) at the centre, east of north.
        var up = Sky(cx, cy + 200);
        double pa = Math.Atan2((up.Ra - c.Ra) * Math.Cos(c.Dec * d), up.Dec - c.Dec) / d;
        double diff = Math.Abs(((pa - l.PaDeg) % 360 + 540) % 360 - 180);
        Assert.True(diff < 0.06, $"{key}: top at PA {((pa % 360) + 360) % 360:F2}°, entry {l.PaDeg}°");
        // The four corners of the full-resolution picture fall on the entry's frame corners (within 0.1′).
        foreach (var (px, py, fx, fy) in new[] { (0.5, 0.5, -1, -1), (w + 0.5, 0.5, 1, -1), (0.5, h + 0.5, -1, 1), (w + 0.5, h + 0.5, 1, 1) })
        {
            var s = Sky(px, py);
            // Tangent-plane place in the entry's frame, as the sky view draws it (arcmin; tan of the offset).
            var (x, y) = InPicture(l, s.Ra, s.Dec);
            // The picture's projection is centred on its reference pixel, not its middle, so far from that pixel the
            // corners sit slightly off a true rectangle about the centre: under 0.1′ for five, 0.3′ (of 180′) for the
            // Milky Way core, whose reference pixel is 1.8° from the middle. Allowed: 0.25% of the frame's longer side.
            double tol = Math.Max(0.1, 0.0025 * Math.Max(l.WidthArcmin, l.HeightArcmin));
            Assert.Equal(fx * Math.Tan(l.WidthArcmin / 120 * d) / d * 60, x, tol);
            Assert.Equal(fy * Math.Tan(l.HeightArcmin / 120 * d) / d * 60, y, tol);
        }
    }

    [Fact]
    public void Fornax_A_frame_has_NGC_1317_above_and_left_of_NGC_1316_as_stsci_says()
    {
        // STScI's first-images page: "The spiral galaxy NGC 1317 appears at upper left." SIMBAD positions. With the
        // rotation's sign the other way NGC 1317 would be to the upper right.
        var l = Look("roman-fornax-a");
        var n1316 = InPicture(l, Ra("03 22 41.789"), Dec("-37 12 29.52"));
        var n1317 = InPicture(l, Ra("03 22 44.282"), Dec("-37 06 13.18"));
        Assert.True(n1317.X < n1316.X - 3 && n1317.Y > n1316.Y + 2, $"NGC 1316 at {n1316}, NGC 1317 at {n1317}");
        Assert.True(Math.Abs(n1316.X) < l.WidthArcmin / 8 && Math.Abs(n1316.Y) < l.HeightArcmin / 8, $"NGC 1316 'in the middle': {n1316}");
    }

    [Fact]
    public void Roman_orion_frame_has_M43_above_the_trapezium()
    {
        // Seen in the picture (and in the DSS comparison): M43 (NU Ori) lies above the Trapezium, slightly right.
        var l = Look("roman-orion");
        var trap = InPicture(l, Ra("05 35 16.466"), Dec("-05 23 22.92"));
        var m43 = InPicture(l, Ra("05 35 31.365"), Dec("-05 16 02.58"));
        Assert.True(m43.Y > trap.Y + 6 && Math.Abs(m43.X - trap.X) < 4, $"Trapezium at {trap}, M43 at {m43}");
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
    [InlineData("roman-fornax-a", "03 22 41.789", "-37 12 29.52", 2.5, "SIMBAD NGC 1316 (caption: 'in the middle')")]
    [InlineData("roman-orion", "05 35 16.466", "-05 23 22.92", 3.0, "SIMBAD tet01 Ori C (the Trapezium)")]
    [InlineData("roman-carina", "10 37 21.8", "-58 36 54", 7.5, "SIMBAD NGC 3324, Gum 31's cluster (caption: 'near the center')")]
    [InlineData("roman-abell3128", "03 29 50.6", "-52 34 48", 7.5, "SIMBAD ACO 3128 (caption: 'centers on Abell 3128')")]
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
    [InlineData("roman-galactic-centre", "17 45 40.036", "-29 00 28.17", "Sgr A* (SIMBAD): the mosaic is of the Milky Way's core")]
    [InlineData("roman-lmc", "05 23 34.6", "-69 45 22", "the LMC's centre (SIMBAD NAME LMC), in the bar")]
    [InlineData("roman-carina", "10 36 51.03", "-58 37 12.06", "Webb's Cosmic Cliffs frame centre (NGC 3324's edge) lies in Roman's Carina mosaic")]
    [InlineData("roman-fornax-a", "03 22 44.282", "-37 06 13.18", "NGC 1317 (SIMBAD)")]
    [InlineData("roman-orion", "05 35 31.365", "-05 16 02.58", "NU Ori, M43's star (SIMBAD)")]
    [InlineData("roman-abell3128", "03 29 50.6", "-52 34 48", "Abell 3128 (SIMBAD)")]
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
    [InlineData("Roman Carina", "look:roman-carina")]
    [InlineData("Gum 31", "look:roman-carina")]
    [InlineData("Roman Abell 3128", "look:roman-abell3128")]
    [InlineData("Abell 3128", "look:roman-abell3128")]
    [InlineData("Roman Fornax A", "look:roman-fornax-a")]
    [InlineData("Roman LMC", "look:roman-lmc")]
    [InlineData("Roman Galactic Center", "look:roman-galactic-centre")]
    [InlineData("Roman Milky Way", "look:roman-galactic-centre")]
    [InlineData("Roman Orion", "look:roman-orion")]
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
    public void Search_finds_all_six_roman_pictures_and_keeps_the_objects_themselves_first()
    {
        var svc = new AstronomyService();
        var roman = svc.Search("Roman first images", 20).Select(h => h.Id).Where(FamousDeepLooks.IsId).ToList();
        Assert.Equal(6, roman.Count);
        Assert.All(roman, id => Assert.StartsWith("look:roman-", id));
        // The Orion Nebula itself stays the first hit; Roman's picture of it is found too.
        var orion = svc.Search("Orion Nebula").Select(h => h.Id).ToList();
        Assert.Equal("M42", orion[0]);
        Assert.Contains("look:roman-orion", orion);
        Assert.Equal("M42", svc.Search("M42")[0].Id);
        // Likewise the other objects: the picture is listed, never ahead of a catalogue object of that name.
        foreach (var (q, id) in new[] { ("Fornax A", "look:roman-fornax-a"), ("NGC 1316", "look:roman-fornax-a"), ("Large Magellanic Cloud", "look:roman-lmc"),
                     ("Milky Way core", "look:roman-galactic-centre"), ("Carina Nebula", "look:roman-carina") })
        {
            var hits = svc.Search(q).Select(h => h.Id).ToList();
            Assert.Contains(id, hits);
            if (hits.Any(h => !FamousDeepLooks.IsId(h))) Assert.False(FamousDeepLooks.IsId(hits[0]), $"{q}: {string.Join(", ", hits)}");
        }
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
        // STScI's Fast Facts for the Roman pictures.
        Assert.Contains("Carina", Con("roman-carina"));
        Assert.Contains("Horologium", Con("roman-abell3128"));
        Assert.Contains("Fornax", Con("roman-fornax-a"));
        Assert.Contains("Dorado", Con("roman-lmc"));
        Assert.Contains("Sagittarius", Con("roman-galactic-centre"));
        Assert.Contains("Orion", Con("roman-orion"));
    }

    [Fact]
    public void Field_text_reads_naturally()
    {
        Assert.Equal("2.7′ across", Look("hdf").FieldText);
        Assert.Equal("6.34′ × 6.08′, top of the picture at position angle 62°", Look("stephans-quintet").FieldText);
        Assert.Equal("178.75′ × 197.67′, top of the picture at position angle 120.5°", Look("roman-galactic-centre").FieldText);
        Assert.Equal(string.Create(CultureInfo.InvariantCulture, $"{Math.Sqrt(3.1 * 3.1 * 2):0.###}"),
            Look("hudf").SpanArcmin.ToString("0.###", CultureInfo.InvariantCulture));
    }
}
