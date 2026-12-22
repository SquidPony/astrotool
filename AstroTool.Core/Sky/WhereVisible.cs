namespace AstroTool.Core.Sky;

/// <summary>How an object behaves at one latitude: by its upper and lower culmination against two altitudes.</summary>
public enum VisibilityZone
{
    /// <summary>Upper culmination below the rising altitude: never seen.</summary>
    NeverRises,
    /// <summary>Rises, but culminates below the useful altitude: only ever skims the horizon.</summary>
    RisesLow,
    /// <summary>Rises and culminates at or above the useful altitude (and sets).</summary>
    RisesWell,
    /// <summary>Lower culmination at or above the rising altitude: never sets.</summary>
    Circumpolar,
}

/// <summary>A stretch of latitude (degrees, south to north) where the object is in one <see cref="VisibilityZone"/>.</summary>
public readonly record struct LatitudeBand(double FromDeg, double ToDeg, VisibilityZone Zone);

/// <summary>
/// An object with a fixed place among the stars: J2000 position at epoch J2000 and, for a star, its motion. Stars use
/// the same space motion as the sky view (<see cref="StarMotion.Propagate"/>); deep-sky objects do not move.
/// </summary>
public sealed record VisibilityTarget(string Id, string Name, double RaDeg, double DecDeg, double PmRaMas = 0,
    double PmDecMas = 0, double ParallaxMas = 0, double RadialVelocityKms = 0, double? VMag = null, double? BV = null)
{
    public static VisibilityTarget Of(CatalogStar s) => new(s.Id, s.DisplayName, s.RaDeg, s.DecDeg, s.PmRaMas, s.PmDecMas,
        s.ParallaxMas, s.RadialVelocityKms ?? 0, s.VMag, s.BV);

    public static VisibilityTarget Of(DeepSkyObject d) => new(d.Id, d.DisplayName, d.RaDeg, d.DecDeg, VMag: d.Magnitude);

    public static VisibilityTarget Of(FaintStar s) => new(s.Id, $"TYC {s.Tyc1}-{s.Tyc2}-{s.Tyc3}", s.RaDeg, s.DecDeg,
        s.PmRaMas, s.PmDecMas, VMag: s.VMag, BV: s.BV);

    /// <summary>A catalogue star ("hip:…"), a faint star the sky view has handed over ("tyc:…") or a deep-sky object; else null.</summary>
    public static VisibilityTarget? Resolve(string? id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (SkyCatalog.Star(id) is { } s) return Of(s);
        if (FaintStars.Find(id) is { } f) return Of(f);
        if (SkyCatalog.DeepSky(id) is { } d) return Of(d);
        return null;
    }

    /// <summary>J2000-frame direction at a Julian epoch (space motion only).</summary>
    public (double RaDeg, double DecDeg) PositionAt(double julianEpoch) =>
        StarMotion.Propagate(RaDeg, DecDeg, PmRaMas, PmDecMas, ParallaxMas, RadialVelocityKms, julianEpoch - 2000.0);

    /// <summary>
    /// Mean declination of date (degrees) at a Julian epoch: space motion, then the long-term precession of Vondrák,
    /// Capitaine and Wallace (2011). No nutation or aberration (together under 30″).
    /// </summary>
    public double MeanDeclination(double julianEpoch)
    {
        var (ra, dec) = PositionAt(julianEpoch);
        double r = ra * Math.PI / 180, d = dec * Math.PI / 180;
        double x = Math.Cos(d) * Math.Cos(r), y = Math.Cos(d) * Math.Sin(r), z = Math.Sin(d);
        var m = Precession.Matrix(julianEpoch);
        return Math.Asin(Math.Clamp(m[6] * x + m[7] * y + m[8] * z, -1, 1)) * 180 / Math.PI;
    }
}

/// <summary>Choices for <see cref="WhereVisible.Compute"/>. Altitudes are apparent (refraction included), on a level horizon.</summary>
public sealed record WhereVisibleOptions
{
    /// <summary>Apparent altitude that counts as "rises" (default 0°: the centre on a level sea horizon).</summary>
    public double RiseAltitudeDeg { get; init; } = 0;

