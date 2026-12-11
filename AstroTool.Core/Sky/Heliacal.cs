using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>Heliacal (first morning) rising and (last evening) setting of a star in one year at a site.</summary>
public sealed record HeliacalResult(string StarId, string StarName, double ArcusVisionisDeg,
    SkyTime? Rising, SkyTime? Setting, string Method);

/// <summary>
/// Heliacal events by the classical arcus visionis criterion (Ptolemy, Almagest VIII.6 and XIII.7; Schoch 1924;
/// Neugebauer): the arcus visionis is the Sun's depression below the horizon at the moment the star is on the
/// horizon (true altitude 0°, no refraction), i.e. the difference in altitude between star and Sun. The star is seen
/// rising (or setting) on the first (last) day that depression is at least the arcus visionis. This is a geometric
/// model: haze, extinction, the star's azimuth distance from the Sun and the observer's eyes can shift the date by
/// several days, which is why the arcus visionis is adjustable.
/// <para>
/// Until the 2026-12 audit the star was taken at 1° true altitude, not 0°: the same number then meant a criterion
/// about 1° stricter (a day later for Sirius in Egypt) and could not be compared with published values or with the
/// "implied arcus visionis" of the physical model. <c>visibilityAltitude</c> still allows that variant.
/// </para>
/// </summary>
public static class Heliacal
{
    /// <summary>
    /// Default arcus visionis (degrees) by visual magnitude: 11.5 + 1.1·m, clamped to 9.5°–17° (Sirius 9.9°, magnitude
    /// 1: 12.6°, magnitude 2: 13.7°). For comparison: Sirius 9°–11° (9° is the traditional Egyptological value; Gautschy 2011 about 10°; Schaefer 2000
    /// about 11°); Ptolemy's Phaseis 12° for first-magnitude and 15° for second-magnitude stars. For stars of
    /// magnitude 1 and fainter this default is at the early (optimistic) end: the physical model at k = 0.25 implies
    /// 14°–17° for magnitude 1 and about 20° for the Pleiades (docs/ARCHAEO-AUDIT.md).
    /// </summary>
    public static double DefaultArcusVisionis(double mag) => Math.Clamp(11.5 + 1.1 * mag, 9.5, 17.0);

    /// <summary>
    /// Search the year starting at <paramref name="yearStart"/> for the star's heliacal rising and setting.
    /// <paramref name="visibilityAltitude"/> is the star's true altitude at which the Sun's depression is taken
    /// (default 0°: the classical definition).
    /// </summary>
    public static HeliacalResult Find(CatalogStar star, SkyTime yearStart, GeoLocation where,
        double? arcusVisionis = null, double visibilityAltitude = 0.0)
    {
        double av = arcusVisionis ?? DefaultArcusVisionis(star.VMag);
        var obs = where.ToObserver();
        var (ra, dec) = star.PositionAt(yearStart.Astro.tt / 365.25);
        SkyTime? rising = null, setting = null;
        lock (StarSlot.Gate)
        {
            AE.DefineStar(Body.Star1, ra / 15, dec, star.ParallaxMas > 0 ? 3261.56 / star.ParallaxMas : 1000);
            // Daily: when the star reaches the visibility altitude in the morning (rising) / evening (setting),
            // how deep is the Sun? Rising = first morning after a run of invisible mornings; setting = last evening.
            bool? prevMorning = null;
            bool? prevEvening = null;
            for (int day = 0; day < 366 + 60; day++)
            {
                var t0 = yearStart.AddDays(day - 30).Astro;
                AstroTime? up = null, down = null;
                try
                {
                    up = AE.SearchAltitude(Body.Star1, obs, Direction.Rise, t0, 1, visibilityAltitude);
                    down = AE.SearchAltitude(Body.Star1, obs, Direction.Set, t0, 1, visibilityAltitude);
                }
                catch (InternalError) { continue; } // rare search failure near grazing geometry: skip the day
                if (up != null)
                {
                    bool visible = SunAltitude(up, obs) <= -av;
                    var when = SkyTime.FromAstro(up);
                    if (prevMorning == false && visible && rising == null && when >= yearStart) rising = when;
                    prevMorning = visible;
                }
                if (down != null)
                {
                    bool visible = SunAltitude(down, obs) <= -av;
                    var when = SkyTime.FromAstro(down);
                    if (prevEvening == true && !visible && setting == null && when >= yearStart) setting = when.AddDays(-1);
                    prevEvening = visible;
                }
            }
        }
        return new HeliacalResult(star.Id, star.DisplayName, av, rising, setting,
            visibilityAltitude == 0
                ? $"Arcus visionis {av:F1}°: the Sun's depression (centre, no refraction) when the star is on the level horizon at true altitude 0° (Ptolemy's and Schoch's definition); the times are that moment"
                : $"Arcus visionis {av:F1}° with the star at {visibilityAltitude:F1}° true altitude (not the classical definition, which takes the star at 0°)");
    }

