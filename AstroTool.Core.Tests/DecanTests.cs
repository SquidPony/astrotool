using System.Text.Json;
using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;
using AstroTool.Services;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Tests;

/// <summary>
/// The Egyptian decans (<see cref="Decans"/>): the Core tables against the sky layer's file (both written by
/// scripts/skycultures/build_decans.py), the civil-calendar arithmetic, and the heliacal risings against Sirius.
/// Numbers: DECISIONS.md, "Egyptian decans: sky layer and Tools card from published identifications" (2026-12-11).
/// </summary>
public class DecanTests
{
    private readonly ITestOutputHelper _out;
    public DecanTests(ITestOutputHelper o) => _out = o;

    private static JsonElement Json()
    {
        var path = Path.Combine(DeepTimeDiagnostics.FindRepo(), "AstroTool", "wwwroot", "data", "decans.json");
        return JsonDocument.Parse(File.ReadAllText(path)).RootElement;
    }

    private static string? Str(JsonElement e, string name) => e.TryGetProperty(name, out var v) ? v.GetString() : null;

    private static IEnumerable<int> Hips(JsonElement e)
    {
        if (e.TryGetProperty("lines", out var ls))
            foreach (var l in ls.EnumerateArray()) foreach (var h in l.EnumerateArray()) yield return h.GetInt32();
        if (e.TryGetProperty("points", out var ps))
            foreach (var h in ps.EnumerateArray()) yield return h.GetInt32();
        if (e.TryGetProperty("label", out var lab)) yield return lab.GetInt32();
    }

    [Fact]
    public void Layer_file_and_Core_tables_agree()
    {
        var root = Json();
        var decans = root.GetProperty("decans").EnumerateArray().ToList();
        Assert.Equal(Decans.All.Count, decans.Count);
        for (int i = 0; i < decans.Count; i++)
        {
            var (j, c) = (decans[i], Decans.All[i]);
            Assert.Equal(c.N, j.GetProperty("n").GetInt32());
            Assert.Equal(c.Name, Str(j, "name"));
            Assert.Equal(c.T, Str(j, "t"));
            Assert.Equal(c.K, Str(j, "k"));
            Assert.Equal(c.Group, Str(j, "group"));
            Assert.Equal(c.BookOfNut, Str(j, "bookOfNut"));
            Assert.True(c.T != null || c.K != null, c.Name);
        }
        var entries = root.GetProperty("entries").EnumerateArray().ToList();
        Assert.Equal(Decans.Groups.Count, entries.Count);
        for (int i = 0; i < entries.Count; i++)
        {
            var (j, g) = (entries[i], Decans.Groups[i]);
            Assert.Equal(g.Id, Str(j, "id"));
            Assert.Equal(g.Cert, Str(j, "cert"));
            Assert.Contains(g.Cert, new[] { "firm", "probable", "uncertain" });
            Assert.Equal(g.DecanNames, j.GetProperty("decans").EnumerateArray().Select(x => x.GetString()!).ToArray());
            // Every star the card computes is drawn by the layer; every star drawn exists in the catalogue.
            var drawn = Hips(j).ToHashSet();
            Assert.All(g.Hips, h => Assert.Contains(h, drawn));
            Assert.All(drawn, h => Assert.NotNull(SkyCatalog.Star("hip:" + h)));
            int alts = j.TryGetProperty("alts", out var a) ? a.GetArrayLength() : 0;
            Assert.Equal(g.Others.Length, alts);
            for (int k = 0; k < alts; k++)
            {
                var aj = a[k];
                Assert.Equal(g.Others[k].Who, Str(aj, "who"));
                var ad = Hips(aj).ToHashSet();
                Assert.All(g.Others[k].Hips, h => Assert.Contains(h, ad));
                Assert.All(ad, h => Assert.NotNull(SkyCatalog.Star("hip:" + h)));
            }
            // Each group's decans are in the list and point back at it.
            Assert.All(g.DecanNames, n => Assert.Equal(g.Id, Decans.All.Single(d => d.Name == n).Group));
        }
        // A region (ḳdty) and the unplaced pair (bꜣwy) are not computed.
        Assert.Empty(Decans.Groups.Single(g => g.Id == "qdty").Hips);
        Assert.Empty(Decans.Groups.Single(g => g.Id == "bAwy").Hips);
        Assert.Equal(new[] { 32349 }, Decans.Groups.Single(g => g.Id == Decans.SiriusGroup).Hips);
    }