    /// <summary>Apparent altitude that counts as a useful culmination (default 1°). Ignored when <see cref="UsefulFromExtinction"/>.</summary>
    public double UsefulAltitudeDeg { get; init; } = 1;

    /// <summary>Take the useful altitude from the extinction model: the lowest altitude at which the object is seen in a dark sky.</summary>
    public bool UsefulFromExtinction { get; init; }

    /// <summary>Half-width of the zenith band (degrees): latitudes where the object culminates within this of the zenith.</summary>
    public double ZenithToleranceDeg { get; init; } = 1;

    /// <summary>Zenith extinction (V mag per air mass) for the extinction-limited altitude; null derives it (Schaefer).</summary>
    public double? ExtinctionV { get; init; }

    /// <summary>Site height (m) and latitude for the derived extinction.</summary>
    public double SiteHeightM { get; init; }
    public double SiteLatitudeDeg { get; init; }

    /// <summary>The eye for the extinction-limited altitude (age, acuity, binocular). Its weather fields feed the derived extinction.</summary>
    public VisibilityConditions Eye { get; init; } = new();
}

/// <summary>The extinction-limited altitude and how it was found.</summary>
/// <param name="AltitudeDeg">Lowest apparent altitude at which the object is seen in a dark sky; null if not even at the zenith.</param>
/// <param name="ZenithExtinction">The k used (V mag per air mass).</param>
/// <param name="ExtinctionAtAltitude">Extinction (mag) at that altitude.</param>
public sealed record ExtinctionLimit(double? AltitudeDeg, double ZenithExtinction, bool Derived, double ExtinctionAtAltitude);

/// <summary>A band of latitude where the object culminates at or above an apparent altitude.</summary>
/// <param name="ZenithExtinction">The k (V mag per air mass) the altitude was found for.</param>
/// <param name="AltitudeDeg">Apparent altitude needed at culmination; null when not even the zenith is enough.</param>
/// <param name="SouthDeg">Southern edge; null when the band reaches the south pole.</param>
/// <param name="NorthDeg">Northern edge; null when the band reaches the north pole.</param>
public sealed record SeenBand(double ZenithExtinction, double? AltitudeDeg, double? SouthDeg, double? NorthDeg)
{
    /// <summary>Seen from no latitude at all.</summary>
    public bool Nowhere => AltitudeDeg is null;
}

/// <summary>
/// Where the object rises (geometry and refraction) and where it could be seen with the naked eye (also extinction, the
/// dark night sky and the eye), from <see cref="WhereVisible.Seen"/>.
/// </summary>
/// <param name="Limit">The extinction-limited altitude at the options' k.</param>
/// <param name="Rises">Band where it culminates at or above the rising altitude.</param>
/// <param name="Nominal">Band where it is seen, at k.</param>
/// <param name="Clearer">The same at k ÷ <see cref="WhereVisible.SeenKFactor"/>.</param>
/// <param name="Hazier">The same at k × <see cref="WhereVisible.SeenKFactor"/>.</param>
/// <param name="ZenithMarginMag">Magnitudes to spare at the zenith at k (negative: too faint anywhere).</param>
/// <param name="Extended">Not a star: the model treats it as a point of light, which flatters a galaxy or nebula.</param>
public sealed record SeenLimits(ExtinctionLimit Limit, SeenBand Rises, SeenBand Nominal, SeenBand Clearer, SeenBand Hazier,
    double ZenithMarginMag, bool Extended);

/// <summary>When the "never rises" (or "rises well") boundary passes a latitude: the object appears or disappears there.</summary>
/// <param name="Year">Julian epoch of the crossing (fractional year; astronomical numbering, 0 = 1 BCE).</param>
/// <param name="Appears">True when the object becomes visible (culminates above the altitude) from then on.</param>
/// <param name="YearsPerTenthDegree">How many years the date moves for a 0.1° change in the altitude limit (or the declination).</param>
public readonly record struct VisibilityCrossing(double Year, bool Appears, double YearsPerTenthDegree);

