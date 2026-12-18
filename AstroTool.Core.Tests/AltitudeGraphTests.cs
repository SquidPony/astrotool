using System.Globalization;
using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// Altitude graph and ephemeris table (DECISIONS 2026-12-18 "Altitude graph and ephemeris"): the moments against the
/// app's tested event searches (<see cref="EventEngine"/>), a deep-time case, a constructed skyline, the CSV.
/// </summary>
public class AltitudeGraphTests
{
    private readonly ITestOutputHelper _out;
    public AltitudeGraphTests(ITestOutputHelper o) => _out = o;

    private static readonly GeoLocation Stonehenge = new(51.1789, -1.8262, 100);
    private static readonly GeoLocation Giza = new(29.9792, 31.1342, 60);
    private static readonly ObserverClock Utc = new(TimeZoneInfo.Utc, 0);

    private static EphemerisTarget T(string id) => EphemerisTarget.Resolve(id) ?? throw new ArgumentException(id);

    private static SkyTime Ut(int y, int m, int d, int h = 0) => SkyTime.FromCalendar(new CalendarDate(y, m, d, h));

    [Theory]
    [InlineData("sun", 5)]
    [InlineData("moon", 8)]
    [InlineData("mars", 5)]
    [InlineData("jupiter", 5)]
    public void Level_rise_set_and_transit_match_the_event_list(string id, double toleranceSeconds)
    {
        var from = Ut(2026, 3, 10, 12);
        var to = from.AddDays(3);
        var g = AltitudeGraph.Compute(T(id), Stonehenge, from, to, null, new AltitudeGraphOptions { DeltaTShifts = false });
        var events = EventEngine.Find(from, to, Stonehenge)
            .Where(e => e.BodyId == id && e.Kind is SkyEventKind.Rise or SkyEventKind.Set or SkyEventKind.Culmination)
            .Where(e => e.Time - from > 0.01 && to - e.Time > 0.01)
            .ToList();
        Assert.True(events.Count >= 6, $"{id}: only {events.Count} events");
        foreach (var e in events)
        {
            var kind = e.Kind switch { SkyEventKind.Rise => GraphEventKind.Rise, SkyEventKind.Set => GraphEventKind.Set, _ => GraphEventKind.Transit };
            var mine = g.Events.Where(x => x.Kind == kind).MinBy(x => Math.Abs(x.Time - e.Time));
            Assert.NotNull(mine);
            double ds = (mine!.Time - e.Time) * 86400;
            _out.WriteLine($"{id} {kind}: {e.Time} vs {mine.Time}: {ds:+0.0;-0.0} s");
            Assert.True(Math.Abs(ds) <= toleranceSeconds, $"{id} {kind} at {e.Time}: off by {ds:F1} s");
        }
        // No extra moments of these kinds inside the window.
        int mineInside = g.Events.Count(x => x.Kind is GraphEventKind.Rise or GraphEventKind.Set or GraphEventKind.Transit
            && x.Time - from > 0.01 && to - x.Time > 0.01);
        Assert.Equal(events.Count, mineInside);
    }

    [Fact]
    public void Curve_is_the_sky_views_altitude_and_each_sample_steps_evenly()
    {
        var from = Ut(2026, 12, 18, 16);
        var to = from.AddHours(16);
        var g = AltitudeGraph.Compute(T("hip:32349"), Stonehenge, from, to, null);
        Assert.Equal(AltitudeGraph.AutoStepMinutes(from, to), g.StepMinutes);
        Assert.InRange(g.Samples.Count, 100, 400);
        for (int i = 0; i < g.Samples.Count; i += 37)
        {
            var s = g.Samples[i];
            var proj = new SkyEngine.StarProjector(s.Point.Time, Stonehenge);
            var p = proj.Project(SkyCatalog.Star("hip:32349")!);
            Assert.Equal(p.AltDeg, s.Point.AltitudeDeg, 1e-9);
            Assert.Equal(p.AzDeg, s.Point.AzimuthDeg, 1e-9);
            Assert.Equal(0, s.SkylineDeg);
            Assert.Equal(s.Point.AltitudeDeg, s.LimbApparentDeg, 1e-12); // a point: the limb is the centre
        }
        Assert.Equal(from.Ut, g.Samples[0].Point.Time.Ut, 1e-9);
        Assert.Equal(to.Ut, g.Samples[^1].Point.Time.Ut, 1e-9);
    }

