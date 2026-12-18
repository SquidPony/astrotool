using System.Globalization;
using System.Text;
using AstroTool.Core.Services;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>Which of the Moon's monthly extremes go into the calendar.</summary>
public enum LunarExtremeChoice
{
    Off,
    /// <summary>Only months within <see cref="SiteEventCalendar.StandstillSeasonYears"/> of a major or minor standstill.</summary>
    NearStandstills,
    EveryMonth,
}

/// <summary>Twilight levels to add on the season days and the visit dates.</summary>
[Flags]
public enum TwilightLevels { None = 0, Civil = 1, Nautical = 2, Astronomical = 4 }

/// <summary>The site the calendar is for: its name, place, wall clock, skyline (null: level) and saved-site id (null:
/// not a saved site; the UID then uses the coordinates).</summary>
public sealed record CalendarSite(string Name, GeoLocation Where, ObserverClock Clock, HorizonProfile? Horizon = null, string? SiteId = null)
{
    /// <summary>The site part of every UID: the saved site's id, or the coordinates to 4 decimals ("n58p1975-w6p7449").</summary>
    public string Key
    {
        get
        {
            if (!string.IsNullOrEmpty(SiteId) && SiteId.All(char.IsAsciiLetterOrDigit)) return SiteId.ToLowerInvariant();
            static string Part(double v, char pos, char neg) =>
                (v < 0 ? neg : pos) + Math.Abs(v).ToString("0.0000", CultureInfo.InvariantCulture).Replace('.', 'p');
            return Part(Where.LatitudeDeg, 'n', 's') + "-" + Part(Where.LongitudeDeg, 'e', 'w');
        }
    }
}

/// <summary>What to put in the calendar, and over which dates.</summary>
public sealed record CalendarExportOptions
{
    public required SkyTime From { get; init; }
    public required SkyTime To { get; init; }
    /// <summary>Sunrise and sunset on the days of the solstices and equinoxes.</summary>
    public bool SolsticesAndEquinoxes { get; init; } = true;
    /// <summary>Sunrise and sunset on the days the Sun is at apparent longitude 45°, 135°, 225° and 315°.</summary>
    public bool CrossQuarters { get; init; } = true;
    public LunarExtremeChoice LunarExtremes { get; init; } = LunarExtremeChoice.NearStandstills;
    public bool FullAndNewMoon { get; init; } = true;
    /// <summary>Lunar and solar eclipses with some part above the site's skyline.</summary>
    public bool Eclipses { get; init; } = true;
    /// <summary>Catalogue ids of stars whose heliacal rising at the site is wanted.</summary>
    public IReadOnlyList<string> HeliacalStarIds { get; init; } = Array.Empty<string>();
    /// <summary>Dawn and dusk at these levels on the season days and the visit dates.</summary>
    public TwilightLevels Twilight { get; init; } = TwilightLevels.None;
    /// <summary>Local dates of planned visits: sunrise, sunset, moonrise and moonset (and the twilight chosen) on each.</summary>
    public IReadOnlyList<CalendarDate> VisitDates { get; init; } = Array.Empty<CalendarDate>();
}

/// <summary>One computed event, ready for <see cref="IcsCalendar"/>.</summary>
/// <param name="Key">The event's kind ("sun-rise-jun-solstice"); with the local date and the site it makes the UID.</param>
public sealed record SiteCalendarEvent(string Key, SkyTime Start, SkyTime? End, string Summary, string Description, CalendarDate LocalDate)
{
    /// <summary>"sun-rise-jun-solstice-20270621-n58p1975-w6p7449@astrotool": the same for the same site, event and day.</summary>
    public string Uid(CalendarSite site) =>
        string.Create(CultureInfo.InvariantCulture, $"{Key}-{LocalDate.Year:0000}{LocalDate.Month:00}{LocalDate.Day:00}-{site.Key}@astrotool");
}

/// <summary>The events found, in time order, and notes for the user (what was left out and why).</summary>
public sealed record SiteCalendarResult(IReadOnlyList<SiteCalendarEvent> Events, IReadOnlyList<string> Notes);

/// <summary>
/// The site's events for a calendar (.ics) export, for planning real visits (today to <see cref="MaxYears"/> years
/// ahead): sunrise and sunset on the solstices, equinoxes and cross-quarters over the site's skyline, moonrise and
/// moonset at the Moon's monthly extremes (near the standstills, or every month), full and new Moon, eclipses seen from
/// the site, heliacal risings of chosen stars, twilight, and the visit dates. Rise and set are the first and last gleam
/// of the upper limb, with refraction for 1010 hPa and 10 °C (<see cref="Archaeo.RefractionForTrue"/>), against the
/// skyline's apparent altitude at the body's azimuth (0° with no skyline); this is the almanac convention on a level
/// horizon. Every number is computed by the app's engine; this class only finds and words them.
/// </summary>
public static class SiteEventCalendar
{
    public const int MaxYears = 10;