/// <summary>Everything for one object at one epoch.</summary>
public sealed record WhereVisibleResult(
    VisibilityTarget Target,
    int Year,
    SkyTime When,
    double DeclinationDeg,
    double DeclinationMinDeg,
    double DeclinationMaxDeg,
    double MeanDeclinationDeg,
    double RiseAltitudeDeg,
    double RiseGeometricDeg,
    double UsefulAltitudeDeg,
    double UsefulGeometricDeg,
    ExtinctionLimit? Extinction,
    IReadOnlyList<LatitudeBand> Bands,
    double ZenithFromDeg,
    double ZenithToDeg,
    double ZenithToleranceDeg,
    double ObliquityDeg)
{
    public VisibilityZone ZoneAt(double latDeg) => WhereVisible.Zone(DeclinationDeg, latDeg, RiseGeometricDeg, UsefulGeometricDeg);

    /// <summary>Apparent altitude of the upper culmination at a latitude (refraction by Bennett, 1010 hPa, 10 °C).</summary>
    public double UpperCulminationDeg(double latDeg) => WhereVisible.Apparent(90 - Math.Abs(latDeg - DeclinationDeg));

    /// <summary>Apparent altitude of the lower culmination (negative: below the horizon).</summary>
    public double LowerCulminationDeg(double latDeg) => WhereVisible.Apparent(Math.Abs(latDeg + DeclinationDeg) - 90);

    /// <summary>True when the object passes within <see cref="ZenithToleranceDeg"/> of the zenith at this latitude.</summary>
    public bool InZenithBand(double latDeg) => latDeg >= ZenithFromDeg && latDeg <= ZenithToDeg;

    /// <summary>The latitudes where the zone changes, south to north.</summary>
    public IEnumerable<(double LatDeg, VisibilityZone South, VisibilityZone North)> Boundaries()
    {
        for (int i = 1; i < Bands.Count; i++) yield return (Bands[i].FromDeg, Bands[i - 1].Zone, Bands[i].Zone);
    }

    /// <summary>How far (degrees of latitude) the boundaries move over the year as aberration and nutation move the declination.</summary>
    public double AnnualSpreadDeg => DeclinationMaxDeg - DeclinationMinDeg;
}

/// <summary>
/// Where on Earth an object can be seen at an epoch, by latitude only (the answer does not depend on longitude):
/// never rises, rises but stays low, rises well, passes near the zenith, circumpolar. The question of Stellarium's
/// Object Visibility plugin (26.3), asked the way archaeoastronomy asks it ("from which latitudes was Canopus visible
/// in 2000 BCE?").
/// </summary>
/// <remarks>
/// Geometry. At latitude φ an object of declination δ culminates at geometric altitude 90° − |φ − δ| (upper) and
/// |φ + δ| − 90° (lower). It rises when the upper culmination reaches the rising altitude h₀ and never sets when the
/// lower one does. With h₀ = 0° and no refraction the classical boundaries follow: never rises beyond
/// φ = ∓(90° − |δ|) on the far side, circumpolar beyond ±(90° − |δ|) on its own side, zenith passage at φ = δ.
/// The altitudes are apparent: each is turned into a geometric altitude with Bennett's refraction (1010 hPa, 10 °C;
/// 34.5′ at the horizon), which moves every horizon boundary about 0.57° in the object's favour. Real horizon
/// refraction varies by about ±0.15° (1σ, Schaefer and Liller 1990), so a boundary is not sharper than that, and a
/// hill, haze or a raised viewpoint moves it further. δ is the apparent declination of date (space motion, Vondrák
/// precession, nutation, annual aberration) at mid-year; its spread over the year is reported too.
/// </remarks>
public static class WhereVisible
{
    /// <summary>Earliest and latest epoch accepted (astronomical years).</summary>
    public const int MinYear = -12999, MaxYear = 12999;

    /// <summary>Apparent altitude for a geometric one (Bennett, standard atmosphere).</summary>
    public static double Apparent(double geometricDeg) => geometricDeg + Archaeo.RefractionForTrue(geometricDeg);