    [Fact]
    public void Deep_time_sun_at_Stonehenge_2500_BCE_matches_the_event_list()
    {
        // Summer solstice season, 2500 BCE (astronomical −2499), Julian calendar.
        var from = SkyTime.FromCalendar(new CalendarDate(-2499, 7, 5, 0, 0, 0, CalendarKind.Julian));
        var to = from.AddDays(1);
        var g = AltitudeGraph.Compute(T("sun"), Stonehenge, from, to, null);
        var events = EventEngine.Find(from, to, Stonehenge, includePlanets: false)
            .Where(e => e.BodyId == "sun" && e.Kind is SkyEventKind.Rise or SkyEventKind.Set or SkyEventKind.Culmination).ToList();
        Assert.Equal(3, events.Count);
        foreach (var e in events)
        {
            var kind = e.Kind switch { SkyEventKind.Rise => GraphEventKind.Rise, SkyEventKind.Set => GraphEventKind.Set, _ => GraphEventKind.Transit };
            var mine = g.Events.Single(x => x.Kind == kind);
            _out.WriteLine($"{kind}: {e.Time} vs {mine.Time}, az {mine.Point.AzimuthDeg:F2}, ΔT shift {mine.DeltaTShiftSeconds:F0} s");
            Assert.True(Math.Abs(mine.Time - e.Time) * 86400 <= 5, $"{kind}: {(mine.Time - e.Time) * 86400:F1} s");
        }
        // The Sun moves 0.04° per hour along the ecliptic: a ΔT σ of about an hour moves sunrise by seconds, not minutes.
        Assert.True(g.DeltaTSigmaSeconds > 1800, $"σ {g.DeltaTSigmaSeconds}");
        var rise = g.Events.Single(x => x.Kind == GraphEventKind.Rise);
        Assert.InRange(Math.Abs(rise.DeltaTShiftSeconds), 0.5, 120);
        // Near the solstice the rise azimuth is the textbook ~49–51° for Stonehenge then (obliquity 24.0°).
        Assert.InRange(rise.Point.AzimuthDeg, 48, 52);
    }

    [Fact]
    public void Deep_time_star_transit_altitude_and_rise_follow_its_declination_and_ignore_delta_t()
    {
        // Sirius from Giza, 2500 BCE: transit altitude = 90 − |φ − δ| (geometric), with δ the apparent declination of date.
        var from = SkyTime.FromCalendar(new CalendarDate(-2499, 1, 10, 12, 0, 0, CalendarKind.Julian));
        var to = from.AddDays(1);
        var sirius = T("hip:32349");
        var g = AltitudeGraph.Compute(sirius, Giza, from, to, null);
        var transit = g.Events.Single(e => e.Kind == GraphEventKind.Transit);
        double dec = WhereVisible.ApparentDeclination(VisibilityTarget.Resolve("hip:32349")!, transit.Time);
        _out.WriteLine($"Sirius δ {dec:F4}°, transit {transit.Time} geometric alt {transit.Point.GeometricAltitudeDeg:F4}°");
        Assert.Equal(90 - Math.Abs(Giza.LatitudeDeg - dec), transit.Point.GeometricAltitudeDeg, 0.01);
        Assert.Equal(0, EphemerisTarget.HourAngleDeg(transit.Point, Giza), 0.01);

        var rise = g.Events.Single(e => e.Kind == GraphEventKind.Rise);
        Assert.Equal(g.LevelRiseGeometricDeg, rise.Point.GeometricAltitudeDeg, 0.003);
        // A star's place at a UT instant does not depend on ΔT (only precession, by a hair).
        Assert.True(Math.Abs(rise.DeltaTShiftSeconds) < 1, $"{rise.DeltaTShiftSeconds} s");
        Assert.True(Math.Abs(transit.DeltaTShiftSeconds) < 1, $"{transit.DeltaTShiftSeconds} s");
        // One sidereal day between transits.
        var g2 = AltitudeGraph.Compute(sirius, Giza, from, from.AddDays(2), null, new AltitudeGraphOptions { DeltaTShifts = false });
        var tr = g2.Events.Where(e => e.Kind == GraphEventKind.Transit).Select(e => e.Time).ToList();
        Assert.Equal(2, tr.Count);
        Assert.Equal(0.99726957, tr[1] - tr[0], 4e-5);
    }