    [Fact]
    public void Civil_calendar_and_the_ten_day_steps()
    {
        Assert.Equal(0, Decans.CivilDay("I ꜣḫt 1"));
        Assert.Equal(359, Decans.CivilDay("IV šmw 30"));
        Assert.Equal(225, Decans.CivilDay("IV prt 16"));
        Assert.Throws<FormatException>(() => Decans.CivilDay("V šmw 1"));
        Assert.Equal(130, Decans.CivilDaysBetween("IV prt 16", "IV šmw 26"));
        Assert.Equal(15, Decans.CivilDaysBetween("IV šmw 26", "I ꜣḫt 6"));   // the five epagomenal days lie between
        Assert.Equal(235, Decans.CivilDaysBetween("IV šmw 26", "IV prt 16")); // 365 − 130
        // The T list puts ṯms n ḫntt (T6) 23 steps before spdt (T29): 13 steps, 130 days after it, as the Book of Nut.
        Assert.Equal(130, Decans.IdealFromSirius(6, 29));
        Assert.Equal(0, Decans.IdealFromSirius(29, 29));
        Assert.Null(Decans.IdealFromSirius(null, 29));
        var tms = Decans.All.Single(d => d.Name == "ṯms n ḫntt");
        Assert.Equal(6, tms.TNumber);
        Assert.Equal(14, tms.KNumber);
        Assert.Equal(1, Decans.All.Single(d => d.T == "1a").TNumber);
        // The Book of Nut's boat decans (Lull 2018, Table 3): 10 days apart in its ideal scheme, 5 more across the
        // epagomenal days in the civil year.
        string[] boat = { "tpy-ꜥ ḫntt", "ḫntt ḥrt", "ḫntt ẖrt", "ṯms n ḫntt", "sꜣptỉ ḫnwy", "ḥry-ỉb wỉꜣ", "sšmw", "knmw", "tpy-ꜥ smd" };
        int[] civil = { 100, 110, 120, 130, 145, 155, 165, 175, 185 };
        string sirius = Decans.All.Single(d => d.Group == Decans.SiriusGroup).BookOfNut!;
        Assert.Equal("IV prt 16", sirius);
        for (int i = 0; i < boat.Length; i++)
            Assert.Equal(civil[i], Decans.CivilDaysBetween(sirius, Decans.All.Single(d => d.Name == boat[i]).BookOfNut!));
    }

    [Fact]
    public void Thebes_1830_BCE()
    {
        // Lull 2018 dates the Book of Nut's decan dates to about 1830 BCE (Senusret III). At Thebes (25.70°), AV by
        // magnitude: Sirius rises 13 July (Julian); Antares (ṯms n ḫntt) 116.5 days later, where the T list and the
        // Book of Nut have 130; it culminates at the same hour 136.5 days later.
        var res = Decans.ComputeAll(-1829, 25.70, 0);
        foreach (var r in res.Where(r => r.Star != null))
            _out.WriteLine($"{r.Decan.Name,-16} {r.Star!.DisplayName,-14} after Sirius {r.AfterSirius,6:F1} transit {r.TransitAfterSirius,6:F1} T {r.IdealT,4} K {r.IdealK,4} nut {r.BookOfNut,4}");
        Assert.Equal(Decans.All.Count, res.Count);
        var s = res.Single(r => r.Decan.Name == "spdt");
        Assert.Equal(0, s.AfterSirius!.Value, 9);
        Assert.Equal((-1829, 7, 13, CalendarKind.Julian), (s.Date!.Value.Year, s.Date.Value.Month, s.Date.Value.Day, s.Date.Value.Calendar));
        var tms = res.Single(r => r.Decan.Name == "ṯms n ḫntt");
        Assert.Equal("Antares", tms.Star!.DisplayName);
        Assert.Equal(116.5, tms.AfterSirius!.Value, 0.2);
        Assert.Equal(136.5, tms.TransitAfterSirius!.Value, 0.2);
        Assert.Equal(130, tms.IdealT);
        Assert.Equal(140, tms.IdealK);
        Assert.Equal(130, tms.BookOfNut);
        // Every group identified with stars rises and sets there; region-only and unplaced ones are not computed.
        Assert.All(res.Where(r => r.Group is { Hips.Length: > 0 }), r => Assert.NotNull(r.AfterSirius));
        Assert.Null(res.Single(r => r.Decan.Name == "ḳdty").AfterSirius);
        Assert.Null(res.Single(r => r.Decan.Name == "bꜣwy").AfterSirius);
        Assert.Null(res.Single(r => r.Decan.Name == "sšpt").Star);
        // Along the T list the boat decans step 10.8, 11.7, 16.4 (two steps), 10.8 days.
        var steps = Decans.Spacing(res, false).ToDictionary(x => x.From.Decan.Name + ">" + x.To.Decan.Name);
        Assert.Equal(10.8, steps["ḫntt ḥrt>ḫntt ẖrt"].Computed, 0.2);
        Assert.Equal(11.7, steps["ḫntt ẖrt>ṯms n ḫntt"].Computed, 0.2);
        Assert.Equal(2, steps["ṯms n ḫntt>\"ḫnwy\""].Steps);
        Assert.Equal(16.4, steps["ṯms n ḫntt>\"ḫnwy\""].Computed, 0.2);
    }

