using System.Text;
using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// Telescope targets: the showpieces list, the dark window and what is up tonight (DECISIONS 2026-12-09 "Telescope
/// targets: the dark window and the list").
/// </summary>
public class ShowpiecesTests
{
    private readonly ITestOutputHelper _out;
    public ShowpiecesTests(ITestOutputHelper o) => _out = o;

    private static readonly GeoLocation London = new(51.5, -0.1, 20);
    private static SkyTime Ut(int y, int mo, int d, int h, int mi = 0) => SkyTime.FromCalendar(new CalendarDate(y, mo, d, h, mi, 0));

    /// <summary>The rows of the embedded showpieces.csv as written (Showpieces.Load drops rows it cannot resolve).</summary>
    private static List<string[]> RawRows()
    {
        using var s = typeof(SkyCatalog).Assembly.GetManifestResourceStream("AstroTool.Core.Data.showpieces.csv")!;
        using var r = new StreamReader(s);
        var rows = new List<string[]>();
        bool header = true;
        while (r.ReadLine() is { } line)
        {
            if (line.Length == 0 || line[0] == '#') continue;
            if (header) { header = false; continue; }
            var cells = new List<string>();
            var sb = new StringBuilder();
            bool q = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (q) { if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; } else if (c == '"') q = false; else sb.Append(c); }
                else if (c == '"') q = true;
                else if (c == ',') { cells.Add(sb.ToString()); sb.Clear(); }
                else sb.Append(c);
            }
            cells.Add(sb.ToString());
            rows.Add(cells.ToArray());
        }
        return rows;
    }

    [Fact]
    public void Every_row_resolves_with_allowed_category_and_equipment_and_all_110_Messier_objects()
    {
        var rows = RawRows();
        Assert.Equal(221, rows.Count);
        var categories = Showpieces.Categories.Select(c => c.Key).ToHashSet();
        foreach (var c in rows)
        {
            Assert.Equal(5, c.Length);
            bool resolves = c[0].StartsWith("hip:") ? SkyCatalog.Star(c[0]) != null : SkyCatalog.DeepSky(c[0]) != null;
            Assert.True(resolves, $"{c[0]} is not in the catalogue");
            Assert.Contains(c[2], categories);
            Assert.Contains(c[3], new[] { "eye", "binoculars", "small", "large" });
            Assert.False(string.IsNullOrWhiteSpace(c[4]), $"{c[0]} has no note");
        }
        Assert.Equal(221, Showpieces.All.Count);
        Assert.Equal(221, Showpieces.All.Select(s => s.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        var messier = Showpieces.All.Where(s => !s.IsStar && SkyCatalog.DeepSky(s.Id)!.IsMessier).Select(s => s.Id).ToHashSet();
        for (int m = 1; m <= 110; m++) Assert.Contains($"M{m}", messier);
    }

    [Fact]
    public void Find_takes_Messier_NGC_and_star_ids()
    {
        Assert.Equal("M42", Showpieces.Find("M42")!.Id);
        Assert.Equal("M42", Showpieces.Find("NGC 1976")!.Id);
        Assert.Equal("hip:95947", Showpieces.Find("hip:95947")!.Id);   // Albireo
        Assert.NotNull(SkyCatalog.DeepSky("IC 10"));                    // in the catalogue, not on the list
        Assert.Null(Showpieces.Find("IC 10"));
    }

    private static List<SkyEvent> Twilight(SkyTime from, GeoLocation where) =>
        EventEngine.Find(from, from.AddDays(2), where, includePlanets: false)
            .Where(e => e.Kind is SkyEventKind.NauticalDusk or SkyEventKind.NauticalDawn).ToList();

    private static void Within(SkyTime expected, SkyTime actual, double minutes) =>
        Assert.InRange(Math.Abs(actual.Ut - expected.Ut) * 1440, 0, minutes);

    [Fact]
    public void At_noon_the_window_is_nautical_dusk_to_dawn()
    {
        var now = Ut(2026, 12, 21, 12);
        var w = Showpieces.FindDarkWindow(now, London);
        var tw = Twilight(now, London);
        var dusk = tw.First(e => e.Kind == SkyEventKind.NauticalDusk).Time;
        var dawn = tw.First(e => e.Kind == SkyEventKind.NauticalDawn && e.Time.Ut > dusk.Ut).Time;
        _out.WriteLine($"window {w.Start} – {w.End}; events {dusk} – {dawn}");
        Within(dusk, w.Start, 1);
        Within(dawn, w.End, 1);
        Assert.False(w.DarkNow);
        Assert.Equal(-12, w.SunLimitDeg);
        Assert.Equal("", w.Note);
    }

    [Fact]
    public void At_23_UT_dark_now_until_dawn_and_after_dawn_the_next_evening()
    {
        var late = Ut(2026, 12, 21, 23);
        var w = Showpieces.FindDarkWindow(late, London);
        var dawn = Twilight(late, London).First(e => e.Kind == SkyEventKind.NauticalDawn).Time;
        Assert.True(w.DarkNow);
        Assert.Equal(late.Ut, w.Start.Ut);
        Within(dawn, w.End, 1);

        var morning = Ut(2026, 12, 22, 7);   // nautical dawn at London is about 06:40 UT
        var m = Showpieces.FindDarkWindow(morning, London);
        var tw = Twilight(morning, London);
        var dusk = tw.First(e => e.Kind == SkyEventKind.NauticalDusk).Time;
        Assert.False(m.DarkNow);
        Within(dusk, m.Start, 1);
        Assert.InRange(m.Start.Ut - morning.Ut, 0.3, 0.5);   // the evening of the 22nd
    }

    [Fact]
    public void Summer_fallbacks_at_60_66_and_70_north()
    {
        var noon = Ut(2026, 6, 21, 12);
        var w60 = Showpieces.FindDarkWindow(noon, new GeoLocation(60, 10));
        Assert.Equal(-6, w60.SunLimitDeg);
        Assert.Contains("−6°", w60.Note);

        var w66 = Showpieces.FindDarkWindow(noon, new GeoLocation(66, 10));
        Assert.Equal(0, w66.SunLimitDeg);
        Assert.Contains("horizon", w66.Note);

        var w70 = Showpieces.FindDarkWindow(noon, new GeoLocation(70, 10));
        Assert.True(double.IsNaN(w70.SunLimitDeg));
        Assert.Contains("No night", w70.Note);
        Assert.Equal(6, (w70.End.Ut - w70.Start.Ut) * 24, 0.01);
        // Centred on the Sun's lowest point: local midnight at 10° E, about 23:20 UT (± the 10-minute sampling).
        double mid = (w70.Start.Ut + w70.End.Ut) / 2;
        Within(Ut(2026, 6, 21, 23, 20), new SkyTime(mid), 15);
    }

    [Fact]
    public void Polar_night_gives_24_hours_and_a_southern_December_night_is_short()
    {
        // At 78° N the Sun's noon altitude in December is −11.4° at best, above the −12° limit, so the window there
        // ends near noon; at 80° N it stays below −13.4° and the polar-night branch applies (see DECISIONS).
        var now = Ut(2026, 12, 21, 12);
        var w78 = Showpieces.FindDarkWindow(now, new GeoLocation(78, 15));
        _out.WriteLine($"78° N: {w78.Start} – {w78.End} ({(w78.End.Ut - w78.Start.Ut) * 24:F1} h) {w78.Note}");
        Assert.Equal(-12, w78.SunLimitDeg);
        Assert.Equal("", w78.Note);
        Assert.InRange((w78.End.Ut - w78.Start.Ut) * 24, 20, 23);   // 21.6 h: a gap of about 2.4 h around noon
        var w80 = Showpieces.FindDarkWindow(now, new GeoLocation(80, 15));
        Assert.True(w80.DarkNow);
        Assert.Equal(-12, w80.SunLimitDeg);
        Assert.Equal(1, w80.End.Ut - w80.Start.Ut, 1e-9);
        Assert.Contains("polar night", w80.Note);

        var santiago = new GeoLocation(-33.4, -70.6, 500);
        var s = Showpieces.FindDarkWindow(now, santiago);
        double hours = (s.End.Ut - s.Start.Ut) * 24;
        _out.WriteLine($"Santiago: {hours:F2} h");
        Assert.Equal(-12, s.SunLimitDeg);
        Assert.Equal("", s.Note);
        Assert.InRange(hours, 6, 8.5);    // nautical night near the December solstice at 33° S
    }

    [Fact]
    public void Tonight_gives_the_transit_altitude_and_time_and_the_window_start_for_a_setting_object()
    {
        var now = Ut(2026, 12, 21, 12);
        var night = Showpieces.Tonight(now, London);
        var w = night.Window;

        // M42 transits near 23:40 UT. Find the transit on a 1-minute grid with the same projection.
        var m42 = night.Items.Single(i => i.Item.Id == "M42");
        var d = SkyCatalog.DeepSky("M42")!;
        double best = double.NegativeInfinity; SkyTime bestT = w.Start;
        for (var t = w.Start; t < w.End; t = t.AddMinutes(1))
        {
            double a = new SkyEngine.StarProjector(t, London).Altitude(d.RaDeg / 15, d.DecDeg, 0, 0, 0, 0);
            if (a > best) { best = a; bestT = t; }
        }
        _out.WriteLine($"M42 max {m42.MaxAltitudeDeg:F3}° at {m42.BestTime}; 1-min transit {best:F3}° at {bestT}");
        Assert.Equal(best, m42.MaxAltitudeDeg, 0.1);
        Within(bestT, m42.BestTime, 5);
        // And against the meridian formula: 90° − φ + δ (δ of date a few tenths of an arcminute off J2000) + ~1.5′ refraction.
        Assert.Equal(90 - 51.5 + d.DecDeg, m42.MaxAltitudeDeg, 0.1);

        // M11 (18h51m, −6°) is low in the south-west at dusk and sets: its best time is the window's start.
        var m11 = night.Items.Single(i => i.Item.Id == "M11");
        _out.WriteLine($"M11 max {m11.MaxAltitudeDeg:F2}° at {m11.BestTime}; window {w.Start}");
        Assert.Equal(w.Start.Ut, m11.BestTime.Ut);
    }

    [Fact]
    public void Tonight_orders_useful_objects_first_by_altitude_and_47_Tuc_never_rises()
    {
        var night = Showpieces.Tonight(Ut(2026, 12, 21, 12), London);
        var items = night.Items;
        var tuc = items.Single(i => i.Item.Id == "NGC 104");
        _out.WriteLine($"47 Tuc max {tuc.MaxAltitudeDeg:F1}°, place {items.ToList().IndexOf(tuc) + 1} of {items.Count}");
        Assert.True(tuc.MaxAltitudeDeg < 0);           // the card reads "does not rise in the dark" for these
        Assert.False(tuc.UsefulTonight);
        // Everything below it never rises either: 47 Tuc is among the bottom group.
        Assert.All(items.SkipWhile(i => i != tuc), i => Assert.True(i.MaxAltitudeDeg <= tuc.MaxAltitudeDeg));
        // Order: those reaching 10° first, then by highest altitude.
        int firstNotUseful = items.ToList().FindIndex(i => !i.UsefulTonight);
        Assert.True(firstNotUseful > 0);
        Assert.All(items.Take(firstNotUseful), i => Assert.True(i.UsefulTonight));
        Assert.All(items.Skip(firstNotUseful), i => Assert.False(i.UsefulTonight));
        for (int k = 1; k < items.Count; k++)
            if (items[k].UsefulTonight == items[k - 1].UsefulTonight)
                Assert.True(items[k].MaxAltitudeDeg <= items[k - 1].MaxAltitudeDeg);
    }

    [Theory]
    [InlineData(-2999)]
    [InlineData(5000)]
    public void Tonight_works_in_deep_time(int year)
    {
        var night = Showpieces.Tonight(SkyTime.FromCalendar(new CalendarDate(year, 12, 21, 12, 0, 0)), London, stepMinutes: 30);
        Assert.Equal(221, night.Items.Count);
        Assert.All(night.Items, i =>
        {
            Assert.InRange(i.MaxAltitudeDeg, -90, 90);
            Assert.InRange(i.AltitudeNowDeg, -90, 90);
            Assert.InRange(i.BestTime.Ut, night.Window.Start.Ut - 1e-9, night.Window.End.Ut + 1e-9);
        });
        Assert.True(night.Items.Count(i => i.UsefulTonight) > 50);
    }
}