    /// <summary>Geometric altitude for an apparent one (Bennett, standard atmosphere).</summary>
    public static double Geometric(double apparentDeg) => apparentDeg - Archaeo.RefractionFromApparent(apparentDeg);

    /// <summary>The zone at a latitude for a declination, with the two thresholds as geometric altitudes.</summary>
    public static VisibilityZone Zone(double decDeg, double latDeg, double riseGeoDeg, double usefulGeoDeg)
    {
        double upper = 90 - Math.Abs(latDeg - decDeg);
        double lower = Math.Abs(latDeg + decDeg) - 90;
        if (lower >= riseGeoDeg) return VisibilityZone.Circumpolar;
        if (upper < riseGeoDeg) return VisibilityZone.NeverRises;
        if (upper < usefulGeoDeg) return VisibilityZone.RisesLow;
        return VisibilityZone.RisesWell;
    }

    /// <summary>
    /// The latitude bands for a declination, south to north, covering −90° to +90°. The candidate boundaries are
    /// δ ± (90° − h) for both thresholds and ±(90° + h₀) − δ for circumpolarity; each stretch between them is classified
    /// at its middle and neighbours of the same zone are joined.
    /// </summary>
    public static List<LatitudeBand> Bands(double decDeg, double riseGeoDeg, double usefulGeoDeg)
    {
        var cuts = new List<double> { -90, 90 };
        foreach (double h in new[] { riseGeoDeg, usefulGeoDeg })
        {
            cuts.Add(decDeg - (90 - h));
            cuts.Add(decDeg + (90 - h));
        }
        cuts.Add(90 + riseGeoDeg - decDeg);
        cuts.Add(-(90 + riseGeoDeg) - decDeg);
        var sorted = cuts.Where(c => c >= -90 && c <= 90).Distinct().OrderBy(c => c).ToList();
        var bands = new List<LatitudeBand>();
        for (int i = 1; i < sorted.Count; i++)
        {
            double a = sorted[i - 1], b = sorted[i];
            if (b - a < 1e-9) continue;
            var zone = Zone(decDeg, (a + b) / 2, riseGeoDeg, usefulGeoDeg);
            if (bands.Count > 0 && bands[^1].Zone == zone) bands[^1] = bands[^1] with { ToDeg = b };
            else bands.Add(new LatitudeBand(a, b, zone));
        }
        return bands;
    }

    /// <summary>The instant used for an epoch: 1 July, 0h UT, of the astronomical year (Julian epoch Y + 0.5).</summary>
    public static SkyTime EpochTime(int year) => new((year + 0.5 - 2000.0) * 365.25 - 0.5);

    /// <summary>Apparent declination of date (degrees) as the sky view computes it.</summary>
    public static double ApparentDeclination(VisibilityTarget t, SkyTime when)
    {
        var proj = new SkyEngine.StarProjector(when, new GeoLocation(0, 0));
        return proj.Project(t.RaDeg / 15, t.DecDeg, t.PmRaMas, t.PmDecMas, t.ParallaxMas, t.RadialVelocityKms).DecDeg;
    }