    /// <summary>Months this close (years) to a standstill count as its season: the monthly extremes then fall short of
    /// the standstill's by at most i(1 − cos 29°) ≈ 0.64° (i = 5.145°, the node moving 19.34° a year).</summary>
    public const double StandstillSeasonYears = 1.5;

    /// <summary>Bright stars offered for heliacal risings (Hipparcos ids in the app's catalogue).</summary>
    public static readonly IReadOnlyList<string> SuggestedHeliacalStars =
    [
        "hip:32349", // Sirius
        "hip:30438", // Canopus
        "hip:69673", // Arcturus
        "hip:91262", // Vega
        "hip:24608", // Capella
        "hip:24436", // Rigel
        "hip:37279", // Procyon
        "hip:27989", // Betelgeuse
        "hip:97649", // Altair
        "hip:21421", // Aldebaran
        "hip:80763", // Antares
        "hip:65474", // Spica
        "hip:37826", // Pollux
        "hip:113368", // Fomalhaut
        "hip:102098", // Deneb
        "hip:49669", // Regulus
        "hip:17702", // Alcyone (Pleiades)
    ];

    private const double Deg = Math.PI / 180;
    private const double KmPerAu = 149597870.7, MoonRadiusKm = 1737.4;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>
    /// Why a range cannot be exported, or null when it can: BCE dates, a start before today, an end not after the start,
    /// or an end more than <see cref="MaxYears"/> years after <paramref name="now"/>.
    /// </summary>
    public static string? RangeProblem(SkyTime from, SkyTime to, SkyTime now)
    {
        if (from.Year < 1 || to.Year < 1)
            return "BCE dates are refused: the calendar export is for planning real visits, from today to 10 years ahead. " +
                   "For an ancient sky use the Time panel, the Horizon calendar or the Tools cards.";
        if (from < now.AddDays(-1.5))
            return "The calendar starts today or later: it is for planning visits, not for past events. " +
                   "For past dates use the Events list or the Time panel.";
        if (to <= from) return "The end date must be after the start date.";
        if (to > now.AddDays(MaxYears * 365.25 + 1.5))
            return $"The calendar reaches at most {MaxYears} years ahead.";
        return null;
    }

    /// <summary>The Moon's mean ascending node Ω (degrees, 0–360), Meeus, Astronomical Algorithms (2nd ed. 1998), eq. 47.7.</summary>
    public static double MeanNodeDeg(SkyTime t)
    {
        double T = t.Astro.tt / 36525.0;
        double om = 125.0445479 - 1934.1362891 * T + 0.0020754 * T * T + T * T * T / 467441.0 - T * T * T * T / 60616000.0;
        return Mod(om, 360);
    }

    /// <summary>
    /// The standstill nearest to <paramref name="t"/> by the mean node: major when Ω = 0° (the Moon's orbit tilted to add
    /// to the obliquity), minor when Ω = 180°. Ω falls about 19.34° a year, so they alternate every 9.3 years. The true
    /// node swings about ±1.5° round the mean, which moves the true standstill by up to a month.
    /// </summary>
    public static (SkyTime Epoch, bool Major) NearestStandstill(SkyTime t)
    {
        double om = MeanNodeDeg(t);
        double dMajor = Wrap(om - 0), dMinor = Wrap(om - 180);
        bool major = Math.Abs(dMajor) <= Math.Abs(dMinor);
        double target = major ? 0 : 180;
        var e = t;
        for (int i = 0; i < 4; i++) e = e.AddDays(Wrap(MeanNodeDeg(e) - target) / 19.3413 * 365.25);
        return (e, major);
    }

    /// <summary>The first standstill season (± <see cref="StandstillSeasonYears"/>) that has not ended by <paramref name="t"/>.</summary>
    public static (bool Major, SkyTime Epoch, SkyTime Start, SkyTime End) NextStandstillSeason(SkyTime t)
    {
        double half = StandstillSeasonYears * 365.25;
        var probe = t;
        for (int i = 0; i < 4; i++)
        {
            var (e, major) = NearestStandstill(probe);
            if (e.AddDays(half) >= t) return (major, e, e.AddDays(-half), e.AddDays(half));
            probe = e.AddDays(9.3 * 365.25 * 0.6);
        }
        throw new InvalidOperationException("Standstill season search failed");
    }

