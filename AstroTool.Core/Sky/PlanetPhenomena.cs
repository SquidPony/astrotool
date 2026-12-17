using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>
/// The synodic phenomena of the Babylonian planetary texts, with the Greek letters of the modern literature
/// (Neugebauer; Hunger and Pingree; Swerdlow). Outer planets: Γ first appearance (morning), Φ first station,
/// Θ acronychal rising (last rising seen after sunset, before opposition), Ψ second station, Ω last appearance
/// (evening). Venus and Mercury: Ξ first appearance in the west (evening), Ω last in the west, Γ first in the east
/// (morning), Σ last in the east; their stations as Φ and Ψ. Oppositions and conjunctions are given as instants.
/// </summary>
public enum PlanetPhase
{
    /// <summary>Γ: first visibility in the morning (heliacal rising).</summary>
    FirstMorning,
    /// <summary>Σ (Venus, Mercury): last visibility in the morning.</summary>
    LastMorning,
    /// <summary>Ξ (Venus, Mercury): first visibility in the evening.</summary>
    FirstEvening,
    /// <summary>Ω: last visibility in the evening (heliacal setting).</summary>
    LastEvening,
    /// <summary>Φ: first station (the planet turns retrograde).</summary>
    FirstStation,
    /// <summary>Ψ: second station (the planet turns direct again).</summary>
    SecondStation,
    /// <summary>Θ (outer planets): acronychal rising, the last evening the planet is seen rising after sunset.</summary>
    AcronychalRising,
    /// <summary>Opposition in apparent longitude of date (outer planets).</summary>
    Opposition,
    /// <summary>Conjunction with the Sun in apparent longitude of date (superior conjunction for Venus and Mercury).</summary>
    Conjunction,
    /// <summary>Inferior conjunction (Venus, Mercury).</summary>
    InferiorConjunction,
}

/// <summary>How first and last visibility are judged.</summary>
public enum PlanetVisibilityRule
{
    /// <summary>The app's Schaefer model (<see cref="HeliacalPhysical"/>): extinction, twilight and moonlight, the eye.</summary>
    Physical,
    /// <summary>Arcus visionis: the Sun at least this far below the horizon when the planet is on it (Ptolemy's values by default).</summary>
    ArcusVisionis,
}

public sealed record PlanetPhenomenaOptions
{
    public PlanetVisibilityRule Rule { get; init; } = PlanetVisibilityRule.Physical;
    /// <summary>Weather, observer and skyline for the physical rule.</summary>
    public VisibilityConditions Conditions { get; init; } = new();
    /// <summary>Arcus visionis (degrees) for the geometric rule and for Θ; null = Ptolemy's value for the planet.</summary>
    public double? ArcusVisionisDeg { get; init; }
    /// <summary>Also list the conjunctions (and for outer planets the oppositions are always listed).</summary>
    public bool Conjunctions { get; init; } = true;
}

/// <param name="Time">For a visibility: the best moment of that twilight (physical rule) or the moment the planet is on
/// the horizon (arcus visionis); for a station, opposition or conjunction: the instant.</param>
/// <param name="ElongationDeg">Apparent longitude of the planet minus the Sun's, −180…180 (positive: east of the Sun, evening sky).</param>
/// <param name="SunAltDeg">The Sun's true altitude at <paramref name="Time"/> (visibilities only).</param>
/// <param name="ArcusVisionisDeg">The Sun's depression when the planet is at true altitude 0 on that day: the classical
/// arcus visionis the sighting implies (physical rule) or uses (geometric rule).</param>
/// <param name="MarginMag">Physical rule: magnitudes by which the planet beat the eye's limit at its best moment.</param>
/// <param name="Note">E.g. that an apparition of Mercury had no visible day at all.</param>
public sealed record PlanetPhenomenon(Body Planet, PlanetPhase Kind, SkyTime Time, double LongitudeDeg, double LatitudeDeg,
    double ElongationDeg, double Magnitude, double? SunAltDeg, double? ArcusVisionisDeg, double? MarginMag, string? Note)
{
    public string Letter => PlanetPhenomena.Letter(Planet, Kind);
    public string Name => PlanetPhenomena.Description(Planet, Kind);
    /// <summary>A visibility that was looked for but not found (an omitted apparition); <see cref="Time"/> is then the end of the search.</summary>
    public bool Missing => Note != null && MarginMag == null && SunAltDeg == null && IsVisibility;
    public bool IsVisibility => Kind is PlanetPhase.FirstMorning or PlanetPhase.LastMorning or PlanetPhase.FirstEvening
        or PlanetPhase.LastEvening or PlanetPhase.AcronychalRising;
}

