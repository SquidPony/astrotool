using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>The rule that decides whether a crescent counts as seen with the naked eye (month starts, NA, KUR).</summary>
public enum CrescentCriterion
{
    /// <summary>Yallop 1997 q-test, classes A and B (q &gt; −0.014): seen without optical aid.</summary>
    Yallop,
    /// <summary>Yallop classes A to C (q &gt; −0.160): C "may need optical aid to find" the crescent.</summary>
    YallopWithC,
    /// <summary>Odeh 2004 zone A (V ≥ 5.65): visible by naked eye.</summary>
    Odeh,
    /// <summary>Odeh zones A and B (V ≥ 2): B "could be seen by naked eye".</summary>
    OdehWithB,
    /// <summary>The app's Schaefer model with the crescent's whole light as one source (margin ≥ 0).</summary>
    Schaefer,
    /// <summary>
    /// Moonset at least 48 minutes (12 UŠ) after sunset: called the Babylonian rule since Bruin 1977 (p. 333, no source
    /// given); Fatoohi 1998 (Durham PhD, pp. 54, 117–119) traces it to Indian and Arab astronomers and finds 16 Babylonian
    /// sightings with a shorter lag.
    /// </summary>
    Lag48,
    /// <summary>Moonset at least 40 minutes (10 UŠ) after sunset: the limit named in the Babylonian text TU 11.</summary>
    Lag40,
    /// <summary>Indian Astronomical Ephemeris (after Schoch 1930): arc of vision against azimuth difference.</summary>
    Indian,
    /// <summary>Maunder 1911: arc of vision against azimuth difference.</summary>
    Maunder,
}

/// <summary>The Schaefer-model verdict for one twilight: the moment at which the crescent stands out most.</summary>
public sealed record CrescentPhysical(SkyTime Time, double MoonAltDeg, double SunAltDeg, double SkyNl, double ExtinctionMag,
    double Magnitude, double MagAtEye, double LimitingMag, double ZenithExtinction)
{
    /// <summary>Positive: seen, by this many magnitudes.</summary>
    public double Margin => LimitingMag - MagAtEye;
    public double SkyMagPerArcsec2 => SchaeferVisibility.NlToMagPerArcsec2(SkyNl);
}

/// <summary>
/// One evening after (or morning before) conjunction, judged at the "best time" of Yallop 1997 (sunset + 4/9 of the
/// lag; for mornings sunrise − 4/9 of the lag). ARCL, ARCV, DAZ and the width W′ are Yallop's: geocentric angles between
/// the centres of Sun and Moon, no refraction, DAZ = azimuth of Sun − azimuth of Moon, W′ = SD′(1 − cos ARCL) in
/// arcminutes with SD = 0.27245 π and SD′ = SD(1 + sin h sin π). The Topo values are Odeh's: topocentric, airless.
/// Sunset and moonset are almanac ones (upper limb, 34′ refraction, level horizon).
/// </summary>
public sealed record CrescentSighting(bool Evening, SkyTime SunEvent, SkyTime? MoonEvent, double LagMinutes, SkyTime BestTime,
    double AgeHours, double ArclDeg, double ArcvDeg, double DazDeg, double WidthArcmin, double ParallaxArcmin,
    double TopoArclDeg, double TopoArcvDeg, double TopoDazDeg, double TopoWidthArcmin, double MoonAltDeg, double SunAltDeg,
    double Q, double OdehV, CrescentPhysical? Physical)
{
    /// <summary>Part of the disc that is lit, per cent ((1 − cos ARCL)/2).</summary>
    public double IlluminatedPct => 50 * (1 - Math.Cos(ArclDeg * Math.PI / 180));

    /// <summary>Yallop's class A to F (NAO Technical Note 69, Table 5).</summary>
    public char YallopClass => LunarCrescent.YallopClass(Q);
    /// <summary>Odeh's zone A to D (Odeh 2004, section 6).</summary>
    public char OdehZone => LunarCrescent.OdehZone(OdehV);

    /// <summary>Maunder 1911 as fitted by Yallop (TN 69 eq. 3.1): ARCV &gt; 11 − |DAZ|/20 − DAZ²/100.</summary>
    public bool Maunder => ArcvDeg > 11 - Math.Abs(DazDeg) / 20 - DazDeg * DazDeg / 100;
    /// <summary>Indian Astronomical Ephemeris, after Schoch (TN 69 eq. 3.2): ARCV &gt; 10.3743 − 0.0137|DAZ| − 0.0097 DAZ².</summary>
    public bool Indian => ArcvDeg > 10.3743 - 0.0137 * Math.Abs(DazDeg) - 0.0097 * DazDeg * DazDeg;
    /// <summary>Bruin 1977 as fitted by Yallop (TN 69 eq. 3.3–3.4), W = 15′(1 − cos ARCL).</summary>
    public bool Bruin
    {
        get
        {
            double w = 15 * (1 - Math.Cos(ArclDeg * Math.PI / 180));
            return ArcvDeg > 12.4023 - 9.4878 * w + 3.9512 * w * w - 0.5632 * w * w * w;
        }
    }
    /// <summary>
    /// Fotheringham 1910 (MNRAS 70, 527): his own rough approximation, minimum altitude 12.0° − 0.008 DAZ², as quoted by
    /// Fatoohi 1998 (Durham PhD, p. 102, eq. 7.1; his curve itself, table 7.2, lies up to 1.2° higher near DAZ 15–20°).
    /// Fotheringham's altitude is the Moon's true geocentric altitude at sunset; like Yallop's readings of Maunder and
    /// the Indian table it is applied here to ARCV at the best time.
    /// </summary>
    public bool Fotheringham => ArcvDeg > 12.0 - 0.008 * DazDeg * DazDeg;

    public bool Meets(CrescentCriterion c) => c switch
    {
        CrescentCriterion.Yallop => Q > -0.014,
        CrescentCriterion.YallopWithC => Q > -0.160,
        CrescentCriterion.Odeh => OdehV >= 5.65,
        CrescentCriterion.OdehWithB => OdehV >= 2,
        CrescentCriterion.Schaefer => Physical is { Margin: >= 0 },
        CrescentCriterion.Lag48 => LagMinutes >= 48,
        CrescentCriterion.Lag40 => LagMinutes >= 40,
        CrescentCriterion.Indian => Indian,
        CrescentCriterion.Maunder => Maunder,
        _ => false,
    };
}

