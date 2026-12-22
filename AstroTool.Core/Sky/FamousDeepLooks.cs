using System.Globalization;

namespace AstroTool.Core.Sky;

/// <summary>How a famous picture's patch of sky is drawn.</summary>
public enum LookShape
{
    /// <summary>The picture's own frame: <see cref="DeepLook.WidthArcmin"/> × <see cref="DeepLook.HeightArcmin"/>, its top at <see cref="DeepLook.PaDeg"/>.</summary>
    Rectangle,
    /// <summary>A circle <see cref="DeepLook.WidthArcmin"/> across (no published frame, or not a frame at all: see <see cref="DeepLook.SizeNote"/>).</summary>
    Circle,
}

/// <summary>Who published the picture, with the page that states its licence and how to credit it.</summary>
public sealed record LookPublisher(string Name, string Host, string TermsUrl);

/// <summary>
/// One famous deep picture: where it was taken (J2000/ICRS centre of the picture, its size and turn), why it is famous,
/// and the publisher's picture with the exact credit line and licence (CC BY 4.0, or public domain with a credit
/// requested for NASA/STScI's Roman pictures). Sources for every value:
/// docs/research/famous-deep-looks.md.
/// </summary>
/// <param name="Key">Short id; the sky view and the details sheet use <see cref="Id"/> ("look:" + key).</param>
/// <param name="Aliases">Other names search should find it by ("HUDF", "SMACS 0723").</param>
/// <param name="Year">Year the picture is known by: its release year, except the Hubble Deep Field (observed December 1995,
/// released January 1996), which is known by 1995.</param>
/// <param name="RaHms">Right ascension of the picture's centre, J2000 (ICRS), "h m s".</param>
/// <param name="DecDms">Declination of the picture's centre, J2000 (ICRS), "±d m s".</param>
/// <param name="WidthArcmin">Rectangle: the picture's width (its x axis); circle: the diameter.</param>
/// <param name="HeightArcmin">Rectangle: the picture's height (its y axis, "up" in the picture); circle: the diameter.</param>
/// <param name="PaDeg">Rectangle: position angle of the picture's top (its y axis), degrees east of north, 0-360. Circle: 0.</param>
/// <param name="SizeNote">What the size is and where it comes from, in words for the details sheet.</param>
/// <param name="Facts">One or two plain sentences on why it is famous (facts from <see cref="FactsSource"/> only).</param>
/// <param name="PositionSource">Where the centre, size and turn come from.</param>
/// <param name="ImageUrl">The publisher's JPEG (downloaded only when the user taps; never bundled).</param>
/// <param name="ImageBytes">Size of that JPEG when it was checked (2026-12-12; Roman 2026-12-16), for the "~N MB" on the button.</param>
/// <param name="Credit">The credit line exactly as the publisher gives it under the picture.</param>
/// <param name="PageUrl">The publisher's page for the picture (caption, credit, other sizes).</param>
public sealed record DeepLook(
    string Key, string Name, string[] Aliases, int Year, string Telescope, string Instrument,
    string RaHms, string DecDms, LookShape Shape, double WidthArcmin, double HeightArcmin, double PaDeg,
    string SizeNote, string Facts, string FactsSource, string PositionSource,
    string ImageUrl, long ImageBytes, string Credit, string Licence, string LicenceUrl, string PageUrl, LookPublisher Publisher)
{
    public const string IdPrefix = "look:";
    public string Id => IdPrefix + Key;
    public double RaDeg => FamousDeepLooks.ParseHms(RaHms) * 15;
    public double DecDeg => FamousDeepLooks.ParseDms(DecDms);

    /// <summary>Largest extent of the patch in arcminutes (the rectangle's diagonal, or the circle's diameter).</summary>
    public double SpanArcmin => Shape == LookShape.Rectangle ? Math.Sqrt(WidthArcmin * WidthArcmin + HeightArcmin * HeightArcmin) : WidthArcmin;

    /// <summary>"~2.8 MB" / "~310 KB".</summary>
    public string DownloadSizeText => FamousDeepLooks.SizeText(ImageBytes);

    /// <summary>"3.10′ × 3.10′, turned 313.5°" or "2.7′ across".</summary>
    public string FieldText
    {
        get
        {
            var c = CultureInfo.InvariantCulture;
            string Arc(double a) => a >= 1 ? a.ToString("0.0#", c) + "′" : a >= 1.0 / 60 ? (a * 60).ToString("0.#", c) + "″" : (a * 60e6).ToString("0", c) + " µas";
            return Shape == LookShape.Rectangle
                ? $"{Arc(WidthArcmin)} × {Arc(HeightArcmin)}, top of the picture at position angle {PaDeg.ToString("0.#", c)}°"
                : $"{Arc(WidthArcmin)} across";
        }
    }

    /// <summary>
    /// The DSS2 colour survey cutout of the same patch, for comparison: 1.6× the patch's largest extent, 10′ to 3°
    /// (<see cref="SurveyImageSource.FovForDeepSky"/>). Same hips2fits service, licence and cache as the survey photo.
    /// </summary>
    public SurveyRequest SurveyComparison(int sizePx = SurveyImageSource.DefaultSizePx) =>
        new(SurveyImageSource.Dss2Color, RaDeg, DecDeg, SurveyImageSource.FovForDeepSky(SpanArcmin), sizePx);
}

