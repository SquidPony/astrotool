using AstroTool.Core.Services;
using AstroTool.Core.Sky;
using Xunit;
using Xunit.Abstractions;

namespace AstroTool.Core.Tests;

/// <summary>
/// The home-screen widget's content (WidgetSnapshot, WidgetText): today's rises, sets and twilight against the app's own
/// tested EventEngine (level horizon) and SiteEventCalendar.Crossings (skyline), the phase names, the next site event,
/// the refresh time, and the read-only site reader the widget uses.
/// </summary>
public sealed class WidgetSnapshotTests(ITestOutputHelper output) : IDisposable
{
    private static readonly GeoLocation CallanishWhere = new(58.1975, -6.7449, 0);
    private static readonly GeoLocation TromsoWhere = new(69.6492, 18.9553, 0);
    private static SkyTime Utc(int y, int m, int d, int h = 0, int min = 0) => new DateTime(y, m, d, h, min, 0, DateTimeKind.Utc);
    private static ObserverClock UtcClock(double lon) => SiteEventCalendar.ClockFor("UTC+00:00", lon);

    private static WidgetSite Callanish(HorizonProfile? horizon = null) => new("Callanish", CallanishWhere, UtcClock(CallanishWhere.LongitudeDeg), horizon);
    private static WidgetSite Tromso() => new("Tromsø", TromsoWhere, SiteEventCalendar.ClockFor("UTC+01:00", TromsoWhere.LongitudeDeg));

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "astrotool-widgettest-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { try { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); } catch (IOException) { } }

    private static SkyTime First(List<SkyEvent> events, string body, SkyEventKind kind) => events.First(e => e.BodyId == body && e.Kind == kind).Time;

    [Fact]
    public void Level_horizon_times_are_the_event_engines_to_the_second()
    {
        var now = Utc(2027, 6, 21, 10);
        var s = WidgetSnapshots.Build(Callanish(), now);
        Assert.Equal(Utc(2027, 6, 21), s.DayStart);
        Assert.Equal(Utc(2027, 6, 22), s.DayEnd);
        var ev = EventEngine.Find(s.DayStart, s.DayEnd, CallanishWhere, includePlanets: false);
        foreach (var e in ev.Where(e => e.Category is SkyEventCategory.Sun or SkyEventCategory.Moon or SkyEventCategory.Twilight))
            output.WriteLine($"{e.Time} {e.Title} {e.Detail}");

        Assert.InRange((s.Sunrise!.Time - First(ev, "sun", SkyEventKind.Rise)) * 86400, -1, 1);
        Assert.InRange((s.Sunset!.Time - First(ev, "sun", SkyEventKind.Set)) * 86400, -1, 1);
        Assert.InRange((s.CivilDawn!.Value - First(ev, "sun", SkyEventKind.CivilDawn)) * 86400, -1, 1);
        Assert.InRange((s.CivilDusk!.Value - First(ev, "sun", SkyEventKind.CivilDusk)) * 86400, -1, 1);
        // 58° N at midsummer: the Sun is never 18° down, so there is no astronomical twilight (nor in the engine's list).
        Assert.Null(s.AstronomicalDawn);
        Assert.Null(s.AstronomicalDusk);
        Assert.DoesNotContain(ev, e => e.Kind is SkyEventKind.AstronomicalDawn or SkyEventKind.AstronomicalDusk);
        // USNO (as SiteEventCalendarTests): sunrise 03:21, sunset 21:36 UT.
        Assert.InRange((s.Sunrise.Time - Utc(2027, 6, 21, 3, 21)) * 86400, -90, 90);
        Assert.InRange(s.Sunrise.AzimuthDeg, 38, 42);
        // The azimuth as the event list states it (rounded there to the degree).
        Assert.Equal(ev.First(e => e.BodyId == "sun" && e.Kind == SkyEventKind.Rise).Detail, $"Azimuth {s.Sunrise.AzimuthDeg:F0}°");

        var moonEvents = ev.Where(e => e.BodyId == "moon" && e.Kind is SkyEventKind.Rise or SkyEventKind.Set).ToList();
        if (moonEvents.FirstOrDefault(e => e.Kind == SkyEventKind.Rise) is { } mr) Assert.InRange((s.Moonrise!.Time - mr.Time) * 86400, -1, 1);
        else Assert.Null(s.Moonrise);
        if (moonEvents.FirstOrDefault(e => e.Kind == SkyEventKind.Set) is { } ms) Assert.InRange((s.Moonset!.Time - ms.Time) * 86400, -1, 1);
        else Assert.Null(s.Moonset);
        Assert.False(s.OverSkyline);
    }

