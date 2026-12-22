using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

public enum SkyEventCategory { Sun, Twilight, Moon, MoonPhase, Planet, Eclipse, Season, Meteors }

public enum SkyEventKind
{
    Rise, Set, Culmination,
    CivilDawn, CivilDusk, NauticalDawn, NauticalDusk, AstronomicalDawn, AstronomicalDusk,
    NewMoon, FirstQuarter, FullMoon, LastQuarter,
    LunarPerigee, LunarApogee,
    Opposition, Conjunction, GreatestElongationEast, GreatestElongationWest,
    LunarEclipse, SolarEclipse,
    MarchEquinox, JuneSolstice, SeptemberEquinox, DecemberSolstice,
    MeteorShowerPeak,
}

/// <summary>One dated sky event. <see cref="BodyId"/> matches <see cref="SkyEngine.Bodies"/> ids (empty for meteor showers).
/// <see cref="SeeAt"/>, when set, is the moment worth looking at if it is not the event itself (a shower's pre-dawn sky).</summary>
public sealed record SkyEvent(SkyTime Time, SkyEventKind Kind, SkyEventCategory Category, string BodyId, string Title, string? Detail = null,
    SkyTime? SeeAt = null)
{
    /// <summary>Stable key for alert preferences, e.g. "sun.rise", "moon.culmination", "phase.full".</summary>
    public string AlertKey => Category switch
    {
        SkyEventCategory.MoonPhase => "phase." + Kind.ToString().ToLowerInvariant(),
        SkyEventCategory.Twilight => "twilight." + Kind.ToString().ToLowerInvariant(),
        SkyEventCategory.Eclipse or SkyEventCategory.Season or SkyEventCategory.Meteors => Category.ToString().ToLowerInvariant() + "." + Kind.ToString().ToLowerInvariant(),
        _ => BodyId + "." + Kind.ToString().ToLowerInvariant(),
    };
}

/// <summary>
/// Finds sky events in a time window for an observer, using Astronomy Engine's root-finding searches.
/// Rise/set use the body's upper limb with standard refraction (the almanac convention);
/// "culmination" is upper transit (hour angle 0): solar noon for the Sun, lunar noon for the Moon.
/// </summary>
public static class EventEngine
{
    public static List<SkyEvent> Find(SkyTime startTime, SkyTime endUtc, GeoLocation where, bool includePlanets = true)
    {
        var obs = where.ToObserver();
        var start = startTime.Astro;
        double days = endUtc - startTime;
        var events = new List<SkyEvent>();

        RiseSetTransit(events, Body.Sun, "sun", "Sun", SkyEventCategory.Sun, obs, start, endUtc, days, "Sunrise", "Sunset", "Solar noon");
        RiseSetTransit(events, Body.Moon, "moon", "Moon", SkyEventCategory.Moon, obs, start, endUtc, days, "Moonrise", "Moonset", "Lunar noon");
        Twilight(events, obs, start, endUtc, days);
        MoonPhases(events, start, endUtc);
        LunarApsides(events, start, endUtc);
        Eclipses(events, obs, start, endUtc);
        Seasons(events, startTime, endUtc);
        foreach (var p in MeteorShowers.Peaks(startTime, endUtc, where)) events.Add(MeteorShowers.ToEvent(p));

        if (includePlanets)
        {
            foreach (var b in SkyEngine.Bodies.Where(b => b.Kind is SkyObjectKind.Planet))
            {
                RiseSetTransit(events, b.Body, b.Id, b.Name, SkyEventCategory.Planet, obs, start, endUtc, days,
                    $"{b.Name} rises", $"{b.Name} sets", $"{b.Name} transits");
                PlanetConfigurations(events, b, start, endUtc);
            }
        }

        events.Sort((a, b) => a.Time.CompareTo(b.Time));
        return events;
    }

