namespace AstroTool.Core.Sky;

/// <summary>A published source for the medicine-wheel data, cited by key.</summary>
public sealed record WheelSource(string Key, string Citation, string Status);

/// <summary>
/// A peripheral cairn as published: its azimuth from the centre of the hub cairn O (true, degrees) and its distance (m).
/// </summary>
public sealed record WheelCairn(string Id, double AzimuthFromHubDeg, double DistanceM, string Source);

/// <summary>
/// One sightline of a wheel: from a backsight cairn over a foresight cairn. <see cref="HorizonAltDeg"/> is the apparent
/// altitude of the horizon in that direction as published (Eddy's "horizontal dip angle"; null = not published).
/// <see cref="PublishedDecDeg"/> is the declination the source derived. <see cref="Claim"/> is the target a scholar proposed
/// (a hypothesis, not a statement of the builders' intent); <see cref="ClaimedBy"/> names who proposed it.
/// <see cref="Derived"/> = the azimuth is our computation from published cairn positions, not a published value.
/// </summary>
public sealed record WheelAlignment(string Id, string From, string To, double AzimuthDeg, double AzimuthErrDeg,
    double? HorizonAltDeg, bool Rising, double? PublishedDecDeg, string? Claim, string? ClaimTarget, string ClaimedBy,
    string Source, bool Derived, string Note);

/// <summary>A wheel with published astronomical studies.</summary>
public sealed record MedicineWheelSite(string Id, string Name, double LatitudeDeg, double LongitudeDeg, double ElevationM,
    string TimeZoneId, string CoordinateSource, IReadOnlyList<WheelCairn> Cairns, IReadOnlyList<WheelAlignment> Alignments,
    string About, IReadOnlyList<string> SourceKeys)
{
    public GeoLocation Where => new(LatitudeDeg, LongitudeDeg, ElevationM);
}