    [Fact]
    public void Schemes_against_the_sky_1830_BCE_Thebes()
    {
        // Computed − scheme, days after Sirius. The Book of Nut's seven boat decans (Lull's stars) follow the same-hour
        // culmination (mean +3.2, RMS 4.6 d) far better than the heliacal rising (mean −15.4, RMS 15.8 d); Lull chose
        // those stars by right ascension from the same dates, so this agreement is partly built in.
        var res = Decans.ComputeAll(-1829, 25.70, 0);
        var got = new Dictionary<Decans.Scheme, Decans.Comparison>();
        foreach (var s in new[] { Decans.Scheme.TList, Decans.Scheme.KList, Decans.Scheme.BookOfNut })
        {
            var c = got[s] = Decans.Compare(res, s)!;
            _out.WriteLine($"{s}: n {c.N} rise mean {c.MeanRise:F2} rms {c.RmsRise:F2}; culm mean {c.MeanTransit:F2} rms {c.RmsTransit:F2}");
        }
        Assert.Equal((17, -1.2, 15.2, 6.4, 14.3), Round(got[Decans.Scheme.TList]));
        Assert.Equal((16, -14.4, 18.1, -4.7, 8.8), Round(got[Decans.Scheme.KList]));
        Assert.Equal((7, -15.4, 15.8, 3.2, 4.6), Round(got[Decans.Scheme.BookOfNut]));
        Assert.Null(Decans.Compare(Array.Empty<DecanResult>(), Decans.Scheme.TList));
    }

    private static (int, double, double, double, double) Round(Decans.Comparison c) =>
        (c.N, Math.Round(c.MeanRise, 1), Math.Round(c.RmsRise, 1), Math.Round(c.MeanTransit, 1), Math.Round(c.RmsTransit, 1));

    [Fact]
    public void First_rising_agrees_with_Heliacal_Find_at_Thebes()
    {
        // The card's fast model against the app's heliacal search (same classical arcus visionis) for stars of the
        // identified decans at Thebes, 1830 BCE and 1300 BCE: within a day.
        var where = new GeoLocation(25.70, 32.64);
        int[] hips = { 32349, 80763, 85927, 90185, 61084, 42913, 72622, 109268, 20205, 22797 };
        foreach (int year in new[] { -1829, -1299 })
        {
            var sun = new MulApin.SunYear(year);
            var eq = AE.Seasons(year).mar_equinox;
            foreach (int hip in hips)
            {
                var star = SkyCatalog.Star("hip:" + hip)!;
                var (day, first, av) = Decans.FirstRising(new[] { star }, sun, year, where.LatitudeDeg, 0);
                Assert.Same(star, first);
                var full = Heliacal.Find(star, SkyTime.FromAstro(eq).AddDays(-60), where, av);
                double slow = full.Rising!.Value.Ut - eq.ut;
                double diff = MulApin.Wrap(day!.Value - slow);
                _out.WriteLine($"{year,6} {star.DisplayName,-14} fast {day,7:F2} full {slow,7:F2} diff {diff,5:F2}");
                Assert.InRange(diff, -1, 1);
            }
        }
    }