/// <summary>
/// The famous deep pictures for the optional "Famous deep looks" sky layer (off by default; DECISIONS.md 2026-12-12).
/// Pictures only from publishers whose terms allow reuse with a credit line: ESA/Hubble, ESA/Webb and ESO (all
/// Creative Commons Attribution 4.0) and NASA/STScI for the Roman Space Telescope's first images (no copyright claimed,
/// "may be freely used as in the public domain", credit requested; DECISIONS.md 2026-12-16). The picture is fetched
/// only when the user asks (<see cref="DeepLookImageSource"/>).
/// </summary>
public static class FamousDeepLooks
{
    public static readonly LookPublisher EsaHubble = new("ESA/Hubble", "cdn.esahubble.org", "https://esahubble.org/copyright/");
    public static readonly LookPublisher EsaWebb = new("ESA/Webb", "cdn.esawebb.org", "https://esawebb.org/copyright/");
    public static readonly LookPublisher Eso = new("ESO", "cdn.eso.org", "https://www.eso.org/public/outreach/copyright/");

    /// <summary>STScI's outreach pictures (Roman): the image pages are on www.stsci.edu, the files on stsci-opo.org.</summary>
    public static readonly LookPublisher NasaStsci = new("NASA/STScI", "stsci-opo.org", "https://www.stsci.edu/copyright");

    public const string CcBy4 = "CC BY 4.0";
    public const string CcBy4Url = "https://creativecommons.org/licenses/by/4.0/";
    /// <summary>STScI's Content Use Policy: no copyright claimed, free to use as in the public domain, NASA and STScI to be acknowledged.</summary>
    public const string PublicDomainCredit = "Public domain (credit requested)";
    public const string StsciPolicyUrl = "https://www.stsci.edu/copyright";

    /// <summary>The only hosts pictures are fetched from (exact names, https only).</summary>
    public static readonly IReadOnlyList<string> ImageHosts = [EsaHubble.Host, EsaWebb.Host, Eso.Host, NasaStsci.Host];

    private const string Hst = "Hubble Space Telescope", Jwst = "James Webb Space Telescope", Eht = "Event Horizon Telescope";
    private const string RomanTelescope = "Nancy Grace Roman Space Telescope";
    private const string AvmHubble = "ESA/Hubble image page, Coordinates (the picture's own position, field of view and orientation)";
    private const string AvmWebb = "ESA/Webb image page, Coordinates (the picture's own position, field of view and orientation)";

    private static DeepLook Hubble(string key, string name, string[] aka, int year, string instrument, string ra, string dec,
        double w, double h, double pa, string facts, string factsSource, string size, string url, long bytes, string credit, string page,
        LookShape shape = LookShape.Rectangle, string? sizeNote = null, string positionSource = AvmHubble) =>
        new(key, name, aka, year, Hst, instrument, ra, dec, shape, w, h, Norm(pa),
            sizeNote ?? $"The picture's frame, {size} (ESA/Hubble image metadata).", facts, factsSource, positionSource,
            url, bytes, credit, CcBy4, CcBy4Url, page, EsaHubble);

    private static DeepLook Webb(string key, string name, string[] aka, int year, string instrument, string ra, string dec,
        double w, double h, double pa, string facts, string factsSource, string size, string url, long bytes, string credit, string page) =>
        new(key, name, aka, year, Jwst, instrument, ra, dec, LookShape.Rectangle, w, h, Norm(pa),
            $"The picture's frame, {size} (ESA/Webb image metadata).", facts, factsSource, AvmWebb,
            url, bytes, credit, CcBy4, CcBy4Url, page, EsaWebb);