    /// <summary>Where the object is seen at an epoch (astronomical year, 0 = 1 BCE).</summary>
    public static WhereVisibleResult Compute(VisibilityTarget target, int year, WhereVisibleOptions? options = null)
    {
        var o = options ?? new WhereVisibleOptions();
        year = Math.Clamp(year, MinYear, MaxYear);
        var when = EpochTime(year);
        double dec = ApparentDeclination(target, when);
        double lo = dec, hi = dec;
        for (int m = 0; m < 12; m++)
        {
            double d = ApparentDeclination(target, when.AddDays(-182.625 + m * 365.25 / 12));
            lo = Math.Min(lo, d);
            hi = Math.Max(hi, d);
        }
        double epj = Precession.JulianEpoch(when.Astro.tt);
        double mean = target.MeanDeclination(epj);

        double rise = Math.Clamp(o.RiseAltitudeDeg, -2, 30);
        ExtinctionLimit? ext = null;
        double useful = Math.Clamp(o.UsefulAltitudeDeg, -2, 89);
        if (o.UsefulFromExtinction && target.VMag is { } v)
        {
            ext = ExtinctionLimited(v, target.BV ?? 0.5, o);
            if (ext.AltitudeDeg is { } a) useful = a;
        }
        useful = Math.Max(useful, rise);
        double riseGeo = Geometric(rise), usefulGeo = Geometric(useful);
        double tol = Math.Clamp(o.ZenithToleranceDeg, 0, 10);
        return new WhereVisibleResult(target, year, when, dec, lo, hi, mean, rise, riseGeo, useful, usefulGeo, ext,
            Bands(dec, riseGeo, usefulGeo), Math.Max(-90, dec - tol), Math.Min(90, dec + tol), tol,
            Precession.MeanObliquityDeg(epj));
    }

    /// <summary>Zenith extinction parts for the options: Schaefer's model at the site height and latitude, averaged over the
    /// four seasons, scaled to <see cref="WhereVisibleOptions.ExtinctionV"/> when one is given.</summary>
    public static ExtinctionParts ExtinctionFor(WhereVisibleOptions o)
    {
        double t = o.Eye.TemperatureAt(o.SiteHeightM);
        ExtinctionParts sum = default;
        foreach (double sunRa in new[] { 0.0, 90, 180, 270 })
        {
            var k = SchaeferVisibility.Extinction(o.SiteHeightM, o.SiteLatitudeDeg, sunRa, t, o.Eye.RelativeHumidityPct);
            sum = new ExtinctionParts(sum.Rayleigh + k.Rayleigh, sum.Aerosol + k.Aerosol, sum.Ozone + k.Ozone, sum.Water + k.Water);
        }
        var parts = sum.Scaled(0.25);
        if (o.ExtinctionV is { } kv && kv > 0) parts = parts.Scaled(kv / parts.Total);
        return parts;
    }

    /// <summary>
    /// The lowest apparent altitude at which a point source of V magnitude <paramref name="vMag"/> is seen with the naked
    /// eye in a dark, moonless sky (Sun 30° down): Schaefer's extinction, night-sky brightness and eye threshold, the
    /// same model as the physical heliacal tool. Scanned in 0.1° steps and refined by bisection to 0.01°.
    /// </summary>
    public static ExtinctionLimit ExtinctionLimited(double vMag, double bMinusV, WhereVisibleOptions o)
    {
        var k = ExtinctionFor(o);
        double Margin(double h) => DarkSkyMargin(k, vMag, bMinusV, h, o.Eye);
        bool derived = o.ExtinctionV is not > 0;
        if (Margin(0) >= 0) return new ExtinctionLimit(0, k.Total, derived, SchaeferVisibility.ExtinctionMag(k, 0));
        double prev = 0;
        for (double h = 0.1; h <= 90.0001; h += 0.1)
        {
            if (Margin(h) < 0) { prev = h; continue; }
            double a = prev, b = Math.Min(h, 90);
            while (b - a > 0.005)
            {
                double mid = (a + b) / 2;
                if (Margin(mid) >= 0) b = mid; else a = mid;
            }
            return new ExtinctionLimit(b, k.Total, derived, SchaeferVisibility.ExtinctionMag(k, b));
        }
        return new ExtinctionLimit(null, k.Total, derived, SchaeferVisibility.ExtinctionMag(k, 90));
    }

    /// <summary>Magnitudes to spare (positive) or short (negative) for a point source at apparent altitude h in a dark
    /// moonless sky (Sun 30° down, 150° away).</summary>
    private static double DarkSkyMargin(ExtinctionParts k, double vMag, double bMinusV, double h, VisibilityConditions eye)
    {
        var sky = SchaeferVisibility.Sky(k, h, -30, 150);
        return SchaeferVisibility.Threshold(vMag, bMinusV, SchaeferVisibility.ExtinctionMag(k, h), sky.Total, eye).Margin;
    }