/// <summary>
/// The medicine-wheel data set: only published, peer-reviewed or monograph values, each with its source and page
/// (docs/research/medicine-wheels.md has the reading notes). Nothing here states what the builders intended: every target
/// is a scholar's hypothesis, and the critiques are listed with the claims.
/// <para>
/// Site coordinates are those already public for the National Historic Landmark, at the precision published (Eddy 1974
/// gives 44°49.6′ N, 107°55.3′ W, 9640 ft). No other wheel is included: no published cairn azimuths were read for them.
/// </para>
/// </summary>
public static class MedicineWheelData
{
    public static readonly IReadOnlyList<WheelSource> Sources = new WheelSource[]
    {
        new("Eddy1974", "Eddy, J. A. 1974. Astronomical alignment of the Big Horn Medicine Wheel. Science 184 (4141): 1035–1043.",
            "Read in full (scan of the journal pages). Tables 1 and 2 are the numbers used here."),
        new("Eddy1977a", "Eddy, J. A. 1977. Probing the mystery of the medicine wheels. National Geographic 151 (January 1977; issue and pages as cited by secondary sources, not checked).",
            "Not read here; cited for Moose Mountain (popular account)."),
        new("Eddy1977b", "Eddy, J. A. 1977. Medicine wheels and Plains Indian astronomy. In A. F. Aveni (ed.), Native American Astronomy, 147–170. Austin: University of Texas Press.",
            "Not read here."),
        new("Robinson1980", "Robinson, J. H. 1980. Fomalhaut and cairn D at the Big Horn and Moose Mountain medicine wheels. Archaeoastronomy (Bulletin of the Center for Archaeoastronomy): 15–19 (volume not checked).",
            "Not read here; its claim (cairn pair F–D, Fomalhaut rising, about 1050–1450 CE) is known from secondary summaries only."),
        new("KehoeKehoe1979", "Kehoe, A. B., and T. F. Kehoe. 1979. Solstice-aligned boulder configurations in Saskatchewan. Canadian Ethnology Service Paper 48 (Mercury Series). Ottawa: National Museum of Man.",
            "Not read here."),
        new("Schaefer1986", "Schaefer, B. E. 1986. Atmospheric extinction effects on stellar alignments. Archaeoastronomy (supplement to JHA 17) 10: S32–S42.",
            "Not read here (the site did not answer); summarised by secondary sources as finding no statistical evidence for the stellar alignments at Big Horn, Moose Mountain and Fort Smith."),
        new("Haack1987", "Haack, S. C. 1987. A critical evaluation of medicine wheel astronomy. Plains Anthropologist 32 (115): 77–82.",
            "Not read here."),
        new("Vogt1993", "Vogt, D. 1993. Medicine wheel astronomy. In C. L. N. Ruggles and N. J. Saunders (eds.), Astronomies and Cultures (pages not checked). Niwot: University Press of Colorado.",
            "Not read here."),
        new("Liebmann2002", "Liebmann, M. 2002. Demystifying the Big Horn Medicine Wheel. Plains Anthropologist 47 (180) (pages not checked).",
            "Not read here."),
        new("Grey1963", "Grey, D. 1963. [Report of the 1958 survey of the Big Horn Medicine Wheel site]. Plains Anthropologist 8: 27 (as cited by Eddy 1974, ref. 1).",
            "Not read here; its 1958 survey and the tree-ring date (A.D. 1760, cairn F) are quoted by Eddy 1974."),
        new("Merriot2014", "Merriot, I. T. Fisher-Herriges. 2014. Exploratory research of the Big Horn Medicine Wheel acting as an Indigenous place-based pedagogical instrument for learning sky-earth relationships, skywatching fundamentals, and celestial mechanics. PhD dissertation, American Studies, Montana State University. https://scholarworks.montana.edu/handle/1/9132",
            "Abstract read; the full text could not be downloaded in this session (the repository refused requests), so her measurements are not yet in the data."),
        new("USFS-HPP", "USDA Forest Service, Bighorn National Forest. Medicine Wheel / Medicine Mountain National Historic Landmark (web page, updated 2026) and the Historic Preservation Plan (1996) signed by the Medicine Wheel Alliance, the Medicine Wheel Coalition, Big Horn County, the Forest, the FAA, the Wyoming SHPO and the ACHP.",
            "Page read; the plan itself not read."),
        new("Chapman2019", "Chapman, F. 2019. Medicine Wheel. WyoHistory.org (Wyoming State Historical Society).",
            "Read."),
    };