    /// <summary>
    /// One of Roman's first images (released 7 December 2026). Centre, size and turn from the WCS in the JPEG's own
    /// metadata (the frame's middle pixel, not the reference pixel), each checked against a survey cutout: research doc.
    /// <paramref name="page"/> and <paramref name="file"/> are STScI's ids of the image page and of the 2000-pixel JPEG.
    /// Names start "Roman: " so that a search for the object itself ("Orion Nebula", "Fornax A") lists the object first.
    /// </summary>
    private static DeepLook Roman(string key, string name, string[] aka, string ra, string dec, double w, double h, double pa,
        string facts, string size, string page, string file, long bytes, string credit) =>
        new("roman-" + key, name, aka, 2026, RomanTelescope, "WFI (Wide Field Instrument)", ra, dec, LookShape.Rectangle, w, h, Norm(pa),
            $"The picture's whole frame, {size} (from the coordinates stored in the picture file); the mosaic leaves the frame's corners empty.",
            facts, "STScI/NASA release of 7 December 2026 (the image page's caption and Fast Facts)",
            "The picture's own world coordinates (metadata in STScI's JPEG): the frame's centre and the direction of its top, checked against DSS2/2MASS",
            $"https://stsci-opo.org/STScI-{file}.jpg", bytes, credit, PublicDomainCredit, StsciPolicyUrl,
            $"https://www.stsci.edu/contents/media/images/{page}", NasaStsci);

    private const string RomanCredit = "NASA, STScI, Caltech/IPAC; Image Processing: ";

    private static double Norm(double pa) => ((pa % 360) + 360) % 360;