    internal static double SunAltitude(AstroTime t, Observer obs)
    {
        var eq = AE.Equator(Body.Sun, t, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        return AE.Horizon(t, obs, eq.ra, eq.dec, Refraction.None).altitude;
    }
}

/// <summary>A star or planet whose first and last visibilities are sought with the physical model.</summary>
public sealed record HeliacalTarget(string Id, string Name, CatalogStar? Star, Body? Planet)
{
    public static HeliacalTarget Of(CatalogStar s) => new(s.Id, s.DisplayName, s, null);
    public static HeliacalTarget Of(Body planet) => new(planet.ToString().ToLowerInvariant(), planet.ToString(), null, planet);

    /// <summary>
    /// B−V colour for the scotopic colour correction. Stars: Hipparcos B−V (0.5 if missing, swehel.c's default); planets:
    /// typical values (Allen's Astrophysical Quantities, 4th ed.).
    /// </summary>
    public double BMinusV => Star != null ? Star.BV ?? 0.5 : Planet switch
    {
        Body.Mercury => 0.93, Body.Venus => 0.82, Body.Mars => 1.36, Body.Jupiter => 0.83, Body.Saturn => 1.04,
        Body.Uranus => 0.56, Body.Neptune => 0.41, _ => 0.5,
    };
}

/// <summary>The physical model's verdict at one instant: geometry, sky, extinction and the eye's threshold.</summary>
public sealed record VisibilityMoment(SkyTime Time, double ObjectAltDeg, double ObjectAzDeg, double HorizonAltDeg,
    double SunAltDeg, double SunSeparationDeg, double SkyNl, bool SkyIsTwilight, double MoonNl, double ExtinctionMag,
    double ObjectMag, double ObjectMagAtEye, double LimitingMagAtEye, bool Scotopic, double ZenithExtinction)
{
    /// <summary>Limiting minus object magnitude at the eye: ≥ 0 means seen.</summary>
    public double Margin => LimitingMagAtEye - ObjectMagAtEye;
    public double SkyMagPerArcsec2 => SchaeferVisibility.NlToMagPerArcsec2(SkyNl);
}

/// <summary>
/// One morning or evening twilight: the best moment for seeing the object (largest margin; on plainly clear days the
/// first moment it beats the threshold by a full magnitude), or a note on why there was none.
/// </summary>
public sealed record HeliacalDay(SkyTime SunEvent, bool Morning, bool Visible, VisibilityMoment? Best, string? Note);

public enum HeliacalEventKind { FirstMorning, LastMorning, FirstEvening, LastEvening }

/// <summary>
/// A first or last visibility. <see cref="ArcusVisionisDeg"/> is the classical arcus visionis it implies: the Sun's
/// depression when the object is at true altitude 0 on that date (Ptolemy's and Schoch's definition), for comparison
/// with the arcus visionis method.
/// </summary>
public sealed record HeliacalEvent(HeliacalEventKind Kind, VisibilityMoment Moment, double? ArcusVisionisDeg)
{
    public string Label => Kind switch
    {
        HeliacalEventKind.FirstMorning => "First morning visibility (heliacal rising)",
        HeliacalEventKind.LastMorning => "Last morning visibility",
        HeliacalEventKind.FirstEvening => "First evening visibility",
        _ => "Last evening visibility (heliacal setting)",
    };
}

public sealed record PhysicalHeliacalResult(string Id, string Name, double ExtinctionV, bool ExtinctionDerived,
    IReadOnlyList<HeliacalEvent> Events, IReadOnlyList<HeliacalDay> Mornings, IReadOnlyList<HeliacalDay> Evenings,
    string Method)
{
    public HeliacalEvent? Rising => Events.FirstOrDefault(e => e.Kind == HeliacalEventKind.FirstMorning);
    public HeliacalEvent? Setting => Events.FirstOrDefault(e => e.Kind == HeliacalEventKind.LastEvening);
}

/// <summary>
/// Heliacal phenomena by Schaefer's physical visibility model (<see cref="SchaeferVisibility"/>). Each morning (evening)
/// the twilight from astronomical dawn to sunrise (sunset to dusk) is sampled every 2 minutes; at each sample the object
/// must stand above the local horizon (the measured skyline if given), and its magnitude after extinction is compared
/// with the eye's limiting magnitude against the sky in its direction (twilight, moonlight, night sky). A twilight in
/// which some sample passes counts as a sighting; the heliacal rising is the first morning sighting after unseen
/// mornings, the heliacal setting the last evening sighting before unseen evenings. As Schaefer (1987, 1993) stresses,
/// this is the date an attentive observer who knows where to look could first see the object; recorded first
/// sightings scatter by days with the weather.
/// </summary>
public static class HeliacalPhysical
{
    private const double StepMinutes = 2;
    /// <summary>Once the object beats the threshold by this much (mag), the twilight's scan stops: its verdict is settled.</summary>
    private const double ClearMargin = 1.0;

