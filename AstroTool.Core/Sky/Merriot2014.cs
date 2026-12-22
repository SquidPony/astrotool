namespace AstroTool.Core.Sky;

/// <summary>One finding or statement of Merriot 2014, paraphrased (not quoted), with its printed page.</summary>
public sealed record MerriotClaim(string Key, string Text, string Page);

/// <summary>
/// One row of Merriot 2014 Table 6.1 (p. 161), "The Zenith Position of the Star Capella from 3000 BC to 6000 AD":
/// <see cref="ZenithAltDeg"/> is her column "Zenith above the Wheel" and <see cref="NorthAltDeg"/> her column
/// "Altitude above N horizon", both in degrees (her values are degrees and arcminutes). <see cref="Year"/> is the
/// astronomical year (her "3000 BC" read as historical 3000 BC = −2999).
/// </summary>
public sealed record MerriotCapellaRow(int Year, string Label, double ZenithAltDeg, double NorthAltDeg);

/// <summary>
/// A star placed on the Wheel in Merriot 2014 Image 6.7 (p. 160), "Stars That Will Be North Pole Stars".
/// <see cref="FigureAngleDeg"/>: its position angle around the hub in that figure, clockwise from the figure's top,
/// read here from the printed figure (about ±2°; the figure has no stated orientation). <see cref="Basis"/> says where
/// the placement is stated.
/// </summary>
public sealed record MerriotPoleStar(string Id, string Name, double FigureAngleDeg, string Basis);

/// <summary>
/// An outlying stone circle reported by Grinnell (1922) as redrawn in Merriot 2014 Image 5.3 (p. 122; arrows by
/// R. F. Bargatze, 2009): the distance printed on the figure (feet, from the hub) and its direction read here from the
/// drawing (approximate: the drawing is not to scale, about ±5°). The outliers are no longer present (p. 105).
/// </summary>
public sealed record MerriotOutlier(string Label, double DistanceFt, double ApproxAzimuthDeg);

/// <summary>Capella at an epoch at a latitude: declination of date and its two culminations.</summary>
public sealed record CapellaCulmination(int Year, double DecDeg, double ZenithDistanceDeg, double UpperAltDeg,
    double LowerTrueAltDeg, double? LowerApparentAltDeg);

/// <summary>A star's nearest approach to the north celestial pole, and its ecliptic coordinates (J2000).</summary>
public sealed record PoleApproach(CatalogStar Star, double Year, double MinPolarDistanceDeg, double EclLonDeg, double EclLatDeg);

/// <summary>
/// A star of Image 6.7 set on the Wheel as a mirror of the sky around the ecliptic pole: <see cref="WheelAzDeg"/> is
/// where it falls when Deneb is put on cairn E (Merriot p. 148) and the others keep their ecliptic-longitude
/// differences, mirrored; nearest surveyed cairn and the offset. <see cref="FigureResidualDeg"/>: the figure's angle
/// minus the mirrored ecliptic longitude after the best rotation (how closely Image 6.7 follows the sky).
/// </summary>
public sealed record PoleRingRow(MerriotPoleStar Entry, PoleApproach Approach, double WheelAzDeg, string NearestCairn,
    double CairnOffsetDeg, double FigureResidualDeg);

/// <summary>A wheel's star lines against their claimed stars at one epoch: RMS and largest |Δδ|.</summary>
public sealed record StarLineFit(int Year, double RmsDeg, double MaxAbsDeg, string WorstLine);

/// <summary>
/// Dr. Ivy T. Fisher-Herriges Merriot, 2014, "Exploratory research of the Big Horn Medicine Wheel acting as an
/// Indigenous place-based pedagogical instrument …", PhD dissertation, American Studies, Montana State University
/// (232 pp.): the facts and numbers she published, with printed page numbers, and the engine's side of each comparison
/// she makes. Her text is not reproduced; the reading notes are in docs/research/medicine-wheels.md, "Merriot 2014".
/// <para>She published no new azimuth table: her lines are Eddy's cairns (1974, from the 1958 WAS survey) with
/// Robinson's targets (Image 5.4), and she sends the details of her northern-horizon work to a later paper (p. 131).
/// She makes no claim about the builders' purpose (abstract; p. 172). Where the engine differs from a printed number,
/// both are shown and the difference is an open question for her (PROGRESS.md), never a correction.</para>
/// </summary>
public static class Merriot2014
{
    private const double Deg = Math.PI / 180;