/// <summary>
/// Greek-letter phenomena of Mercury … Saturn at a site, for Goal-Year and Diary work.
/// <para>Visibility, physical rule: each morning (evening) twilight judged exactly as the heliacal tool judges it
/// (<see cref="HeliacalPhysical.PlanetTwilight"/>: Schaefer's model sampled every 2 minutes from Sun −18° to sunrise,
/// the planet above the skyline, magnitude from Astronomy Engine). Stepping day by day outward from the conjunction,
/// the first twilight in which the planet is seen gives Γ / Ξ, and stepping back from the next conjunction the first
/// seen gives Ω / Σ.</para>
/// <para>Visibility, arcus visionis rule: the planet is seen on a morning (evening) when the Sun's true altitude is at
/// or below −AV at the moment the planet is at true altitude 0 (Ptolemy's and Schoch's definition, as
/// <see cref="Heliacal"/> uses for stars). Default AV: Ptolemy, Almagest XIII.7 (Toomer 1984): Saturn 11°, Jupiter 10°,
/// Mars 11½°, Venus 5°, Mercury 10°. Θ is always judged this way: the last evening before opposition on which the
/// planet rises after sunset with the Sun already AV below the horizon.</para>
/// <para>Stations: extremes of the apparent geocentric longitude on the true ecliptic and equinox of date (light-time,
/// aberration), found to about a minute; for slow planets the station is flat, so a minute of time is not a minute of
/// longitude that anyone could see. Oppositions and conjunctions in the same longitudes.</para>
/// </summary>
public static class PlanetPhenomena
{
    public static readonly IReadOnlyList<Body> Planets = new[] { Body.Mercury, Body.Venus, Body.Mars, Body.Jupiter, Body.Saturn };

    /// <summary>Ptolemy's arcus visionis, Almagest XIII.7 (as tabulated in docs/research/heliacal-visibility.md).</summary>
    public static double PtolemyArcusVisionis(Body p) => p switch
    {
        Body.Saturn => 11,
        Body.Jupiter => 10,
        Body.Mars => 11.5,
        Body.Venus => 5,
        Body.Mercury => 10,
        _ => 10,
    };

    public static bool IsInner(Body p) => p is Body.Mercury or Body.Venus;

    public static string Letter(Body p, PlanetPhase k) => k switch
    {
        PlanetPhase.FirstMorning => "Γ",
        PlanetPhase.LastMorning => "Σ",
        PlanetPhase.FirstEvening => "Ξ",
        PlanetPhase.LastEvening => "Ω",
        PlanetPhase.FirstStation => "Φ",
        PlanetPhase.SecondStation => "Ψ",
        PlanetPhase.AcronychalRising => "Θ",
        PlanetPhase.Opposition => "☍",
        _ => "☌",
    };

    public static string Description(Body p, PlanetPhase k) => k switch
    {
        PlanetPhase.FirstMorning => IsInner(p) ? "first appearance in the east (morning)" : "first appearance (morning)",
        PlanetPhase.LastMorning => "last appearance in the east (morning)",
        PlanetPhase.FirstEvening => "first appearance in the west (evening)",
        PlanetPhase.LastEvening => IsInner(p) ? "last appearance in the west (evening)" : "last appearance (evening)",
        PlanetPhase.FirstStation => "first station (turns retrograde)",
        PlanetPhase.SecondStation => "second station (turns direct)",
        PlanetPhase.AcronychalRising => "acronychal rising (last rising seen after sunset)",
        PlanetPhase.Opposition => "opposition",
        PlanetPhase.InferiorConjunction => "inferior conjunction",
        _ => IsInner(p) ? "superior conjunction" : "conjunction with the Sun",
    };

    private const double Deg = Math.PI / 180;

