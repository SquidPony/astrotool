using System.Globalization;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>The place the home-screen widget is for: the observer's current saved site, its wall clock and its skyline
/// (null: level).</summary>
public sealed record WidgetSite(string Name, GeoLocation Where, ObserverClock Clock, HorizonProfile? Horizon = null);

/// <summary>A rise or set the widget shows: when, and the azimuth (degrees from true north).</summary>
public sealed record WidgetRiseSet(SkyTime Time, bool Rising, double AzimuthDeg);

/// <summary>The notable site event the widget names: a season-day sunrise, or a moonrise at a lunar extreme in a
/// standstill season.</summary>
/// <param name="Title">"December solstice sunrise", "Moonrise at the northern lunar extreme".</param>
public sealed record WidgetSiteEvent(string Title, SkyTime Time, double AzimuthDeg, bool Moon);

/// <summary>The standstill season next ending (<see cref="SiteEventCalendar.NextStandstillSeason"/>), and whether the
/// snapshot's time is inside it.</summary>
public sealed record WidgetStandstill(bool Major, SkyTime Epoch, SkyTime Start, SkyTime End, bool InSeason);

/// <summary>
/// What the home-screen widget shows for a site at one instant: today's (the site's local calendar day) sunrise and
/// sunset (over the saved skyline, else a level horizon), civil and astronomical twilight, moonrise and moonset, the
/// Moon's phase, and the next notable site event. Every number comes from the app's engines: on a level horizon the
/// same searches as <see cref="EventEngine"/> (upper limb, standard refraction), over a skyline
/// <see cref="SiteEventCalendar.Crossings"/> (as the .ics export), the season days from <see cref="TimeJumps"/>, the
/// lunar extremes from <see cref="LunarExtremes"/> and the standstill seasons from <see cref="SiteEventCalendar"/>.
/// </summary>
public sealed record WidgetSnapshot
{
    public required WidgetSite Site { get; init; }
    public required SkyTime AsOf { get; init; }
    /// <summary>The site's local calendar day the rows are for (midnight).</summary>
    public required CalendarDate Day { get; init; }
    public required SkyTime DayStart { get; init; }
    public required SkyTime DayEnd { get; init; }
    /// <summary>True when the rises and sets are over the site's saved skyline; false: a level horizon.</summary>
    public bool OverSkyline => Site.Horizon != null;

    public WidgetRiseSet? Sunrise { get; init; }
    public WidgetRiseSet? Sunset { get; init; }
    /// <summary>With neither sunrise nor sunset today: true when the Sun is up all day (polar day).</summary>
    public bool SunUpAllDay { get; init; }
    public SkyTime? CivilDawn { get; init; }
    public SkyTime? CivilDusk { get; init; }
    public SkyTime? AstronomicalDawn { get; init; }
    public SkyTime? AstronomicalDusk { get; init; }
    public WidgetRiseSet? Moonrise { get; init; }
    public WidgetRiseSet? Moonset { get; init; }
    /// <summary>The Moon's phase angle in longitude from the Sun (0° new, 180° full) at <see cref="AsOf"/>.</summary>
    public double MoonPhaseDeg { get; init; }
    /// <summary>The fraction of the Moon's disc lit, 0–1, at <see cref="AsOf"/>.</summary>
    public double MoonLit { get; init; }
    public string MoonPhaseName => WidgetSnapshots.PhaseName(MoonPhaseDeg);

    public WidgetSiteEvent? NextEvent { get; init; }
    public WidgetStandstill? Standstill { get; init; }

    /// <summary>When the widget should be computed again: just after the next of today's listed events (or the next
    /// site event) passes, else just after the site's next local midnight.</summary>
    public required SkyTime NextRefresh { get; init; }

    /// <summary>Today's listed times in time order (for "next" marks and the refresh time).</summary>
    public IEnumerable<SkyTime> ListedTimes()
    {
        var all = new SkyTime?[] { Sunrise?.Time, Sunset?.Time, CivilDawn, CivilDusk, AstronomicalDawn, AstronomicalDusk, Moonrise?.Time, Moonset?.Time };
        return all.Where(t => t.HasValue).Select(t => t!.Value).OrderBy(t => t);
    }