    /// <summary>Her latitude of the Wheel, 44°49′32″ N (p. 135). She gives no longitude.</summary>
    public const double LatitudeDeg = 44 + 49 / 60.0 + 32 / 3600.0;

    /// <summary>Her length of the precession cycle, 24,000 years, "with the ancient Vedic sources" (note 46, p. 207; also pp. 35, 147).</summary>
    public const double PrecessionCycleYears = 24000;

    /// <summary>Her "the seasons add a day forward every 66.6 years" (pp. 35, 148, 165).</summary>
    public const double YearsPerDayOfSeasonShift = 66.6;

    /// <summary>Capella's "ecliptic latitude", her angular separation from the centre of the precessional circle: 22.53° (p. 133).</summary>
    public const double CapellaEclipticLatitudeDeg = 22.53;

    /// <summary>Capella's proper motion as she gives it: 0.0752″/yr in RA and 0.4268″/yr in declination (p. 133; sign not given).</summary>
    public const double CapellaPmRaArcsec = 0.0752, CapellaPmDecArcsec = 0.4268;

    /// <summary>
    /// Her epoch of the last alignment, "1100AD +/- 100 as suggested by Robinson" (p. 23), and "circa AD 1000" (note 204, p. 221).
    /// </summary>
    public const int LastAlignedYear = 1100, LastAlignedPlusMinus = 100, LastUpdatedYear = 1000;

    /// <summary>Fries 1980's refraction-adjusted date for Eddy's alignments, AD 1270, as reported by her (p. 118).</summary>
    public const int FriesYear = 1270;

    /// <summary>Wheel size as she describes it: about 85 ft across (p. 8); the rim 40 ft from the centre (p. 31).</summary>
    public const double AcrossFt = 85, RimFromCentreFt = 40;

    /// <summary>
    /// Eddy's description of cairn E (1974 p. 1035): about 4 m outside a rim about 25 m across, i.e. about 16.5 m from
    /// the hub against 12.5 m: ratio ≈ 1.32. (His Table 1 separation for E→O is 13.4 m, measured between his reference
    /// points.) Used for her Deneb proportion (p. 148).
    /// </summary>
    public const double EddyEOutsideRatio = (12.5 + 4) / 12.5;

    /// <summary>Table 6.1 (p. 161), as printed.</summary>
    public static readonly IReadOnlyList<MerriotCapellaRow> CapellaTable = new MerriotCapellaRow[]
    {
        new(-2999, "3000 BC", 70 + 6 / 60.0, -(19 + 15 / 60.0)),
        new(-1999, "2000 BC", 75 + 31.5 / 60, -(13 + 45.5 / 60)),
        new(-999, "1000 BC", 80 + 34.5 / 60, -(8 + 38 / 60.0)),
        new(1, "AD 1", 84 + 55 / 60.0, -(4 + 14 / 60.0)),
        new(500, "AD 500", 86 + 4.5 / 60, -(2 + 26 / 60.0)),
        new(1000, "AD 1000", 87 + 59 / 60.0, -(57 / 60.0)),
        new(2000, "AD 2000", 87 + 35.5 / 60, 1 + 11 / 60.0),
        new(3000, "AD 3000", 87 + 31 / 60.0, 1 + 12.5 / 60),
        new(3800, "AD 3800 (her: closest to zenith)", 88 + 41 / 60.0, 8 / 60.0),
        new(4000, "AD 4000 (her: Vega and Capella on the meridian)", 88 + 12.5 / 60, 52.5 / 60),
        new(4500, "AD 4500", 86 + 48 / 60.0, -(2 + 20 / 60.0)),
        new(5000, "AD 5000", 85, -(4 + 7 / 60.0)),
        new(6000, "AD 6000", 80 + 4 / 60.0, -(8 + 3.5 / 60)),
    };

    /// <summary>
    /// Image 6.7 (p. 160): the stars she places on the rim (and Deneb on the outlying small circle, p. 148). Angles
    /// read here from the printed figure: star-marker centroids about the hub (pixel measurement of a 2800-px render).
    /// </summary>
    public static readonly IReadOnlyList<MerriotPoleStar> PoleStars = new MerriotPoleStar[]
    {
        new("hip:91262", "Vega", 1.0, "Image 6.7"),
        new("hip:79992", "τ Herculis", 63.6, "Image 6.7"),
        new("hip:68756", "Thuban", 128.1, "Image 6.7"),
        new("hip:11767", "Polaris", 199.9, "Image 6.7"),
        new("hip:108917", "Kurhah (ξ Cephei; her \"Kuhrah\")", 260.9, "Image 6.7"),
        new("hip:105199", "Alderamin", 274.0, "Image 6.7"),
        new("hip:102098", "Deneb", 306.6, "Image 6.7; text p. 148: Deneb sits in the small circle of stones (cairn E)"),
    };