    [Fact]
    public void Moon_moments_move_with_delta_t_in_deep_time()
    {
        var from = SkyTime.FromCalendar(new CalendarDate(-1999, 3, 1, 12, 0, 0, CalendarKind.Julian));
        var g = AltitudeGraph.Compute(T("moon"), Giza, from, from.AddDays(1.5), null);
        var rs = g.Events.Where(e => e.Kind is GraphEventKind.Rise or GraphEventKind.Set).ToList();
        Assert.NotEmpty(rs);
        // σ is hours at 2000 BCE; the Moon moves 0.55° per hour, so its rise moves by minutes.
        foreach (var e in rs) Assert.True(Math.Abs(e.DeltaTShiftSeconds) > 60, $"{e.Kind}: {e.DeltaTShiftSeconds:F0} s");
    }

    [Fact]
    public void Constructed_flat_skyline_is_cleared_when_the_upper_limb_reaches_it()
    {
        var sky = new HorizonProfile(new[] { (0.0, 5.0), (90.0, 5.0), (180.0, 5.0), (270.0, 5.0) });
        var from = Ut(2026, 6, 21, 0);
        var g = AltitudeGraph.Compute(T("sun"), Stonehenge, from, from.AddDays(1), sky);
        var rise = g.Events.Single(e => e.Kind == GraphEventKind.Rise);
        var clear = g.Events.Single(e => e.Kind == GraphEventKind.ClearsSkyline);
        var hide = g.Events.Single(e => e.Kind == GraphEventKind.BehindSkyline);
        var set = g.Events.Single(e => e.Kind == GraphEventKind.Set);
        Assert.True(rise.Time < clear.Time && clear.Time < hide.Time && hide.Time < set.Time);
        Assert.Equal(5.0, clear.Point.ApparentAltitude(LimbChoice.UpperLimb), 0.003);
        Assert.Equal(5.0, hide.Point.ApparentAltitude(LimbChoice.UpperLimb), 0.003);
        Assert.Equal(5.0, clear.SkylineDeg!.Value, 1e-9);
        Assert.Null(clear.SkylineSpreadMinutes);
        // About 5° / (15° h⁻¹ × sin of the Sun's angle to the horizon) after the level rise: 35–50 min at 51° N.
        double minutes = (clear.Time - rise.Time) * 1440;
        _out.WriteLine($"rise {rise.Time}, clears 5° skyline {clear.Time} ({minutes:F1} min later)");
        Assert.InRange(minutes, 30, 55);

        // Centre and lower limb clear it later, by about the semidiameter's worth.
        var gc = AltitudeGraph.Compute(T("sun"), Stonehenge, from, from.AddDays(1), sky, new AltitudeGraphOptions { Limb = LimbChoice.Centre, DeltaTShifts = false });
        var gl = AltitudeGraph.Compute(T("sun"), Stonehenge, from, from.AddDays(1), sky, new AltitudeGraphOptions { Limb = LimbChoice.LowerLimb, DeltaTShifts = false });
        var c = gc.Events.Single(e => e.Kind == GraphEventKind.ClearsSkyline).Time;
        var l = gl.Events.Single(e => e.Kind == GraphEventKind.ClearsSkyline).Time;
        Assert.InRange((c - clear.Time) * 1440, 1.5, 4.5);
        Assert.InRange((l - c) * 1440, 1.5, 4.5);
    }

