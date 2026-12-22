namespace AstroTool.Core.Sky;

/// <summary>A star group of MUL.APIN as used in its schemes, with the stars that stand for it in a computation.</summary>
/// <param name="Name">English name (Oracc GKAB translation of Mul-Apin 1).</param>
/// <param name="Written">Transliteration.</param>
/// <param name="Hips">Hipparcos numbers of the stars computed for it (our choice, see <see cref="MulApin"/>).</param>
/// <param name="Stars">Those stars in words.</param>
/// <param name="Uncertain">The identification itself is queried in the sources (Hunger &amp; Pingree 1989).</param>
public sealed record MulApinGroup(string Name, string Written, int[] Hips, string Stars, bool Uncertain = false)
{
    public IEnumerable<CatalogStar> CatalogStars =>
        Hips.Select(h => SkyCatalog.Star("hip:" + h.ToString(System.Globalization.CultureInfo.InvariantCulture)))
            .Where(s => s != null)!;
}

/// <summary>One dated heliacal rising of MUL.APIN I ii 36 – iii 12 (Oracc lines 78–101).</summary>
public sealed record MulApinRising(int Line, int Month, int Day, MulApinGroup Group)
{
    /// <summary>Days from the ideal vernal equinox (I 15) in the 360-day ideal year.</summary>
    public int IdealDaysFromEquinox => ((Month - 1) * 30 + Day - 1 - 14 + 540) % 360 - 180;
}

/// <summary>One ziqpu pair of MUL.APIN I iv 10–30 (Oracc lines 149–173): when <paramref name="Culminating"/> stands in
/// the middle of the sky, <paramref name="Rising"/> rises.</summary>
public sealed record MulApinZiqpu(int Line, int Month, int Day, string Part, MulApinGroup Culminating, MulApinGroup Rising,
    string? Note = null);

/// <summary>A computed heliacal rising against the text.</summary>
/// <param name="ComputedDays">Days after the true vernal equinox of the computed first morning visibility; null if the
/// star never rises or never sets there (circumpolar or never above the horizon).</param>
/// <param name="TextDays">The text's date as days after the vernal equinox (ideal days × 365.2422/360).</param>
/// <param name="Star">The star that rises first among the group's stars.</param>
public sealed record MulApinRisingResult(MulApinRising Entry, double? ComputedDays, double TextDays, CatalogStar? Star,
    double ArcusVisionisDeg)
{
    public double? Residual => ComputedDays is { } c ? MulApin.Wrap(c - TextDays) : null;
}

/// <summary>Root-mean-square residuals of one epoch and latitude.</summary>
public sealed record MulApinFit(int Year, double LatitudeDeg, double Rms, double Mean, double RmsFreeOffset, int Count);