    public static PhysicalHeliacalResult Find(HeliacalTarget target, SkyTime yearStart, GeoLocation where,
        VisibilityConditions cond)
    {
        var obs = where.ToObserver();
        var mornings = new List<HeliacalDay>();
        var evenings = new List<HeliacalDay>();
        double kUsed = 0;
        bool derived = cond.ExtinctionV is null;
        object gate = target.Star != null ? StarSlot.Gate : new object();
        lock (gate)
        {
            if (target.Star is { } star)
            {
                var (ra, dec) = star.PositionAt(yearStart.Astro.tt / 365.25);
                AE.DefineStar(Body.Star1, ra / 15, dec, star.ParallaxMas > 0 ? 3261.56 / star.ParallaxMas : 1000);
            }
            var body = target.Star != null ? Body.Star1 : target.Planet!.Value;
            for (int day = -30; day < 366 + 30; day++)
            {
                var t0 = yearStart.AddDays(day).Astro;
                if (OneTwilight(target, body, obs, cond, t0, true, ref kUsed) is { } m) mornings.Add(m);
                if (OneTwilight(target, body, obs, cond, t0, false, ref kUsed) is { } e) evenings.Add(e);
            }

            var events = new List<HeliacalEvent>();
            var yearEnd = yearStart.AddDays(365.25);
            void Transitions(List<HeliacalDay> days, bool morning)
            {
                for (int i = 1; i < days.Count; i++)
                {
                    var (a, b) = (days[i - 1], days[i]);
                    if (b.SunEvent.Ut - a.SunEvent.Ut > 1.5) continue; // a gap (no sunrise or sunset): no verdict
                    // A change decided at the dark end of the window (Sun at −18°) is not a twilight phenomenon: it marks
                    // the object rising (setting) in full night, e.g. an outer planet's evening appearance before
                    // opposition. Such acronychal/cosmical dates hang on definitions, not on the sky (Schaefer 1987): skipped.
                    var decisive = b.Visible ? b.Best : a.Best;
                    if (decisive != null && decisive.SunAltDeg <= -17.8) continue; // the window's first/last sample
                    if (!a.Visible && b.Visible && b.SunEvent >= yearStart && b.SunEvent < yearEnd)
                        events.Add(Event(morning ? HeliacalEventKind.FirstMorning : HeliacalEventKind.FirstEvening, b, body, obs));
                    else if (a.Visible && !b.Visible && a.SunEvent >= yearStart && a.SunEvent < yearEnd)
                        events.Add(Event(morning ? HeliacalEventKind.LastMorning : HeliacalEventKind.LastEvening, a, body, obs));
                }
            }
            Transitions(mornings, true);
            Transitions(evenings, false);
            events.Sort((x, y) => x.Moment.Time.Ut.CompareTo(y.Moment.Time.Ut));

            // A derived k follows the season (aerosols, ozone): quote the value at the heliacal rising, else the mean.
            var ks = mornings.Concat(evenings).Where(d => d.Best != null).Select(d => d.Best!.ZenithExtinction).ToList();
            var key = events.FirstOrDefault(e => e.Kind == HeliacalEventKind.FirstMorning) ?? events.FirstOrDefault();
            kUsed = key?.Moment.ZenithExtinction ?? (ks.Count > 0 ? ks.Average() : kUsed);
            string kText = derived && ks.Count > 0
                ? $"k = {ks.Min():F2}–{ks.Max():F2} mag/air mass over the year (derived from the weather)"
                : $"k = {kUsed:F2} mag/air mass";
            string method = $"Schaefer physical model, {kText}, age {cond.ObserverAgeYears:F0}, Snellen {cond.Snellen:F1}"
                            + (cond.Horizon != null ? ", measured horizon" : ", flat horizon");
            return new PhysicalHeliacalResult(target.Id, target.Name, kUsed, derived, events, mornings, evenings, method);
        }
    }