    /// <summary>Factor on the zenith extinction for the clearer and hazier nights of <see cref="Seen"/>.</summary>
    public const double SeenKFactor = 4.0 / 3.0;

    /// <summary>
    /// The latitudes where a declination culminates at or above an apparent altitude: |φ − δ| ≤ 90° − h (geometric h).
    /// Null on a side where the band reaches the pole. Null altitude: no band (both null, <see cref="SeenBand.Nowhere"/>).
    /// </summary>
    public static SeenBand BandAbove(double decDeg, double? apparentAltDeg, double k)
    {
        if (apparentAltDeg is not { } h) return new SeenBand(k, null, null, null);
        double half = 90 - Geometric(h);
        double s = decDeg - half, n = decDeg + half;
        return new SeenBand(k, h, s > -90 ? s : null, n < 90 ? n : null);
    }

    /// <summary>
    /// "From which latitudes could it actually be seen?": the band where the object culminates high enough for its
    /// extincted magnitude to beat the naked-eye threshold in a dark moonless sky (<see cref="ExtinctionLimited"/>, the
    /// Schaefer model of the heliacal tools, with the options' k, site and eye), beside the geometric band where it rises
    /// at all. The needed altitude is never taken below the rising altitude (a raised skyline hides it first). The same
    /// question for a night with k ÷ and × <see cref="SeenKFactor"/> gives a rough spread. Null when the object has no
    /// magnitude.
    /// </summary>
    public static SeenLimits? Seen(WhereVisibleResult r, WhereVisibleOptions? options = null)
    {
        if (r.Target.VMag is not { } v || !double.IsFinite(v)) return null;
        var o = options ?? new WhereVisibleOptions();
        double bv = r.Target.BV ?? 0.5;
        var lim = ExtinctionLimited(v, bv, o);
        double k = lim.ZenithExtinction;
        double? Need(ExtinctionLimit l) => l.AltitudeDeg is { } a ? Math.Max(a, r.RiseAltitudeDeg) : null;
        var clear = ExtinctionLimited(v, bv, o with { ExtinctionV = k / SeenKFactor });
        var hazy = ExtinctionLimited(v, bv, o with { ExtinctionV = k * SeenKFactor });
        var parts = ExtinctionFor(o);
        double zenithMargin = DarkSkyMargin(parts, v, bv, 90, o.Eye);
        bool star = r.Target.Id.StartsWith("hip:", StringComparison.Ordinal) || r.Target.Id.StartsWith("tyc:", StringComparison.Ordinal);
        return new SeenLimits(lim, BandAbove(r.DeclinationDeg, r.RiseAltitudeDeg, k),
            BandAbove(r.DeclinationDeg, Need(lim), k), BandAbove(r.DeclinationDeg, Need(clear), k / SeenKFactor),
            BandAbove(r.DeclinationDeg, Need(hazy), k * SeenKFactor), zenithMargin, !star);
    }

    /// <summary>Plain sentence for a band: "south of 37.9° N", "north of 2.1° S", "between …", "from every latitude".</summary>
    public static string BandText(SeenBand b)
    {
        if (b.Nowhere) return "from nowhere";
        return (b.SouthDeg, b.NorthDeg) switch
        {
            (null, null) => "from every latitude",
            (null, { } n) => $"south of {LatText(n)}",
            ({ } s, null) => $"north of {LatText(s)}",
            ({ } s, { } n) => $"between {LatText(s)} and {LatText(n)}",
        };
    }