/// <summary>
/// MUL.APIN's own schemes: the dated heliacal risings in the ideal calendar and the ziqpu pairs, and a comparison with
/// computed risings at a chosen epoch and latitude.
/// <para><b>Text.</b> Oracc GKAB, Mul-Apin 1 (Q002715), lines 78–101 (risings) and 149–173 (ziqpu), CC BY-SA 3.0; the
/// edition of record is Hunger &amp; Steele 2018 (I ii 36 – iii 12, I iv 10–30). The ideal year has 12 months of 30 days;
/// the text puts the summer solstice (day 4 minas, night 2), the autumn equinox and the winter solstice on IV 15,
/// VII 15 and X 15 (lines 84, 91, 96), so the vernal equinox is I 15.</para>
/// <para><b>Stars.</b> The groups are identified as in Hunger &amp; Pingree 1989 / Hunger &amp; Steele 2018 (the
/// layer's data, wwwroot/data/mulapin.json). Which star of a group is computed is our choice: a group is taken to
/// appear when the first of the listed stars appears (usually its brightest or leading stars). Other authors chose
/// differently; Schaefer (2007) and de Jong (2007) are the studies of this list to compare with.</para>
/// <para><b>Model.</b> Classical arcus visionis (as <see cref="Heliacal.Find"/>): the star at true altitude 0°, the Sun
/// (no refraction) at least AV below the horizon, AV by magnitude (<see cref="Heliacal.DefaultArcusVisionis"/>) plus a
/// user offset. Computed day by day through a year counted from the true vernal equinox, with the star's mean place of
/// date (Vondrák precession and the catalogue's space motion) and the Sun on a Kepler orbit with Meeus's e and
/// longitude of perihelion for the epoch: fast enough to scan epochs and latitudes; it agrees with
/// <see cref="Heliacal.Find"/> to within a day (DECISIONS.md).</para>
/// </summary>
public static class MulApin
{
    // Groups (identifications: wwwroot/data/mulapin.json and its sources).
    private static readonly MulApinGroup Hireling = new("Hireling", "LU₂.ḪUN.GA₂", new[] { 9884 }, "α Ari (Hamal)");
    private static readonly MulApinGroup Crook = new("Crook", "GAM₃", new[] { 24608 }, "α Aur (Capella)");
    private static readonly MulApinGroup Bristle = new("Bristle", "MUL.MUL", new[] { 17702 }, "η Tau (Alcyone, Pleiades)");
    private static readonly MulApinGroup Jaw = new("Bull's Jaw", "is lê", new[] { 21421 }, "α Tau (Aldebaran)");
    private static readonly MulApinGroup Shepherd = new("True Shepherd of Anu", "SIPA.ZI.AN.NA", new[] { 27989 }, "α Ori (Betelgeuse)");
    private static readonly MulApinGroup GreatTwins = new("Great Twins", "MAŠ.TAB.BA.GAL.GAL", new[] { 36850, 37826 }, "α, β Gem");
    private static readonly MulApinGroup SmallTwins = new("Small Twins", "MAŠ.TAB.BA.TUR.TUR", new[] { 34088, 35350 }, "ζ, λ Gem");
    private static readonly MulApinGroup Crab = new("Crab", "AL.LUL", new[] { 40526 }, "β Cnc");
    private static readonly MulApinGroup Arrow = new("Arrow", "KAK.SI.SA₂", new[] { 32349 }, "α CMa (Sirius)");
    private static readonly MulApinGroup Snake = new("Snake", "MUŠ", new[] { 43813, 43109, 46390 }, "ζ, ε, α Hya (head and Alphard)");
    private static readonly MulApinGroup Lion = new("Lion", "UR.GU.LA", new[] { 47908, 48455 }, "ε, μ Leo (the head)");
    private static readonly MulApinGroup Bow = new("Bow", "PAN", new[] { 33579, 34444 }, "ε, δ CMa");
    private static readonly MulApinGroup King = new("King", "LUGAL", new[] { 49669 }, "α Leo (Regulus)");
    private static readonly MulApinGroup Eridu = new("Eridu", "NUN.KI", new[] { 39429 }, "ζ Pup (parts of Puppis and Vela)", true);
    private static readonly MulApinGroup Raven = new("Raven", "UGA", new[] { 59803 }, "γ Crv");
    private static readonly MulApinGroup Shupa = new("ŠU.PA", "ŠU.PA", new[] { 69673 }, "α Boo (Arcturus)");
    private static readonly MulApinGroup Furrow = new("Furrow", "AB.SIN₂", new[] { 65474 }, "α Vir (Spica)");
    private static readonly MulApinGroup Scales = new("Scales", "ZI.BA.AN.NA", new[] { 72622, 74785 }, "α², β Lib");
    private static readonly MulApinGroup WildDog = new("Wild Dog", "UR.IDIM", new[] { 71860 }, "α Lup");
    private static readonly MulApinGroup Mouse = new("Mouse", "EN.TE.NA.BAR.ḪUM", new[] { 68933 }, "θ Cen (Menkent)");
    private static readonly MulApinGroup Dog = new("Dog", "UR.GI₇", new[] { 80816 }, "β Her (southern Hercules)");
    private static readonly MulApinGroup Scorpion = new("Scorpion", "GIR₂.TAB", new[] { 78401, 78820 }, "δ, β¹ Sco (the head)");
    private static readonly MulApinGroup Goat = new("Goat", "UZ₃", new[] { 91262 }, "α Lyr (Vega)");
    private static readonly MulApinGroup Chest = new("Scorpion's Chest", "GABA.GIR₂.TAB", new[] { 80763 }, "α Sco (Antares)");
    private static readonly MulApinGroup Leopard = new("Leopard", "UD.KA.DU₈.A", new[] { 102098 }, "α Cyg (Deneb)");
    private static readonly MulApinGroup Eagle = new("Eagle", "TI₈", new[] { 97649 }, "α Aql (Altair)");
    private static readonly MulApinGroup Pabilsag = new("Pabilsag", "PA.BIL.SAG", new[] { 90496, 92855 }, "λ, σ Sgr");
    private static readonly MulApinGroup Swallow = new("Swallow", "SIM.MAḪ", new[] { 107315 }, "ε Peg (Enif)");
    private static readonly MulApinGroup GreatOne = new("Great One", "GU.LA", new[] { 106278 }, "β Aqr");
    private static readonly MulApinGroup Field = new("Field", "IKU", new[] { 677, 113881 }, "α And, β Peg");
    private static readonly MulApinGroup Stag = new("Stag", "LU.LIM", new[] { 9640 }, "γ And (Hunger & Pingree 1989, 142, queried)", true);
    private static readonly MulApinGroup Anunitu = new("Anunitu", "A.NU.NI.TU₄", new[] { 7097 }, "η Psc (band of the Fishes; the eastern fish is fainter)", true);
    private static readonly MulApinGroup Fish = new("Fish", "KU₆", new[] { 113368 }, "α PsA (Fomalhaut)");
    private static readonly MulApinGroup OldMan = new("Old Man", "ŠU.GI", new[] { 15863 }, "α Per (Mirfak)");
    // For the ziqpu pairs only.
    private static readonly MulApinGroup OldManBright = new("bright star of the Old Man", "MUL nebû ša ŠU.GI", new[] { 15863 }, "α Per (Gössmann 1950: ziqpu XIV)");
    private static readonly MulApinGroup Frond = new("Frond", "E₄.RU₆", new[] { 60742 }, "γ Com");
    private static readonly MulApinGroup LionZ = new("Lion", "UR.GU.LA", new[] { 47908, 48455 }, "ε, μ Leo (ziqpu XXI: Hunger & Pingree 1999, 88)");
    private static readonly MulApinGroup Standing = new("Standing Gods", "DINGIR.GUB.BA.MEŠ", new[] { 81693, 81833 }, "ζ, η Her", true);