/// <summary>The same evenings and mornings worked out with ΔT moved by <see cref="ShiftSeconds"/>.</summary>
public sealed record CrescentVariant(double ShiftSeconds, SkyTime Conjunction, IReadOnlyList<CrescentSighting> Evenings,
    IReadOnlyList<CrescentSighting> Mornings);

/// <summary>
/// One conjunction with the evenings after it and the mornings before it (both in time order). When ΔT is uncertain by
/// 30 s or more, <see cref="Minus"/> and <see cref="Plus"/> hold the same evenings and mornings for ΔT − σ and ΔT + σ.
/// </summary>
public sealed record Lunation(SkyTime Conjunction, IReadOnlyList<CrescentSighting> Evenings,
    IReadOnlyList<CrescentSighting> Mornings, double DeltaTSigmaSeconds, CrescentVariant? Minus, CrescentVariant? Plus)
{
    /// <summary>The first evening on which the new crescent passes the rule.</summary>
    public CrescentSighting? First(CrescentCriterion c) => Evenings.FirstOrDefault(e => e.Meets(c));
    /// <summary>The last morning on which the old crescent passes the rule.</summary>
    public CrescentSighting? Last(CrescentCriterion c) => Mornings.LastOrDefault(e => e.Meets(c));

    /// <summary>
    /// Days by which the first evening moves if ΔT is one σ smaller (Item1) or larger (Item2); 0 = the same evening;
    /// null when ΔT is well known or nothing passes.
    /// </summary>
    public (int Minus, int Plus)? FirstEveningShift(CrescentCriterion c)
    {
        if (Minus == null || Plus == null || First(c) is not { } f) return null;
        int Shift(CrescentVariant v) => v.Evenings.FirstOrDefault(e => e.Meets(c)) is { } g
            ? (int)Math.Round(g.SunEvent.Ut - f.SunEvent.Ut) : 99;
        return (Shift(Minus), Shift(Plus));
    }

    /// <summary>The same for the last morning of the old crescent.</summary>
    public (int Minus, int Plus)? LastMorningShift(CrescentCriterion c)
    {
        if (Minus == null || Plus == null || Last(c) is not { } f) return null;
        int Shift(CrescentVariant v) => v.Mornings.LastOrDefault(e => e.Meets(c)) is { } g
            ? (int)Math.Round(g.SunEvent.Ut - f.SunEvent.Ut) : 99;
        return (Shift(Minus), Shift(Plus));
    }
}

public sealed record CrescentOptions
{
    /// <summary>Also judge the old crescent on the mornings before conjunction.</summary>
    public bool Mornings { get; init; } = true;
    /// <summary>Run the Schaefer model for each twilight (about half the cost).</summary>
    public bool Physical { get; init; } = true;
    /// <summary>Weather, observer and skyline for the Schaefer model. The skyline is used by that model only.</summary>
    public VisibilityConditions Conditions { get; init; } = new();
    /// <summary>Repeat each lunation at ΔT ± σ when σ is at least <see cref="LunarCrescent.VariantSigmaSeconds"/>.</summary>
    public bool DeltaTVariants { get; init; } = true;
}

/// <summary>A month of a lunar calendar that begins at the sunset of the first crescent.</summary>
/// <param name="Sighting">The evening that begins day 1 (the crescent of that evening).</param>
/// <param name="LengthDays">Days to the next month start; null for the last month of the list.</param>
/// <param name="Forced">The rule did not pass on this evening: the month begins here because the one before
/// had reached 30 days (or, if none of the evenings passed at all, on the last one looked at).</param>
/// <param name="Number">Babylonian month number, 1 = Nisannu … 12 = Addaru, 13 = a thirteenth month; null if not named.</param>
public sealed record MonthStart(Lunation Lunation, CrescentSighting Sighting, int? LengthDays, bool Forced, int? Number)
{
    public string? BabylonianName => Number is { } n ? LunarCrescent.BabylonianMonthName(n) : null;
}

/// <summary>How risings and settings are taken for the Lunar Six.</summary>
public sealed record LunarSixOptions
{
    /// <summary>True: the upper limbs of Sun and Moon on the apparent horizon (first gleam, last gleam). False: the centres.</summary>
    public bool UpperLimb { get; init; } = true;
    /// <summary>Measured skyline of the site; null = level horizon at 0°.</summary>
    public HorizonProfile? Horizon { get; init; }
    public double PressureHPa { get; init; } = Archaeo.StandardPressureHPa;
    public double TemperatureC { get; init; } = Archaeo.StandardTemperatureC;
    /// <summary>
    /// Observer's eye above the plain (m), e.g. on a wall or a temple terrace: the level horizon then lies
    /// <see cref="LunarCrescent.DipDeg"/> below the astronomical one. Not applied to a measured skyline, which is already
    /// seen from the observer's height.
    /// </summary>
    public double ObserverHeightM { get; init; }
}

/// <summary>One of the Lunar Six: the interval between the Sun's and the Moon's crossing of the horizon.</summary>
/// <param name="Name">NA (new crescent), ŠÚ, na, ME, GE₆ or KUR.</param>
/// <param name="Day">Day of the Babylonian month (day 1 begins at the sunset of first visibility); null if that is unknown.</param>
public sealed record LunarSixValue(string Name, SkyTime SunEvent, SkyTime MoonEvent, int? Day)
{
    public double Minutes => Math.Abs(MoonEvent.Ut - SunEvent.Ut) * 1440;
    /// <summary>Time degrees: 1 UŠ = 4 minutes (1/360 of a day).</summary>
    public double Us => Minutes / 4;
}