    /// <summary>Image 5.3 (p. 122): Grinnell's outlying stone circles, distances as printed, directions read from the drawing.</summary>
    public static readonly IReadOnlyList<MerriotOutlier> Outliers = new MerriotOutlier[]
    {
        new("NNE", 110, 13), new("ESE", 107, 121), new("S", 71, 181), new("SSW", 95, 192),
        new("W", 277, 265), new("NW", 114, 301),
    };

    /// <summary>Her findings and statements, paraphrased, with printed pages (the card's list).</summary>
    public static readonly IReadOnlyList<MerriotClaim> Claims = new MerriotClaim[]
    {
        new("method", "Five seasons of night observing at the Wheel (2009–2014; first instrumental work summer 2011): naked eye, binoculars, surveyor's transit, GPS, compass, an 8-inch Meade telescope (altitude–azimuth of stars) and landscape astrophotography; photographs since about 1905 compared; oral histories; Native Science alongside Western science.", "abstract; pp. 23, 131"),
        new("solstice", "Confirms Eddy's solstice-sunrise line (E over O); the most distinguishable and uncontested alignment.", "pp. 23, 85"),
        new("robinson", "Her field work supported Robinson's, not Eddy's, heliacal star positions: last aligned about AD 1100 ± 100 (also \"circa AD 1000\"). Robinson's figure (1000–1100 A.D.): F–A Pleiades, E–B Aldebaran, F–B Spica, F–O Sirius, F–D Fomalhaut, plus the solstice lines.", "p. 23; Image 5.4 p. 123; note 204 p. 221"),
        new("fries", "Fries (1980) adjusted Eddy's dating for refraction and got AD 1270.", "p. 118"),
        new("capella", "Capella is the only bright star overhead: a zenith star that also skims the northern horizon, changing less than 3° in zenith altitude between AD 500 and 4500 (Table 6.1); Eddy missed it by treating it as circumpolar.", "pp. 115–116, 132–133, Table 6.1 p. 161"),
        new("dip", "The northern horizon seen from the Wheel lies below 0° altitude; Capella's lowest point (lower culmination) is right above the centre of the dip, which would not happen if the Wheel stood a little to either side; details to a later paper.", "pp. 131, 132"),
        new("vega", "About AD 4000 Capella and Vega lie on the meridian together, Capella at the zenith and Vega at the northern horizon.", "p. 134; Image 6.1 p. 156; Table 6.1"),
        new("sweet", "The latitude (about 45°) is a \"sweet spot\": a zenith star stays near the zenith longest, and a star's rising point moves more along the horizon over precession than at the equator.", "p. 135"),
        new("pole", "The rim, cairns and outlying circle mirror the circle of north pole stars around the ecliptic pole (the precession circle): Polaris, Thuban, τ Herculis, Vega, Deneb, Alderamin, Kurhah; Deneb sits in the small outlying circle at its proportional distance; the flattened side of the rim is needed for the match. The Wheel is a mirror image of the sky.", "pp. 147–149; Images 6.6, 6.7 p. 160"),
        new("segments", "The 28 unevenly spaced spokes correspond to the 28 lunar stations (asterism-based divisions of the sky; Indian nakshatras, Chinese/Korean xiu): large and small sections match; \"needs the angular mathematical details carefully studied\" (no spoke azimuths published).", "pp. 138–142; Image 6.2 p. 157"),
        new("outliers", "Grinnell's 1922 outlying stone circles (now gone) were long-baseline sighting posts; one aligns with the middle and easternmost cairns and a sharp ridge edge 180° opposite (measured with M. Fulton, 21 September 2009).", "pp. 104–105, 137–138; note 144 p. 216; Image 5.3"),
        new("design", "Table 6.2 lists the astronomical function of each design element (zenith star, true north, solstices, equation of time from the flattened rim, moon stations, precession…), marking each yes / possible / unknown.", "Table 6.2 p. 162"),
        new("precession", "She takes the precession cycle as 24,000 years (Vedic sources) and the seasons as shifting a day every 66.6 years.", "note 46 p. 207; pp. 35, 148"),
        new("notclaimed", "She makes no conclusion about the builders' purpose, only about the Wheel's possible pedagogical uses in its Place; there is little ethnographic and no archaeological evidence that it was built for teaching.", "abstract; pp. 34, 152, 171–172"),
        new("dating", "No one knows the Wheel's age; she follows the Majorville wheel's dates (about 3200 BC, Calder 1977) for the antiquity of the design, and notes a hearth date of about 4350 BP twenty feet from the rim.", "pp. 36, 106"),
    };