    /// <summary>The dated heliacal risings (VI 1 is broken; X 15's evening rising of the Arrow is left out).</summary>
    public static readonly IReadOnlyList<MulApinRising> Risings = new MulApinRising[]
    {
        new(78, 1, 1, Hireling), new(79, 1, 20, Crook), new(80, 2, 1, Bristle), new(81, 2, 20, Jaw),
        new(82, 3, 10, Shepherd), new(82, 3, 10, GreatTwins), new(83, 4, 5, SmallTwins), new(83, 4, 5, Crab),
        new(84, 4, 15, Arrow), new(84, 4, 15, Snake), new(84, 4, 15, Lion), new(86, 5, 5, Bow), new(86, 5, 5, King),
        new(88, 6, 10, Eridu), new(88, 6, 10, Raven), new(89, 6, 15, Shupa), new(90, 6, 25, Furrow),
        new(91, 7, 15, Scales), new(91, 7, 15, WildDog), new(91, 7, 15, Mouse), new(91, 7, 15, Dog),
        new(93, 8, 5, Scorpion), new(94, 8, 15, Goat), new(94, 8, 15, Chest),
        new(95, 9, 15, Leopard), new(95, 9, 15, Eagle), new(95, 9, 15, Pabilsag), new(96, 10, 15, Swallow),
        new(99, 11, 5, GreatOne), new(99, 11, 5, Field), new(99, 11, 5, Stag), new(100, 11, 25, Anunitu),
        new(101, 12, 15, Fish), new(101, 12, 15, OldMan),
    };