    [Fact]
    public void Skyline_with_a_notch_gives_several_crossings_and_its_plus_minus_a_spread()
    {
        // 8° everywhere with a 1°-deep notch from 46° to 53° azimuth: the solstice Sun rises inside the notch, goes behind
        // the higher skyline south of it, then comes out above 8°. Measured, ± 0.2°.
        var pts = new List<HorizonPoint> { new(0, 8), new(45.9, 8), new(46, 1), new(53, 1), new(53.1, 8), new(359, 8) };
        var layer = HorizonLayer.Create(HorizonSourceKind.Measured, "theodolite (test)", pts, errDeg: 0.2);
        var sky = HorizonProfile.FromLayers(new[] { layer }, 0);
        var from = Ut(2026, 6, 21, 0);
        var g = AltitudeGraph.Compute(T("sun"), Stonehenge, from, from.AddHours(12), sky, new AltitudeGraphOptions { StepMinutes = 1 });
        var sk = g.Events.Where(e => e.Kind is GraphEventKind.ClearsSkyline or GraphEventKind.BehindSkyline).ToList();
        foreach (var e in sk) _out.WriteLine($"{e.Kind} {e.Time} az {e.Point.AzimuthDeg:F2} alt {e.Point.ApparentAltitude(LimbChoice.UpperLimb):F2} skyline {e.SkylineDeg:F2} ± {e.SkylineSpreadMinutes:F1} min");
        Assert.Equal(new[] { GraphEventKind.ClearsSkyline, GraphEventKind.BehindSkyline, GraphEventKind.ClearsSkyline }, sk.Select(e => e.Kind));
        Assert.Equal(1.0, sk[0].SkylineDeg!.Value, 1e-6);
        Assert.InRange(sk[1].Point.AzimuthDeg, 52.9, 53.2);  // goes behind the notch's southern wall
        Assert.Equal(8.0, sk[2].SkylineDeg!.Value, 1e-6);
        Assert.All(sk, e => Assert.NotNull(e.SkylineSpreadMinutes));
        Assert.InRange(sk[0].SkylineSpreadMinutes!.Value, 0.5, 4);  // 0.2° at roughly 0.1–0.2° per minute

        // The table marks rows within ± 0.2° of the skyline as uncertain.
        var site = new EphemerisSite("Test", Stonehenge, Utc, sky);
        var table = EphemerisTable.Build(T("sun"), site, from, from.AddHours(12), 1);
        Assert.Contains(table.Rows, r => r.Status == SkylineStatus.Uncertain);
        Assert.All(table.Rows.Where(r => r.Status == SkylineStatus.Uncertain), r => Assert.True(Math.Abs(r.ClearanceDeg) <= 0.2));
        Assert.All(table.Rows.Where(r => r.Status == SkylineStatus.Above), r => Assert.True(r.ClearanceDeg > 0.2));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Skyline_crossings_match_the_site_calendars_first_and_last_gleam(bool moon)
    {
        // A rolling skyline, 1° to 6°: the .ics export and the widget find first and last gleam with SiteEventCalendar.Crossings
        // (upper limb, Bennett's refraction); the graph's skyline moments (upper limb, Sæmundsson's) agree to a few seconds.
        var pts = Enumerable.Range(0, 72).Select(i => (i * 5.0, 3.5 + 2.5 * Math.Sin(i * 5.0 * Math.PI / 40))).ToList();
        var sky = new HorizonProfile(pts);
        var from = Ut(2026, 4, 2, 0);
        var to = from.AddDays(2);
        var g = AltitudeGraph.Compute(T(moon ? "moon" : "sun"), Stonehenge, from, to, sky, new AltitudeGraphOptions { StepMinutes = 2, DeltaTShifts = false });
        var mine = g.Events.Where(e => e.Kind is GraphEventKind.ClearsSkyline or GraphEventKind.BehindSkyline).ToList();
        var theirs = SiteEventCalendar.Crossings(moon, Stonehenge, from, to, sky.AltitudeAt);
        Assert.True(theirs.Count >= 3);
        Assert.Equal(theirs.Count, mine.Count);
        for (int i = 0; i < theirs.Count; i++)
        {
            double ds = (mine[i].Time - theirs[i].Time) * 86400;
            _out.WriteLine($"{(moon ? "Moon" : "Sun")} {mine[i].Kind}: {theirs[i].Time} vs {mine[i].Time} ({ds:+0.0;-0.0} s), skyline {theirs[i].SkylineAltDeg:F2}°");
            Assert.Equal(theirs[i].Rising, mine[i].Kind == GraphEventKind.ClearsSkyline);
            Assert.True(Math.Abs(ds) <= 4, $"{mine[i].Kind} at {theirs[i].Time}: {ds:F1} s");
            Assert.Equal(theirs[i].AzimuthDeg, mine[i].Point.AzimuthDeg, 0.05);
        }
    }

    [Fact]
    public void Twilight_spans_cover_the_window_in_order_and_match_the_event_list()
    {
        var site = Stonehenge;
        var (from, to, note) = AltitudeGraph.Window(GraphWindow.Night, new CalendarDate(2026, 12, 18), site, Utc);
        Assert.Null(note);
        var ev = EventEngine.Find(from.AddHours(-1), to.AddHours(1), site, includePlanets: false);
        var sunset = ev.Single(e => e.BodyId == "sun" && e.Kind == SkyEventKind.Set && Math.Abs(e.Time - from) < 0.1);
        var sunrise = ev.Single(e => e.BodyId == "sun" && e.Kind == SkyEventKind.Rise && Math.Abs(e.Time - to) < 0.1);
        Assert.Equal(sunset.Time.Ut, from.Ut, 2e-5); // the same search from another start: within a second
        Assert.Equal(sunrise.Time.Ut, to.Ut, 2e-5);

        var g = AltitudeGraph.Compute(T("moon"), site, from, to, null);
        Assert.Equal(from, g.Twilight[0].From);
        Assert.Equal(to, g.Twilight[^1].To);
        for (int i = 1; i < g.Twilight.Count; i++) Assert.Equal(g.Twilight[i - 1].To, g.Twilight[i].From);
        Assert.Equal(new[] { TwilightLevel.Civil, TwilightLevel.Nautical, TwilightLevel.Astronomical, TwilightLevel.Night,
            TwilightLevel.Astronomical, TwilightLevel.Nautical, TwilightLevel.Civil }, g.Twilight.Select(s => s.Level));
        var dusk = ev.Single(e => e.Kind == SkyEventKind.CivilDusk);
        var astroDawn = ev.Single(e => e.Kind == SkyEventKind.AstronomicalDawn);
        Assert.True(Math.Abs(g.Twilight[0].To - dusk.Time) * 86400 < 3);
        Assert.True(Math.Abs(g.Twilight[3].To - astroDawn.Time) * 86400 < 3);
    }

    [Fact]
    public void Polar_day_falls_back_to_noon_to_noon_with_a_note()
    {
        var tromso = new GeoLocation(69.6492, 18.9553, 10);
        var (from, to, note) = AltitudeGraph.Window(GraphWindow.Night, new CalendarDate(2026, 6, 21), tromso, Utc);
        Assert.NotNull(note);
        Assert.Contains("midnight sun", note);
        Assert.Equal(1.0, to - from, 1e-6);
        var (_, _, winter) = AltitudeGraph.Window(GraphWindow.Day, new CalendarDate(2026, 12, 21), tromso, Utc);
        Assert.Contains("polar night", winter);
    }

    [Fact]
    public void Hour_ticks_fall_on_whole_local_hours()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("T+2", TimeSpan.FromHours(2), "T+2", "T+2");
        var clock = new ObserverClock(zone, 30);
        var from = Ut(2026, 12, 18, 15).AddMinutes(17);
        var ticks = AltitudeGraph.HourTicks(from, from.AddHours(14), clock, 8);
        Assert.InRange(ticks.Count, 4, 8);
        Assert.All(ticks, t => { Assert.Equal(0, t.Local.Minute); Assert.Equal(0, t.Local.Hour % 2); });
        Assert.Equal(18, ticks[0].Local.Hour); // 15:17 UT = 17:17 local, so the first even hour is 18:00
        // Local mean time in 2500 BCE: ticks at whole LMT hours.
        var lmt = new ObserverClock(null, Giza.LongitudeDeg, CalendarKind.Julian);
        var old = SkyTime.FromCalendar(new CalendarDate(-2499, 1, 10, 12, 0, 0, CalendarKind.Julian));
        var t2 = AltitudeGraph.HourTicks(old, old.AddHours(10), lmt, 12);
        Assert.InRange(t2.Count, 9, 11);
        Assert.All(t2, t => Assert.Equal(0, t.Local.Minute));
    }