    /// <summary>
    /// The phenomena of <paramref name="planet"/> from <paramref name="start"/> to <paramref name="end"/> at
    /// <paramref name="where"/>, in time order. CPU-bound: a few seconds per planet and decade on a PC; off the UI thread.
    /// </summary>
    public static List<PlanetPhenomenon> Find(Body planet, GeoLocation where, SkyTime start, SkyTime end,
        PlanetPhenomenaOptions? options = null, Action<double>? progress = null, CancellationToken ct = default)
    {
        options ??= new PlanetPhenomenaOptions();
        var obs = where.ToObserver();
        bool inner = IsInner(planet);
        double av = options.ArcusVisionisDeg is > 0 and < 30 ? options.ArcusVisionisDeg.Value : PtolemyArcusVisionis(planet);
        // Longest stretch looked through from a conjunction for a first or last visibility.
        double reach = planet switch { Body.Mars => 200, Body.Venus => 150, Body.Mercury => 60, _ => 120 };
        double pad = reach + 10;

        // Conjunctions (180 for outer planets, both 0 and 180 for inner ones) and oppositions, refined to longitude of date.
        var events = new List<(double Ut, PlanetPhase Kind)>();
        foreach (double rel in new[] { 0.0, 180.0 })
        {
            var t = new AstroTime(start.Ut - pad);
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                var e = AE.SearchRelativeLongitude(planet, rel, t);
                if (e.ut > end.Ut + pad) break;
                PlanetPhase kind = inner ? (rel == 0 ? PlanetPhase.InferiorConjunction : PlanetPhase.Conjunction)
                    : (rel == 0 ? PlanetPhase.Opposition : PlanetPhase.Conjunction);
                events.Add((Refine(planet, e.ut, kind == PlanetPhase.Opposition ? 180 : 0), kind));
                t = e.AddDays(20);
            }
        }
        events.Sort((a, b) => a.Ut.CompareTo(b.Ut));