    /// <summary>The ziqpu pairs. The Leopard's body parts are not identified in the sources read: Deneb stands in.</summary>
    public static readonly IReadOnlyList<MulApinZiqpu> Ziqpu = new MulApinZiqpu[]
    {
        new(149, 1, 20, "shoulder", Leopard, Crook, "part not identified: Deneb stands for the Leopard"),
        new(154, 2, 1, "chest", Leopard, Bristle, "part not identified: Deneb stands for the Leopard"),
        new(156, 2, 20, "shin", Leopard, Jaw, "part not identified: Deneb stands for the Leopard"),
        new(158, 3, 10, "heel", Leopard, Shepherd, "part not identified: Deneb stands for the Leopard"),
        new(160, 4, 15, "", OldManBright, Arrow),
        new(162, 5, 15, "twinkling stars", OldMan, Bow, "h and χ Per in Hunger & Pingree 1999, 88; α Per stands in"),
        new(164, 6, 15, "", GreatTwins, Shupa, "Eridu also rises"),
        new(166, 7, 15, "", LionZ, Scales),
        new(168, 8, 15, "", Frond, Goat),
        new(170, 9, 15, "", Shupa, Leopard),
        new(171, 10, 15, "", Standing, Swallow),
        new(172, 11, 15, "", Dog, Field),
        new(173, 12, 15, "", Goat, Fish),
    };

    public const double TropicalYear = 365.2422, AnomalisticYear = 365.259636;

    public static double Wrap(double days)
    {
        double y = TropicalYear;
        double r = ((days % y) + y) % y;
        return r > y / 2 ? r - y : r;
    }

    /// <summary>The text's date as days after the vernal equinox: ideal days from I 15, scaled to the tropical year.</summary>
    public static double TextDays(MulApinRising r) => r.IdealDaysFromEquinox * TropicalYear / 360.0;

    /// <summary>Mean place of date (RA, Dec in degrees) of a star at an astronomical year.</summary>
    public static (double Ra, double Dec) PlaceOfDate(CatalogStar s, double year)
    {
        double epj = year + 0.25;
        var (ra, dec) = s.PositionAt(epj - 2000);
        double r = ra * Math.PI / 180, d = dec * Math.PI / 180;
        double x = Math.Cos(d) * Math.Cos(r), y = Math.Cos(d) * Math.Sin(r), z = Math.Sin(d);
        var m = Precession.Matrix(epj);
        double X = m[0] * x + m[1] * y + m[2] * z, Y = m[3] * x + m[4] * y + m[5] * z, Z = m[6] * x + m[7] * y + m[8] * z;
        return ((Math.Atan2(Y, X) * 180 / Math.PI + 360) % 360, Math.Asin(Math.Clamp(Z, -1, 1)) * 180 / Math.PI);
    }

    /// <summary>The Sun through one tropical year from the vernal equinox, one entry a day (+1 to close the year).</summary>
    public sealed class SunYear
    {
        public readonly double[] SinDec, CosDec, Ra; // Ra in radians
        public SunYear(double year)
        {
            double epj = year + 0.25, T = (epj - 2000) / 100;
            double e = 0.016708634 - 0.000042037 * T - 0.0000001267 * T * T;
            // Longitude of the Earth's perihelion (Meeus, ch. 31) + 180°: the Sun's perigee.
            double varpi = (102.93735 + 1.71946 * T + 0.00046 * T * T + 180) * Math.PI / 180;
            double eps = Precession.MeanObliquityDeg(epj) * Math.PI / 180;
            // Mean anomaly at the equinox (true longitude 0, so true anomaly -varpi).
            double nu0 = -varpi;
            double E0 = 2 * Math.Atan(Math.Sqrt((1 - e) / (1 + e)) * Math.Tan(nu0 / 2));
            double M0 = E0 - e * Math.Sin(E0);
            int n = (int)Math.Ceiling(TropicalYear) + 1;
            SinDec = new double[n]; CosDec = new double[n]; Ra = new double[n];
            for (int d = 0; d < n; d++)
            {
                double M = M0 + 2 * Math.PI * d / AnomalisticYear, E = M;
                for (int k = 0; k < 6; k++) E -= (E - e * Math.Sin(E) - M) / (1 - e * Math.Cos(E));
                double nu = 2 * Math.Atan(Math.Sqrt((1 + e) / (1 - e)) * Math.Tan(E / 2));
                double lam = nu + varpi;
                double sd = Math.Sin(eps) * Math.Sin(lam);
                SinDec[d] = sd; CosDec[d] = Math.Sqrt(1 - sd * sd);
                Ra[d] = Math.Atan2(Math.Cos(eps) * Math.Sin(lam), Math.Cos(lam));
            }
        }
    }

