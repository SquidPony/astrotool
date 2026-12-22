using AstroTool.Core.Services;
using AstroTool.Core.Sky;
using Xunit;
using Xunit.Abstractions;

namespace AstroTool.Core.Tests;

/// <summary>
/// The site-events calendar: the times and azimuths against the engine's own tested functions and against the US Naval
/// Observatory (aa.usno.navy.mil/api, fetched 2026-12-18: seasons?year=2027 gives the June solstice 2027-06-21 14:11 UT;
/// rstt/oneday?date=2027-06-21&amp;coords=58.1975,-6.7449&amp;tz=0 gives sunrise 03:21 and sunset 21:36 UT at Callanish,
/// to the minute, upper limb on a level sea-level horizon), the UIDs, and the refusals.
/// </summary>
public class SiteEventCalendarTests(ITestOutputHelper output)
{
    private static readonly GeoLocation CallanishWhere = new(58.1975, -6.7449, 0);
    private static readonly SkyTime Now = new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc);
    private static SkyTime Utc(int y, int m, int d, int h = 0, int min = 0) => new DateTime(y, m, d, h, min, 0, DateTimeKind.Utc);

    private static CalendarSite Callanish(HorizonProfile? horizon = null, string? id = null) =>
        new("Callanish", CallanishWhere, SiteEventCalendar.ClockFor("UTC+00:00", CallanishWhere.LongitudeDeg), horizon, id);

    private static CalendarExportOptions Only(SkyTime from, SkyTime to) => new()
    {
        From = from, To = to, SolsticesAndEquinoxes = false, CrossQuarters = false, LunarExtremes = LunarExtremeChoice.Off,
        FullAndNewMoon = false, Eclipses = false,
    };

    private static readonly Lazy<SiteCalendarResult> Year2027 = new(() =>
        SiteEventCalendar.Build(Callanish(), Only(Utc(2027, 1, 1), Utc(2027, 12, 31)) with { SolsticesAndEquinoxes = true, CrossQuarters = true }, Now));

    [Fact]
    public void June_solstice_2027_matches_USNO()
    {
        var t = TimeJumps.SunAtLongitude(90, Utc(2027, 6, 1), true);
        Assert.InRange((t - Utc(2027, 6, 21, 14, 11)) * 1440, -1.5, 1.5);
    }

    [Fact]
    public void Callanish_June_solstice_sunrise_and_sunset_match_USNO_and_the_engine()
    {
        var events = Year2027.Value.Events;
        var rise = Assert.Single(events, e => e.Key == "sun-rise-jun-solstice");
        var set = Assert.Single(events, e => e.Key == "sun-set-jun-solstice");
        output.WriteLine(rise.Summary + "\n" + rise.Description);
        // USNO to the minute: 03:21 and 21:36 UT (± 60 s for its rounding, + 30 s for model differences).
        Assert.InRange((rise.Start - Utc(2027, 6, 21, 3, 21)) * 86400, -90, 90);
        Assert.InRange((set.Start - Utc(2027, 6, 21, 21, 36)) * 86400, -90, 90);
        // The engine's almanac search (EventEngine, tested against JPL Horizons) within 30 s.
        var almanac = EventEngine.Find(Utc(2027, 6, 21), Utc(2027, 6, 22), CallanishWhere, includePlanets: false);
        Assert.InRange((rise.Start - almanac.First(e => e.BodyId == "sun" && e.Kind == SkyEventKind.Rise).Time) * 86400, -30, 30);
        Assert.InRange((set.Start - almanac.First(e => e.BodyId == "sun" && e.Kind == SkyEventKind.Set).Time) * 86400, -30, 30);
        Assert.Equal(new CalendarDate(2027, 6, 21, 0, 0, 0, CalendarKind.Gregorian), rise.LocalDate with { Hour = 0, Minute = 0, Second = 0 });

        // The azimuth: Archaeo.RiseAzimuth (the declination's circle meeting a level horizon, upper limb) for the
        // Sun's declination at that moment.
        var c = SiteEventCalendar.Crossings(false, CallanishWhere, Utc(2027, 6, 21), Utc(2027, 6, 22)).First(k => k.Rising);
        double sd = ZenithPassages.SemiDiameterAt1Au / 1.0163; // the Sun's distance on 21 June 2027, 1.0163 au
        double az = Archaeo.RiseAzimuth(c.DeclinationDeg, CallanishWhere.LatitudeDeg, null, true, false, sd)!.Value;
        output.WriteLine($"az {c.AzimuthDeg:F3} vs RiseAzimuth {az:F3}; dec {c.DeclinationDeg:F3}");
        Assert.InRange(c.AzimuthDeg - az, -0.05, 0.05);
        Assert.InRange(c.AzimuthDeg, 38, 42); // the well-known NE midsummer sunrise at 58° N
        Assert.Contains("az " + c.AzimuthDeg.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "°", rise.Summary);
        Assert.StartsWith("June solstice sunrise, az ", rise.Summary);
        Assert.EndsWith(" — Callanish", rise.Summary);
        Assert.Contains("Level horizon (0°)", rise.Description);
        Assert.Contains("ΔT ", rise.Description);
        Assert.Contains("2027-06-21 14:11 UT", rise.Description); // the solstice instant
    }

    [Fact]
    public void A_year_has_the_four_season_days_and_the_four_cross_quarters_each_with_sunrise_and_sunset()
    {
        var events = Year2027.Value.Events;
        foreach (var k in new[] { "mar-equinox", "jun-solstice", "sep-equinox", "dec-solstice", "xq-045", "xq-135", "xq-225", "xq-315" })
        {
            Assert.Single(events, e => e.Key == "sun-rise-" + k);
            Assert.Single(events, e => e.Key == "sun-set-" + k);
        }
        Assert.Equal(16, events.Count);
        Assert.Equal(events.OrderBy(e => e.Start).Select(e => e.Start), events.Select(e => e.Start));
        // The December solstice of 2027 is on 22 December UT (USNO: 02:42 UT).
        Assert.Equal(22, events.Single(e => e.Key == "sun-rise-dec-solstice").LocalDate.Day);
    }

    [Fact]
    public void Uids_are_stable_per_site_event_and_date()
    {
        var a = SiteEventCalendar.Build(Callanish(), Only(Utc(2027, 6, 1), Utc(2027, 7, 1)) with { SolsticesAndEquinoxes = true }, Now);
        var b = SiteEventCalendar.Build(Callanish(), Only(Utc(2027, 6, 10), Utc(2027, 6, 30)) with { SolsticesAndEquinoxes = true },
            Now.AddDays(30));
        var site = Callanish();
        Assert.Equal(a.Events.Select(e => e.Uid(site)), b.Events.Select(e => e.Uid(site)));
        Assert.Equal("sun-rise-jun-solstice-20270621-n58p1975-w6p7449@astrotool", a.Events[0].Uid(site));
        // A saved site uses its id, so moving the pin a little does not orphan the old events.
        var saved = Callanish(id: "0123456789abcdef0123456789ABCDEF");
        Assert.Equal("sun-rise-jun-solstice-20270621-0123456789abcdef0123456789abcdef@astrotool", a.Events[0].Uid(saved));
        var elsewhere = Callanish() with { Where = new GeoLocation(-33.8568, 151.2153) };
        Assert.Equal("s33p8568-e151p2153", elsewhere.Key);

        // Re-exporting gives the same UIDs with a later SEQUENCE.
        string first = SiteEventCalendar.ToIcs(site, a.Events, new DateTime(2026, 12, 18, 0, 0, 0, DateTimeKind.Utc));
        string again = SiteEventCalendar.ToIcs(site, a.Events, new DateTime(2026, 12, 19, 0, 0, 0, DateTimeKind.Utc));
        string Uids(string ics) => string.Join(",", IcsCalendar.Unfold(ics).Split("\r\n").Where(l => l.StartsWith("UID:", StringComparison.Ordinal)));
        Assert.Equal(Uids(first), Uids(again));
        Assert.NotEqual(first, again);
    }

    [Fact]
    public void A_raised_skyline_delays_sunrise_and_moves_it_south_and_its_error_is_carried()
    {
        var pts = Enumerable.Range(0, 36).Select(i => new HorizonPoint(i * 10, 2.0)).ToList();
        var profile = HorizonProfile.FromLayers(new[] { HorizonLayer.Create(HorizonSourceKind.Measured, "theodolite survey", pts, errDeg: 0.1) });
        var opts = Only(Utc(2027, 6, 1), Utc(2027, 7, 1)) with { SolsticesAndEquinoxes = true };
        var level = SiteEventCalendar.Build(Callanish(), opts, Now).Events.Single(e => e.Key == "sun-rise-jun-solstice");
        var raised = SiteEventCalendar.Build(Callanish(profile), opts, Now).Events.Single(e => e.Key == "sun-rise-jun-solstice");
        output.WriteLine(raised.Description);
        Assert.InRange((raised.Start - level.Start) * 1440, 15, 40); // 2° at a shallow 58° N slant takes 20–30 min
        var c = SiteEventCalendar.Crossings(false, CallanishWhere, Utc(2027, 6, 21), Utc(2027, 6, 22), profile.AltitudeAt).First(k => k.Rising);
        Assert.InRange(c.SkylineAltDeg, 1.99, 2.01);
        Assert.True(c.AzimuthDeg > 42, "a higher skyline moves the midsummer sunrise towards the east");
        Assert.Contains("Skyline altitude +2.00° ± 0.10° (so the time ± ", raised.Description);
        Assert.Contains("theodolite survey", raised.Description);
    }

    [Fact]
    public void Ranges_outside_today_to_ten_years_are_refused_with_a_note()
    {
        Assert.Null(SiteEventCalendar.RangeProblem(Now, Now.AddDays(365), Now));
        Assert.Contains("BCE", SiteEventCalendar.RangeProblem(SkyTime.FromCalendar(new CalendarDate(-500, 6, 1)), SkyTime.FromCalendar(new CalendarDate(-499, 6, 1)), Now));
        Assert.Contains("today or later", SiteEventCalendar.RangeProblem(Utc(2025, 1, 1), Utc(2027, 1, 1), Now));
        Assert.Contains("after the start", SiteEventCalendar.RangeProblem(Utc(2027, 2, 1), Utc(2027, 1, 1), Now));
        Assert.Contains("10 years", SiteEventCalendar.RangeProblem(Now, Now.AddDays(11 * 365.25), Now));
        Assert.Null(SiteEventCalendar.RangeProblem(Now.AddDays(-0.5), Now.AddDays(10 * 365.25), Now)); // today's start, ten years
        var ex = Assert.Throws<ArgumentException>(() => SiteEventCalendar.Build(Callanish(), Only(Utc(2020, 1, 1), Utc(2021, 1, 1)), Now));
        Assert.Contains("today or later", ex.Message);
    }

    [Fact]
    public void Standstills_by_the_mean_node_fall_in_2025_and_2034_and_agree_with_the_engine()
    {
        var (major, isMajor) = SiteEventCalendar.NearestStandstill(Utc(2025, 6, 1));
        Assert.True(isMajor);
        Assert.InRange(major.Year, 2024.9, 2025.3);
        var (minor, isMinor) = SiteEventCalendar.NearestStandstill(Utc(2034, 1, 1));
        Assert.False(isMinor);
        Assert.InRange(minor.Year, 2034.1, 2034.6);
        // The engine's standstill (the largest monthly extremes, TimeJumps) within a few months of the mean-node epoch.
        var engine = TimeJumps.Standstill(true, Utc(2023, 1, 1), CallanishWhere, true);
        Assert.InRange(Math.Abs(engine.North.Time - major) / 30.44, 0, 6);
        var season = SiteEventCalendar.NextStandstillSeason(Utc(2027, 1, 1));
        Assert.False(season.Major);
        Assert.InRange(season.Start.Year, 2032.6, 2033.1);
    }

    [Fact]
    public void Lunar_extremes_only_in_a_standstill_season_unless_every_month_is_asked()
    {
        var none = SiteEventCalendar.Build(Callanish(), Only(Utc(2027, 1, 1), Utc(2027, 12, 31)) with { LunarExtremes = LunarExtremeChoice.NearStandstills }, Now);
        Assert.Empty(none.Events);
        Assert.Contains(none.Notes, n => n.Contains("minor standstill", StringComparison.Ordinal) && n.Contains("2034", StringComparison.Ordinal));

        var season = SiteEventCalendar.Build(Callanish(), Only(Utc(2034, 1, 1), Utc(2034, 12, 31)) with { LunarExtremes = LunarExtremeChoice.NearStandstills }, Now);
        var north = season.Events.Where(e => e.Key == "moon-rise-north-extreme").ToList();
        output.WriteLine(north[0].Summary + "\n" + north[0].Description);
        Assert.InRange(north.Count, 12, 14);
        Assert.InRange(season.Events.Count(e => e.Key == "moon-set-south-extreme"), 12, 14);
        // At a minor standstill the northern extreme is about ε − i ≈ 18.3°: moonrise well north of east but south of
        // the midsummer sunrise.
        foreach (var e in north)
        {
            var c = SiteEventCalendar.Crossings(true, CallanishWhere, e.Start.AddMinutes(-1), e.Start.AddMinutes(1)).Single();
            Assert.InRange(c.AzimuthDeg, 45, 70);
        }
        Assert.Contains("minor standstill", north[0].Description);

        var every = SiteEventCalendar.Build(Callanish(), Only(Utc(2027, 1, 1), Utc(2027, 3, 31)) with { LunarExtremes = LunarExtremeChoice.EveryMonth }, Now);
        Assert.InRange(every.Events.Count(e => e.Key == "moon-rise-north-extreme"), 3, 4);
    }

    [Fact]
    public void Phases_eclipses_heliacal_rising_twilight_and_visits()
    {
        var luxor = new CalendarSite("Luxor", new GeoLocation(25.6989, 32.6421, 80), SiteEventCalendar.ClockFor("UTC+02:00", 32.6421));
        var r = SiteEventCalendar.Build(luxor, Only(Utc(2027, 1, 1), Utc(2027, 12, 31)) with
        {
            FullAndNewMoon = true, Eclipses = true, HeliacalStarIds = ["hip:32349"], Twilight = TwilightLevels.Civil,
            VisitDates = [new CalendarDate(2027, 3, 3), new CalendarDate(2029, 1, 1)],
        }, Now);
        foreach (var e in r.Events.Where(e => !e.Key.Contains("moon", StringComparison.Ordinal))) output.WriteLine($"{e.Start} {e.Key} {e.Summary}");
        Assert.InRange(r.Events.Count(e => e.Key == "full-moon"), 12, 13);
        Assert.InRange(r.Events.Count(e => e.Key == "new-moon"), 12, 13);

        // The total solar eclipse of 2 August 2027 crosses Egypt; Luxor is near the centre line (about 6 min of totality).
        var solar = Assert.Single(r.Events, e => e.Key == "solar-eclipse");
        output.WriteLine(solar.Description);
        Assert.StartsWith("Total solar eclipse", solar.Summary);
        Assert.Equal(new DateTime(2027, 8, 2), solar.Start.Utc!.Value.Date);
        Assert.NotNull(solar.End);
        Assert.Contains("eye protection", solar.Description);

        // Sirius rises heliacally at Luxor once a year, in summer.
        var sirius = Assert.Single(r.Events, e => e.Key == "heliacal-hip32349");
        Assert.InRange(sirius.Start.Utc!.Value.Month, 7, 8);
        Assert.Equal(TimeJumps.HeliacalRising(SkyCatalog.Star("hip:32349")!, Utc(2027, 1, 1), luxor.Where, true), sirius.Start);

        // A visit day: sunrise, sunset, moonrise or moonset, civil dawn and dusk; the out-of-range date is reported.
        var visit = r.Events.Where(e => e.LocalDate.Month == 3 && e.LocalDate.Day == 3).ToList();
        Assert.Contains(visit, e => e.Key == "visit-sun-rise");
        Assert.Contains(visit, e => e.Key == "visit-sun-set");
        Assert.Contains(visit, e => e.Key.StartsWith("visit-moon-", StringComparison.Ordinal));
        var dawn = visit.Single(e => e.Key == "visit-civil-dawn");
        Assert.True(dawn.Start < visit.Single(e => e.Key == "visit-sun-rise").Start);
        Assert.Contains(r.Notes, n => n.Contains("2029-01-01", StringComparison.Ordinal));

        // Every UID is unique, and the whole file is valid line by line.
        Assert.Equal(r.Events.Count, r.Events.Select(e => e.Uid(luxor)).Distinct().Count());
        string ics = SiteEventCalendar.ToIcs(luxor, r.Events, new DateTime(2026, 12, 18, 0, 0, 0, DateTimeKind.Utc), 60);
        Assert.All(ics.Split("\r\n"), l => Assert.True(System.Text.Encoding.UTF8.GetByteCount(l) <= 75));
        Assert.Equal(r.Events.Count, IcsCalendar.Unfold(ics).Split("\r\n").Count(l => l == "BEGIN:VEVENT"));
    }

    [Fact]
    public void The_suggested_stars_are_in_the_catalogue()
    {
        Assert.All(SiteEventCalendar.SuggestedHeliacalStars, id => Assert.NotNull(SkyCatalog.Star(id)));
        Assert.Equal("Sirius", SkyCatalog.Star(SiteEventCalendar.SuggestedHeliacalStars[0])!.DisplayName);
    }
}