    private static void RiseSetTransit(List<SkyEvent> events, Body body, string id, string name, SkyEventCategory cat,
        Observer obs, AstroTime start, SkyTime endUtc, double days, string riseTitle, string setTitle, string transitTitle)
    {
        Repeat(t => AE.SearchRiseSet(body, obs, Direction.Rise, t, days + 1), start, endUtc,
            t => events.Add(new SkyEvent(SkyTime.FromAstro(t), SkyEventKind.Rise, cat, id, riseTitle,
                $"Azimuth {Azimuth(body, obs, t):F0}°")));
        Repeat(t => AE.SearchRiseSet(body, obs, Direction.Set, t, days + 1), start, endUtc,
            t => events.Add(new SkyEvent(SkyTime.FromAstro(t), SkyEventKind.Set, cat, id, setTitle,
                $"Azimuth {Azimuth(body, obs, t):F0}°")));
        var from = start;
        for (int guard = 0; guard < 2000; guard++)
        {
            var info = AE.SearchHourAngle(body, obs, 0.0, from, +1);
            if (SkyTime.FromAstro(info.time) > endUtc) break;
            events.Add(new SkyEvent(SkyTime.FromAstro(info.time), SkyEventKind.Culmination, cat, id, transitTitle,
                $"Altitude {info.hor.altitude:F1}°"));
            from = info.time.AddDays(0.01);
        }
    }

    private static void Twilight(List<SkyEvent> events, Observer obs, AstroTime start, SkyTime endUtc, double days)
    {
        var levels = new (double Alt, SkyEventKind Dawn, SkyEventKind Dusk, string Name)[]
        {
            (-6, SkyEventKind.CivilDawn, SkyEventKind.CivilDusk, "Civil"),
            (-12, SkyEventKind.NauticalDawn, SkyEventKind.NauticalDusk, "Nautical"),
            (-18, SkyEventKind.AstronomicalDawn, SkyEventKind.AstronomicalDusk, "Astronomical"),
        };
        foreach (var (alt, dawn, dusk, name) in levels)
        {
            Repeat(t => AE.SearchAltitude(Body.Sun, obs, Direction.Rise, t, days + 1, alt), start, endUtc,
                t => events.Add(new SkyEvent(SkyTime.FromAstro(t), dawn, SkyEventCategory.Twilight, "sun", $"{name} dawn",
                    $"Sun {-alt:F0}° below the horizon")));
            Repeat(t => AE.SearchAltitude(Body.Sun, obs, Direction.Set, t, days + 1, alt), start, endUtc,
                t => events.Add(new SkyEvent(SkyTime.FromAstro(t), dusk, SkyEventCategory.Twilight, "sun", $"{name} dusk",
                    $"Sun {-alt:F0}° below the horizon")));
        }
    }

    private static void MoonPhases(List<SkyEvent> events, AstroTime start, SkyTime endUtc)
    {
        var q = AE.SearchMoonQuarter(start);
        while (SkyTime.FromAstro(q.time) <= endUtc)
        {
            var (kind, title) = q.quarter switch
            {
                0 => (SkyEventKind.NewMoon, "New Moon"),
                1 => (SkyEventKind.FirstQuarter, "First Quarter"),
                2 => (SkyEventKind.FullMoon, "Full Moon"),
                _ => (SkyEventKind.LastQuarter, "Last Quarter"),
            };
            events.Add(new SkyEvent(SkyTime.FromAstro(q.time), kind, SkyEventCategory.MoonPhase, "moon", title));
            q = AE.NextMoonQuarter(q);
        }
    }

    private static void LunarApsides(List<SkyEvent> events, AstroTime start, SkyTime endUtc)
    {
        var a = AE.SearchLunarApsis(start);
        while (SkyTime.FromAstro(a.time) <= endUtc)
        {
            bool perigee = a.kind == ApsisKind.Pericenter;
            events.Add(new SkyEvent(SkyTime.FromAstro(a.time), perigee ? SkyEventKind.LunarPerigee : SkyEventKind.LunarApogee,
                SkyEventCategory.Moon, "moon", perigee ? "Moon at perigee" : "Moon at apogee", $"{a.dist_km:N0} km"));
            a = AE.NextLunarApsis(a);
        }
    }