    // ---- Engine side ----

    /// <summary>Mean place of date (long-term precession of Vondrák et al. 2011, with space motion) at a Julian epoch.</summary>
    public static (double RaDeg, double DecDeg) MeanOfDate(CatalogStar s, double epj)
    {
        var (ra, de) = s.PositionAt(epj - 2000);
        double cr = Math.Cos(ra * Deg), sr = Math.Sin(ra * Deg), cd = Math.Cos(de * Deg), sd = Math.Sin(de * Deg);
        double vx = cd * cr, vy = cd * sr, vz = sd;
        var m = Precession.Matrix(epj);
        double x = m[0] * vx + m[1] * vy + m[2] * vz, y = m[3] * vx + m[4] * vy + m[5] * vz, z = m[6] * vx + m[7] * vy + m[8] * vz;
        double a = Math.Atan2(y, x) / Deg;
        return ((a + 360) % 360, Math.Asin(Math.Clamp(z, -1, 1)) / Deg);
    }

    /// <summary>Julian epoch of the middle of an astronomical year.</summary>
    public static double Epoch(double year) => year + 0.5;

    /// <summary>
    /// Capella's culminations at a latitude in an astronomical year: zenith distance at upper culmination (+ = south of
    /// the zenith), upper altitude (90° − |z|), lower-culmination altitude above the north point (true, and apparent
    /// with refraction at <paramref name="pressureHPa"/> when within 2° of the horizon).
    /// </summary>
    public static CapellaCulmination Capella(int year, double latDeg, double pressureHPa)
    {
        var cap = SkyCatalog.Star("hip:24608") ?? throw new InvalidOperationException("Capella missing from the catalogue");
        double dec = MeanOfDate(cap, Epoch(year)).DecDeg;
        double z = latDeg - dec, lower = dec + latDeg - 90;
        double? app = lower > -2 ? lower + Archaeo.RefractionForTrue(lower, pressureHPa) : null;
        return new CapellaCulmination(year, dec, z, 90 - Math.Abs(z), lower, app);
    }

    /// <summary>Ecliptic longitude and latitude (J2000 mean ecliptic and equinox) of a catalogue star.</summary>
    public static (double LonDeg, double LatDeg) EclipticJ2000(CatalogStar s)
    {
        double cr = Math.Cos(s.RaDeg * Deg), sr = Math.Sin(s.RaDeg * Deg), cd = Math.Cos(s.DecDeg * Deg), sd = Math.Sin(s.DecDeg * Deg);
        return Precession.EclipticOfDate(new[] { cd * cr, cd * sr, sd }, 2000);
    }

    /// <summary>
    /// When a star comes nearest the north celestial pole between <paramref name="fromYear"/> and <paramref name="toYear"/>
    /// (long-term precession and space motion): a 100-year scan refined to a year. The default window is one precession
    /// cycle (10,000 BCE to 15,800 CE), so each star's one approach in the cycle is found.
    /// </summary>
    public static PoleApproach ClosestToPole(CatalogStar s, double fromYear = -10000, double toYear = 15800)
    {
        double Pd(double y) => 90 - MeanOfDate(s, Epoch(y)).DecDeg;
        double best = fromYear, bestPd = double.MaxValue;
        for (double y = fromYear; y <= toYear; y += 100)
        {
            double p = Pd(y);
            if (p < bestPd) (best, bestPd) = (y, p);
        }
        // Golden-section refinement within ±100 years.
        double a = best - 100, b = best + 100, g = (Math.Sqrt(5) - 1) / 2;
        double c = b - g * (b - a), d = a + g * (b - a);
        while (b - a > 0.5)
        {
            if (Pd(c) < Pd(d)) b = d; else a = c;
            c = b - g * (b - a); d = a + g * (b - a);
        }
        double yr = (a + b) / 2;
        var (lon, lat) = EclipticJ2000(s);
        return new PoleApproach(s, yr, Pd(yr), lon, lat);
    }