    /// <summary>The wall clock for a site from its time-zone id: the zone, "LMT"/"LAT"/a fixed offset
    /// (<see cref="LocalTimeZones"/>), else <paramref name="fallback"/>, else local mean time.</summary>
    public static ObserverClock ClockFor(string? timeZoneId, double longitudeDeg, TimeZoneInfo? fallback = null)
    {
        TimeZoneInfo? zone = LocalTimeZones.Create(timeZoneId);
        if (zone == null && !string.IsNullOrWhiteSpace(timeZoneId))
        {
            try { zone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId); }
            catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException) { }
        }
        zone ??= fallback;
        return new ObserverClock(zone, longitudeDeg, CalendarKind.Gregorian, LocalTimeZones.KindOf(timeZoneId));
    }

    /// <summary>
    /// Every chosen event between <see cref="CalendarExportOptions.From"/> and <see cref="CalendarExportOptions.To"/>.
    /// Throws <see cref="ArgumentException"/> with <see cref="RangeProblem"/>'s text for a range that is refused.
    /// </summary>
    public static SiteCalendarResult Build(CalendarSite site, CalendarExportOptions o, SkyTime now, CancellationToken cancel = default)
    {
        if (RangeProblem(o.From, o.To, now) is { } problem) throw new ArgumentException(problem);
        var b = new Builder(site, o, cancel);
        b.Run();
        var events = b.Events.GroupBy(e => e.Uid(site)).Select(g => g.First()).OrderBy(e => e.Start).ToList();
        return new SiteCalendarResult(events, b.Notes);
    }

    /// <summary>The calendar file for <see cref="Build"/>'s events.</summary>
    public static string ToIcs(CalendarSite site, IEnumerable<SiteCalendarEvent> events, DateTime stampUtc, int? alarmMinutesBefore = null) =>
        IcsCalendar.Write("AstroTool: " + site.Name, new IcsPlace(site.Name, site.Where.LatitudeDeg, site.Where.LongitudeDeg),
            events.Select(e => new IcsEvent(e.Uid(site), ToUtc(e.Start), e.End is { } end ? ToUtc(end) : null, e.Summary, e.Description)),
            stampUtc, alarmMinutesBefore);

    private static DateTime ToUtc(SkyTime t) => t.Utc ?? throw new ArgumentOutOfRangeException(nameof(t), "Outside the years 1–9999");

    /// <summary>A rise or set over the skyline: when, where, and what the skyline and the body were doing.</summary>
    public sealed record HorizonCrossing(SkyTime Time, bool Rising, double AzimuthDeg, double SkylineAltDeg, double DeclinationDeg);

    /// <summary>
    /// Every rise (first gleam of the upper limb) and set (last gleam) of the Sun or Moon between two instants over a
    /// skyline given as apparent altitude by azimuth (null: level, 0°), in time order. Sampled every 4 minutes, then
    /// bisected to under a second; a ridge the body crosses within one step can be missed.
    /// </summary>
    public static List<HorizonCrossing> Crossings(bool moon, GeoLocation where, SkyTime from, SkyTime to, Func<double, double>? skyline = null)
    {
        var obs = where.ToObserver();
        var body = moon ? Body.Moon : Body.Sun;
        skyline ??= _ => 0;
        double F(double ut) { var p = Upper(body, obs, ut); return p.App - skyline(p.Az); }
        var list = new List<HorizonCrossing>();
        const double step = 4.0 / 1440;
        double a = from.Ut, fa = F(a);
        while (a < to.Ut)
        {
            double bUt = Math.Min(a + step, to.Ut), fb = F(bUt);
            if ((fa < 0) != (fb < 0))
            {
                bool rising = fa < 0;
                double lo = a, hi = bUt, flo = fa;
                while (hi - lo > 0.5 / 86400)
                {
                    double mid = (lo + hi) / 2, fm = F(mid);
                    if ((fm < 0) == (flo < 0)) { lo = mid; flo = fm; } else hi = mid;
                }
                double ut = (lo + hi) / 2;
                var p = Upper(body, obs, ut);
                list.Add(new HorizonCrossing(new SkyTime(ut), rising, p.Az, skyline(p.Az), p.Dec));
            }
            a = bUt; fa = fb;
        }
        return list;
    }

    /// <summary>Apparent altitude of the upper limb (refraction for its true altitude), azimuth and declination (topocentric, of date).</summary>
    private static (double App, double Az, double Dec, double TrueCentre) Upper(Body body, Observer obs, double ut)
    {
        var t = new AstroTime(ut);
        var eq = AE.Equator(body, t, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        var hor = AE.Horizon(t, obs, eq.ra, eq.dec, Refraction.None);
        double sd = body == Body.Sun ? ZenithPassages.SemiDiameterAt1Au / eq.dist : Math.Asin(MoonRadiusKm / (eq.dist * KmPerAu)) / Deg;
        double upper = hor.altitude + sd;
        return (upper + Archaeo.RefractionForTrue(upper), hor.azimuth, eq.dec, hor.altitude);
    }

    /// <summary>The Moon's geocentric declination of date (degrees), as <see cref="LunarExtremes"/> takes it.</summary>
    private static double MoonGeoDec(SkyTime t)
    {
        var at = t.Astro;
        var v = AE.RotateVector(AE.Rotation_EQJ_EQD(at), AE.GeoMoon(at));
        return Math.Asin(v.z / v.Length()) / Deg;
    }

    private static double Mod(double x, double m) => ((x % m) + m) % m;
    private static double Wrap(double d) => Mod(d + 180, 360) - 180;

    private sealed class Builder(CalendarSite site, CalendarExportOptions o, CancellationToken cancel)
    {
        public readonly List<SiteCalendarEvent> Events = new();
        public readonly List<string> Notes = new();
        private readonly HashSet<string> _sunDays = new();
        private ObserverClock Clock => site.Clock;

        public void Run()
        {
            Seasons();
            cancel.ThrowIfCancellationRequested();
            Visits();
            cancel.ThrowIfCancellationRequested();
            if (o.LunarExtremes != LunarExtremeChoice.Off) Lunar();
            cancel.ThrowIfCancellationRequested();
            if (o.FullAndNewMoon) Phases();
            if (o.Eclipses) { LunarEclipses(); SolarEclipses(); }
            cancel.ThrowIfCancellationRequested();
            foreach (var id in o.HeliacalStarIds) { Heliacal(id); cancel.ThrowIfCancellationRequested(); }
        }

        private bool InRange(SkyTime t) => t >= o.From && t <= o.To;

        // ---- Seasons ------------------------------------------------------------------------------------------

        private static readonly (double Lon, string Key, string Name)[] SeasonPoints =
        [
            (0, "mar-equinox", "March equinox"), (90, "jun-solstice", "June solstice"),
            (180, "sep-equinox", "September equinox"), (270, "dec-solstice", "December solstice"),
        ];

        private static readonly (double Lon, string Key, string Name)[] CrossQuarterPoints =
        [
            (45, "xq-045", "May cross-quarter"), (135, "xq-135", "August cross-quarter"),
            (225, "xq-225", "November cross-quarter"), (315, "xq-315", "February cross-quarter"),
        ];

        private void Seasons()
        {
            var points = new List<(double Lon, string Key, string Name)>();
            if (o.SolsticesAndEquinoxes) points.AddRange(SeasonPoints);
            if (o.CrossQuarters) points.AddRange(CrossQuarterPoints);
            foreach (var (lon, key, name) in points)
            {
                var t = TimeJumps.SunAtLongitude(lon, o.From.AddDays(-2), true);
                for (int guard = 0; guard < 20 && t <= o.To.AddDays(1); guard++)
                {
                    cancel.ThrowIfCancellationRequested();
                    var day = Clock.Local(t) with { Hour = 0, Minute = 0, Second = 0 };
                    string context = name + ": the Sun reaches apparent longitude " + lon.ToString("0", Inv) + "° at " + Ut(t) +
                        (lon % 90 == 45 ? " (halfway in longitude between the solstice and the equinox, not halfway in days)" : "");
                    SunDay(day, "sun-rise-" + key, "sun-set-" + key, name + " sunrise", name + " sunset", context);
                    Twilights(day, key + " ");
                    t = TimeJumps.SunAtLongitude(lon, t.AddDays(300), true);
                }
            }
        }

        private void Visits()
        {
            foreach (var d0 in o.VisitDates.Distinct())
            {
                var day = d0 with { Hour = 0, Minute = 0, Second = 0, Calendar = CalendarKind.Gregorian };
                var start = Clock.FromLocal(day);
                if (start.AddDays(1) < o.From || start > o.To)
                {
                    Notes.Add($"Visit date {DateKey(day)} is outside the range; left out.");
                    continue;
                }
                SunDay(day, "visit-sun-rise", "visit-sun-set", "Sunrise", "Sunset", "Visit day.");
                Twilights(day, "visit ");
                MoonDay(day);
            }
        }

        /// <summary>Sunrise and sunset over the skyline on one local day. A visit date that is also a season day is skipped
        /// (the season's events are already there); <see cref="_sunDays"/> holds the season days.</summary>
        private void SunDay(CalendarDate day, string riseKey, string setKey, string riseName, string setName, string context)
        {
            bool visit = riseKey.StartsWith("visit", StringComparison.Ordinal);
            if (visit ? _sunDays.Contains(DateKey(day)) : !_sunDays.Add(DateKey(day))) return;
            var start = Clock.FromLocal(day);
            var list = Crossings(false, site.Where, start, start.AddDays(1), Skyline);
            var rise = list.FirstOrDefault(c => c.Rising);
            var set = list.LastOrDefault(c => !c.Rising);
            if (rise == null && set == null)
            {
                Notes.Add($"{DateLine(day)}: the Sun does not cross the skyline that day (polar day or night); no sunrise or sunset.");
                return;
            }
            if (rise != null && InRange(rise.Time)) Add(riseKey, rise.Time, null, $"{riseName}, az {Az(rise.AzimuthDeg)}", RiseText(false, rise, context));
            if (set != null && InRange(set.Time)) Add(setKey, set.Time, null, $"{setName}, az {Az(set.AzimuthDeg)}", RiseText(false, set, context));
        }

        private void MoonDay(CalendarDate day)
        {
            var start = Clock.FromLocal(day);
            foreach (var c in Crossings(true, site.Where, start, start.AddDays(1), Skyline))
            {
                if (!InRange(c.Time)) continue;
                Add(c.Rising ? "visit-moon-rise" : "visit-moon-set", c.Time, null,
                    $"{(c.Rising ? "Moonrise" : "Moonset")}, az {Az(c.AzimuthDeg)}",
                    RiseText(true, c, $"Visit day. Moon's geocentric declination {Signed(MoonGeoDec(c.Time))}°, {Illumination(c.Time)}."));
            }
        }

        private void Twilights(CalendarDate day, string keyPrefix)
        {
            if (o.Twilight == TwilightLevels.None) return;
            if (keyPrefix == "visit " && _sunDays.Contains(DateKey(day))) return; // the season day already has them
            var start = Clock.FromLocal(day);
            var obs = site.Where.ToObserver();
            foreach (var (level, alt, name) in new[] { (TwilightLevels.Civil, -6.0, "Civil"), (TwilightLevels.Nautical, -12.0, "Nautical"), (TwilightLevels.Astronomical, -18.0, "Astronomical") })
            {
                if (!o.Twilight.HasFlag(level)) continue;
                foreach (bool dawn in new[] { true, false })
                {
                    var hit = AE.SearchAltitude(Body.Sun, obs, dawn ? Direction.Rise : Direction.Set, start.Astro, 1, alt);
                    if (hit == null) continue;
                    var t = SkyTime.FromAstro(hit);
                    if (!InRange(t) || Clock.Local(t).Day != day.Day) continue;
                    string what = $"{name} {(dawn ? "dawn" : "dusk")}";
                    var sb = new StringBuilder();
                    sb.Append(what).Append(" at ").Append(site.Name).Append(", ").Append(LocalLine(t)).Append('\n');
                    sb.Append("The Sun's centre ").Append((-alt).ToString("0", Inv)).Append("° below a level horizon (geometric, no refraction; twilight is defined by the Sun's depression, not the skyline).\n");
                    Footer(sb, t);
                    Add(keyPrefix.Replace(' ', '-') + name.ToLowerInvariant() + (dawn ? "-dawn" : "-dusk"), t, null, what, sb.ToString());
                }
            }
        }

        // ---- Moon ---------------------------------------------------------------------------------------------

        private void Lunar()
        {
            var extremes = LunarExtremes.Find(o.From.AddDays(-1), o.To.AddDays(1), site.Where);
            int kept = 0;
            foreach (var x in extremes)
            {
                cancel.ThrowIfCancellationRequested();
                var (epoch, major) = NearestStandstill(x.Time);
                double years = (x.Time - epoch) / 365.25;
                if (o.LunarExtremes == LunarExtremeChoice.NearStandstills && Math.Abs(years) > StandstillSeasonYears) continue;
                kept++;
                var list = Crossings(true, site.Where, x.Time.AddDays(-0.8), x.Time.AddDays(0.8), Skyline);
                string side = x.North ? "northern" : "southern";
                foreach (bool rising in new[] { true, false })
                {
                    var c = list.Where(k => k.Rising == rising).MinBy(k => Math.Abs(k.Time - x.Time));
                    if (c == null || !InRange(c.Time)) continue;
                    double? flat = rising ? x.RiseAzimuthDeg : x.SetAzimuthDeg;
                    string ctx =
                        $"The Moon's {side} monthly extreme: geocentric declination {Signed(x.DeclinationDeg)}° at {Ut(x.Time)}" +
                        (flat is { } f ? $"; the {(rising ? "rising" : "setting")} azimuth of the Moon's centre for it on a level horizon is {f.ToString("0.00", Inv)}°" : "") + ".\n" +
                        $"Moon's geocentric declination at this {(rising ? "rising" : "setting")} {Signed(MoonGeoDec(c.Time))}°.\n" +
                        $"{Math.Abs(years).ToString("0.0", Inv)} years {(years < 0 ? "before" : "after")} the {(major ? "major" : "minor")} standstill " +
                        $"(mean node Ω = {(major ? "0" : "180")}° in {MonthYear(epoch)}; Meeus 1998 eq. 47.7).";
                    Add($"moon-{(rising ? "rise" : "set")}-{(x.North ? "north" : "south")}-extreme", c.Time, null,
                        $"{(rising ? "Moonrise" : "Moonset")} at the {side} lunar extreme, az {Az(c.AzimuthDeg)}", RiseText(true, c, ctx));
                }
            }
            if (kept == 0 && o.LunarExtremes == LunarExtremeChoice.NearStandstills)
            {
                var s = NextStandstillSeason(o.From);
                Notes.Add($"No standstill season in this range: the next is the {(s.Major ? "major" : "minor")} standstill of {MonthYear(s.Epoch)}, " +
                          $"season {MonthYear(s.Start)} – {MonthYear(s.End)}. Choose \"every month\" for the extremes now.");
            }
        }

        private void Phases()
        {
            var q = AE.SearchMoonQuarter(o.From.Astro);
            for (int guard = 0; guard < 600 && SkyTime.FromAstro(q.time) <= o.To; guard++, q = AE.NextMoonQuarter(q))
            {
                if (q.quarter is not (0 or 2)) continue;
                var t = SkyTime.FromAstro(q.time);
                if (!InRange(t)) continue;
                string name = q.quarter == 0 ? "New Moon" : "Full Moon";
                var sb = new StringBuilder();
                sb.Append(name).Append(", ").Append(LocalLine(t)).Append(" at ").Append(site.Name).Append('\n');
                sb.Append("Moon's geocentric declination ").Append(Signed(MoonGeoDec(t))).Append("° (the Moon's longitude ")
                  .Append(q.quarter == 0 ? "equals" : "is 180° from").Append(" the Sun's).\n");
                Footer(sb, t);
                Add(q.quarter == 0 ? "new-moon" : "full-moon", t, null, name, sb.ToString());
            }
        }

        private void LunarEclipses()
        {
            var obs = site.Where.ToObserver();
            var e = AE.SearchLunarEclipse(o.From.AddDays(-0.5).Astro);
            for (int guard = 0; guard < 100 && SkyTime.FromAstro(e.peak) <= o.To.AddDays(0.5); guard++, e = AE.NextLunarEclipse(e.peak))
            {
                cancel.ThrowIfCancellationRequested();
                var peak = SkyTime.FromAstro(e.peak);
                var contacts = new List<(string Name, SkyTime T)> { ("Penumbral eclipse begins", peak.AddMinutes(-e.sd_penum)) };
                if (e.sd_partial > 0) contacts.Add(("Partial eclipse begins", peak.AddMinutes(-e.sd_partial)));
                if (e.sd_total > 0) contacts.Add(("Total eclipse begins", peak.AddMinutes(-e.sd_total)));
                contacts.Add(("Greatest eclipse", peak));
                if (e.sd_total > 0) contacts.Add(("Total eclipse ends", peak.AddMinutes(e.sd_total)));
                if (e.sd_partial > 0) contacts.Add(("Partial eclipse ends", peak.AddMinutes(e.sd_partial)));
                contacts.Add(("Penumbral eclipse ends", peak.AddMinutes(e.sd_penum)));
                var start = contacts[0].T; var end = contacts[^1].T;
                if (!InRange(start) && !InRange(end)) continue;
                // Seen from the site: the Moon's upper limb above the skyline at some time of the umbral phase
                // (the penumbral phase for a penumbral eclipse), sampled every 2 minutes.
                double half = e.sd_partial > 0 ? e.sd_partial : e.sd_penum;
                bool seen = false;
                for (double m = -half; m <= half && !seen; m += 2) seen = Above(Body.Moon, obs, peak.AddMinutes(m));
                if (!seen) continue;
                string kind = e.kind.ToString();
                var sb = new StringBuilder();
                sb.Append(kind).Append(" eclipse of the Moon seen from ").Append(site.Name).Append('\n');
                foreach (var (name, t) in contacts)
                {
                    var p = Upper(Body.Moon, obs, t.Ut);
                    sb.Append(name).Append(": ").Append(LocalLine(t)).Append(", Moon's altitude ").Append((p.TrueCentre + Archaeo.RefractionForTrue(p.TrueCentre)).ToString("0.0", Inv))
                      .Append("° az ").Append(p.Az.ToString("0.0", Inv)).Append('°').Append(Above(Body.Moon, obs, t) ? "" : " (below the skyline)").Append('\n');
                }
                sb.Append("Umbral magnitude per Astronomy Engine; contact times from its shadow model (about a minute).\n");
                Footer(sb, peak);
                Add("lunar-eclipse", start, end, $"{kind} lunar eclipse", sb.ToString(), peak);
            }
        }

        private void SolarEclipses()
        {
            var obs = site.Where.ToObserver();
            var e = AE.SearchLocalSolarEclipse(o.From.AddDays(-0.5).Astro, obs);
            for (int guard = 0; guard < 100 && SkyTime.FromAstro(e.peak.time) <= o.To.AddDays(0.5); guard++, e = AE.NextLocalSolarEclipse(e.peak.time, obs))
            {
                cancel.ThrowIfCancellationRequested();
                var begin = SkyTime.FromAstro(e.partial_begin.time);
                var end = SkyTime.FromAstro(e.partial_end.time);
                var peak = SkyTime.FromAstro(e.peak.time);
                if (!InRange(begin) && !InRange(end)) continue;
                bool seen = false;
                for (var t = begin; t <= end && !seen; t = t.AddMinutes(2)) seen = Above(Body.Sun, obs, t);
                if (!seen) seen = Above(Body.Sun, obs, end);
                if (!seen) continue;
                string kind = e.kind.ToString();
                string covered = (e.obscuration * 100).ToString("0", Inv);
                var contacts = new List<(string, SkyTime)> { ("Partial eclipse begins", begin) };
                if (e.kind is EclipseKind.Total or EclipseKind.Annular)
                    contacts.Add(($"{kind} phase begins", SkyTime.FromAstro(e.total_begin.time)));
                contacts.Add(("Greatest eclipse", peak));
                if (e.kind is EclipseKind.Total or EclipseKind.Annular)
                    contacts.Add(($"{kind} phase ends", SkyTime.FromAstro(e.total_end.time)));
                contacts.Add(("Partial eclipse ends", end));
                var sb = new StringBuilder();
                sb.Append(kind).Append(" eclipse of the Sun seen from ").Append(site.Name).Append(": ").Append(covered).Append("% of the Sun's disc covered at greatest eclipse\n");
                foreach (var (name, t) in contacts)
                {
                    var p = Upper(Body.Sun, obs, t.Ut);
                    sb.Append(name).Append(": ").Append(LocalLine(t)).Append(", Sun's altitude ").Append((p.TrueCentre + Archaeo.RefractionForTrue(p.TrueCentre)).ToString("0.0", Inv))
                      .Append("° az ").Append(p.Az.ToString("0.0", Inv)).Append('°').Append(Above(Body.Sun, obs, t) ? "" : " (below the skyline)").Append('\n');
                }
                sb.Append("Never look at the Sun without proper eye protection.\n");
                Footer(sb, peak);
                Add("solar-eclipse", begin, end, $"{kind} solar eclipse, {covered}% covered", sb.ToString(), peak);
            }
        }

        private void Heliacal(string id)
        {
            if (SkyCatalog.Star(id) is not { } star)
            {
                Notes.Add($"Star {id} is not in the catalogue; left out.");
                return;
            }
            var t = o.From.AddDays(-1);
            int found = 0;
            for (int guard = 0; guard < MaxYears + 3; guard++)
            {
                cancel.ThrowIfCancellationRequested();
                if (TimeJumps.HeliacalRising(star, t, site.Where, true) is not { } r || r > o.To) break;
                if (InRange(r))
                {
                    found++;
                    double av = global::AstroTool.Core.Sky.Heliacal.DefaultArcusVisionis(star.VMag);
                    var sb = new StringBuilder();
                    sb.Append("First morning ").Append(star.DisplayName).Append(" is seen rising before the Sun at ").Append(site.Name)
                      .Append(", star on the horizon at ").Append(LocalLine(r)).Append('\n');
                    sb.Append("Classical arcus visionis ").Append(av.ToString("0.0", Inv)).Append("° for magnitude ").Append(star.VMag.ToString("0.00", Inv))
                      .Append(" (the Sun that far below the horizon when the star is at 0° true altitude; level horizon). Haze, the star's distance from the Sun in azimuth and the observer's eyes shift it by days; the Heliacal card has the physical model.\n");
                    Footer(sb, r);
                    Add("heliacal-" + id.Replace(":", "", StringComparison.Ordinal).ToLowerInvariant(), r, null,
                        $"Heliacal rising of {star.DisplayName}", sb.ToString());
                }
                t = r.AddDays(1);
            }
            if (found == 0) Notes.Add($"{star.DisplayName}: no heliacal rising at this site in the range (circumpolar, never rising, or outside the dates).");
        }

        // ---- Wording ------------------------------------------------------------------------------------------

        private Func<double, double>? Skyline => site.Horizon is { } h ? h.AltitudeAt : null;

        /// <summary>The body's upper limb above the skyline (0° with none).</summary>
        private bool Above(Body body, Observer obs, SkyTime t)
        {
            var p = Upper(body, obs, t.Ut);
            return p.App > (Skyline?.Invoke(p.Az) ?? 0);
        }

        private void Add(string key, SkyTime start, SkyTime? end, string summary, string description, SkyTime? dateFrom = null)
        {
            var local = Clock.Local(dateFrom ?? start);
            Events.Add(new SiteCalendarEvent(key, start, end, summary + " — " + site.Name, description.TrimEnd('\n'), local));
        }

        /// <summary>The text of a rise or set: local time, azimuth, skyline (with ±), declination, context, footer.</summary>
        private string RiseText(bool moon, HorizonCrossing c, string context)
        {
            string body = moon ? (c.Rising ? "Moonrise" : "Moonset") : (c.Rising ? "Sunrise" : "Sunset");
            var sb = new StringBuilder();
            sb.Append(body).Append(" at ").Append(site.Name).Append(", ").Append(LocalLine(c.Time)).Append('\n');
            sb.Append("Azimuth ").Append(c.AzimuthDeg.ToString("0.00", Inv)).Append("° from true north, ")
              .Append(c.Rising ? "first" : "last").Append(" gleam of the upper limb\n");
            if (site.Horizon is { } h)
            {
                var at = h.At(c.AzimuthDeg);
                sb.Append("Skyline altitude ").Append(Signed(c.SkylineAltDeg)).Append('°');
                if (at.Err is { } err && err > 0)
                {
                    sb.Append(" ± ").Append(err.ToString("0.00", Inv)).Append('°');
                    if (Spread(moon, c, err) is { } s)
                        sb.Append(" (so the time ± ").Append(s.Seconds.ToString("0", Inv)).Append(" s, the azimuth ± ").Append(s.Az.ToString("0.00", Inv)).Append("°)");
                }
                sb.Append(", from ").Append(at.Source ?? h.Source ?? "the site's horizon profile").Append('\n');
            }
            else sb.Append("Level horizon (0°): no skyline saved for this site\n");
            sb.Append(moon ? "Moon's" : "Sun's").Append(" declination ").Append(Signed(c.DeclinationDeg)).Append("° (topocentric, of date)\n");
            sb.Append(context).Append('\n');
            sb.Append("Refraction for 1010 hPa and 10 °C; real refraction at the horizon varies by about ±0.15° (a minute or more in time).\n");
            Footer(sb, c.Time);
            return sb.ToString();
        }

        /// <summary>Half the spread in time (s) and azimuth (°) of a crossing when the skyline is moved by ±err.</summary>
        private (double Seconds, double Az)? Spread(bool moon, HorizonCrossing c, double err)
        {
            var h = site.Horizon!;
            HorizonCrossing? Shifted(double d) => Crossings(moon, site.Where, c.Time.AddMinutes(-40), c.Time.AddMinutes(40), az => h.AltitudeAt(az) + d)
                .Where(k => k.Rising == c.Rising).MinBy(k => Math.Abs(k.Time - c.Time));
            if (Shifted(err) is not { } up || Shifted(-err) is not { } down) return null;
            return (Math.Abs(up.Time - down.Time) * 86400 / 2, Math.Abs(Wrap(up.AzimuthDeg - down.AzimuthDeg)) / 2);
        }

        private void Footer(StringBuilder sb, SkyTime t)
        {
            sb.Append("Site ").Append(site.Name).Append(", ").Append(IcsCalendar.LatLonText(site.Where.LatitudeDeg, site.Where.LongitudeDeg))
              .Append(", ").Append(site.Where.HeightM.ToString("0", Inv)).Append(" m\n");
            sb.Append("ΔT ").Append(DeltaT.Seconds(t.Ut).ToString("0.0", Inv)).Append(" s ± ").Append(DeltaT.SigmaSeconds(t.Ut).ToString("0.0", Inv))
              .Append(" s (").Append(DeltaT.ShortName(DeltaT.Current)).Append("); times are UT, within a second of UTC\n");
            sb.Append("Computed by AstroTool\n");
        }

        private string LocalLine(SkyTime t)
        {
            var d = Clock.Local(t);
            return $"{TimeText.DateLine(d)} {TimeText.ClockSeconds(d)} {Clock.Offset(t).Label} ({Ut(t)})";
        }

        private string Illumination(SkyTime t)
        {
            var ill = AE.Illumination(Body.Moon, t.Astro);
            return (ill.phase_fraction * 100).ToString("0", Inv) + "% lit";
        }

        /// <summary>"2027-06-21 14:11 UT", rounded to the minute (as the almanacs give it).</summary>
        private static string Ut(SkyTime t) => t.AddSeconds(30).Utc is { } u ? u.ToString("yyyy-MM-dd HH:mm 'UT'", Inv) : t.ToString();
        private static string MonthYear(SkyTime t) => t.Utc is { } u ? u.ToString("MMM yyyy", Inv) : t.ToString();
        private static string DateKey(CalendarDate d) => string.Create(Inv, $"{d.Year:0000}-{d.Month:00}-{d.Day:00}");
        private static string DateLine(CalendarDate d) => TimeText.DateLine(d);
        private static string Az(double az) => az.ToString("0.0", Inv) + "°";
        private static string Signed(double v) => (v < 0 ? "−" : "+") + Math.Abs(v).ToString("0.00", Inv);
    }
}