    /// <summary>
    /// The first sunrise (or sunset) after <paramref name="t0"/> and the twilight before it (after it): the same
    /// verdict <see cref="Find"/> gives for that day; null when the Sun does not rise (set) within a day.
    /// </summary>
    private static HeliacalDay? OneTwilight(HeliacalTarget target, Body body, Observer obs, VisibilityConditions cond,
        AstroTime t0, bool morning, ref double kUsed)
    {
        if (morning)
        {
            var sr = AE.SearchRiseSet(Body.Sun, obs, Direction.Rise, t0, 1);
            if (sr == null) return null;
            var dawn = AE.SearchAltitude(Body.Sun, obs, Direction.Rise, sr.AddDays(-0.25), 0.25, -18);
            var start = dawn != null && sr.ut - dawn.ut < 4 / 24.0 ? dawn : sr.AddDays(-3 / 24.0);
            return Twilight(target, body, obs, cond, start, sr, SkyTime.FromAstro(sr), true, ref kUsed);
        }
        var ss = AE.SearchRiseSet(Body.Sun, obs, Direction.Set, t0, 1);
        if (ss == null) return null;
        var dusk = AE.SearchAltitude(Body.Sun, obs, Direction.Set, ss, 0.25, -18);
        var end = dusk != null && dusk.ut - ss.ut < 4 / 24.0 ? dusk : ss.AddDays(3 / 24.0);
        return Twilight(target, body, obs, cond, ss, end, SkyTime.FromAstro(ss), false, ref kUsed);
    }

    /// <summary>
    /// One morning (evening) twilight of a planet by the physical model: the first sunrise (sunset) after
    /// <paramref name="from"/>, judged exactly as <see cref="Find"/> judges each day. For the planetary phenomena
    /// (<see cref="PlanetPhenomena"/>), which step day by day outward from a conjunction.
    /// </summary>
    public static HeliacalDay? PlanetTwilight(Body planet, Observer obs, VisibilityConditions cond, SkyTime from, bool morning)
    {
        double k = 0;
        return OneTwilight(HeliacalTarget.Of(planet), planet, obs, cond, from.Astro, morning, ref k);
    }

    private static HeliacalEvent Event(HeliacalEventKind kind, HeliacalDay d, Body body, Observer obs)
    {
        // Classical arcus visionis implied: the Sun's depression when the object crosses true altitude 0 nearest the
        // sighting (rising in the morning, setting in the evening).
        bool morning = kind is HeliacalEventKind.FirstMorning or HeliacalEventKind.LastMorning;
        double? av = null;
        try
        {
            var t = AE.SearchAltitude(body, obs, morning ? Direction.Rise : Direction.Set, d.Best!.Time.AddDays(-0.3).Astro, 0.6, 0);
            if (t != null) av = -Heliacal.SunAltitude(t, obs);
        }
        catch (InternalError) { }
        return new HeliacalEvent(kind, d.Best!, av);
    }