    /// <summary>
    /// Image 6.7 tested against the sky: each star's nearest approach to the pole; where it falls on the Wheel when Deneb
    /// is on cairn E (p. 148) and the others keep their ecliptic-longitude differences in mirror image (clockwise on the
    /// ground = decreasing ecliptic longitude, as in her figure), the nearest cairn of <paramref name="site"/>; and the
    /// figure's own angles against the mirrored longitudes after the best rotation (returned with it).
    /// </summary>
    public static (List<PoleRingRow> Rows, double FigureRotationDeg, double WheelRotationDeg) PoleRing(MedicineWheelSite site)
    {
        var entries = PoleStars.Select(p => (Entry: p, Star: SkyCatalog.Star(p.Id) ?? throw new InvalidOperationException(p.Id + " missing"))).ToList();
        var approaches = entries.Select(e => ClosestToPole(e.Star)).ToList();
        // Figure rotation: circular mean of (figure angle + λ).
        double sx = 0, sy = 0;
        for (int i = 0; i < entries.Count; i++)
        {
            double t = (entries[i].Entry.FigureAngleDeg + approaches[i].EclLonDeg) * Deg;
            sx += Math.Cos(t); sy += Math.Sin(t);
        }
        double figRot = (Math.Atan2(sy, sx) / Deg + 360) % 360;
        int iDeneb = entries.FindIndex(e => e.Entry.Id == "hip:102098");
        double eAz = site.Cairns.First(c => c.Id == "E").AzimuthFromHubDeg;
        double wheelRot = (eAz + approaches[iDeneb].EclLonDeg) % 360;
        var rows = new List<PoleRingRow>();
        for (int i = 0; i < entries.Count; i++)
        {
            double az = ((wheelRot - approaches[i].EclLonDeg) % 360 + 360) % 360;
            var nearest = site.Cairns.OrderBy(c => Math.Abs(MedicineWheels.Wrap180(c.AzimuthFromHubDeg - az))).First();
            double resid = MedicineWheels.Wrap180(entries[i].Entry.FigureAngleDeg - (figRot - approaches[i].EclLonDeg));
            rows.Add(new PoleRingRow(entries[i].Entry, approaches[i], az, nearest.Id,
                MedicineWheels.Wrap180(az - nearest.AzimuthFromHubDeg), resid));
        }
        return (rows, figRot, wheelRot);
    }

    /// <summary>
    /// Deneb's proportion (p. 148): its angular distance from the ecliptic pole over the radius of the precession circle
    /// (the obliquity at J2000).
    /// </summary>
    public static double DenebRatio()
    {
        var deneb = SkyCatalog.Star("hip:102098")!;
        return (90 - EclipticJ2000(deneb).LatDeg) / Precession.MeanObliquityDeg(2000);
    }

    /// <summary>
    /// The lowest point of a skyline between west and east through north (azimuths 270°–90°), and the centre of the dip:
    /// the middle of the azimuth span, around the lowest point, where the skyline stays within <paramref name="withinDeg"/>
    /// of the minimum.
    /// </summary>
    public static (double LowestAzDeg, double LowestAltDeg, double CentreAzDeg, double SpanDeg) NorthernDip(HorizonProfile p, double withinDeg = 0.5)
    {
        double bestAz = 0, bestAlt = double.MaxValue;
        for (double a = -90; a <= 90; a += 0.1)
        {
            double alt = p.AltitudeAt((a + 360) % 360);
            if (alt < bestAlt) (bestAz, bestAlt) = (a, alt);
        }
        double lo = bestAz, hi = bestAz;
        while (lo > -90 && p.AltitudeAt((lo - 0.1 + 360) % 360) <= bestAlt + withinDeg) lo -= 0.1;
        while (hi < 90 && p.AltitudeAt((hi + 0.1 + 360) % 360) <= bestAlt + withinDeg) hi += 0.1;
        double centre = (lo + hi) / 2;
        return ((bestAz + 360) % 360, bestAlt, (centre + 360) % 360, hi - lo);
    }