    [Fact]
    public void A_skyline_gives_the_calendars_crossings_and_says_so()
    {
        var pts = Enumerable.Range(0, 36).Select(i => new HorizonPoint(i * 10, 2.0)).ToList();
        var profile = HorizonProfile.FromLayers(new[] { HorizonLayer.Create(HorizonSourceKind.Measured, "theodolite survey", pts, errDeg: 0.1) });
        var now = Utc(2027, 6, 21, 10);
        var level = WidgetSnapshots.Build(Callanish(), now);
        var raised = WidgetSnapshots.Build(Callanish(profile), now);
        var c = SiteEventCalendar.Crossings(false, CallanishWhere, Utc(2027, 6, 21), Utc(2027, 6, 22), profile.AltitudeAt);
        Assert.Equal(c.First(k => k.Rising).Time, raised.Sunrise!.Time);
        Assert.Equal(c.Last(k => !k.Rising).Time, raised.Sunset!.Time);
        Assert.Equal(c.First(k => k.Rising).AzimuthDeg, raised.Sunrise.AzimuthDeg);
        Assert.InRange((raised.Sunrise.Time - level.Sunrise!.Time) * 1440, 15, 40);
        Assert.True(raised.OverSkyline);
        Assert.Equal("over the skyline", WidgetText.For(raised).Horizon);
        Assert.Equal("level horizon", WidgetText.For(level).Horizon);
        // Twilight is by the Sun's depression, not the skyline.
        Assert.Equal(level.CivilDawn, raised.CivilDawn);
        // The next site event (the August cross-quarter sunrise: today's solstice sunrise has passed) is over the skyline too.
        var e = raised.NextEvent!;
        Assert.Equal("August cross-quarter sunrise", e.Title);
        var (_, start, end) = WidgetSnapshots.LocalDay(raised.Site.Clock, e.Time);
        Assert.Equal(SiteEventCalendar.Crossings(false, CallanishWhere, start, end, profile.AltitudeAt).First(k => k.Rising).Time, e.Time);
    }

    [Theory]
    [InlineData(0, "New Moon")]
    [InlineData(5.99, "New Moon")]
    [InlineData(6, "Waxing crescent")]
    [InlineData(83.99, "Waxing crescent")]
    [InlineData(84, "First quarter")]
    [InlineData(95.99, "First quarter")]
    [InlineData(96, "Waxing gibbous")]
    [InlineData(173.99, "Waxing gibbous")]
    [InlineData(174, "Full Moon")]
    [InlineData(185.99, "Full Moon")]
    [InlineData(186, "Waning gibbous")]
    [InlineData(264, "Last quarter")]
    [InlineData(276, "Waning crescent")]
    [InlineData(353.99, "Waning crescent")]
    [InlineData(354, "New Moon")]
    [InlineData(360, "New Moon")]
    [InlineData(-1, "New Moon")]
    [InlineData(-90, "Last quarter")]
    public void Phase_names_change_at_the_details_sheets_boundaries(double phaseDeg, string name) =>
        Assert.Equal(name, WidgetSnapshots.PhaseName(phaseDeg));

    [Fact]
    public void At_a_full_moon_the_phase_is_full_and_a_day_and_a_half_before_waxing_gibbous()
    {
        var full = TimeJumps.MoonPhase(180, Utc(2027, 1, 1), true);
        var s = WidgetSnapshots.Build(Callanish(), full);
        Assert.Equal("Full Moon", s.MoonPhaseName);
        Assert.InRange(s.MoonLit, 0.98, 1.0);
        Assert.StartsWith("Moon 100% lit, full Moon", WidgetText.For(s).Phase[..24]);
        var before = WidgetSnapshots.Build(Callanish(), full.AddDays(-1.5));
        Assert.Equal("Waxing gibbous", before.MoonPhaseName);
        Assert.InRange(before.MoonLit, 0.9, 0.99);
    }