    /// <summary>The first of today's listed times after <see cref="AsOf"/>, or null when all have passed.</summary>
    public SkyTime? NextListed => ListedTimes().Where(t => t > AsOf).Select(t => (SkyTime?)t).FirstOrDefault();
}

/// <summary>Builds <see cref="WidgetSnapshot"/>s (see there for the conventions).</summary>
public static class WidgetSnapshots
{
    /// <summary>The refresh comes this long after the event it waits for, so the event has surely passed.</summary>
    public const double RefreshAfterSeconds = 30;

    /// <summary>Days ahead searched for a lunar extreme's moonrise in a standstill season (the extremes are about two weeks apart).</summary>
    private const double LunarLookDays = 40;

    /// <summary>The Moon's phase name, as in the sky's details sheet (<see cref="ObjectDescriber.PhaseName"/>).</summary>
    public static string PhaseName(double phaseDeg) => ObjectDescriber.PhaseName(((phaseDeg % 360) + 360) % 360);

    /// <summary>Season points: the Sun's apparent longitude and the name (as in the .ics export).</summary>
    public static readonly IReadOnlyList<(double Lon, string Name)> SeasonPoints =
    [
        (0, "March equinox"), (45, "May cross-quarter"), (90, "June solstice"), (135, "August cross-quarter"),
        (180, "September equinox"), (225, "November cross-quarter"), (270, "December solstice"), (315, "February cross-quarter"),
    ];

    public static WidgetSnapshot Build(WidgetSite site, SkyTime now, CancellationToken cancel = default)
    {
        var clock = site.Clock;
        var (day, dayStart, dayEnd) = LocalDay(clock, now);
        var obs = site.Where.ToObserver();

        var sun = RisesAndSets(false, site, dayStart, dayEnd);
        var sunrise = sun.FirstOrDefault(c => c.Rising);
        var sunset = sun.LastOrDefault(c => !c.Rising);
        bool upAllDay = false;
        if (sunrise == null && sunset == null)
        {
            var noon = dayStart.AddDays((dayEnd - dayStart) / 2);
            var eq = AE.Equator(Body.Sun, noon.Astro, obs, EquatorEpoch.OfDate, Aberration.Corrected);
            var hor = AE.Horizon(noon.Astro, obs, eq.ra, eq.dec, Refraction.Normal);
            upAllDay = hor.altitude > (site.Horizon?.AltitudeAt(hor.azimuth) ?? 0);
        }
        cancel.ThrowIfCancellationRequested();

        var moon = RisesAndSets(true, site, dayStart, dayEnd);
        var moonrise = moon.FirstOrDefault(c => c.Rising);
        var moonset = moon.FirstOrDefault(c => !c.Rising);
        cancel.ThrowIfCancellationRequested();

        double phase = AE.MoonPhase(now.Astro);
        double lit = AE.Illumination(Body.Moon, now.Astro).phase_fraction;

        var standstill = Standstill(now);
        var next = NextSiteEvent(site, now, standstill, cancel);

        var snap = new WidgetSnapshot
        {
            Site = site, AsOf = now, Day = day, DayStart = dayStart, DayEnd = dayEnd,
            Sunrise = sunrise, Sunset = sunset, SunUpAllDay = upAllDay,
            CivilDawn = Twilight(obs, Direction.Rise, -6, dayStart, dayEnd),
            CivilDusk = Twilight(obs, Direction.Set, -6, dayStart, dayEnd),
            AstronomicalDawn = Twilight(obs, Direction.Rise, -18, dayStart, dayEnd),
            AstronomicalDusk = Twilight(obs, Direction.Set, -18, dayStart, dayEnd),
            Moonrise = moonrise, Moonset = moonset, MoonPhaseDeg = phase, MoonLit = lit,
            NextEvent = next, Standstill = standstill,
            NextRefresh = now, // set below
        };
        return snap with { NextRefresh = RefreshTime(snap) };
    }

    /// <summary>The site's local calendar day holding <paramref name="now"/>: the date and its first and last instants.</summary>
    public static (CalendarDate Day, SkyTime Start, SkyTime End) LocalDay(ObserverClock clock, SkyTime now)
    {
        var local = clock.Local(now);
        var day = local with { Hour = 0, Minute = 0, Second = 0 };
        var start = clock.FromLocal(day);
        // The next date by the same calendar: noon of the next day in local reckoning, then back to its midnight.
        var nextLocal = clock.Local(start.AddDays(1.5));
        var end = clock.FromLocal(nextLocal with { Hour = 0, Minute = 0, Second = 0 });
        return (day, start, end);
    }