    /// <summary>The seen limit in one sentence, with the needed altitude, k and the spread for a clearer or hazier night.</summary>
    public static string SeenText(SeenLimits s)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        string rises = $"Rises {BandText(s.Rises)}";
        if (s.Nominal.Nowhere)
            return $"{rises}, but too faint for the naked eye from anywhere: even at the zenith it falls "
                + $"{(-s.ZenithMarginMag).ToString("0.0", inv)} mag short of the dark-sky limit (k = {s.Limit.ZenithExtinction.ToString("0.00", inv)}).";
        string need = $"needs ≥ {s.Nominal.AltitudeDeg!.Value.ToString("0.0", inv)}° altitude at k = {s.Limit.ZenithExtinction.ToString("0.00", inv)}";
        string spread = SpreadText(s, inv);
        return $"{rises}; seen by the naked eye {BandText(s.Nominal)} ({need}{spread}).";
    }

    /// <summary>The model and inputs behind <see cref="SeenText"/>, in one or two sentences.</summary>
    public static string SeenAssumptions(SeenLimits s, WhereVisibleOptions o)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var e = o.Eye;
        string k = s.Limit.Derived
            ? $"k derived for {o.SiteHeightM.ToString("0", inv)} m at this site's latitude, year-round mean, {e.RelativeHumidityPct.ToString("0", inv)} % humidity"
            : "k as entered";
        string text = $"Seen = culminates where its extincted magnitude beats the naked-eye threshold in a dark moonless sky (Sun 30° down): "
            + $"Schaefer's extinction and threshold (1993), {k}; observer {e.ObserverAgeYears.ToString("0", inv)} years, "
            + $"acuity {e.Snellen.ToString("0.##", inv)}, {(e.Binocular ? "both eyes" : "one eye")}. Clearer and hazier night: k ÷ and × "
            + $"{SeenKFactor.ToString("0.00", inv)}. Level horizon, standard refraction.";
        if (s.Extended) text += " Treated as a point of light: a galaxy or nebula of this total magnitude is harder to see, so its real band is narrower.";
        return text;
    }

    private static string SpreadText(SeenLimits s, IFormatProvider inv)
    {
        string kc = s.Clearer.ZenithExtinction.ToString("0.00", inv), kh = s.Hazier.ZenithExtinction.ToString("0.00", inv);
        var n = s.Nominal;
        bool oneEdge = (n.SouthDeg == null) != (n.NorthDeg == null);
        if (oneEdge && !s.Hazier.Nowhere)
        {
            // Only the edge away from the star's own pole exists, and it is the one that moves with k.
            bool north = n.NorthDeg != null;
            double? c = north ? s.Clearer.NorthDeg : s.Clearer.SouthDeg, h = north ? s.Hazier.NorthDeg : s.Hazier.SouthDeg;
            if (c is { } cv && h is { } hv)
                return $"; {LatText(cv)} at k {kc}, {LatText(hv)} at k {kh}";
        }
        static bool Same(SeenBand a, SeenBand b) => a.Nowhere == b.Nowhere && a.SouthDeg == b.SouthDeg && a.NorthDeg == b.NorthDeg;
        if (Same(s.Clearer, n) && Same(s.Hazier, n)) return "";
        return $"; k {kc}: {BandText(s.Clearer)}; k {kh}: {(s.Hazier.Nowhere ? "not seen anywhere" : BandText(s.Hazier))}";
    }

    private static string LatText(double lat) =>
        $"{Math.Abs(lat).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}° {(lat >= 0 ? "N" : "S")}";

    /// <summary>
    /// The epochs in [<paramref name="fromYear"/>, <paramref name="toYear"/>] at which the object's upper culmination at
    /// latitude <paramref name="latDeg"/> passes the apparent altitude <paramref name="apparentAltDeg"/>: the object
    /// appears there (or is lost). Mean declination of date (no nutation or aberration, under 30″), sampled every
    /// 20 years and bisected to 0.1 year. Each crossing also says how many years a 0.1° change in the limit (refraction,
    /// horizon, declination) moves it.
    /// </summary>
    public static List<VisibilityCrossing> Crossings(VisibilityTarget target, double latDeg, double apparentAltDeg,
        int fromYear = MinYear, int toYear = MaxYear, CancellationToken cancel = default)
    {
        double geo = Geometric(apparentAltDeg);
        // Culmination minus the limit: 90 − |φ − δ| − h.
        double F(double epj) => 90 - Math.Abs(latDeg - target.MeanDeclination(epj)) - geo;
        var list = new List<VisibilityCrossing>();
        const double Step = 20;
        double y0 = fromYear + 0.5, f0 = F(y0);
        for (double y1 = y0 + Step; y1 <= toYear + 0.5 + 1e-9; y1 += Step)
        {
            cancel.ThrowIfCancellationRequested();
            double f1 = F(y1);
            if ((f0 < 0) != (f1 < 0))
            {
                double a = y0, b = y1, fa = f0;
                while (b - a > 0.1)
                {
                    double m = (a + b) / 2, fm = F(m);
                    if ((fm < 0) == (fa < 0)) { a = m; fa = fm; } else b = m;
                }
                double y = (a + b) / 2;
                double rate = Math.Abs(F(y + 5) - F(y - 5)) / 10; // degrees per year
                list.Add(new VisibilityCrossing(y, f1 >= 0, rate > 0 ? 0.1 / rate : double.PositiveInfinity));
            }
            y0 = y1; f0 = f1;
        }
        return list;
    }

    /// <summary>
    /// The highest the object gets above a site's skyline at an epoch: the culmination may face a hill while a lower part
    /// of its path clears a notch. Hour angle sampled every 0.25°; apparent altitude (Bennett) against the skyline's
    /// apparent altitude at each azimuth. Positive = seen above the skyline by that much at best.
    /// </summary>
    public static (double ClearanceDeg, double AzimuthDeg, double AltitudeDeg) BestAboveSkyline(double decDeg, double latDeg,
        HorizonProfile skyline)
    {
        double best = double.NegativeInfinity, bestAz = 0, bestAlt = 0;
        for (double ha = -180; ha < 180; ha += 0.25)
        {
            var (alt, az) = Archaeo.HorizonOf(decDeg, ha, latDeg);
            if (alt < -2) continue;
            double app = Apparent(alt);
            double clear = app - skyline.AltitudeAt(az);
            if (clear > best) (best, bestAz, bestAlt) = (clear, az, app);
        }
        return (best, bestAz, bestAlt);
    }

    /// <summary>Plain-language name of a zone.</summary>
    public static string ZoneName(VisibilityZone z) => z switch
    {
        VisibilityZone.NeverRises => "never rises",
        VisibilityZone.RisesLow => "rises, stays low",
        VisibilityZone.RisesWell => "rises well",
        _ => "circumpolar",
    };

    /// <summary>One paragraph on the method, for the card and for a methods section.</summary>
    public static string Method(WhereVisibleResult r)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        string useful = r.Extinction is { } e
            ? e.AltitudeDeg is { } a
                ? $"the lowest altitude at which it is seen in a dark moonless sky, {a.ToString("0.0", inv)}° (Schaefer's extinction, k = {e.ZenithExtinction.ToString("0.00", inv)} mag per air mass{(e.Derived ? " derived for the site's height and latitude, year-round mean, 40 % humidity" : " as entered")}; naked-eye threshold of Schaefer 1993)"
                : "the dark-sky limit, but it is too faint for the naked eye even at the zenith in this model, so the fixed altitude is used"
            : $"{r.UsefulAltitudeDeg.ToString("0.0", inv)}°";
        return $"Apparent declination of date {r.DeclinationDeg.ToString("0.000", inv)}° on 1 July of the year (space motion; precession of "
            + $"Vondrák, Capitaine and Wallace 2011; nutation and annual aberration as in the sky view); over the year it runs "
            + $"{r.DeclinationMinDeg.ToString("0.000", inv)}° to {r.DeclinationMaxDeg.ToString("0.000", inv)}°. Level horizon, standard refraction "
            + $"(Bennett, 1010 hPa, 10 °C): \"rises\" = apparent altitude {r.RiseAltitudeDeg.ToString("0.0", inv)}° at culmination, "
            + $"\"rises well\" = {useful}. Zenith band: culminates within {r.ZenithToleranceDeg.ToString("0.#", inv)}° of the zenith. "
            + "Horizon refraction varies by about ±0.15° from night to night (Schaefer and Liller 1990), so no boundary is sharper than that; "
            + "a hill, haze or a raised viewpoint moves it further.";
    }
}