    [Fact]
    public void Next_event_is_the_next_season_day_sunrise_still_to_come()
    {
        var site = Callanish();
        // Ten days before the June solstice: its sunrise, on the solstice's local day, at the engine's time.
        var s = WidgetSnapshots.Build(site, Utc(2027, 6, 10, 12));
        var e = Assert.IsType<WidgetSiteEvent>(s.NextEvent);
        Assert.Equal("June solstice sunrise", e.Title);
        Assert.False(e.Moon);
        var ev = EventEngine.Find(Utc(2027, 6, 21), Utc(2027, 6, 22), CallanishWhere, includePlanets: false);
        Assert.InRange((e.Time - First(ev, "sun", SkyEventKind.Rise)) * 86400, -1, 1);
        Assert.InRange(e.AzimuthDeg, 38, 42);

        // On the solstice day before sunrise (the solstice instant itself is at 14:11 UT): still that sunrise.
        Assert.Equal("June solstice sunrise", WidgetSnapshots.Build(site, Utc(2027, 6, 21, 1)).NextEvent!.Title);
        // After it: the August cross-quarter (the Sun at 135°, about 7 August).
        var after = WidgetSnapshots.Build(site, Utc(2027, 6, 21, 12)).NextEvent!;
        Assert.Equal("August cross-quarter sunrise", after.Title);
        Assert.Equal(8, site.Clock.Local(after.Time).Month);
        // The day after the solstice: the August cross-quarter too (the solstice day is past).
        Assert.Equal("August cross-quarter sunrise", WidgetSnapshots.Build(site, Utc(2027, 6, 22, 1)).NextEvent!.Title);

        var text = WidgetText.For(s);
        Assert.Equal("Next: June solstice sunrise", text.NextTitle);
        Assert.StartsWith("Mon 21 Jun 03:2", text.NextWhen);
        Assert.Contains(", az ", text.NextWhen);
        // 2027 is outside a standstill season: the next one (minor, 2034) is named instead.
        Assert.False(s.Standstill!.InSeason);
        Assert.False(s.Standstill.Major);
        Assert.StartsWith("Minor standstill season from ", text.Standstill);
        Assert.EndsWith(" 2032", text.Standstill);
    }

    [Fact]
    public void In_a_standstill_season_a_sooner_lunar_extreme_moonrise_wins()
    {
        var site = Callanish();
        var now = Utc(2034, 3, 1);
        var s = WidgetSnapshots.Build(site, now);
        output.WriteLine($"{s.NextEvent} {s.Standstill}");
        Assert.True(s.Standstill!.InSeason);
        Assert.False(s.Standstill.Major);
        var solar = WidgetSnapshots.NextSiteEvent(site, now, s.Standstill with { InSeason = false })!;
        Assert.Equal("March equinox sunrise", solar.Title);
        var e = s.NextEvent!;
        // The extremes come every 13.7 days, so one falls before the 20 March equinox.
        Assert.True(e.Moon);
        Assert.True(e.Time < solar.Time);
        Assert.Matches("^Moonrise at the (northern|southern) lunar extreme$", e.Title);
        // The moonrise is the one the .ics export gives for that extreme (its Crossings over a level horizon: within 30 s).
        var c = SiteEventCalendar.Crossings(true, CallanishWhere, e.Time.AddMinutes(-30), e.Time.AddMinutes(30)).Single(k => k.Rising);
        Assert.InRange((c.Time - e.Time) * 86400, -30, 30);
        // Minor standstill at 58° N: the northern extreme rises well north of east, the southern well south.
        Assert.InRange(Math.Abs(e.AzimuthDeg - 90), 25, 60);
        Assert.StartsWith("In the minor standstill season until ", WidgetText.For(s).Standstill);
    }

    [Fact]
    public void Polar_night_and_day_say_so_and_the_next_event_skips_a_sunless_solstice()
    {
        var night = WidgetSnapshots.Build(Tromso(), Utc(2026, 12, 18, 11));
        Assert.Null(night.Sunrise);
        Assert.Null(night.Sunset);
        Assert.False(night.SunUpAllDay);
        var text = WidgetText.For(night);
        Assert.Equal("Sun down all day", WidgetText.Plain(text.Sun));
        Assert.Equal("Sun down all day", WidgetText.Plain(text.CompactSun));
        // No sunrise at Tromsø on the December solstice: the next season day with one is the February cross-quarter.
        Assert.Equal("February cross-quarter sunrise", night.NextEvent!.Title);

        var day = WidgetSnapshots.Build(Tromso(), Utc(2027, 6, 21, 11));
        Assert.True(day.SunUpAllDay);
        Assert.Equal("Sun up all day", WidgetText.Plain(WidgetText.For(day).Sun));
        Assert.Equal("Civil none–none · Astro none–none", WidgetText.Plain(WidgetText.For(day).Twilight));
    }