    private static SkyTime RefreshTime(WidgetSnapshot s)
    {
        var candidates = new List<SkyTime> { s.DayEnd };
        if (s.NextListed is { } n) candidates.Add(n);
        if (s.NextEvent is { } e && e.Time > s.AsOf) candidates.Add(e.Time);
        var at = candidates.Min().AddSeconds(RefreshAfterSeconds);
        return at > s.AsOf.AddMinutes(1) ? at : s.AsOf.AddMinutes(1);
    }

    private static SkyTime? Twilight(Observer obs, Direction dir, double alt, SkyTime from, SkyTime to)
    {
        // As EventEngine.Find: the Sun's centre at the altitude, geometric (twilight is defined by the depression).
        var hit = AE.SearchAltitude(Body.Sun, obs, dir, from.Astro, to - from + 1, alt);
        if (hit == null) return null;
        var t = SkyTime.FromAstro(hit);
        return t <= to ? t : null;
    }

    /// <summary>Every rise and set of the Sun or Moon in [from, to], in time order: over the skyline as the .ics export
    /// (<see cref="SiteEventCalendar.Crossings"/>), on a level horizon as <see cref="EventEngine"/>.</summary>
    public static List<WidgetRiseSet> RisesAndSets(bool moon, WidgetSite site, SkyTime from, SkyTime to)
    {
        if (site.Horizon is { } h)
            return SiteEventCalendar.Crossings(moon, site.Where, from, to, h.AltitudeAt)
                .Select(c => new WidgetRiseSet(c.Time, c.Rising, c.AzimuthDeg)).ToList();
        var obs = site.Where.ToObserver();
        var body = moon ? Body.Moon : Body.Sun;
        var list = new List<WidgetRiseSet>();
        foreach (var dir in new[] { Direction.Rise, Direction.Set })
        {
            var t = from.Astro;
            for (int guard = 0; guard < 8; guard++)
            {
                var hit = AE.SearchRiseSet(body, obs, dir, t, to - SkyTime.FromAstro(t) + 1);
                if (hit == null || SkyTime.FromAstro(hit) > to) break;
                list.Add(new WidgetRiseSet(SkyTime.FromAstro(hit), dir == Direction.Rise, EventEngine.Azimuth(body, obs, hit)));
                t = hit.AddDays(0.01);
            }
        }
        list.Sort((a, b) => a.Time.CompareTo(b.Time));
        return list;
    }

    /// <summary>The standstill season next ending, and whether <paramref name="now"/> is in it.</summary>
    public static WidgetStandstill Standstill(SkyTime now)
    {
        var s = SiteEventCalendar.NextStandstillSeason(now);
        return new WidgetStandstill(s.Major, s.Epoch, s.Start, s.End, s.Start <= now);
    }

    /// <summary>
    /// The next notable site event after <paramref name="now"/>: the first sunrise still to come on the local day of a
    /// solstice, equinox or cross-quarter; in a lunar standstill season, the moonrise nearest the next monthly extreme of
    /// the Moon's declination if that comes sooner. Null only when no such sunrise is found (the Sun not rising on any
    /// of the next eight season days, as in a polar winter) and no extreme applies.
    /// </summary>
    public static WidgetSiteEvent? NextSiteEvent(WidgetSite site, SkyTime now, WidgetStandstill standstill, CancellationToken cancel = default)
    {
        WidgetSiteEvent? solar = null;
        // Each point's next instant from a day and a half back, so a season day whose sunrise is still to come counts.
        var points = SeasonPoints.Select(p => (p.Name, T: TimeJumps.SunAtLongitude(p.Lon, now.AddDays(-1.5), true)))
            .OrderBy(p => p.T).ToList();
        foreach (var (name, t) in points)
        {
            cancel.ThrowIfCancellationRequested();
            var (_, start, end) = LocalDay(site.Clock, t);
            var rise = RisesAndSets(false, site, start, end).FirstOrDefault(c => c.Rising);
            if (rise != null && rise.Time > now) { solar = new WidgetSiteEvent(name + " sunrise", rise.Time, rise.AzimuthDeg, false); break; }
        }

        WidgetSiteEvent? lunar = null;
        if (standstill.InSeason)
        {
            foreach (var x in LunarExtremes.Find(now.AddDays(-1), now.AddDays(LunarLookDays), site.Where))
            {
                cancel.ThrowIfCancellationRequested();
                if (x.Time < now.AddDays(-1)) continue;
                var c = RisesAndSets(true, site, x.Time.AddDays(-0.8), x.Time.AddDays(0.8))
                    .Where(k => k.Rising).MinBy(k => Math.Abs(k.Time - x.Time));
                if (c == null || c.Time <= now) continue;
                lunar = new WidgetSiteEvent($"Moonrise at the {(x.North ? "northern" : "southern")} lunar extreme", c.Time, c.AzimuthDeg, true);
                break;
            }
        }
        if (solar == null) return lunar;
        if (lunar == null) return solar;
        return lunar.Time < solar.Time ? lunar : solar;
    }
}