/// <summary>The six intervals of one month, for one value of ΔT.</summary>
public sealed record LunarSixSet(double ShiftSeconds, SkyTime Conjunction, SkyTime FullMoon, SkyTime NextConjunction,
    SkyTime? FirstSunset, int? LengthDays, LunarSixValue? NewCrescent, LunarSixValue? Su, LunarSixValue? Na,
    LunarSixValue? Me, LunarSixValue? Ge6, LunarSixValue? Kur)
{
    public IEnumerable<LunarSixValue?> All => new[] { NewCrescent, Su, Na, Me, Ge6, Kur };
}

/// <summary>The Lunar Six of a month, with the crescent evidence for its first and last day and the ΔT ± σ variants.</summary>
public sealed record LunarSixMonth(LunarSixSet Nominal, LunarSixSet? Minus, LunarSixSet? Plus, double DeltaTSigmaSeconds,
    Lunation Lunation, Lunation NextLunation);

/// <summary>
/// First and last visibility of the lunar crescent, month beginnings and the Babylonian Lunar Six.
/// <para>Criteria, each judged at Yallop's best time (sunset + 4/9 lag):</para>
/// <list type="bullet">
/// <item>Yallop 1997, NAO Technical Note 69: q = (ARCV − (11.8371 − 6.3226 W′ + 0.7319 W′² − 0.1018 W′³))/10, classes
///   A q &gt; 0.216, B &gt; −0.014, C &gt; −0.160, D &gt; −0.232, E &gt; −0.293, F below (read from the Note).</item>
/// <item>Odeh 2004, Experimental Astronomy 18, 39: V = ARCV − (−0.1018 W³ + 0.7319 W² − 6.3226 W + 7.1651) with
///   topocentric airless ARCV and topocentric W; zones A V ≥ 5.65, B ≥ 2, C ≥ −0.96, D below (read from the paper).</item>
/// <item>Schaefer's physical model (<see cref="SchaeferVisibility"/>): see <see cref="CrescentMagnitude"/> for what is
///   approximated.</item>
/// <item>Lag rules, Maunder, Indian (Schoch), Bruin, Fotheringham: see <see cref="CrescentSighting"/>.</item>
/// </list>
/// <para>Lunar Six (Sachs and Hunger 1988, Diaries I, introduction; Brack-Bernsen): NA sunset to moonset on the evening
/// of first visibility; ŠÚ moonset to sunrise at the last moonset before sunrise; na sunrise to moonset at the first
/// moonset after sunrise; ME moonrise to sunset at the last moonrise before sunset; GE₆ sunset to moonrise at the first
/// moonrise after sunset; KUR moonrise to sunrise on the last morning the Moon is seen. 1 UŠ = 4 minutes.</para>
/// </summary>
public static class LunarCrescent
{
    /// <summary>ΔT ± σ variants are worked out when σ is at least this (s): 30 s moves the Moon 15″ against the horizon.</summary>
    public const double VariantSigmaSeconds = 30;

    private const double Deg = Math.PI / 180;
    private const double EarthRadiusKm = 6378.14, MoonRadiusKm = 1737.4, SunRadiusKm = 695700;
    private const double MoonBMinusV = 0.92;

    public static char YallopClass(double q) => q > 0.216 ? 'A' : q > -0.014 ? 'B' : q > -0.160 ? 'C' : q > -0.232 ? 'D' : q > -0.293 ? 'E' : 'F';

    public static char OdehZone(double v) => v >= 5.65 ? 'A' : v >= 2 ? 'B' : v >= -0.96 ? 'C' : 'D';

    public static string YallopText(char c) => c switch
    {
        'A' => "easily visible",
        'B' => "visible under perfect conditions",
        'C' => "may need optical aid to find it",
        'D' => "optical aid needed",
        'E' => "not visible with a telescope",
        _ => "not visible, below the Danjon limit",
    };

    public static string OdehText(char c) => c switch
    {
        'A' => "visible by naked eye",
        'B' => "visible with optical aid, could be seen by naked eye",
        'C' => "visible with optical aid only",
        _ => "not visible even with optical aid",
    };

    public static string CriterionName(CrescentCriterion c) => c switch
    {
        CrescentCriterion.Yallop => "Yallop A–B (q > −0.014)",
        CrescentCriterion.YallopWithC => "Yallop A–C (q > −0.160)",
        CrescentCriterion.Odeh => "Odeh zone A (V ≥ 5.65)",
        CrescentCriterion.OdehWithB => "Odeh zones A–B (V ≥ 2)",
        CrescentCriterion.Schaefer => "Schaefer physical model",
        CrescentCriterion.Lag48 => "Lag ≥ 12 UŠ (48 min)",
        CrescentCriterion.Lag40 => "Lag ≥ 10 UŠ (40 min, TU 11)",
        CrescentCriterion.Indian => "Indian / Schoch",
        CrescentCriterion.Maunder => "Maunder",
        _ => c.ToString(),
    };

    private static readonly string[] MonthNames =
    {
        "Nisannu", "Ajjaru", "Simānu", "Duʾūzu", "Abu", "Ulūlu", "Tašrītu", "Araḫsamnu", "Kislīmu", "Ṭebētu", "Šabāṭu", "Addaru",
    };
    private static readonly string[] Roman = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI", "XII" };

    /// <summary>"I Nisannu" … "XII Addaru" (Sachs and Hunger's spelling); 13 = a thirteenth month.</summary>
    public static string BabylonianMonthName(int number) => number is >= 1 and <= 12
        ? $"{Roman[number - 1]} {MonthNames[number - 1]}"
        : "13th month (intercalary: XII₂ Addaru II or, earlier in the year, VI₂ Ulūlu II)";