    [Fact]
    public void Refresh_comes_just_after_the_next_listed_event_or_midnight()
    {
        var now = Utc(2027, 6, 21, 10);
        var s = WidgetSnapshots.Build(Callanish(), now);
        var next = s.ListedTimes().First(t => t > now);
        Assert.Equal(next, s.NextListed);
        Assert.Equal(next.AddSeconds(WidgetSnapshots.RefreshAfterSeconds), s.NextRefresh);

        // Late evening, with all of the Sun's events past: the Moon's event if one is left, else midnight.
        var late = WidgetSnapshots.Build(Callanish(), Utc(2027, 6, 21, 23, 50));
        var expect = (late.NextListed ?? late.DayEnd).AddSeconds(WidgetSnapshots.RefreshAfterSeconds);
        Assert.Equal(expect, late.NextRefresh);
        Assert.True(late.NextRefresh > late.AsOf);
    }

    [Fact]
    public void The_next_listed_time_is_marked_in_the_text()
    {
        var now = Utc(2027, 6, 21, 10);
        var s = WidgetSnapshots.Build(Callanish(), now);
        var t = WidgetText.For(s);
        output.WriteLine(WidgetText.Plain(t.Sun));
        output.WriteLine(WidgetText.Plain(t.Twilight));
        output.WriteLine(WidgetText.Plain(t.Moon));
        output.WriteLine(t.Phase);
        output.WriteLine(WidgetText.Plain(t.CompactSun) + " | " + WidgetText.Plain(t.CompactMoon));
        Assert.Matches(@"^Sunrise 03:2\d · Sunset 21:3\d$", WidgetText.Plain(t.Sun));
        Assert.Matches(@"^Sun ↑03:2\d ↓21:3\d$", WidgetText.Plain(t.CompactSun));
        Assert.Matches(@"^Moon( [↑↓]\d\d:\d\d){0,2} · \d{1,3}%$", WidgetText.Plain(t.CompactMoon));
        Assert.StartsWith("Civil ", WidgetText.Plain(t.Twilight));
        Assert.EndsWith("Astro none–none", WidgetText.Plain(t.Twilight));
        Assert.Equal("Callanish", t.Site);
        Assert.Equal("as of Mon 10:00", t.AsOf); // 21 June 2027 is a Monday
        // Exactly one span marks the next time, and it is that time.
        var marked = t.Sun.Concat(t.Twilight).Concat(t.Moon).Where(x => x.Next).ToList();
        Assert.Single(marked);
        Assert.EndsWith(TimeText.Clock(s.Site.Clock.Local(s.NextListed!.Value)), marked[0].Text);
    }

    [Fact]
    public void Local_day_follows_the_sites_clock_across_a_clock_change()
    {
        var london = new WidgetSite("Stonehenge", new GeoLocation(51.1789, -1.8262, 100), SiteEventCalendar.ClockFor("Europe/London", -1.8262));
        // 28 March 2027: British Summer Time starts, the day is 23 hours long.
        var (day, start, end) = WidgetSnapshots.LocalDay(london.Clock, Utc(2027, 3, 28, 12));
        Assert.Equal((2027, 3, 28), (day.Year, day.Month, day.Day));
        Assert.Equal(Utc(2027, 3, 28), start);
        Assert.InRange((end - start) * 24, 22.999, 23.001);
        // Just after local midnight in summer time (23:30 UT the day before) is already the next local day.
        var (d2, s2, _) = WidgetSnapshots.LocalDay(london.Clock, Utc(2027, 6, 20, 23, 30));
        Assert.Equal(21, d2.Day);
        Assert.Equal(Utc(2027, 6, 20, 23), s2);
    }

    [Fact]
    public void The_site_reader_reads_the_current_site_and_changes_nothing()
    {
        Directory.CreateDirectory(_dir);
        Assert.Null(SiteStore.ReadCurrent(_dir));
        var store = SiteStore.Open(_dir, _ => null);
        store.Add(new SavedSite { Name = "Stone A", Latitude = 51.1789, Longitude = -1.8262, Horizon = "0,1\n180,2" }, makeCurrent: false);
        var b = store.Add(new SavedSite { Name = "Stone B", Latitude = 58.1975, Longitude = -6.7449 }, makeCurrent: true);
        var read = SiteStore.ReadCurrent(_dir);
        Assert.Equal(b.Id, read!.Id);
        Assert.Equal("Stone B", read.Name);

        // A file that does not read: the backup copy is read, and the bad file is left where it is.
        string path = Path.Combine(_dir, SiteStore.FileName);
        File.Copy(path, path + ".bak", overwrite: true);
        File.WriteAllText(path, "{ not json");
        Assert.Equal(b.Id, SiteStore.ReadCurrent(_dir)!.Id);
        Assert.Equal("{ not json", File.ReadAllText(path));
        Assert.Equal(2, Directory.GetFiles(_dir).Length);
    }
}