    private static HeliacalDay Twilight(HeliacalTarget target, Body body, Observer obs, VisibilityConditions cond,
        AstroTime a, AstroTime b, SkyTime sunEvent, bool morning, ref double kUsed)
    {
        // Equatorial positions at the ends of the twilight, interpolated in between (Moon error < 0.2°).
        var mid = a.AddDays((b.ut - a.ut) / 2);
        var sunA = AE.Equator(Body.Sun, a, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        var sunB = AE.Equator(Body.Sun, b, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        var objA = AE.Equator(body, a, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        var objB = AE.Equator(body, b, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        var moonA = AE.Equator(Body.Moon, a, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        var moonB = AE.Equator(Body.Moon, b, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        double moonPhase = AE.Illumination(Body.Moon, mid).phase_angle;
        double mag = target.Star?.VMag ?? AE.Illumination(body, mid).mag;
        double bv = target.BMinusV;

        double h = obs.height;
        var parts = SchaeferVisibility.Extinction(h, obs.latitude, sunA.ra * 15, cond.TemperatureAt(h), cond.RelativeHumidityPct);
        if (cond.ExtinctionV is { } kv && kv > 0) parts = parts.Scaled(kv / parts.Total);
        kUsed = parts.Total;

        VisibilityMoment? best = null;
        double highest = double.NegativeInfinity;
        int n = Math.Max(1, (int)Math.Ceiling((b.ut - a.ut) * 1440 / StepMinutes));
        for (int i = 0; i <= n; i++)
        {
            double f = (double)i / n;
            var t = a.AddDays((b.ut - a.ut) * f);
            var sun = AE.Horizon(t, obs, Lerp(sunA.ra, sunB.ra, f, 24), Lerp(sunA.dec, sunB.dec, f), Refraction.None);
            var o = AE.Horizon(t, obs, Lerp(objA.ra, objB.ra, f, 24), Lerp(objA.dec, objB.dec, f), Refraction.None);
            double app = o.altitude + AE.RefractionAngle(Refraction.Normal, o.altitude);
            double horizon = cond.Horizon?.AltitudeAt(o.azimuth) ?? 0;
            highest = Math.Max(highest, app - horizon);
            if (app < horizon) continue;
            var m = AE.Horizon(t, obs, Lerp(moonA.ra, moonB.ra, f, 24), Lerp(moonA.dec, moonB.dec, f), Refraction.None);
            double mApp = m.altitude + AE.RefractionAngle(Refraction.Normal, m.altitude);
            double sepSun = Separation(o.altitude, o.azimuth, sun.altitude, sun.azimuth);
            double sepMoon = Separation(o.altitude, o.azimuth, m.altitude, m.azimuth);
            var sky = SchaeferVisibility.Sky(parts, app, sun.altitude, sepSun, mApp, sepMoon, moonPhase);
            double dm = SchaeferVisibility.ExtinctionMag(parts, app);
            var th = SchaeferVisibility.Threshold(mag, bv, dm, sky.Total, cond);
            var vm = new VisibilityMoment(SkyTime.FromAstro(t), app, o.azimuth, horizon, sun.altitude, sepSun, sky.Total,
                sky.SunIsTwilight, sky.Moon, dm, mag, th.ObjectMagAtEye, th.LimitingMagAtEye, th.Scotopic, parts.Total);
            if (best == null || vm.Margin > best.Margin) best = vm;
            if (best.Margin >= ClearMargin) break; // plainly visible: no need to find the very best moment
        }
        bool visible = best != null && best.Margin >= 0;
        string? note = best == null ? $"below the horizon all twilight (at best {highest:F1}° relative to it)" : null;
        return new HeliacalDay(sunEvent, morning, visible, best, note);
    }

    private static double Lerp(double x, double y, double f, double wrap = 0)
    {
        if (wrap <= 0) return x + (y - x) * f;
        double d = y - x;
        if (d > wrap / 2) d -= wrap; else if (d < -wrap / 2) d += wrap;
        double r = x + d * f;
        return (r % wrap + wrap) % wrap;
    }

    private static double Separation(double alt1, double az1, double alt2, double az2)
    {
        const double D = Math.PI / 180;
        double c = Math.Sin(alt1 * D) * Math.Sin(alt2 * D) + Math.Cos(alt1 * D) * Math.Cos(alt2 * D) * Math.Cos((az1 - az2) * D);
        return Math.Acos(Math.Clamp(c, -1, 1)) / D;
    }
}