    [Fact]
    public void A_group_rises_with_its_first_star_across_the_year_end()
    {
        // Crux at Thebes in 1830 BCE: the group's date is its earliest star's, and stays in [0, year).
        var sun = new MulApin.SunYear(-1829);
        var crux = Decans.Groups.Single(g => g.Id == "wsAty-bkAty");
        var (day, first, _) = Decans.FirstRising(crux.CatalogStars, sun, -1829, 25.70, 0);
        Assert.InRange(day!.Value, 0, MulApin.TropicalYear);
        foreach (var s in crux.CatalogStars)
        {
            var (d1, _, _) = Decans.FirstRising(new[] { s }, sun, -1829, 25.70, 0);
            Assert.True(MulApin.Wrap(d1!.Value - day.Value) >= -1e-9, s.DisplayName);
        }
        _out.WriteLine($"Crux first: {first!.DisplayName} day {day:F1}");
        // Nothing to compute: no stars, or only a star that never sets there (Polaris at 25.7°).
        Assert.Null(Decans.FirstRising(Array.Empty<CatalogStar>(), sun, -1829, 25.70, 0).Day);
        Assert.Null(Decans.FirstRising(new[] { SkyCatalog.Star("hip:11767")! }, sun, -1829, 25.70, 0).Day);
    }
}

/// <summary>
/// The sky option for the decan layer (<c>SkyOptions.EgyptDecans</c>, AstroTool/Services/SkySettings.cs, compiled into
/// the tests with stand-ins for MAUI Preferences): options saved before it existed load with it off and keep the rest.
/// </summary>
[Collection(FieldLogStoreCollection.Name)] // the Preferences stand-in is one shared store: no other test may run alongside
public class DecanLayerSaveCompatTests
{
    private const string Key = "sky.options.v1";
    private static readonly object Gate = new();

    // The shape a build before the decan layer stored (1.18.1: MUL.APIN existed, egyptDecans did not), with
    // non-default values so a lost field shows.
    private const string Saved1181 = """
        {"constellations":true,"bounds":false,"conNames":false,"grid":"eqdate","ecliptic":true,"equator":false,"paths":true,
         "track":true,"labels":true,"daylight":false,"ground":true,"deep":true,"milkyWay":true,"refraction":true,"archaeo":true,
         "crosshair":false,"limitMag":5.5,"starScale":1.2,"skyMatch":false,"nelm":6,"reach":0,"inkAlpha":0.8,"terrainAlpha":1,
         "perf":false,"targets":false,"moonlight":true,"mulApin":true,"fov":false,"fovPick":0,"fovOnSelected":false,
         "instruments":[{"name":"Binoculars 10×50","kind":"binoculars","trueFieldDeg":6.5,"focalLengthMm":0,"eyepieceMm":0,"apparentFieldDeg":0,"fieldStopMm":0,"sensorWidthMm":0,"sensorHeightMm":0,"rotationDeg":0,"magnification":0}],
         "fovW":0,"fovH":0,"fovRot":0,"fovName":""}
        """;

    [Fact]
    public void Options_saved_before_the_decan_layer_load_with_it_off()
    {
        lock (Gate)
        {
            Preferences.Default.Clear();
            Preferences.Default.Set("sky.defaults.v2", true);
            Preferences.Default.Set(Key, Saved1181);
            var o = new SkySettings().Options;
            Assert.False(o.EgyptDecans);
            Assert.True(o.MulApin);
            Assert.True(o.Constellations);
            Assert.True(o.Archaeo);
            Assert.Equal("eqdate", o.Grid);
            Assert.Equal(5.5, o.LimitMag);
            Assert.Equal(0.8, o.InkAlpha);
            Assert.Single(o.Instruments);
            Assert.False(new SkyOptions().EgyptDecans); // off for a new install
        }
    }

    [Fact]
    public void The_decan_layer_choice_round_trips_and_an_older_build_skips_it()
    {
        lock (Gate)
        {
            Preferences.Default.Clear();
            Preferences.Default.Set("sky.defaults.v2", true);
            int errorsBefore = AstroTool.AppLog.Errors.Count; // other tests may log on purpose (unreadable saves)
            var s = new SkySettings();
            s.Options.EgyptDecans = true;
            s.Save();
            string json = Preferences.Default.Get<string?>(Key, null)!;
            Assert.Contains("\"egyptDecans\":true", json);
            Assert.True(new SkySettings().Options.EgyptDecans);
            // An older build reads this JSON with System.Text.Json's default for unknown members: skipped, no error.
            Assert.Equal(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Skip,
                new JsonSerializerOptions(JsonSerializerDefaults.Web).UnmappedMemberHandling);
            Assert.Equal(errorsBefore, AstroTool.AppLog.Errors.Count);
        }
    }
}