        var list = new List<PlanetPhenomenon>();
        double span = Math.Max(1, end.Ut - start.Ut + 2 * pad);
        for (int i = 0; i < events.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var (ut, kind) = events[i];
            double prev = i > 0 ? events[i - 1].Ut : ut - 2 * reach;
            double next = i + 1 < events.Count ? events[i + 1].Ut : ut + 2 * reach;
            // Look no further than halfway to the neighbouring conjunction or opposition (for inner planets: the
            // neighbouring conjunction of the other kind), and no further than the planet's reach.
            double back = Math.Min(reach, (ut - prev) * (inner ? 0.98 : 1.0));
            double fwd = Math.Min(reach, (next - ut) * (inner ? 0.98 : 1.0));
            if (!inner && kind == PlanetPhase.Conjunction)
            {
                back = Math.Min(reach, ut - prev); // back to the opposition
                fwd = Math.Min(reach, next - ut);
            }

            if (kind != PlanetPhase.Opposition && options.Conjunctions)
                list.Add(Instant(planet, kind, ut));

            switch (kind)
            {
                case PlanetPhase.Conjunction when !inner:
                    list.Add(Visibility(planet, obs, options, av, ut, back, false, true, PlanetPhase.LastEvening, ct));
                    list.Add(Visibility(planet, obs, options, av, ut, fwd, true, false, PlanetPhase.FirstMorning, ct));
                    break;
                case PlanetPhase.Opposition:
                    list.Add(Instant(planet, PlanetPhase.Opposition, ut));
                    list.Add(Acronychal(planet, obs, av, ut, Math.Min(back, 120), ct));
                    list.AddRange(Stations(planet, ut, planet == Body.Mars ? 60 : 100));
                    break;
                case PlanetPhase.InferiorConjunction:
                    list.Add(Visibility(planet, obs, options, av, ut, back, false, true, PlanetPhase.LastEvening, ct));
                    list.Add(Visibility(planet, obs, options, av, ut, fwd, true, false, PlanetPhase.FirstMorning, ct));
                    list.AddRange(Stations(planet, ut, planet == Body.Venus ? 40 : 25));
                    break;
                case PlanetPhase.Conjunction: // superior conjunction of Venus or Mercury
                    list.Add(Visibility(planet, obs, options, av, ut, back, true, true, PlanetPhase.LastMorning, ct));
                    list.Add(Visibility(planet, obs, options, av, ut, fwd, false, false, PlanetPhase.FirstEvening, ct));
                    break;
            }
            progress?.Invoke(Math.Clamp((ut - (start.Ut - pad)) / span, 0, 1));
        }
        progress?.Invoke(1);
        return list.Where(p => p.Time.Ut >= start.Ut && p.Time.Ut < end.Ut).OrderBy(p => p.Time.Ut).ToList();
    }

    // ---------------------------------------------------------------- ΔT

    /// <summary>
    /// How far each first or last visibility (and Θ) of <paramref name="nominal"/> moves when ΔT is shifted by
    /// −σ and +σ: the same search is run again under <see cref="DeltaT.ShiftOnThisThread(double)"/> and each phenomenon
    /// is matched to the one of the same kind nearest to it (within 20 days). The result is the change of the local
    /// calendar day at the site (local mean time), so 0 where the sighting stays on its evening or morning; null for a
    /// side on which no match was found (an apparition lost or gained). Stations, oppositions and conjunctions are
    /// instants of uniform time: ΔT moves them by σ on the clock only, and they are left out. Runs on the calling
    /// thread; about twice the cost of <see cref="Find"/>.
    /// </summary>
    public static Dictionary<PlanetPhenomenon, (int? Minus, int? Plus)> DeltaTDayShifts(Body planet, GeoLocation where,
        SkyTime start, SkyTime end, IReadOnlyList<PlanetPhenomenon> nominal, double sigmaSeconds,
        PlanetPhenomenaOptions? options = null, CancellationToken ct = default)
    {
        var result = new Dictionary<PlanetPhenomenon, (int? Minus, int? Plus)>(ReferenceEqualityComparer.Instance);
        var wanted = nominal.Where(p => p.Planet == planet && p.IsVisibility && !p.Missing).ToList();
        if (wanted.Count == 0 || !(sigmaSeconds > 0)) return result;
        double lonDays = where.LongitudeDeg / 360;
        long LocalDay(double ut) => (long)Math.Floor(ut + 0.5 + lonDays);
        var shifted = new List<PlanetPhenomenon>[2];
        double baseShift = DeltaT.ShiftSecondsOnThisThread;
        for (int i = 0; i < 2; i++)
        {
            using var scope = DeltaT.ShiftOnThisThread(baseShift + (i == 0 ? -sigmaSeconds : sigmaSeconds));
            shifted[i] = Find(planet, where, new SkyTime(start.Ut - 25), new SkyTime(end.Ut + 25), options, null, ct);
        }
        foreach (var p in wanted)
        {
            int? Shift(List<PlanetPhenomenon> alt)
            {
                PlanetPhenomenon? best = null;
                foreach (var a in alt)
                    if (a.Kind == p.Kind && !a.Missing && Math.Abs(a.Time.Ut - p.Time.Ut) < 20
                        && (best == null || Math.Abs(a.Time.Ut - p.Time.Ut) < Math.Abs(best.Time.Ut - p.Time.Ut)))
                        best = a;
                return best == null ? null : (int)(LocalDay(best.Time.Ut) - LocalDay(p.Time.Ut));
            }
            result[p] = (Shift(shifted[0]), Shift(shifted[1]));
        }
        return result;
    }

    // ---------------------------------------------------------------- visibility

    private readonly record struct Verdict(bool Seen, SkyTime Time, double SunAlt, double? Margin);

    /// <summary>
    /// Steps day by day from the conjunction at <paramref name="conjUt"/> (backward or forward, up to
    /// <paramref name="days"/>) through mornings or evenings; the first twilight in which the planet is seen.
    /// </summary>
    private static PlanetPhenomenon Visibility(Body planet, Observer obs, PlanetPhenomenaOptions o, double av, double conjUt,
        double days, bool morning, bool backward, PlanetPhase kind, CancellationToken ct)
    {
        // Step from local noons so that consecutive steps meet consecutive sunrises (sunsets).
        double noon = Math.Round(conjUt + obs.longitude / 360) - obs.longitude / 360;
        int n = Math.Max(1, (int)Math.Floor(days));
        for (int d = 0; d <= n; d++)
        {
            ct.ThrowIfCancellationRequested();
            // Morning: the sunrise after noon of day D is that of D + 1; evening: the sunset of day D.
            double from = backward ? noon - d - (morning ? 1 : 0) : noon + d;
            var v = o.Rule == PlanetVisibilityRule.Physical
                ? PhysicalDay(planet, obs, o.Conditions, from, morning)
                : ArcusDay(planet, obs, av, from, morning);
            if (v is { Seen: true } seen)
            {
                double? implied = o.Rule == PlanetVisibilityRule.Physical ? ImpliedArcus(planet, obs, seen.Time.Ut, morning) : av;
                return Make(planet, kind, seen.Time.Ut, seen.SunAlt, implied, seen.Margin, null);
            }
        }
        return Make(planet, kind, conjUt, null, null, null,
            $"not seen within {days:F0} days {(backward ? "before" : "after")} the conjunction{(planet == Body.Mercury ? " (an apparition without a visible day)" : "")}")
            with { Time = new SkyTime(backward ? conjUt - 0.001 : conjUt + 0.001) };
    }

    private static Verdict? PhysicalDay(Body planet, Observer obs, VisibilityConditions cond, double fromUt, bool morning)
    {
        var day = HeliacalPhysical.PlanetTwilight(planet, obs, cond, new SkyTime(fromUt), morning);
        if (day == null) return null;
        if (!day.Visible || day.Best == null) return new Verdict(false, day.SunEvent, 0, day.Best?.Margin);
        return new Verdict(true, day.Best.Time, day.Best.SunAltDeg, day.Best.Margin);
    }

    /// <summary>Arcus visionis: the Sun's true altitude when the planet is at true altitude 0, against −AV.</summary>
    private static Verdict? ArcusDay(Body planet, Observer obs, double av, double fromUt, bool morning)
    {
        var sunEvent = AE.SearchRiseSet(Body.Sun, obs, morning ? Direction.Rise : Direction.Set, new AstroTime(fromUt), 1);
        if (sunEvent == null) return null;
        AstroTime? p;
        try
        {
            // Morning: the planet's rising in the 12 hours before sunrise; evening: its setting in the 12 hours after sunset.
            p = morning
                ? AE.SearchAltitude(planet, obs, Direction.Rise, sunEvent.AddDays(-0.5), 0.5, 0)
                : AE.SearchAltitude(planet, obs, Direction.Set, sunEvent, 0.5, 0);
        }
        catch (InternalError) { return null; }
        if (p == null) return new Verdict(false, SkyTime.FromAstro(sunEvent), 0, null);
        double sunAlt = Heliacal.SunAltitude(p, obs);
        return new Verdict(sunAlt <= -av, SkyTime.FromAstro(p), sunAlt, null);
    }

    /// <summary>The classical arcus visionis on a day: the Sun's depression when the planet is at true altitude 0.</summary>
    private static double? ImpliedArcus(Body planet, Observer obs, double ut, bool morning)
    {
        try
        {
            var t = AE.SearchAltitude(planet, obs, morning ? Direction.Rise : Direction.Set, new AstroTime(ut - 0.3), 0.6, 0);
            return t == null ? null : -Heliacal.SunAltitude(t, obs);
        }
        catch (InternalError) { return null; }
    }

    /// <summary>Θ: stepping back from opposition, the first evening on which the planet rises after sunset with the Sun ≥ AV down.</summary>
    private static PlanetPhenomenon Acronychal(Body planet, Observer obs, double av, double oppUt, double days, CancellationToken ct)
    {
        double noon = Math.Round(oppUt + obs.longitude / 360) - obs.longitude / 360;
        for (int d = 0; d <= (int)days; d++)
        {
            ct.ThrowIfCancellationRequested();
            var ss = AE.SearchRiseSet(Body.Sun, obs, Direction.Set, new AstroTime(noon - d), 1);
            if (ss == null || ss.ut > oppUt) continue;
            AstroTime? rise;
            try { rise = AE.SearchAltitude(planet, obs, Direction.Rise, ss.AddDays(-0.2), 0.7, 0); }
            catch (InternalError) { continue; }
            if (rise == null || rise.ut < ss.ut) continue; // already up at sunset
            double sunAlt = Heliacal.SunAltitude(rise, obs);
            if (sunAlt <= -av) return Make(planet, PlanetPhase.AcronychalRising, rise.ut, sunAlt, -sunAlt, null, null);
        }
        return Make(planet, PlanetPhase.AcronychalRising, oppUt - 0.001, null, null, null, $"no rising seen within {days:F0} days before opposition");
    }

    // ---------------------------------------------------------------- stations and instants

    /// <summary>Apparent geocentric ecliptic longitude and latitude, true ecliptic and equinox of date (degrees).</summary>
    public static (double Lon, double Lat) EclipticOfDate(Body body, double ut)
    {
        var t = new AstroTime(ut);
        var v = AE.RotateVector(AE.Rotation_EQJ_ECT(t), AE.GeoVector(body, t, Aberration.Corrected));
        double r = Math.Sqrt(v.x * v.x + v.y * v.y + v.z * v.z);
        double lon = Math.Atan2(v.y, v.x) / Deg;
        return ((lon + 360) % 360, Math.Asin(v.z / r) / Deg);
    }

    private static double Wrap180(double d) => d - 360 * Math.Floor((d + 180) / 360);

    private static double Elongation(Body planet, double ut) =>
        Wrap180(EclipticOfDate(planet, ut).Lon - EclipticOfDate(Body.Sun, ut).Lon);

    /// <summary>The instant near <paramref name="ut0"/> at which the elongation in longitude equals <paramref name="target"/> (0 or 180).</summary>
    private static double Refine(Body planet, double ut0, double target)
    {
        double F(double u) => Wrap180(Elongation(planet, u) - target);
        double lo = ut0 - 2, hi = ut0 + 2;
        double flo = F(lo), fhi = F(hi);
        if (Math.Sign(flo) == Math.Sign(fhi) || Math.Abs(flo - fhi) > 90) return ut0;
        for (int i = 0; i < 40 && hi - lo > 1e-5; i++)
        {
            double mid = (lo + hi) / 2, fm = F(mid);
            if (Math.Sign(fm) == Math.Sign(flo)) { lo = mid; flo = fm; } else hi = mid;
        }
        return (lo + hi) / 2;
    }

    /// <summary>The stations within <paramref name="halfWidth"/> days of an opposition or inferior conjunction.</summary>
    private static IEnumerable<PlanetPhenomenon> Stations(Body planet, double centreUt, double halfWidth)
    {
        double LonUnwrapped(double u, double reference)
        {
            double l = EclipticOfDate(planet, u).Lon;
            return reference + Wrap180(l - reference);
        }
        double a = centreUt - halfWidth, b = centreUt + halfWidth;
        double prevLon = EclipticOfDate(planet, a).Lon, prevDiff = double.NaN;
        for (double u = a + 1; u <= b + 1e-9; u += 1)
        {
            double lon = LonUnwrapped(u, prevLon);
            double diff = lon - prevLon;
            if (!double.IsNaN(prevDiff) && Math.Sign(diff) != Math.Sign(prevDiff) && diff != 0)
            {
                bool first = prevDiff > 0; // direct → retrograde: a maximum of longitude
                // The extreme lies within [u − 2, u]: golden-section search on the signed longitude.
                double ref0 = lon;
                double G(double x) => (first ? 1 : -1) * LonUnwrapped(x, ref0);
                double lo = u - 2, hi = u;
                const double R = 0.6180339887498949;
                double x1 = hi - R * (hi - lo), x2 = lo + R * (hi - lo), g1 = G(x1), g2 = G(x2);
                while (hi - lo > 0.5 / 1440)
                {
                    if (g1 > g2) { hi = x2; x2 = x1; g2 = g1; x1 = hi - R * (hi - lo); g1 = G(x1); }
                    else { lo = x1; x1 = x2; g1 = g2; x2 = lo + R * (hi - lo); g2 = G(x2); }
                }
                yield return Instant(planet, first ? PlanetPhase.FirstStation : PlanetPhase.SecondStation, (lo + hi) / 2);
            }
            prevDiff = diff;
            prevLon = lon;
        }
    }

    private static PlanetPhenomenon Instant(Body planet, PlanetPhase kind, double ut) => Make(planet, kind, ut, null, null, null, null);

    private static PlanetPhenomenon Make(Body planet, PlanetPhase kind, double ut, double? sunAlt, double? av, double? margin, string? note)
    {
        var (lon, lat) = EclipticOfDate(planet, ut);
        double elong = Wrap180(lon - EclipticOfDate(Body.Sun, ut).Lon);
        double mag = AE.Illumination(planet, new AstroTime(ut)).mag;
        return new PlanetPhenomenon(planet, kind, new SkyTime(ut), lon, lat, elong, mag, sunAlt, av, margin, note);
    }
}