    [Fact]
    public void Targets_resolve_for_every_kind()
    {
        Assert.Equal(SkyObjectKind.Sun, T("sun").Kind);
        Assert.True(T("moon").HasDisc);
        Assert.False(T("mars").HasDisc);
        Assert.Equal(SkyObjectKind.PlanetMoon, T("io").Kind);
        Assert.Equal(SkyObjectKind.Star, T("hip:32349").Kind);
        Assert.Equal(SkyObjectKind.DeepSky, T("M42").Kind);
        Assert.Null(EphemerisTarget.Resolve("nothing-like-this"));
        Assert.Null(EphemerisTarget.Resolve(""));
        var io = T("io").At(Ut(2026, 12, 18), Stonehenge);
        Assert.NotNull(io.DistanceAu);
        var star = T("hip:32349").At(Ut(2026, 12, 18), Stonehenge);
        Assert.Null(star.DistanceAu);
        Assert.Equal(0, star.SemiDiameterDeg);
        var moon = T("moon").At(Ut(2026, 12, 18), Stonehenge);
        Assert.InRange(moon.SemiDiameterDeg, 0.24, 0.28);
        Assert.NotNull(moon.IlluminatedFraction);
    }

    [Fact]
    public void Csv_has_the_header_block_columns_and_invariant_numbers()
    {
        var old = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE"); // comma decimals must not leak into the CSV
            var from = SkyTime.FromCalendar(new CalendarDate(-2499, 6, 20, 0, 0, 0, CalendarKind.Julian));
            var clock = new ObserverClock(null, Stonehenge.LongitudeDeg, CalendarKind.Auto);
            var site = new EphemerisSite("Stonehenge, test", Stonehenge, clock, null);
            var table = EphemerisTable.Build(T("moon"), site, from, from.AddHours(2), 10);
            Assert.Equal(13, table.Rows.Count); // 0, 10, … 120 minutes
            Assert.False(table.Truncated);
            var g = AltitudeGraph.Compute(T("moon"), Stonehenge, from, from.AddDays(1), null);
            string csv = table.ToCsv(g.Events, "9.9.9");
            Assert.DoesNotContain('\r', csv);
            var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            var header = lines.TakeWhile(l => l.StartsWith("# ")).ToList();
            foreach (var h in header) _out.WriteLine(h);
            Assert.Contains(header, h => h.Contains("Moon (moon"));
            Assert.Contains(header, h => h.Contains("Stonehenge, test") && h.Contains("51.17890") && h.Contains("-1.82620"));
            Assert.Contains(header, h => h.Contains(DeltaT.Name(DeltaT.Current)) && h.Contains("1σ"));
            Assert.Contains(header, h => h.Contains("Sæmundsson") && h.Contains("1010 hPa"));
            Assert.Contains(header, h => h.Contains("Astronomical year numbering") && h.Contains("Julian before 15 October 1582"));
            Assert.Contains(header, h => h.Contains("local mean time"));
            Assert.Contains(header, h => h.StartsWith("# Skyline: none saved"));
            Assert.Contains(header, h => h.StartsWith("# Reliability:"));
            Assert.Contains(header, h => h.StartsWith("# Moment: rise (level)") || h.StartsWith("# Moment: set (level)"));
            Assert.Equal(string.Join(",", EphemerisTable.Columns), lines[header.Count]);
            var rows = lines.Skip(header.Count + 1).ToList();
            Assert.Equal(13, rows.Count);
            foreach (var r in rows) Assert.Equal(EphemerisTable.Columns.Count, r.Split(',').Length);
            var first = rows[0].Split(',');
            Assert.Equal("-2499-06-20", first[1]);
            Assert.Equal("00:00:00", first[2]);
            Assert.Equal("J", first[5]);
            Assert.Equal(from.JulianDay.ToString("F5", CultureInfo.InvariantCulture), first[0]);
            // Local mean time at 1.8262° W is UT − 7 min 18 s.
            Assert.Equal("-2499-06-19", first[3]);
            Assert.Equal("23:52:42", first[4]);
            Assert.Matches(@"^-?\d+\.\d{3}$", first[6]);
            Assert.NotEqual("", first[11]);  // distance_au for the Moon
            Assert.NotEqual("", first[13]);  // illuminated fraction
            Assert.Equal("0.000", first[16]); // level skyline
            Assert.Contains(first[20], new[] { "yes", "no" });
        }
        finally { CultureInfo.CurrentCulture = old; }
    }

    [Fact]
    public void Table_stops_at_the_row_limit_and_says_so()
    {
        var from = Ut(2026, 1, 1);
        var site = new EphemerisSite("Test", Stonehenge, Utc, null);
        var t = EphemerisTable.Build(T("hip:32349"), site, from, from.AddDays(4), 1);
        Assert.True(t.Truncated);
        Assert.Equal(EphemerisTable.MaxRows, t.Rows.Count);
        Assert.Contains(t.HeaderLines(), h => h.Contains("row limit"));
        var daily = EphemerisTable.Build(T("hip:32349"), site, from, from.AddDays(365), 1440);
        Assert.Equal(366, daily.Rows.Count);
        Assert.Equal("1 day", EphemerisTable.StepText(1440));
        Assert.Equal("2 h", EphemerisTable.StepText(120));
        Assert.Equal("5 min", EphemerisTable.StepText(5));
    }
}