    /// <summary>
    /// The list, deepest fields first, then the clusters, the Webb and Hubble showpieces, the two black holes and
    /// Roman's first images.
    /// Position angles: the publishers' pages say "North is X° left/right of vertical"; the picture's top is then at
    /// PA −X (left) or +X (right), east of north (checked on Stephan's Quintet and the Andromeda panorama: research doc).
    /// </summary>
    public static IReadOnlyList<DeepLook> All { get; } =
    [
        Hubble("hdf", "Hubble Deep Field", ["HDF", "HDF-N", "Hubble Deep Field North"], 1995, "WFPC2 (Wide Field and Planetary Camera 2)",
            "12 36 49.5", "+62 12 58", 2.7, 2.7, 0,
            "Hubble looked at one nearly empty speck of sky in Ursa Major for about ten days between 18 and 30 December 1995 (about 150 orbits) and found at least 1,500 galaxies at many stages of evolution. The field is about the width of a dime seen 75 feet away.",
            "STScI release 1996-01 (ESA/Hubble opo9601c); Williams et al. 1996, AJ 112, 1335",
            "", "https://cdn.esahubble.org/archives/images/screen/opo9601c.jpg", 561_768,
            "R. Williams (STScI), the Hubble Deep Field Team and NASA/ESA", "https://esahubble.org/images/opo9601c/",
            shape: LookShape.Circle,
            sizeNote: "About 2.7′ across: the L-shaped WFPC2 field, drawn as a circle (the page gives no frame; a dime at 75 feet is 2.7′). The picture is not turned north-up.",
            positionSource: "SIMBAD, NAME Hubble Deep Field (12 36 49.5 +62 12 58; Williams et al. 1996: 12 36 49.4 +62 12 58)"),
        Hubble("hdf-s", "Hubble Deep Field South", ["HDF-S", "HDFS"], 1998, "WFPC2 (Wide Field and Planetary Camera 2)",
            "22 32 51.99", "-60 33 08.96", 1.18, 1.21, 6.5,
            "The southern counterpart of the Hubble Deep Field, observed in 1998 in Tucana: a view down a 12-billion-light-year corridor of space with thousands of galaxies never seen before.",
            "STScI release 1998-41 (ESA/Hubble opo9841b)",
            "1.18′ × 1.21′ (the published part of the WFPC2 field)", "https://cdn.esahubble.org/archives/images/large/opo9841b.jpg", 2_510_449,
            "R. Williams (STScI), the HDF-S Team, and NASA/ESA", "https://esahubble.org/images/opo9841b/"),
        Hubble("hudf", "Hubble Ultra Deep Field", ["HUDF", "UDF", "Ultra Deep Field"], 2004, "ACS (Advanced Camera for Surveys)",
            "03 32 38.91", "-27 47 29.01", 3.10, 3.10, -46.5,
            "About 10,000 galaxies in a patch of Fornax one tenth the Moon's width that looks almost empty from the ground: 800 exposures over 400 orbits, 11.3 days in all (24 September 2003 to 16 January 2004). It was the deepest visible-light image of the cosmos.",
            "ESA/Hubble heic0406; Beckwith et al. 2006, AJ 132, 1729",
            "3.10′ × 3.10′", "https://cdn.esahubble.org/archives/images/screen/heic0406a.jpg", 313_355,
            "NASA, ESA, and S. Beckwith (STScI) and the HUDF Team", "https://esahubble.org/images/heic0406a/"),
        Hubble("xdf", "Hubble eXtreme Deep Field", ["XDF", "eXtreme Deep Field", "Extreme Deep Field"], 2012, "ACS and WFC3/IR",
            "03 32 38.84", "-27 47 30.11", 2.38, 2.08, -51.2,
            "Ten years of Hubble pictures of the centre of the Ultra Deep Field added together, over two million seconds of exposure: about 5,500 galaxies, some seen when the Universe was less than 5% of its present age.",
            "ESA/Hubble heic1214; Illingworth et al. 2013, ApJS 209, 6",
            "2.38′ × 2.08′", "https://cdn.esahubble.org/archives/images/large/heic1214a.jpg", 2_811_377,
            "NASA, ESA, G. Illingworth, D. Magee, and P. Oesch (University of California, Santa Cruz), R. Bouwens (Leiden University), and the HUDF09 Team",
            "https://esahubble.org/images/heic1214a/"),
        Hubble("hlf", "Hubble Legacy Field (GOODS-South)", ["HLF", "GOODS-S", "GOODS South", "Chandra Deep Field South", "CDFS"], 2019, "ACS and WFC3",
            "03 32 26.42", "-27 47 27.56", 20.78, 19.19, 0.1,
            "16 years of Hubble observations around the Ultra Deep Field in one mosaic, nearly 7,500 exposures from 31 programmes: about 200,000 galaxies. Hubble has spent more time on this area than on any other part of the sky.",
            "ESA/Hubble heic1909",
            "20.78′ × 19.19′", "https://cdn.esahubble.org/archives/images/publicationjpg/heic1909a.jpg", 2_806_044,
            "NASA, ESA, G. Illingworth and D. Magee (University of California, Santa Cruz), K. Whitaker (University of Connecticut), R. Bouwens (Leiden University), P. Oesch (University of Geneva), and the Hubble Legacy Field team.",
            "https://esahubble.org/images/heic1909a/"),
        Webb("smacs0723", "Webb's First Deep Field (SMACS 0723)", ["SMACS 0723", "SMACS J0723.3-7327", "SMACS J0723", "Webb First Deep Field", "JWST First Deep Field"], 2022, "NIRCam",
            "07 23 08.56", "-73 26 59.18", 2.27, 2.31, -35.0,
            "Webb's first deep image, released 12 July 2022: the galaxy cluster SMACS 0723 as it was 4.6 billion years ago, magnifying far more distant galaxies behind it, in a patch about the size of a grain of sand held at arm's length.",
            "ESA/Webb weic2209",
            "2.27′ × 2.31′", "https://cdn.esawebb.org/archives/images/publicationjpg/weic2209a.jpg", 3_153_825,
            "NASA, ESA, CSA, and STScI", "https://esawebb.org/images/weic2209a/"),
        Webb("jades", "JADES deep field (GOODS-South)", ["JADES", "JADES-GS-z14-0", "JWST Advanced Deep Extragalactic Survey"], 2024, "NIRCam",
            "03 32 21.57", "-27 51 52.42", 6.19, 6.04, 38.0,
            "Part of the JADES survey's deep Webb field in GOODS-South. The galaxy JADES-GS-z14-0 in it was measured in 2024 at redshift 14.32, less than 300 million years after the Big Bang: the most distant galaxy known when it was released.",
            "ESA/Webb image jades5 (30 May 2024); Carniani et al. 2024, Nature 633, 318",
            "6.19′ × 6.04′", "https://cdn.esawebb.org/archives/images/publicationjpg/jades5.jpg", 3_156_092,
            "NASA, ESA, CSA, J. Olmsted (STScI), S. Carniani (Scuola Normale Superiore), JADES Collaboration", "https://esawebb.org/images/jades5/"),
        Webb("uncover", "Pandora's Cluster, Abell 2744 (Webb UNCOVER)", ["Abell 2744", "Pandora's Cluster", "Pandora Cluster", "UNCOVER", "ACO 2744"], 2023, "NIRCam",
            "00 14 18.28", "-30 22 44.51", 5.88, 4.47, 42.4,
            "Several galaxy clusters merging into a megacluster whose gravity lenses the early Universe behind it; about 50,000 sources of near-infrared light in Webb's mosaic.",
            "ESA/Webb weic2305",
            "5.88′ × 4.47′", "https://cdn.esawebb.org/archives/images/publicationjpg/weic2305a.jpg", 1_680_595,
            "NASA, ESA, CSA, I. Labbe (Swinburne University of Technology), R. Bezanson (University of Pittsburgh), A. Pagan (STScI)",
            "https://esawebb.org/images/weic2305a/"),
        Hubble("abell2218", "Abell 2218", ["ACO 2218", "Abell 2218 lens"], 2008, "ACS (Advanced Camera for Surveys)",
            "16 35 51.89", "+66 12 38.71", 3.16, 3.00, 8.8,
            "A rich galaxy cluster about 2.1 billion light-years away in Draco. As a gravitational lens it magnifies galaxies far behind it and draws them out into long thin arcs.",
            "ESA/Hubble heic0814",
            "3.16′ × 3.00′", "https://cdn.esahubble.org/archives/images/screen/heic0814a.jpg", 265_490,
            "NASA, ESA, and Johan Richard (Caltech, USA) Acknowledgement: Davide de Martin & James Long (ESA/Hubble)",
            "https://esahubble.org/images/heic0814a/"),
        Hubble("abell370", "Abell 370 (Frontier Fields)", ["ACO 370", "Frontier Fields", "Hubble Frontier Fields"], 2017, "ACS and WFC3",
            "02 39 52.87", "-01 34 36.59", 2.08, 2.32, 27.9,
            "A galaxy cluster about five billion light-years away, one of the first in which gravitational lensing was seen; this picture was the last of Hubble's Frontier Fields programme.",
            "ESA/Hubble heic1711",
            "2.08′ × 2.32′", "https://cdn.esahubble.org/archives/images/screen/heic1711a.jpg", 428_749,
            "NASA, ESA/Hubble, HST Frontier Fields", "https://esahubble.org/images/heic1711a/"),
        Webb("cosmic-cliffs", "Cosmic Cliffs (NGC 3324, Carina)", ["Cosmic Cliffs", "NGC 3324", "Carina Cosmic Cliffs"], 2022, "NIRCam",
            "10 36 51.03", "-58 37 12.06", 7.29, 4.22, 103.0,
            "One of Webb's first images (12 July 2022): the edge of a cavity of gas in NGC 3324, at the north-west corner of the Carina Nebula about 7,600 light-years away, with jets from stars only tens of thousands of years old.",
            "ESA/Webb weic2205",
            "7.29′ × 4.22′", "https://cdn.esawebb.org/archives/images/publicationjpg/weic2205a.jpg", 2_433_041,
            "NASA, ESA, CSA, and STScI", "https://esawebb.org/images/weic2205a/"),
        Webb("stephans-quintet", "Stephan's Quintet (Webb)", ["Stephan's Quintet", "Stephans Quintet", "HCG 92", "Hickson Compact Group 92"], 2022, "NIRCam and MIRI",
            "22 35 59.57", "+33 57 30.24", 6.34, 6.08, 62.0,
            "Webb's largest image at its release (12 July 2022), over 150 million pixels. Four of the five galaxies, about 290 million light-years away, interact; NGC 7320, at the left, is only 40 million light-years away.",
            "ESA/Webb weic2208",
            "6.34′ × 6.08′", "https://cdn.esawebb.org/archives/images/publicationjpg/weic2208a.jpg", 2_841_574,
            "NASA, ESA, CSA, and STScI", "https://esawebb.org/images/weic2208a/"),
        Webb("southern-ring", "Southern Ring Nebula (NGC 3132, Webb)", ["Southern Ring Nebula", "Southern Ring", "NGC 3132", "Eight-Burst Nebula"], 2022, "NIRCam",
            "10 07 01.69", "-40 26 11.16", 2.42, 2.25, 112.0,
            "One of Webb's first images (12 July 2022): shells of gas thrown off by a dying star about 2,500 light-years away in Vela, with distant galaxies seen through and around it.",
            "ESA/Webb weic2207",
            "2.42′ × 2.25′", "https://cdn.esawebb.org/archives/images/publicationjpg/weic2207b.jpg", 2_253_092,
            "NASA, ESA, CSA, STScI, and the Webb ERO Production Team", "https://esawebb.org/images/weic2207b/"),
        Hubble("pillars-hubble", "Pillars of Creation (Hubble 1995)", ["Pillars of Creation", "Eagle Nebula pillars", "M16 pillars"], 1995, "WFPC2 (Wide Field and Planetary Camera 2)",
            "18 18 50.63", "-13 49 51.76", 2.51, 2.47, -42.3,
            "Hubble's 1995 picture of columns of cool hydrogen gas and dust in the Eagle Nebula (M16), in which new stars are forming.",
            "ESA/Hubble opo9544a (STScI release 1995-44)",
            "2.51′ × 2.47′", "https://cdn.esahubble.org/archives/images/large/opo9544a.jpg", 936_651,
            "Jeff Hester and Paul Scowen (Arizona State University), and NASA/ESA", "https://esahubble.org/images/opo9544a/"),
        Webb("pillars-webb", "Pillars of Creation (Webb 2022)", ["Pillars of Creation", "Eagle Nebula pillars", "M16 pillars"], 2022, "NIRCam",
            "18 18 55.18", "-13 51 06.26", 4.21, 7.30, 2.6,
            "Webb's near-infrared view (19 October 2022) of the same pillars in the Eagle Nebula, 6,500 light-years away, showing newly formed stars in and around them.",
            "ESA/Webb weic2216",
            "4.21′ × 7.30′", "https://cdn.esawebb.org/archives/images/screen/weic2216b.jpg", 1_088_429,
            "NASA, ESA, CSA, STScI; J. DePasquale, A. Koekemoer, A. Pagan (STScI).", "https://esawebb.org/images/weic2216b/"),
        Hubble("mystic-mountain", "Mystic Mountain (Carina, Hubble)", ["Mystic Mountain", "HH 901", "HH 902"], 2010, "WFC3",
            "10 44 02.38", "-59 30 29.55", 1.39, 1.28, -165.5,
            "Released for Hubble's 20th anniversary (April 2010): the top of a pillar of gas and dust three light-years tall in the Carina Nebula, with jets (HH 901 and HH 902) from young stars inside it.",
            "ESA/Hubble heic1007",
            "1.39′ × 1.28′", "https://cdn.esahubble.org/archives/images/large/heic1007a.jpg", 1_646_802,
            "NASA, ESA, M. Livio and the Hubble 20th Anniversary Team (STScI)", "https://esahubble.org/images/heic1007a/"),
        Hubble("westerlund2", "Westerlund 2 (Hubble 25th anniversary)", ["Westerlund 2", "Gum 29", "RCW 49"], 2015, "ACS and WFC3",
            "10 24 06.50", "-57 45 48.42", 7.44, 5.57, -8.8,
            "Released for Hubble's 25th year in orbit (April 2015): a giant cluster of about 3,000 stars in the stellar nursery Gum 29, 20,000 light-years away in Carina.",
            "ESA/Hubble heic1509",
            "7.44′ × 5.57′", "https://cdn.esahubble.org/archives/images/screen/heic1509a.jpg", 327_770,
            "NASA, ESA, the Hubble Heritage Team (STScI/AURA), A. Nota (ESA/STScI), and the Westerlund 2 Science Team. " +
            "The original observations of Westerlund 2 were obtained by the science team: Antonella Nota (ESA/STScI), Elena Sabbi (STScI), Eva Grebel and Peter Zeidler (Astronomisches Rechen-Institut Heidelberg), Monica Tosi (INAF, Osservatorio Astronomico di Bologna), Alceste Bonanos (National Observatory of Athens, Astronomical Institute), Carol Christian (STScI/AURA) and Selma de Mink (University of Amsterdam). " +
            "Follow-up observations were made by the Hubble Heritage team: Zoltan Levay (STScI), Max Mutchler, Jennifer Mack, Lisa Frattare, Shelly Meyett, Mario Livio, Carol Christian (STScI/AURA), and Keith Noll (NASA/GSFC).",
            "https://esahubble.org/images/heic1509a/"),
        Hubble("phat", "Andromeda Galaxy, PHAT panorama", ["PHAT", "Panchromatic Hubble Andromeda Treasury", "Andromeda panorama", "Hubble Andromeda"], 2015, "ACS and WFC3",
            "00 44 36.99", "+41 35 33.81", 57.98, 18.54, 123.5,
            "The biggest Hubble image released up to then (January 2015): over 100 million stars and thousands of star clusters in a 40,000-light-year stretch of Andromeda's disc, from the Panchromatic Hubble Andromeda Treasury.",
            "ESA/Hubble heic1502",
            "57.98′ × 18.54′", "https://cdn.esahubble.org/archives/images/screen/heic1502a.jpg", 142_195,
            "NASA, ESA, J. Dalcanton (University of Washington, USA), B. F. Williams (University of Washington, USA), L. C. Johnson (University of Washington, USA), the PHAT team, and R. Gendler.",
            "https://esahubble.org/images/heic1502a/"),
        new("m87-eht", "M87*, first image of a black hole", ["M87*", "M87 black hole", "Event Horizon Telescope", "EHT"], 2019, Eht, "8 radio observatories at 1.3 mm",
            "12 30 49.423", "+12 23 28.04", LookShape.Circle, 42e-6 / 60, 42e-6 / 60, 0,
            "The ring's diameter, 42 microarcseconds (EHT Collaboration 2019, ApJL 875, L1); the whole picture is far smaller than a pixel of this view.",
            "The first image of a black hole (released 10 April 2019): the shadow of the black hole at the centre of the galaxy M87, 55 million light-years away and 6.5 billion times the Sun's mass, from 2017 observations.",
            "ESO eso1907; EHT Collaboration 2019, ApJL 875, L1",
            "SIMBAD, M 87 (VLBI position 12 30 49.423 +12 23 28.04)",
            "https://cdn.eso.org/images/publicationjpg/eso1907a.jpg", 413_166,
            "EHT Collaboration", CcBy4, CcBy4Url, "https://www.eso.org/public/images/eso1907a/", Eso),
        new("sgra-eht", "Sgr A*, the Milky Way's black hole", ["Sgr A*", "Sagittarius A*", "Milky Way black hole"], 2022, Eht, "8 radio observatories at 1.3 mm",
            "17 45 40.036", "-29 00 28.17", LookShape.Circle, 51.8e-6 / 60, 51.8e-6 / 60, 0,
            "The ring's diameter, 51.8 microarcseconds (EHT Collaboration 2022, ApJL 930, L12); far smaller than a pixel of this view.",
            "The first image of the black hole at the centre of our galaxy (released 12 May 2022), four million times the Sun's mass and about 27,000 light-years away; an average of the images from the 2017 observations.",
            "ESO eso2208-eht-mw; EHT Collaboration 2022, ApJL 930, L12",
            "SIMBAD, NAME Sgr A* (VLBI position 17 45 40.036 -29 00 28.17)",
            "https://cdn.eso.org/images/large/eso2208-eht-mwa.jpg", 571_188,
            "EHT Collaboration", CcBy4, CcBy4Url, "https://www.eso.org/public/images/eso2208-eht-mwa/", Eso),
        Roman("carina", "Roman: Carina Nebula Complex (Gum 31)", ["Roman Carina", "Roman Carina Nebula", "Gum 31", "Carina Nebula Complex", "Roman first images"],
            "10 38 13.23", "-58 34 35.1", 83.75, 52.08, 79.7,
            "One of Roman's first images (released 7 December 2026), taken on 23 October 2026 during commissioning: a billion-pixel mosaic of part of the Carina Nebula Complex, made in 9 hours, with the bubble Gum 31, carved by massive stars, near its centre. A preview of Roman's Galactic Plane Survey.",
            "83.75′ × 52.08′", "01M8PNH1R695ME1QFH6XFKF164", "01M8XXBV6589HK6PDE6W0Q163B", 3_561_588,
            RomanCredit + "Joseph DePasquale (STScI), Alyssa Pagan (STScI), Robert L. Hurt (Caltech/IPAC), Dario Fadda (STScI), Maxime Rizzo (NASA-GSFC)"),
        Roman("abell3128", "Roman: Abell 3128", ["Roman Abell 3128", "Abell 3128", "ACO 3128", "Roman deep field", "Roman first images"],
            "03 30 35.91", "-52 35 29.6", 56.19, 38.06, 284.5,
            "One of Roman's first images (released 7 December 2026), taken on 26 and 27 October 2026 during commissioning: a deep field centred on Abell 3128, a cluster of a few hundred galaxies about 800 million light-years away, with hundreds of thousands of galaxies behind it. A preview of the High-Latitude Wide-Area Survey.",
            "56.19′ × 38.06′", "01M8PR7VW15VN734N59F9GHHET", "01M8YEMK659BN4196TCBV7WECY", 2_747_812,
            "NASA, Caltech/IPAC, STScI; Image Processing: Robert L. Hurt (Caltech/IPAC), Alyssa Pagan (STScI), Joseph DePasquale (STScI), Dario Fadda (STScI), Vihang Mehta (Caltech/IPAC), Maxime Rizzo (NASA-GSFC)"),
        Roman("fornax-a", "Roman: Fornax A (NGC 1316)", ["Roman Fornax A", "Roman NGC 1316", "Roman first images"],
            "03 22 43.61", "-37 14 49.9", 55.43, 36.62, 303.0,
            "One of Roman's first images (released 7 December 2026), taken on 10 November 2026 during commissioning: the lenticular galaxy NGC 1316 (Fornax A), about 65 million light-years away, with the haze of stars and concentric shells that tell of past mergers, and the spiral NGC 1317 beside it, in a single 9-hour frame.",
            "55.43′ × 36.62′", "01M8PPJS9E6ZSF1JZAN96VHMBM", "01M8Y2ZAZZD6E7TYB794ZE8H14", 2_679_642,
            RomanCredit + "Alyssa Pagan (STScI), Joseph DePasquale (STScI), Robert L. Hurt (Caltech/IPAC), Dario Fadda (STScI), Maxime Rizzo (NASA-GSFC)"),
        Roman("lmc", "Roman: Large Magellanic Cloud bar", ["Roman LMC", "Roman Large Magellanic Cloud", "LMC bar", "Roman first images"],
            "05 21 21.09", "-69 30 23.9", 95.71, 57.15, 82.1,
            "One of Roman's first images (released 7 December 2026), taken on 9 and 10 November 2026 during commissioning, at first for calibration: the dense bar of stars of the Large Magellanic Cloud, 163,000 light-years away. About 28 hours of observing caught 10 to 15 million stars, among them variable stars and dense clusters.",
            "95.71′ × 57.15′", "01M8PM9JKER78TDVV13JWZ9ATC", "01M8XVRSQTP6S92R908DYATP5C", 3_627_264,
            RomanCredit + "Alyssa Pagan (STScI), Joseph DePasquale (STScI), Robert L. Hurt (Caltech/IPAC), Dario Fadda (STScI), Maxime Rizzo (NASA-GSFC), Rachel Akeson (Caltech/IPAC), Andrea Bellini (STScI)"),
        Roman("galactic-centre", "Roman: Milky Way core", ["Roman Galactic Center", "Roman Galactic Centre", "Roman Milky Way", "Roman first images"],
            "17 47 59.78", "-28 56 52.0", 178.75, 197.67, 120.5,
            "The largest of Roman's first images (released 7 December 2026): 28 fields of view, taken in October 2026 during commissioning, stitched into a mosaic of about 300 million stars around the centre of the Milky Way. Roman will come back to part of this region again and again for its Galactic Bulge Time-Domain Survey.",
            "178.75′ × 197.67′ (2.98° × 3.29°)", "01M8PYYY8JHFNCGTSHXPYW0YYF", "01M8YHP1KXHR8VGPNA6DAGXQP4", 6_009_604,
            RomanCredit + "Alyssa Pagan (STScI), Joseph DePasquale (STScI), Robert L. Hurt (Caltech/IPAC), Dario Fadda (STScI), Maxime Rizzo (NASA-GSFC)"),
        Roman("orion", "Roman: Orion Nebula", ["Roman Orion", "Roman Orion Nebula", "Roman first images"],
            "05 35 25.14", "-05 24 59.5", 101.42, 106.05, 29.9,
            "One of Roman's first images (released 7 December 2026): eight fields of view, taken on 8 October 2026 in an opening in the commissioning schedule, stitched into a view of the Orion Nebula, a busy hub of star and planet formation about 1,400 light-years away.",
            "101.42′ × 106.05′", "01M8PTXZE1G93VD0VKC93WE705", "01M8YFK0EKRK36T3ECFDYEQGRN", 3_550_437,
            RomanCredit + "Joseph DePasquale (STScI), Robert L. Hurt (Caltech/IPAC), Alyssa Pagan (STScI), Dario Fadda (STScI), Maxime Rizzo (NASA-GSFC)"),
    ];