    /// <summary>The Bighorn (Big Horn) Medicine Wheel, Medicine Wheel / Medicine Mountain National Historic Landmark, Wyoming.</summary>
    public static readonly MedicineWheelSite Bighorn = new(
        "bighorn", "Bighorn Medicine Wheel (Medicine Wheel / Medicine Mountain NHL), Wyoming",
        44 + 49.6 / 60, -(107 + 55.3 / 60), 2940, "America/Denver",
        "Eddy 1974, p. 1035: 44°49.6′ N, 107°55.3′ W, about 9640 ft (2940 m): the published National Historic Landmark position",
        new WheelCairn[]
        {
            // Azimuth of each cairn's centre from the centre of O: Eddy 1974 Table 2, his 1972 column (p. 1042);
            // distance: Table 1, "Separation" (p. 1038). The 1917 (Stockwell) and 1958 (Grey) azimuths agree within 1°–8°.
            new("A", 17, 12.4, "Eddy 1974 Tables 1–2"),
            new("B", 84, 12.3, "Eddy 1974 Tables 1–2"),
            new("C", 129, 12.5, "Eddy 1974 Tables 1–2"),
            new("D", 169, 12.9, "Eddy 1974 Tables 1–2"),
            new("E", 235, 13.4, "Eddy 1974 Tables 1–2"),
            new("F", 295, 12.1, "Eddy 1974 Tables 1–2"),
        },
        new WheelAlignment[]
        {
            // Eddy 1974 Table 1 (p. 1038). His survey uncertainty is ±1.5° in alignment (cairn reference points ±15 cm; p. 1037).
            new("EO", "E", "O", 55.0, 1.5, 0.18, true, 23.6, "June solstice sunrise", "sun-rise", "Eddy 1974",
                "Eddy 1974, Table 1, p. 1038", false, "Eddy watched the solstice sunrise over O from E on 20–22 June 1972/73 (Figs. 4, 5)."),
            new("CO", "C", "O", 308.6, 1.5, -0.25, false, 25.5, "June solstice sunset", "sun-set", "Eddy 1974",
                "Eddy 1974, Table 1, p. 1038", false, "2.1° in declination from the solstice; C is a widely spread cairn (p. 1037)."),
            new("AO", "A", "O", 196.5, 1.5, -0.5, false, -43.8, null, null, "Eddy 1974",
                "Eddy 1974, Table 1, p. 1038", false, "No target found by Eddy."),
            new("BO", "B", "O", 263.6, 1.5, -1.0, false, -5.7, null, null, "Eddy 1974",
                "Eddy 1974, Table 1, p. 1038", false, "No target found by Eddy."),
            new("DO", "D", "O", 348.5, 1.5, -0.2, false, 43.4, null, null, "Eddy 1974",
                "Eddy 1974, Table 1, p. 1038", false, "Eddy (p. 1041): perhaps a crude attempt (11.5° error) to mark the celestial pole, or a later addition."),
            new("FO", "F", "O", 114.5, 1.5, 1.9, true, -15.7, "Sirius rising", "hip:32349", "Eddy 1974",
                "Eddy 1974, Table 1, p. 1038", false, "Toward Medicine Mountain's summit: the horizon stands 1.9° high."),
            new("FA", "F", "A", 65, 1.5, -0.6, true, 16.6, "Aldebaran rising (heliacal, near the June solstice)", "hip:21421", "Eddy 1974",
                "Eddy 1974, Table 1, p. 1038", false, "The basis of Eddy's dating: Aldebaran rising 11° before the solstice Sun about A.D. 1700 (A.D. 1500–1900), pp. 1040–1041."),
            new("FB", "F", "B", 99, 1.5, 0, true, -6.7, "Rigel rising", "hip:24436", "Eddy 1974",
                "Eddy 1974, Table 1, p. 1038", false, "Rigel rose heliacally about one lunar month after Aldebaran, Sirius a month later (p. 1040)."),
            new("EB", "E", "B", 69, 1.5, -0.4, true, 14.1, "Aldebaran rising (alternative)", "hip:21421", "Eddy 1974",
                "Eddy 1974, Table 1, p. 1038", false, "Eddy's alternative to FA: within 4° of Aldebaran (p. 1040)."),
            // Robinson's F–D line. His paper was not read: the azimuth below is ours, from Eddy's cairn positions (the same
            // construction reproduces Eddy's FA 065° and FB 099° to 0.4°), and no horizon altitude is published for it.
            new("FD", "F", "D", 142.9, 2.0, null, true, null, "Fomalhaut rising", "hip:113368", "Robinson 1980",
                "Robinson 1980 (claim, via secondary sources); azimuth derived from Eddy 1974 Tables 1–2", true,
                "Azimuth computed here from Eddy's cairn positions, not Robinson's published value; check against Robinson 1980."),
        },
        "Sacred to many nations (among them Crow, Eastern Shoshone, Northern Arapaho, Northern Cheyenne, Lakota and others), " +
        "still used for ceremony, and managed by the Bighorn National Forest under a Historic Preservation Plan (1996) agreed with " +
        "tribal consulting parties. Most artifacts date to about 900–1800 CE; the only published date for the wheel is a tree-ring " +
        "date of A.D. 1760 for wood in cairn F (Grey; Eddy 1974 p. 1035). Mountain-wide use spans about 7,000 years (Chapman 2019).",
        new[] { "Eddy1974", "Robinson1980", "Schaefer1986", "Haack1987", "Vogt1993", "Liebmann2002", "Grey1963", "Merriot2014", "USFS-HPP", "Chapman2019" });

    public static readonly IReadOnlyList<MedicineWheelSite> Sites = new[] { Bighorn };

    public static WheelSource? Source(string key) => Sources.FirstOrDefault(s => s.Key == key);
}