    /// <summary>
    /// Days after the vernal equinox of the star's first visible morning rising (fractional, between the last invisible
    /// and the first visible morning), or null if the star does not rise and set at this latitude.
    /// </summary>
    public static double? RisingDay(SunYear sun, double raDeg, double decDeg, double latDeg, double av)
    {
        double phi = latDeg * Math.PI / 180, dec = decDeg * Math.PI / 180;
        double c = -Math.Tan(phi) * Math.Tan(dec);
        if (c <= -1 || c >= 1) return null;
        double lstRise = raDeg * Math.PI / 180 - Math.Acos(c); // sidereal angle when the star rises
        double sp = Math.Sin(phi), cp = Math.Cos(phi), lim = -Math.Sin(av * Math.PI / 180);
        int n = sun.Ra.Length - 1;
        // sin(altitude of the Sun) when the star rises, day by day; visible when below -AV.
        double prev = sp * sun.SinDec[n - 1] + cp * sun.CosDec[n - 1] * Math.Cos(lstRise - sun.Ra[n - 1]);
        for (int d = 0; d < n; d++)
        {
            double s = sp * sun.SinDec[d] + cp * sun.CosDec[d] * Math.Cos(lstRise - sun.Ra[d]);
            // A morning rising: the Sun is still below and climbing towards the star's rising time from day to day;
            // the transition from "too bright" (above the limit) to "dark enough" is the heliacal rising.
            if (prev > lim && s <= lim && IsMorning(sun, d, lstRise))
            {
                double f = (prev - lim) / (prev - s);
                return d - 1 + f;
            }
            prev = s;
        }
        return null;
    }

    // At the star's rising the Sun is east of the meridian, below the horizon (morning), when its hour angle is negative.
    private static bool IsMorning(SunYear sun, int d, double lstRise)
    {
        double h = lstRise - sun.Ra[d];
        h = Math.IEEERemainder(h, 2 * Math.PI);
        return h < 0;
    }

    /// <summary>The group's first rising among its stars, for one epoch and latitude.</summary>
    public static MulApinRisingResult Compute(MulApinRising r, SunYear sun, double year, double latDeg, double avOffset)
    {
        double? best = null; CatalogStar? bestStar = null; double bestAv = 0;
        double text = TextDays(r);
        foreach (var s in r.Group.CatalogStars)
        {
            var (ra, dec) = PlaceOfDate(s, year);
            double av = Heliacal.DefaultArcusVisionis(s.VMag) + avOffset;
            var d = RisingDay(sun, ra, dec, latDeg, av);
            if (d is not { } v) continue;
            // "First" counted from half a year before the text's date, so a wrap at the equinox does not decide.
            double key = Wrap(v - text), bestKey = best is { } b ? Wrap(b - text) : double.MaxValue;
            if (best == null || key < bestKey) { best = v; bestStar = s; bestAv = av; }
        }
        return new MulApinRisingResult(r, best, text, bestStar ?? r.Group.CatalogStars.FirstOrDefault(), bestAv);
    }

    public static IReadOnlyList<MulApinRisingResult> ComputeAll(double year, double latDeg, double avOffset)
    {
        var sun = new SunYear(year);
        return Risings.Select(r => Compute(r, sun, year, latDeg, avOffset)).ToList();
    }

    /// <summary>RMS of the residuals (days): with the text's equinox anchor, and with the mean residual removed.</summary>
    public static MulApinFit Fit(IEnumerable<MulApinRisingResult> results, int year, double lat, bool includeUncertain)
    {
        var res = results.Where(x => includeUncertain || !x.Entry.Group.Uncertain)
            .Select(x => x.Residual).OfType<double>().ToList();
        if (res.Count == 0) return new MulApinFit(year, lat, double.NaN, double.NaN, double.NaN, 0);
        double mean = res.Average();
        double rms = Math.Sqrt(res.Average(v => v * v));
        double rmsFree = Math.Sqrt(res.Average(v => (v - mean) * (v - mean)));
        return new MulApinFit(year, lat, rms, mean, rmsFree, res.Count);
    }