    /// <summary>
    /// V magnitude of the whole crescent: Krisciunas and Schaefer 1991, eq. 9, m = −12.73 + 0.026|α| + 4×10⁻⁹ α⁴ for
    /// phase angle α in degrees (the formula the app's moonlight model uses), moved from the mean distance to the
    /// distance of the day. Approximations of the physical verdict built on it: (1) the crescent, an arc under 1′
    /// wide and some 20′–30′ long, is treated as one source holding all its light, as the Swiss Ephemeris does in
    /// its heliacal module; the eye does add light along a thin line, but not perfectly, so this is on the generous
    /// side; (2) the phase law is an extrapolation beyond α ≈ 150°, and the shortening of the horns near the Danjon
    /// limit is not modelled; (3) the Moon's own light is left out of the sky brightness; (4) V band only.
    /// </summary>
    public static double CrescentMagnitude(double phaseAngleDeg, double distanceKm)
    {
        double a = Math.Abs(phaseAngleDeg);
        return -12.73 + 0.026 * a + 4e-9 * Math.Pow(a, 4) + 5 * Math.Log10(distanceKm / 384400.0);
    }

    // ---------------------------------------------------------------- crescents

    /// <summary>
    /// Every conjunction from <paramref name="start"/> to <paramref name="end"/> with its evenings and mornings.
    /// CPU-bound: about 5 ms per lunation on a PC, three times that where ΔT is uncertain; call it off the UI thread.
    /// </summary>
    public static List<Lunation> Find(GeoLocation where, SkyTime start, SkyTime end, CrescentOptions? options = null,
        Action<double>? progress = null, CancellationToken ct = default)
    {
        options ??= new CrescentOptions();
        var obs = where.ToObserver();
        var list = new List<Lunation>();
        double span = Math.Max(end.Ut - start.Ut, 1);
        double ut = start.Ut;
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var conj = AE.SearchMoonPhase(0, new AstroTime(ut), 40);
            if (conj == null || conj.ut >= end.Ut) break;
            list.Add(Evaluate(obs, conj.ut, options));
            ut = conj.ut + 25;
            progress?.Invoke(Math.Clamp((conj.ut - start.Ut) / span, 0, 1));
        }
        progress?.Invoke(1);
        return list;
    }

    /// <summary>The lunation whose conjunction is the last one before <paramref name="t"/>.</summary>
    public static Lunation LunationBefore(GeoLocation where, SkyTime t, CrescentOptions? options = null)
    {
        var conj = LastConjunctionBefore(t.Ut);
        return Evaluate(where.ToObserver(), conj, options ?? new CrescentOptions());
    }

    private static double LastConjunctionBefore(double ut)
    {
        var c = AE.SearchMoonPhase(0, new AstroTime(ut - 31), 40)!;
        var next = AE.SearchMoonPhase(0, c.AddDays(25), 40);
        return next != null && next.ut <= ut ? next.ut : c.ut;
    }

    private static Lunation Evaluate(Observer obs, double conjUt, CrescentOptions options)
    {
        // Seeds: UT of the sunsets after and the sunrises before conjunction. They are found once, at the nominal ΔT
        // (a change of ΔT moves a sunset by well under a second), so that the variants line up evening for evening.
        var conj = new AstroTime(conjUt);
        var eveningSeeds = new List<double>();
        var morningSeeds = new List<double>();
        var evenings = new List<CrescentSighting>();
        var mornings = new List<CrescentSighting>();

        var t = conj;
        for (int i = 0; i < 6; i++)
        {
            var ss = AE.SearchRiseSet(Body.Sun, obs, Direction.Set, t, 1.5);
            if (ss == null) break;
            var s = Sighting(obs, ss.ut, true, conjUt, options);
            if (s == null) break;
            eveningSeeds.Add(ss.ut);
            evenings.Add(s);
            t = ss.AddDays(0.5);
            // Three evenings at least, on until the crescent is plain (class A) and every rule has passed once: a rule
            // still failing then (a short lag on an autumn evening, Odeh's zone A) would otherwise have no first evening.
            if (i >= 2 && s.Q > 0.216 && EveryRulePassed(evenings, options.Physical)) break;
        }
        if (options.Mornings)
        {
            var rises = new List<double>();
            var r = AE.SearchRiseSet(Body.Sun, obs, Direction.Rise, conj.AddDays(-6.2), 1.5);
            while (r != null && r.ut < conjUt)
            {
                rises.Add(r.ut);
                r = AE.SearchRiseSet(Body.Sun, obs, Direction.Rise, r.AddDays(0.5), 1.5);
            }
            for (int i = rises.Count - 1, n = 0; i >= 0; i--, n++)
            {
                var s = Sighting(obs, rises[i], false, conjUt, options);
                if (s == null) break;
                morningSeeds.Insert(0, rises[i]);
                mornings.Insert(0, s);
                if (n >= 2 && s.Q > 0.216 && EveryRulePassed(mornings, options.Physical)) break;
            }
        }

        double sigma = DeltaT.CautiousSigmaSeconds(conjUt);
        CrescentVariant? minus = null, plus = null;
        if (options.DeltaTVariants && sigma >= VariantSigmaSeconds && double.IsFinite(sigma))
        {
            CrescentVariant Variant(double shift)
            {
                // Added to whatever shift the caller already has on this thread.
                using var scope = DeltaT.ShiftOnThisThread(DeltaT.ShiftSecondsOnThisThread + shift);
                var c = AE.SearchMoonPhase(0, new AstroTime(conjUt - 2), 5) ?? new AstroTime(conjUt);
                var ev = eveningSeeds.Select(u => Sighting(obs, u, true, c.ut, options)).OfType<CrescentSighting>().ToList();
                var mo = morningSeeds.Select(u => Sighting(obs, u, false, c.ut, options)).OfType<CrescentSighting>().ToList();
                return new CrescentVariant(shift, new SkyTime(c.ut), ev, mo);
            }
            minus = Variant(-sigma);
            plus = Variant(sigma);
        }
        return new Lunation(new SkyTime(conjUt), evenings, mornings, sigma, minus, plus);
    }

    private static readonly CrescentCriterion[] Rules = Enum.GetValues<CrescentCriterion>();

    /// <summary>Every rule (Schaefer's only when the physical model runs) passes on at least one of <paramref name="seen"/>.</summary>
    private static bool EveryRulePassed(List<CrescentSighting> seen, bool physical) =>
        Rules.All(c => (c == CrescentCriterion.Schaefer && !physical) || seen.Exists(e => e.Meets(c)));

    /// <summary>One twilight. <paramref name="sunSeedUt"/> is the UT of the sunset (sunrise) within a few minutes.</summary>
    private static CrescentSighting? Sighting(Observer obs, double sunSeedUt, bool evening, double conjUt, CrescentOptions options)
    {
        var sunDir = evening ? Direction.Set : Direction.Rise;
        var sun = AE.SearchRiseSet(Body.Sun, obs, sunDir, new AstroTime(sunSeedUt - 0.02), 0.5);
        if (sun == null) return null;
        // The Moon's setting (rising) nearest the Sun's: within a few hours of it this close to conjunction.
        var moon = AE.SearchRiseSet(Body.Moon, obs, sunDir, sun.AddDays(-0.3), 0.8);
        double lagDays = moon == null ? double.NaN : evening ? moon.ut - sun.ut : sun.ut - moon.ut;
        double fraction = lagDays > 0 ? 4.0 / 9.0 * lagDays : 0;
        var best = sun.AddDays(evening ? fraction : -fraction);
        var g = Geometry(obs, best);

        double w = g.Width, wt = g.TopoWidth;
        double q = (g.Arcv - (11.8371 - 6.3226 * w + 0.7319 * w * w - 0.1018 * w * w * w)) / 10;
        double v = g.TopoArcv - (-0.1018 * wt * wt * wt + 0.7319 * wt * wt - 6.3226 * wt + 7.1651);

        CrescentPhysical? phys = null;
        if (options.Physical && moon != null && lagDays > 0)
            phys = Physical(obs, sun, moon, evening, options.Conditions);

        return new CrescentSighting(evening, new SkyTime(sun.ut), moon == null ? null : new SkyTime(moon.ut),
            lagDays * 1440, new SkyTime(best.ut), (best.ut - conjUt) * 24, g.Arcl, g.Arcv, g.Daz, w, g.ParallaxArcmin,
            g.TopoArcl, g.TopoArcv, g.TopoDaz, wt, g.MoonApparentAlt, g.SunAlt, q, v, phys);
    }

    private readonly record struct Geo(double Arcl, double Arcv, double Daz, double Width, double ParallaxArcmin,
        double TopoArcl, double TopoArcv, double TopoDaz, double TopoWidth, double MoonApparentAlt, double SunAlt);

    private static Geo Geometry(Observer obs, AstroTime t)
    {
        // Geocentric, true equator of date; altitudes for the place's meridian and latitude (Yallop's ARCV and DAZ).
        var rot = AE.Rotation_EQJ_EQD(t);
        var moonVec = AE.RotateVector(rot, AE.GeoMoon(t));
        var sunVec = AE.RotateVector(rot, AE.GeoVector(Body.Sun, t, Aberration.Corrected));
        var moonEq = AE.EquatorFromVector(moonVec);
        var sunEq = AE.EquatorFromVector(sunVec);
        var moonH = AE.Horizon(t, obs, moonEq.ra, moonEq.dec, Refraction.None);
        var sunH = AE.Horizon(t, obs, sunEq.ra, sunEq.dec, Refraction.None);
        double arcl = Angle(moonVec, sunVec);
        double arcv = moonH.altitude - sunH.altitude;
        double daz = Wrap180(sunH.azimuth - moonH.azimuth);
        double sinPi = EarthRadiusKm / (moonEq.dist * AE.KM_PER_AU);
        double parallax = Math.Asin(sinPi) / Deg * 60;                       // arcminutes
        double sd = 0.27245 * parallax;                                      // TN 69 eq. 3.8
        double sdTopo = sd * (1 + Math.Sin(moonH.altitude * Deg) * sinPi);   // eq. 3.9
        double width = sdTopo * (1 - Math.Cos(arcl * Deg));                  // eq. 3.10

        // Topocentric, airless (Odeh).
        var moonT = AE.Equator(Body.Moon, t, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        var sunT = AE.Equator(Body.Sun, t, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        var moonTh = AE.Horizon(t, obs, moonT.ra, moonT.dec, Refraction.None);
        var sunTh = AE.Horizon(t, obs, sunT.ra, sunT.dec, Refraction.None);
        double tArcl = Angle(moonT.vec, sunT.vec);
        double sdT = Math.Asin(MoonRadiusKm / (moonT.dist * AE.KM_PER_AU)) / Deg * 60;
        double tWidth = sdT * (1 - Math.Cos(tArcl * Deg));
        double app = moonTh.altitude + AE.RefractionAngle(Refraction.Normal, moonTh.altitude);
        return new Geo(arcl, arcv, daz, width, parallax, tArcl, moonTh.altitude - sunTh.altitude,
            Wrap180(sunTh.azimuth - moonTh.azimuth), tWidth, app, sunTh.altitude);
    }

    /// <summary>
    /// The Schaefer model through one twilight, every 2 minutes from an hour before sunset to moonset (moonrise to an
    /// hour after sunrise): the moment of the largest margin between the eye's limit and the crescent's magnitude
    /// after extinction.
    /// </summary>
    private static CrescentPhysical? Physical(Observer obs, AstroTime sun, AstroTime moon, bool evening, VisibilityConditions cond)
    {
        // From an hour before sunset (a thick crescent is found in daylight: "the moon became visible while the sun
        // stood there") to moonset, at most 3 hours after sunset; mirrored in the morning.
        const double Lead = 1 / 24.0, Longest = 3 / 24.0;
        var a = evening ? sun.AddDays(-Lead) : moon.ut < sun.ut - Longest ? sun.AddDays(-Longest) : moon;
        var b = evening ? (moon.ut > sun.ut + Longest ? sun.AddDays(Longest) : moon) : sun.AddDays(Lead);
        var sunA = AE.Equator(Body.Sun, a, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        var sunB = AE.Equator(Body.Sun, b, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        var moonA = AE.Equator(Body.Moon, a, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        var moonB = AE.Equator(Body.Moon, b, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        double elong = Angle(moonA.vec, sunA.vec);
        double mag = CrescentMagnitude(180 - elong, moonA.dist * AE.KM_PER_AU);

        double h = obs.height;
        var parts = SchaeferVisibility.Extinction(h, obs.latitude, sunA.ra * 15, cond.TemperatureAt(h), cond.RelativeHumidityPct);
        if (cond.ExtinctionV is { } kv && kv > 0) parts = parts.Scaled(kv / parts.Total);

        CrescentPhysical? best = null;
        int n = Math.Max(1, (int)Math.Ceiling((b.ut - a.ut) * 1440 / 2));
        for (int i = 0; i <= n; i++)
        {
            double f = (double)i / n;
            var t = a.AddDays((b.ut - a.ut) * f);
            var s = AE.Horizon(t, obs, LerpHours(sunA.ra, sunB.ra, f), sunA.dec + (sunB.dec - sunA.dec) * f, Refraction.None);
            var m = AE.Horizon(t, obs, LerpHours(moonA.ra, moonB.ra, f), moonA.dec + (moonB.dec - moonA.dec) * f, Refraction.None);
            double app = m.altitude + AE.RefractionAngle(Refraction.Normal, m.altitude);
            double horizon = cond.Horizon?.AltitudeAt(m.azimuth) ?? 0;
            if (app < horizon) continue;
            double sep = Separation(m.altitude, m.azimuth, s.altitude, s.azimuth);
            var sky = SchaeferVisibility.Sky(parts, app, s.altitude, sep);
            double dm = SchaeferVisibility.ExtinctionMag(parts, app);
            var th = SchaeferVisibility.Threshold(mag, MoonBMinusV, dm, sky.Total, cond);
            var p = new CrescentPhysical(new SkyTime(t.ut), app, s.altitude, sky.Total, dm, mag, th.ObjectMagAtEye,
                th.LimitingMagAtEye, parts.Total);
            if (best == null || p.Margin > best.Margin) best = p;
        }
        return best;
    }

    // ---------------------------------------------------------------- month starts

    /// <summary>
    /// Month beginnings from a run of consecutive lunations: day 1 begins at the sunset of the first evening that
    /// passes <paramref name="criterion"/>. With <paramref name="thirtyDayRule"/> a month has 29 or 30 days whatever
    /// the sky does, as in the Babylonian calendar (a crescent not seen on the evening after day 30 is taken as read).
    /// With <paramref name="babylonianNames"/> the months are numbered from Nisannu, taken as the first month that
    /// begins on or after the day of the spring equinox: the middle of the late Babylonian 19-year cycle's range. The
    /// actual intercalations are not predicted, so a name can be one month off, and where 13 months fall between two
    /// Nisannus the 13th is marked without saying which month was doubled. Months before the first Nisannu of the
    /// list stay unnamed.
    /// </summary>
    public static List<MonthStart> MonthStarts(IReadOnlyList<Lunation> lunations, CrescentCriterion criterion,
        bool thirtyDayRule = true, bool babylonianNames = false)
    {
        var starts = new List<(Lunation L, CrescentSighting S, bool Forced)>();
        foreach (var l in lunations)
        {
            if (l.Evenings.Count == 0) continue;
            var s = l.First(criterion);
            bool forced = s == null;
            s ??= l.Evenings[^1];
            if (thirtyDayRule && starts.Count > 0)
            {
                double prev = starts[^1].S.SunEvent.Ut;
                int days = (int)Math.Round(s.SunEvent.Ut - prev);
                int want = Math.Clamp(days, 29, 30);
                if (want != days && days is > 25 and < 35
                    && l.Evenings.FirstOrDefault(e => (int)Math.Round(e.SunEvent.Ut - prev) == want) is { } moved)
                {
                    s = moved;
                    forced = !moved.Meets(criterion) || want > days;
                }
            }
            starts.Add((l, s, forced));
        }

        var numbers = new int?[starts.Count];
        if (babylonianNames && starts.Count > 0)
        {
            // Spring equinoxes from the one before the first month on.
            var eq = AE.SearchSunLongitude(0, new AstroTime(starts[0].S.SunEvent.Ut - 370), 380);
            int i = 0;
            while (eq != null && i < starts.Count)
            {
                while (i < starts.Count && starts[i].S.SunEvent.Ut < eq.ut - 0.5) i++;
                var nextEq = AE.SearchSunLongitude(0, eq.AddDays(300), 100);
                // Only a month that begins within a month of the equinox can be Nisannu: the months of a year whose
                // Nisannu lies before the list stay unnamed.
                bool named = i < starts.Count && starts[i].S.SunEvent.Ut < eq.ut + 31;
                for (int n = 1; i < starts.Count && (nextEq == null || starts[i].S.SunEvent.Ut < nextEq.ut - 0.5); i++, n++)
                    if (named) numbers[i] = Math.Min(n, 13);
                eq = nextEq;
            }
        }

        var result = new List<MonthStart>(starts.Count);
        for (int k = 0; k < starts.Count; k++)
        {
            int? len = k + 1 < starts.Count ? (int)Math.Round(starts[k + 1].S.SunEvent.Ut - starts[k].S.SunEvent.Ut) : null;
            result.Add(new MonthStart(starts[k].L, starts[k].S, len, starts[k].Forced, numbers[k]));
        }
        return result;
    }

    // ---------------------------------------------------------------- Lunar Six

    /// <summary>
    /// The Lunar Six of the month whose conjunction is the last one before <paramref name="inMonth"/>. Day 1 begins at
    /// the sunset of the first evening that passes <paramref name="criterion"/>; KUR is taken on the last morning
    /// that passes it before the next conjunction. Risings and settings follow <paramref name="horizon"/>: apparent
    /// horizon (Bennett refraction for the given pressure and temperature), topocentric Moon, upper limbs or centres,
    /// the measured skyline if one is given, else a level horizon lowered by the dip for the observer's height. With ΔT uncertain by 30 s or more the whole
    /// month is repeated at ΔT ± σ.
    /// </summary>
    public static LunarSixMonth LunarSix(GeoLocation where, SkyTime inMonth, CrescentCriterion criterion,
        LunarSixOptions? horizon = null, CrescentOptions? options = null)
    {
        horizon ??= new LunarSixOptions();
        options ??= new CrescentOptions();
        var obs = where.ToObserver();
        double conjUt = LastConjunctionBefore(inMonth.Ut);
        var single = options with { DeltaTVariants = false };

        LunarSixSet Set(double shift, out Lunation lun, out Lunation next)
        {
            using var scope = DeltaT.ShiftOnThisThread(DeltaT.ShiftSecondsOnThisThread + shift);
            var c = AE.SearchMoonPhase(0, new AstroTime(conjUt - 2), 5) ?? new AstroTime(conjUt);
            var c2 = AE.SearchMoonPhase(0, c.AddDays(25), 40)!;
            var full = AE.SearchMoonPhase(180, c.AddDays(10), 12) ?? c.AddDays(14.77);
            lun = Evaluate(obs, c.ut, single);
            next = Evaluate(obs, c2.ut, single);
            return SixOf(obs, shift, lun, next, full, criterion, horizon);
        }

        var nominal = Set(0, out var lunation, out var nextLunation);
        double sigma = DeltaT.CautiousSigmaSeconds(conjUt);
        LunarSixSet? minus = null, plus = null;
        if (options.DeltaTVariants && sigma >= VariantSigmaSeconds && double.IsFinite(sigma))
        {
            minus = Set(-sigma, out _, out _);
            plus = Set(sigma, out _, out _);
        }
        // The crescent tables shown with the result carry their own ΔT variants.
        if (options.DeltaTVariants && sigma >= VariantSigmaSeconds)
        {
            lunation = Evaluate(obs, lunation.Conjunction.Ut, options);
            nextLunation = Evaluate(obs, nextLunation.Conjunction.Ut, options);
        }
        return new LunarSixMonth(nominal, minus, plus, sigma, lunation, nextLunation);
    }

    private static LunarSixSet SixOf(Observer obs, double shift, Lunation lun, Lunation next, AstroTime full,
        CrescentCriterion criterion, LunarSixOptions o)
    {
        // Day 1 begins at the sunset of first visibility.
        LunarSixValue? na1 = null;
        double? s1 = null;
        if (lun.First(criterion) is { MoonEvent: not null } first)
        {
            var ss = Refine(Body.Sun, obs, Direction.Set, first.SunEvent.Ut, o);
            var ms = Refine(Body.Moon, obs, Direction.Set, first.MoonEvent.Value.Ut, o);
            s1 = ss;
            na1 = new LunarSixValue("NA", new SkyTime(ss), new SkyTime(ms), 1);
        }
        int? Day(double ut) => s1 is { } s ? 1 + (int)Math.Floor(ut - s + 0.01) : null;

        int? length = null;
        if (s1 != null && next.First(criterion) is { } nextFirst)
            length = (int)Math.Round(nextFirst.SunEvent.Ut - s1.Value);

        // Full moon: the mornings and evenings on which the order of Sun and Moon at the horizon changes over.
        LunarSixValue? su = null, na = null, me = null, ge6 = null;
        var mornings = Pairs(obs, full, Direction.Rise, Direction.Set, o);
        for (int i = 1; i < mornings.Count; i++)
        {
            // moonset − sunrise: negative before opposition (the Moon sets first), positive after.
            if (mornings[i - 1].Diff < 0 && mornings[i].Diff >= 0)
            {
                su = new LunarSixValue("ŠÚ", new SkyTime(mornings[i - 1].Sun), new SkyTime(mornings[i - 1].Moon), Day(mornings[i - 1].Sun));
                na = new LunarSixValue("na", new SkyTime(mornings[i].Sun), new SkyTime(mornings[i].Moon), Day(mornings[i].Sun));
                break;
            }
        }
        var evenings = Pairs(obs, full, Direction.Set, Direction.Rise, o);
        for (int i = 1; i < evenings.Count; i++)
        {
            // moonrise − sunset: negative before opposition (the Moon is already up at sunset), positive after.
            if (evenings[i - 1].Diff < 0 && evenings[i].Diff >= 0)
            {
                // Both are dated by the day that begins at their sunset, the Babylonian practice (Goal-Year text SE 194:
                // "the 15th ME ... the 16th GE₆"; Huber's tables, Brack-Bernsen, "Prediction of Days and Pattern of the
                // Babylonian Lunar Six", note 10): ME, though measured just before that sunset, is written under the
                // next day, so ME and GE₆ fall on consecutive days.
                me = new LunarSixValue("ME", new SkyTime(evenings[i - 1].Sun), new SkyTime(evenings[i - 1].Moon), Day(evenings[i - 1].Sun + 0.02));
                ge6 = new LunarSixValue("GE₆", new SkyTime(evenings[i].Sun), new SkyTime(evenings[i].Moon), Day(evenings[i].Sun + 0.02));
                break;
            }
        }

        LunarSixValue? kur = null;
        if (next.Last(criterion) is { MoonEvent: not null } last)
        {
            double sr = Refine(Body.Sun, obs, Direction.Rise, last.SunEvent.Ut, o);
            double mr = Refine(Body.Moon, obs, Direction.Rise, last.MoonEvent.Value.Ut, o);
            kur = new LunarSixValue("KUR", new SkyTime(sr), new SkyTime(mr), Day(sr));
        }
        return new LunarSixSet(shift, lun.Conjunction, new SkyTime(full.ut), next.Conjunction, s1 is { } v ? new SkyTime(v) : null,
            length, na1, su, na, me, ge6, kur);
    }

    /// <summary>For the seven days around full moon: each sunrise (sunset) with the moonset (moonrise) nearest to it.</summary>
    private static List<(double Sun, double Moon, double Diff)> Pairs(Observer obs, AstroTime full, Direction sunDir,
        Direction moonDir, LunarSixOptions o)
    {
        var list = new List<(double, double, double)>();
        var t = full.AddDays(-3.6);
        while (true)
        {
            var sun = AE.SearchRiseSet(Body.Sun, obs, sunDir, t, 1.5);
            if (sun == null || sun.ut > full.ut + 3.6) break;
            t = sun.AddDays(0.5);
            var moon = AE.SearchRiseSet(Body.Moon, obs, moonDir, sun.AddDays(-0.5), 1.0);
            if (moon == null) continue;
            double s = Refine(Body.Sun, obs, sunDir, sun.ut, o);
            double m = Refine(Body.Moon, obs, moonDir, moon.ut, o);
            list.Add((s, m, m - s));
        }
        return list;
    }

    /// <summary>
    /// Altitude of the body's reference point (upper limb or centre) as seen, above the skyline in its direction
    /// (degrees): topocentric position, semi-diameter at the body's distance, refraction by the inverse of Bennett's
    /// formula at the given pressure and temperature (<see cref="Archaeo.RefractionForTrue"/>).
    /// </summary>
    private static double Clearance(Body body, Observer obs, double ut, LunarSixOptions o)
    {
        var t = new AstroTime(ut);
        var eq = AE.Equator(body, t, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        var hor = AE.Horizon(t, obs, eq.ra, eq.dec, Refraction.None);
        double alt = hor.altitude;
        if (o.UpperLimb)
            alt += Math.Asin((body == Body.Sun ? SunRadiusKm : MoonRadiusKm) / (eq.dist * AE.KM_PER_AU)) / Deg;
        alt += Archaeo.RefractionForTrue(alt, o.PressureHPa, o.TemperatureC);
        return alt - (o.Horizon?.AltitudeAt(hor.azimuth) ?? -DipDeg(o.ObserverHeightM));
    }

    /// <summary>
    /// The rising or setting under <paramref name="o"/> nearest an almanac one at <paramref name="ut0"/> (UT days).
    /// Level horizon: within a minute of it. With a skyline: the first appearance (rising) or last disappearance
    /// (setting) within 4 hours; if the body never crosses the skyline in that time the level-horizon instant is kept.
    /// </summary>
    internal static double Refine(Body body, Observer obs, Direction dir, double ut0, LunarSixOptions o)
    {
        double sign = dir == Direction.Rise ? 1 : -1;
        double F(double ut) => sign * Clearance(body, obs, ut, o); // negative before the event, positive after
        const double Step = 4.0 / 1440;
        double lo, hi;
        if (o.Horizon == null)
        {
            lo = ut0 - Step; hi = ut0 + Step;
            if (!(F(lo) < 0 && F(hi) >= 0)) { lo = ut0 - 5 * Step; hi = ut0 + 5 * Step; }
            if (!(F(lo) < 0 && F(hi) >= 0)) return ut0;
        }
        else
        {
            // Rising: the first upward crossing from half an hour before the level-horizon time on (a skyline below
            // 0° lets the body up early). Setting: the last downward crossing up to half an hour after it.
            double from = dir == Direction.Rise ? ut0 - 0.5 / 24 : ut0 - 4.0 / 24;
            double to = dir == Direction.Rise ? ut0 + 4.0 / 24 : ut0 + 0.5 / 24;
            double found = double.NaN;
            double prev = F(from);
            for (double u = from + Step; u <= to + 1e-9; u += Step)
            {
                double cur = F(u);
                if (prev < 0 && cur >= 0)
                {
                    found = u - Step;
                    if (dir == Direction.Rise) break;
                }
                prev = cur;
            }
            if (double.IsNaN(found)) return Refine(body, obs, dir, ut0, o with { Horizon = null });
            lo = found; hi = found + Step;
        }
        for (int i = 0; i < 22 && hi - lo > 0.25 / 86400; i++)
        {
            double mid = (lo + hi) / 2;
            if (F(mid) < 0) lo = mid; else hi = mid;
        }
        return (lo + hi) / 2;
    }

    /// <summary>
    /// Dip of the sea-level (plain) horizon for an eye <paramref name="heightM"/> metres up, degrees: 1.76′ √h, the
    /// navigators' rule with the usual allowance for terrestrial refraction (Bowditch, NGA Pub. 9, 2019, vol. 1,
    /// appendix B; geometric dip √(2h/R) = 1.93′ √h for R = 6371 km). 10 m: 5.6′;
    /// 30 m: 9.6′. Heights are clamped to 0–3000 m.
    /// </summary>
    public static double DipDeg(double heightM) => heightM > 0 ? 1.76 * Math.Sqrt(Math.Min(heightM, 3000)) / 60 : 0;

    // ---------------------------------------------------------------- helpers

    private static double Angle(AstroVector a, AstroVector b)
    {
        double dot = a.x * b.x + a.y * b.y + a.z * b.z;
        double na = Math.Sqrt(a.x * a.x + a.y * a.y + a.z * a.z), nb = Math.Sqrt(b.x * b.x + b.y * b.y + b.z * b.z);
        return Math.Acos(Math.Clamp(dot / (na * nb), -1, 1)) / Deg;
    }

    private static double Wrap180(double d) => d - 360 * Math.Floor((d + 180) / 360);

    private static double LerpHours(double x, double y, double f)
    {
        double d = y - x;
        if (d > 12) d -= 24; else if (d < -12) d += 24;
        double r = x + d * f;
        return (r % 24 + 24) % 24;
    }

    private static double Separation(double alt1, double az1, double alt2, double az2)
    {
        double c = Math.Sin(alt1 * Deg) * Math.Sin(alt2 * Deg) + Math.Cos(alt1 * Deg) * Math.Cos(alt2 * Deg) * Math.Cos((az1 - az2) * Deg);
        return Math.Acos(Math.Clamp(c, -1, 1)) / Deg;
    }
}