/// <summary>One piece of a widget line; <see cref="Next"/> marks the next of today's events to come (drawn bold).</summary>
public readonly record struct WidgetSpan(string Text, bool Next = false);

/// <summary>The widget's text, line by line, for <see cref="WidgetSnapshot"/> (times in the site's wall clock).</summary>
public sealed record WidgetText
{
    public required string Site { get; init; }
    /// <summary>"as of Fri 14:05".</summary>
    public required string AsOf { get; init; }
    /// <summary>"Sunrise 08:57 · Sunset 15:35".</summary>
    public required IReadOnlyList<WidgetSpan> Sun { get; init; }
    /// <summary>"over the skyline" or "level horizon".</summary>
    public required string Horizon { get; init; }
    /// <summary>"skyline" or "level", for the end of the Sun line.</summary>
    public required string HorizonShort { get; init; }
    /// <summary>"Civil 08:05–16:27 · Astro 06:43–17:49" (dawn–dusk).</summary>
    public required IReadOnlyList<WidgetSpan> Twilight { get; init; }
    /// <summary>"Moonset 01:02 · Moonrise 11:20" in time order.</summary>
    public required IReadOnlyList<WidgetSpan> Moon { get; init; }
    /// <summary>"Moon 54% lit, waxing gibbous".</summary>
    public required string Phase { get; init; }
    /// <summary>"54% lit".</summary>
    public required string Lit { get; init; }
    /// <summary>"Next: December solstice sunrise".</summary>
    public string? NextTitle { get; init; }
    /// <summary>"Mon 21 Dec 08:44, az 129.4°".</summary>
    public string? NextWhen { get; init; }
    /// <summary>"Minor standstill season from Oct 2032" or "In the major standstill season until Jun 2026".</summary>
    public string? Standstill { get; init; }
    /// <summary>The compact widget's two lines: "Sun ↑08:57 ↓15:35" and "Moon ↓01:02 ↑11:20 · 54%".</summary>
    public required IReadOnlyList<WidgetSpan> CompactSun { get; init; }
    public required IReadOnlyList<WidgetSpan> CompactMoon { get; init; }

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static WidgetText For(WidgetSnapshot s)
    {
        var clock = s.Site.Clock;
        var next = s.NextListed;
        string Hm(SkyTime t) => TimeText.Clock(clock.Local(t));
        WidgetSpan Item(string label, SkyTime? t) => t is { } v ? new WidgetSpan(label + Hm(v), v == next) : new WidgetSpan(label + "–");

        var sun = new List<WidgetSpan>();
        if (s.Sunrise == null && s.Sunset == null) sun.Add(new WidgetSpan(s.SunUpAllDay ? "Sun up all day" : "Sun down all day"));
        else
        {
            var rows = new List<(SkyTime T, string Label)>();
            if (s.Sunrise != null) rows.Add((s.Sunrise.Time, "Sunrise "));
            if (s.Sunset != null) rows.Add((s.Sunset.Time, "Sunset "));
            AddJoined(sun, rows.OrderBy(r => r.T).Select(r => Item(r.Label, r.T)));
        }

        var tw = new List<WidgetSpan>();
        Pair(tw, "Civil ", s.CivilDawn, s.CivilDusk);
        tw.Add(new WidgetSpan(" · "));
        Pair(tw, "Astro ", s.AstronomicalDawn, s.AstronomicalDusk);

        var moon = new List<WidgetSpan>();
        var mrows = new List<(SkyTime T, string Label)>();
        if (s.Moonrise != null) mrows.Add((s.Moonrise.Time, "Moonrise "));
        if (s.Moonset != null) mrows.Add((s.Moonset.Time, "Moonset "));
        if (mrows.Count == 0) moon.Add(new WidgetSpan("No moonrise or moonset today"));
        else
        {
            AddJoined(moon, mrows.OrderBy(r => r.T).Select(r => Item(r.Label, r.T)));
            if (s.Moonrise == null) moon.Add(new WidgetSpan(" · no moonrise"));
            else if (s.Moonset == null) moon.Add(new WidgetSpan(" · no moonset"));
        }

        string pct = Math.Round(s.MoonLit * 100).ToString("0", Inv) + "%";
        string phase = $"Moon {pct} lit, {Lower(s.MoonPhaseName)}";

        string? nextTitle = null, nextWhen = null;
        if (s.NextEvent is { } e)
        {
            var d = clock.Local(e.Time);
            nextTitle = "Next: " + e.Title;
            nextWhen = $"{TimeText.Weekday(d)} {d.Day} {TimeText.MonthName(d.Month)} {TimeText.Clock(d)}, az {e.AzimuthDeg.ToString("0.0", Inv)}°";
        }

        string? standstill = null;
        if (s.Standstill is { } st)
        {
            string kind = st.Major ? "major" : "minor";
            standstill = st.InSeason
                ? $"In the {kind} standstill season until {MonthYear(clock, st.End)}"
                : $"{Upper(kind)} standstill season from {MonthYear(clock, st.Start)}";
        }

        var csun = new List<WidgetSpan> { new("Sun") };
        if (s.Sunrise == null && s.Sunset == null) csun.Add(new WidgetSpan(s.SunUpAllDay ? " up all day" : " down all day"));
        else
            foreach (var r in new[] { s.Sunrise, s.Sunset }.Where(r => r != null).OrderBy(r => r!.Time))
                csun.Add(new WidgetSpan((r!.Rising ? " ↑" : " ↓") + Hm(r.Time), r.Time == next));
        var cmoon = new List<WidgetSpan> { new("Moon") };
        foreach (var r in new[] { s.Moonrise, s.Moonset }.Where(r => r != null).OrderBy(r => r!.Time))
            cmoon.Add(new WidgetSpan((r!.Rising ? " ↑" : " ↓") + Hm(r.Time), r.Time == next));
        cmoon.Add(new WidgetSpan(" · " + pct));

        return new WidgetText
        {
            Site = s.Site.Name,
            AsOf = "as of " + TimeText.Weekday(clock.Local(s.AsOf)) + " " + Hm(s.AsOf), // the weekday shows a late refresh
            Sun = sun,
            Horizon = s.OverSkyline ? "over the skyline" : "level horizon",
            HorizonShort = s.OverSkyline ? "skyline" : "level",
            Twilight = tw,
            Moon = moon,
            Phase = phase,
            Lit = pct + " lit",
            NextTitle = nextTitle,
            NextWhen = nextWhen,
            Standstill = standstill,
            CompactSun = csun,
            CompactMoon = cmoon,
        };

        void Pair(List<WidgetSpan> into, string label, SkyTime? dawn, SkyTime? dusk)
        {
            into.Add(new WidgetSpan(label));
            into.Add(dawn is { } a ? new WidgetSpan(Hm(a), a == next) : new WidgetSpan("none"));
            into.Add(new WidgetSpan("–"));
            into.Add(dusk is { } b ? new WidgetSpan(Hm(b), b == next) : new WidgetSpan("none"));
        }
    }

    /// <summary>The line's plain text.</summary>
    public static string Plain(IEnumerable<WidgetSpan> line) => string.Concat(line.Select(x => x.Text));

    private static void AddJoined(List<WidgetSpan> into, IEnumerable<WidgetSpan> items)
    {
        bool first = true;
        foreach (var i in items)
        {
            if (!first) into.Add(new WidgetSpan(" · "));
            into.Add(i);
            first = false;
        }
    }

    private static string MonthYear(ObserverClock clock, SkyTime t)
    {
        var d = clock.Local(t);
        return $"{TimeText.MonthName(d.Month)} {d.Year}";
    }

    private static string Lower(string s) => s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s[1..];
    private static string Upper(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