    /// <summary>
    /// RMS residual over a grid of epochs (astronomical years) and latitudes. Places of date and the Sun are computed
    /// once per epoch. Uncertain identifications are left out unless asked for. A group that does not rise and set at a
    /// latitude is left out there (the count says how many entered).
    /// </summary>
    public static List<MulApinFit> Scan(int yearFrom, int yearTo, int yearStep, double latFrom, double latTo, double latStep,
        double avOffset, bool includeUncertain, CancellationToken ct = default, IProgress<double>? progress = null)
    {
        var fits = new List<MulApinFit>();
        var risings = Risings.Where(r => includeUncertain || !r.Group.Uncertain).ToList();
        int nYears = (yearTo - yearFrom) / yearStep + 1, done = 0;
        for (int year = yearFrom; year <= yearTo; year += yearStep)
        {
            ct.ThrowIfCancellationRequested();
            var sun = new SunYear(year);
            var stars = risings.Select(r => r.Group.CatalogStars.Select(s =>
            {
                var (ra, dec) = PlaceOfDate(s, year);
                return (ra, dec, av: Heliacal.DefaultArcusVisionis(s.VMag) + avOffset);
            }).ToArray()).ToArray();
            for (double lat = latFrom; lat <= latTo + 1e-9; lat += latStep)
            {
                double sum = 0, sum2 = 0; int n = 0;
                for (int i = 0; i < risings.Count; i++)
                {
                    double text = TextDays(risings[i]);
                    double? bestKey = null;
                    foreach (var (ra, dec, av) in stars[i])
                    {
                        var d = RisingDay(sun, ra, dec, lat, av);
                        if (d is not { } v) continue;
                        double k = Wrap(v - text);
                        if (bestKey == null || k < bestKey) bestKey = k;
                    }
                    if (bestKey is not { } r) continue;
                    sum += r; sum2 += r * r; n++;
                }
                if (n == 0) continue;
                double mean = sum / n, rms = Math.Sqrt(sum2 / n);
                fits.Add(new MulApinFit(year, Math.Round(lat, 4), rms, mean, Math.Sqrt(Math.Max(0, sum2 / n - mean * mean)), n));
            }
            progress?.Report(++done / (double)nYears);
        }
        return fits;
    }

    /// <summary>
    /// A ziqpu pair at an epoch and latitude: the culminating group's hour angle (degrees, + = west of the meridian) at
    /// the moment the rising group's first star rises, and the culminating group's zenith distance on the meridian
    /// (degrees, + = south of the zenith). Null if the rising star does not rise there.
    /// </summary>
    public static (double HourAngleDeg, double ZenithDistanceDeg, CatalogStar RisingStar)? ZiqpuCheck(MulApinZiqpu z, double year, double latDeg)
    {
        // Mean direction of the culminating stars.
        double x = 0, y = 0, zz = 0;
        foreach (var s in z.Culminating.CatalogStars)
        {
            var (ra, dec) = PlaceOfDate(s, year);
            double r = ra * Math.PI / 180, d = dec * Math.PI / 180;
            x += Math.Cos(d) * Math.Cos(r); y += Math.Cos(d) * Math.Sin(r); zz += Math.Sin(d);
        }
        double cra = Math.Atan2(y, x), cdec = Math.Atan2(zz, Math.Sqrt(x * x + y * y));
        double phi = latDeg * Math.PI / 180;
        // The rising group's first star to rise is the one with the smallest sidereal angle at rising, counted from
        // the culminating group's right ascension (the earliest one after the culmination, going round).
        (double lst, CatalogStar s)? first = null;
        foreach (var s in z.Rising.CatalogStars)
        {
            var (ra, dec) = PlaceOfDate(s, year);
            double c = -Math.Tan(phi) * Math.Tan(dec * Math.PI / 180);
            if (c <= -1 || c >= 1) continue;
            double lst = ra * Math.PI / 180 - Math.Acos(c);
            if (first == null || Math.IEEERemainder(lst - cra, 2 * Math.PI) < Math.IEEERemainder(first.Value.lst - cra, 2 * Math.PI))
                first = (lst, s);
        }
        if (first == null) return null;
        double ha = Math.IEEERemainder(first.Value.lst - cra, 2 * Math.PI) * 180 / Math.PI;
        return (ha, latDeg - cdec * 180 / Math.PI, first.Value.s);
    }
}