    private static void Eclipses(List<SkyEvent> events, Observer obs, AstroTime start, SkyTime endUtc)
    {
        var le = AE.SearchLunarEclipse(start);
        while (SkyTime.FromAstro(le.peak) <= endUtc)
        {
            events.Add(new SkyEvent(SkyTime.FromAstro(le.peak), SkyEventKind.LunarEclipse, SkyEventCategory.Eclipse, "moon",
                $"{le.kind} lunar eclipse", $"Penumbral phase {le.sd_penum * 2:F0} min"));
            le = AE.NextLunarEclipse(le.peak);
        }
        var se = AE.SearchLocalSolarEclipse(start, obs);
        while (SkyTime.FromAstro(se.peak.time) <= endUtc)
        {
            events.Add(new SkyEvent(SkyTime.FromAstro(se.peak.time), SkyEventKind.SolarEclipse, SkyEventCategory.Eclipse, "sun",
                $"{se.kind} solar eclipse (visible here)", $"{se.obscuration * 100:F0}% of the Sun covered, Sun altitude {se.peak.altitude:F0}°"));
            se = AE.NextLocalSolarEclipse(se.peak.time, obs);
        }
    }

    private static void Seasons(List<SkyEvent> events, SkyTime startUtc, SkyTime endUtc)
    {
        for (int year = (int)Math.Floor(startUtc.Year) - 1; year <= (int)Math.Floor(endUtc.Year) + 1; year++)
        {
            var s = AE.Seasons(year);
            Add(s.mar_equinox, SkyEventKind.MarchEquinox, "March equinox");
            Add(s.jun_solstice, SkyEventKind.JuneSolstice, "June solstice");
            Add(s.sep_equinox, SkyEventKind.SeptemberEquinox, "September equinox");
            Add(s.dec_solstice, SkyEventKind.DecemberSolstice, "December solstice");
        }

        void Add(AstroTime t, SkyEventKind kind, string title)
        {
            var when = SkyTime.FromAstro(t);
            if (when >= startUtc && when <= endUtc)
                events.Add(new SkyEvent(when, kind, SkyEventCategory.Season, "sun", title));
        }
    }

    private static void PlanetConfigurations(List<SkyEvent> events, SkyEngine.SolarSystemBody b, AstroTime start, SkyTime endUtc)
    {
        if (b.Body is Body.Mercury or Body.Venus)
        {
            var e = AE.SearchMaxElongation(b.Body, start);
            while (SkyTime.FromAstro(e.time) <= endUtc)
            {
                bool east = e.visibility == Visibility.Evening;
                events.Add(new SkyEvent(SkyTime.FromAstro(e.time),
                    east ? SkyEventKind.GreatestElongationEast : SkyEventKind.GreatestElongationWest, SkyEventCategory.Planet, b.Id,
                    $"{b.Name} at greatest {(east ? "eastern" : "western")} elongation",
                    $"{e.elongation:F1}° from the Sun ({(east ? "evening" : "morning")} sky)"));
                e = AE.SearchMaxElongation(b.Body, e.time.AddDays(1));
            }
            // Inferior conjunction: relative longitude 0.
            AddRelLon(0, SkyEventKind.Conjunction, $"{b.Name} at inferior conjunction");
        }
        else
        {
            AddRelLon(180, SkyEventKind.Opposition, $"{b.Name} at opposition");
            AddRelLon(0, SkyEventKind.Conjunction, $"{b.Name} in conjunction with the Sun");
        }

        void AddRelLon(double relLon, SkyEventKind kind, string title)
        {
            var t = AE.SearchRelativeLongitude(b.Body, relLon, start);
            if (SkyTime.FromAstro(t) <= endUtc)
                events.Add(new SkyEvent(SkyTime.FromAstro(t), kind, SkyEventCategory.Planet, b.Id, title));
        }
    }

    /// <summary>Run a forward search repeatedly until it passes <paramref name="endUtc"/> or finds nothing.</summary>
    private static void Repeat(Func<AstroTime, AstroTime?> search, AstroTime start, SkyTime endUtc, Action<AstroTime> found)
    {
        var t = start;
        for (int guard = 0; guard < 2000; guard++)
        {
            var hit = search(t);
            if (hit is null || SkyTime.FromAstro(hit) > endUtc) return;
            found(hit);
            t = hit.AddDays(0.01); // step past this event (~15 min)
        }
    }

    /// <summary>The body's apparent azimuth (standard refraction) at <paramref name="t"/>, as the event details give it.</summary>
    internal static double Azimuth(Body body, Observer obs, AstroTime t)
    {
        var eq = AE.Equator(body, t, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        return AE.Horizon(t, obs, eq.ra, eq.dec, Refraction.Normal).azimuth;
    }
}