    private static readonly Dictionary<string, DeepLook> ById = All.ToDictionary(l => l.Id, StringComparer.Ordinal);

    public static bool IsId(string? id) => id != null && id.StartsWith(DeepLook.IdPrefix, StringComparison.Ordinal);

    public static DeepLook? Find(string? id) => id != null && ById.TryGetValue(id, out var l) ? l : null;

    /// <summary>
    /// For the sky view: [id, name, RA°, Dec°, width′, height′, PA°, circle] per entry (the layer draws the frame and a
    /// marker; nothing else of the entry is needed there).
    /// </summary>
    public static List<object[]> ForSky() =>
        All.Select(l => new object[]
        {
            l.Id, l.Name, Math.Round(l.RaDeg, 7), Math.Round(l.DecDeg, 7), l.WidthArcmin, l.HeightArcmin, l.PaDeg,
            l.Shape == LookShape.Circle,
        }).ToList();

    /// <summary>"~2.8 MB" for a megabyte or more, else "~310 KB".</summary>
    public static string SizeText(long bytes) =>
        bytes >= 1_000_000
            ? string.Create(CultureInfo.InvariantCulture, $"~{bytes / 1e6:0.0} MB")
            : string.Create(CultureInfo.InvariantCulture, $"~{Math.Max(10, Math.Round(bytes / 1e4) * 10):0} KB");

    /// <summary>"12 36 49.5" → 12.6137 hours.</summary>
    public static double ParseHms(string s)
    {
        var p = s.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (p.Length != 3) throw new FormatException("Expected 'h m s': " + s);
        return double.Parse(p[0], CultureInfo.InvariantCulture) + double.Parse(p[1], CultureInfo.InvariantCulture) / 60
            + double.Parse(p[2], CultureInfo.InvariantCulture) / 3600;
    }

    /// <summary>"-27 47 29.01" → -27.7914 degrees (the sign applies to the whole value, "-00 30 00" too).</summary>
    public static double ParseDms(string s)
    {
        var p = s.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (p.Length != 3) throw new FormatException("Expected '±d m s': " + s);
        bool neg = p[0].StartsWith('-');
        double v = Math.Abs(double.Parse(p[0], CultureInfo.InvariantCulture)) + double.Parse(p[1], CultureInfo.InvariantCulture) / 60
            + double.Parse(p[2], CultureInfo.InvariantCulture) / 3600;
        return neg ? -v : v;
    }
}