    /// <summary>
    /// Vega and Capella on the meridian together: the astronomical year (between the bounds) when their right ascensions
    /// of date differ by exactly 180°, and, in a given year, Vega's altitude and azimuth when Capella culminates.
    /// </summary>
    public static double? MeridianOpposition(CatalogStar a, CatalogStar b, int fromYear, int toYear)
    {
        double F(double y) => MedicineWheels.Wrap180(MeanOfDate(a, Epoch(y)).RaDeg - MeanOfDate(b, Epoch(y)).RaDeg - 180);
        double prev = F(fromYear);
        for (int y = fromYear + 10; y <= toYear; y += 10)
        {
            double cur = F(y);
            if (Math.Sign(cur) != Math.Sign(prev) && Math.Abs(cur - prev) < 90)
            {
                double lo = y - 10, hi = y;
                for (int i = 0; i < 40; i++) { double m = (lo + hi) / 2; if (Math.Sign(F(m)) == Math.Sign(prev)) lo = m; else hi = m; }
                return (lo + hi) / 2;
            }
            prev = cur;
        }
        return null;
    }

    /// <summary>Altitude and azimuth (true, degrees) of <paramref name="b"/> at the moment <paramref name="a"/> culminates (upper).</summary>
    public static (double AltDeg, double AzDeg) WhenCulminates(CatalogStar a, CatalogStar b, double latDeg, int year)
    {
        var (raA, _) = MeanOfDate(a, Epoch(year));
        var (raB, decB) = MeanOfDate(b, Epoch(year));
        return Archaeo.HorizonOf(decB, raA - raB, latDeg);
    }

    /// <summary>
    /// How far a star's rising point (true horizon, no refraction) moves between two epochs at a latitude, degrees of
    /// azimuth (null if it does not rise at one of them): her latitude argument (p. 135).
    /// </summary>
    public static double? RisingShift(CatalogStar s, double latDeg, int year1, int year2)
    {
        var a = Archaeo.AzimuthAt(MeanOfDate(s, Epoch(year1)).DecDeg, latDeg, 0, true);
        var b = Archaeo.AzimuthAt(MeanOfDate(s, Epoch(year2)).DecDeg, latDeg, 0, true);
        return a is { } x && b is { } y ? Math.Abs(y - x) : null;
    }

    /// <summary>
    /// The period of the general precession in longitude at J2000 under the app's model (years per 360°) and the drift of
    /// the seasons against the stars it implies (years per day of the tropical year).
    /// </summary>
    public static (double PeriodYears, double YearsPerDay) ModelPrecession()
    {
        // Ecliptic longitude of a fixed direction, a century either side of J2000.
        double[] v = { 1, 0.2, 0.1 };
        double l0 = Precession.EclipticOfDate(v, 1950).LonDeg, l1 = Precession.EclipticOfDate(v, 2050).LonDeg;
        double rate = MedicineWheels.Wrap180(l1 - l0) / 100; // degrees per year
        double period = 360 / rate;
        double daysPerYear = rate / 360 * 365.2422;
        return (period, 1 / daysPerYear);
    }

    /// <summary>
    /// Robinson's test as she describes it (p. 118): the epoch at which all the star lines fit their stars together.
    /// For each epoch, the RMS and largest |Δδ| of the lines whose claimed target is a star (lines listed in
    /// <paramref name="exclude"/>, by id such as "FA", are left out).
    /// </summary>
    public static List<StarLineFit> FitStarLines(MedicineWheelSite site, int fromYear, int toYear, int step,
        WheelHorizonMode mode = WheelHorizonMode.Published, HorizonProfile? profile = null, IReadOnlyCollection<string>? exclude = null)
    {
        var rows = new List<StarLineFit>();
        for (int y = fromYear; y <= toYear; y += step)
        {
            var lines = MedicineWheels.Reduce(site, MedicineWheels.JuneSolstice(y), mode, profile);
            var offs = lines.Where(l => l.Line.ClaimTarget is { } id && id.StartsWith("hip:", StringComparison.Ordinal)
                    && exclude?.Contains(l.Line.Id) != true)
                .Select(l => (l.Line, Off: l.Targets.First(t => t.Target.Id == l.Line.ClaimTarget).OffsetDeg)).ToList();
            if (offs.Count == 0) continue;
            var worst = offs.OrderByDescending(o => Math.Abs(o.Off)).First();
            rows.Add(new StarLineFit(y, Math.Sqrt(offs.Average(o => o.Off * o.Off)), Math.Abs(worst.Off), worst.Line.From + worst.Line.To));
        }
        return rows;
    }
}
