using System.Diagnostics;
using CosineKitty;
using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Services;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// Performance budget: the hot paths at five epochs, each held under a generous ceiling and old dates held within a
/// stated factor of the present-day cost, so a slowdown in deep time fails here and not on the phone. Measured values,
/// ceilings and how they were chosen: docs/research/perf-budget-2026-12-21.md and DECISIONS.md "2026-12-21 Performance
/// budget (W42)". Category=Slow (skip with <c>dotnet test --filter Category!=Slow</c>); in <see cref="AloneCollection"/>
/// so the timings run after the parallel tests, on an otherwise quiet test host.
/// </summary>
[Collection(nameof(AloneCollection))]
[Trait("Category", "Slow")]
public class PerformanceBudgetTests
{
    private readonly ITestOutputHelper _out;
    public PerformanceBudgetTests(ITestOutputHelper o) => _out = o;

    /// <summary>The epochs (astronomical years): the fit runs 9999 BCE to 9999 CE (<see cref="DateReliability.FirstYear"/>).</summary>
    private static readonly (string Name, int Year)[] Epochs =
    {
        ("9000 BCE", -8999), ("3000 BCE", -2999), ("2026", 2026), ("3000 CE", 3000), ("9000 CE", 9000),
    };

    private static readonly GeoLocation Stonehenge = new(51.1789, -1.8262, 100);
    private static readonly ObserverClock StonehengeClock = new(null, Stonehenge.LongitudeDeg, CalendarKind.Auto, LocalClock.MeanSolar);

    private static SkyTime Midsummer(int year) => SkyTime.FromCalendar(new CalendarDate(year, 6, 21, 22));

    /// <summary>Median wall time of <paramref name="reps"/> calls.</summary>
    private static double MedianMs(int reps, Action<int> call)
    {
        var ms = new double[reps];
        for (int i = 0; i < reps; i++)
        {
            var sw = Stopwatch.StartNew();
            call(i);
            ms[i] = sw.Elapsed.TotalMilliseconds;
        }
        Array.Sort(ms);
        return reps % 2 == 1 ? ms[reps / 2] : (ms[reps / 2 - 1] + ms[reps / 2]) / 2;
    }

    /// <summary>
    /// Times <paramref name="callAtYear"/> at every epoch after one warm-up call (JIT, catalogue and table loads), prints
    /// the medians, and checks each against <paramref name="ceilingMs"/> and the deep-time ones (every epoch but the
    /// present) against <paramref name="oldFactor"/> × the present-day median (the present floored at 1 ms, so a path
    /// that costs next to nothing today is not failed for costing 2 ms in deep time). A path over either limit is timed
    /// once more and fails only if it is over again, so one burst of load from another program does not fail the build.
    /// </summary>
    private Dictionary<string, double> Budget(string path, int reps, double ceilingMs, double oldFactor, Func<int, Action<int>> callAtYear)
    {
        callAtYear(Epochs[0].Year)(-1);
        Dictionary<string, double> Run() => Epochs.ToDictionary(e => e.Name, e => MedianMs(reps, callAtYear(e.Year)));
        static double Now(Dictionary<string, double> m) => Math.Max(1, m["2026"]);
        bool Over(Dictionary<string, double> m) =>
            m.Values.Any(v => v > ceilingMs) || m.Where(kv => kv.Key != "2026").Any(kv => kv.Value > oldFactor * Now(m));
        var med = Run();
        if (Over(med))
        {
            _out.WriteLine($"{path}: over budget on the first run (" + Line(med) + "); timing again");
            med = Run();
        }
        _out.WriteLine($"{path}: {Line(med)}  (ceiling {ceilingMs} ms, deep time ≤ {oldFactor}× present)");
        foreach (var (name, ms) in med)
            Assert.True(ms <= ceilingMs, $"{path} at {name}: median {ms:F2} ms over the {ceilingMs} ms ceiling");
        foreach (var (name, ms) in med.Where(kv => kv.Key != "2026"))
            Assert.True(ms <= oldFactor * Now(med), $"{path} at {name}: {ms:F2} ms is over {oldFactor}× the present ({med["2026"]:F2} ms)");
        return med;
    }

    private static string Line(Dictionary<string, double> med) => string.Join(" · ", med.Select(kv => $"{kv.Key} {kv.Value:F1} ms"));

    [Fact]
    public void Sky_frame_steady()
    {
        // What the sky view asks for on every update while the clock runs: horizon matrices, bodies, the Sun; the
        // daily paths, the track and the archaeo lines are kept (rebuilt after 20 sky minutes, 6 sky hours, a year).
        // (Setting the clock clears those, so the clock is set once and paused.)
        Budget("BuildFrame (steady)", 21, C.SteadyFrameMs, C.FrameFactor, year =>
        {
            var svc = new AstronomyService();
            svc.SetSimulatedTime(Midsummer(year));
            svc.SetRate(0);
            svc.BuildFrame("mars", 1, true);
            return _ => svc.BuildFrame("mars", 1, true);
        });
    }

    [Fact]
    public void Sky_frame_animated_by_days()
    {
        // Animating by days or jumping in time: every update also rebuilds the daily paths, the track (Mars) and, at a
        // new year, the archaeo lines.
        Budget("BuildFrame (new day)", 5, C.FrameMs, C.FrameFactor, year =>
        {
            var svc = new AstronomyService();
            var t0 = Midsummer(year);
            svc.SetRate(0);
            return i => { svc.SetSimulatedTime(t0.AddDays(i + 2)); svc.BuildFrame("mars", 1, true); };
        });
    }

    [Fact]
    public void Star_catalogue_at_an_epoch()
    {
        // The whole catalogue (41,205 stars) moved to the epoch: space motion, precession. Once per epoch change.
        Budget("BuildCatalog", 5, C.CatalogMs, C.CatalogFactor, year => i => SkyScene.BuildCatalog(Midsummer(year + i + 2)));
    }

    [Fact]
    public void Where_visible()
    {
        var sirius = VisibilityTarget.Of(SkyCatalog.Star("hip:32349")!);
        Budget("WhereVisible", 5, C.WhereVisibleMs, C.WhereVisibleFactor, year => i => WhereVisible.Compute(sirius, year + i + 2));
    }

    [Fact]
    public void Curvigram_card()
    {
        // One refresh of the card: the curve of 30 sightlines, a 300-run random test (the card's default is 1000; the
        // test's cost is linear in runs and does not depend on the date) and the epoch's lines with six bright stars.
        var inputs = Enumerable.Range(0, 30)
            .Select(k => new OrientationInput($"o{k}", 51.18, 40 + 4.5 * k, 1, 0.5, 0.3)).ToList();
        var stars = new[] { "hip:32349", "hip:30438", "hip:69673", "hip:91262", "hip:24436", "hip:27989" }
            .Select(id => SkyCatalog.Star(id)!).ToList();
        Budget("Curvigram", 3, C.CurvigramMs, C.CurvigramFactor, year => i =>
        {
            Curvigram.Curve(inputs);
            Curvigram.Test(inputs, new CurvigramOptions(300, (ulong)(i + 2)));
            Curvigram.AtEpoch(new SkyTime(AstroCalendar.UtDays(new CalendarDate(year + i + 2, 7, 1))), stars);
        });
    }

    [Fact]
    public void Rise_azimuth_through_the_year()
    {
        Budget("RiseAzimuthYear", 3, C.RiseAzimuthYearMs, C.RiseAzimuthYearFactor, year => i =>
            RiseAzimuthYear.Compute(year + i + 2, StonehengeClock, Stonehenge, null));
    }

    // A landmark due east on a level skyline: the Sun crosses it twice a year and the Moon about twice a month at any epoch.
    private static readonly Landmark East = new(90, 0.5, 0, 0.1);

    [Fact]
    public void Sun_on_a_landmark()
    {
        Budget("LandmarkDates (Sun, 1 yr)", 3, C.LandmarkSunMs, C.LandmarkSunFactor, year => i =>
            LandmarkDates.Compute(East, LandmarkBody.Sun, LimbChoice.UpperLimb, year + i + 2, year + i + 2, StonehengeClock, Stonehenge));
    }

    [Fact]
    public void Moon_on_a_landmark()
    {
        // In deep time ΔT ± σ moves the Moon by degrees (0.55° an hour), so the search band widens and more risings are
        // found and each is timed again at ΔT − σ and + σ: the cost follows the number of risings listed.
        var seen = new Dictionary<int, LandmarkResult>();
        Budget("LandmarkDates (Moon, 1 yr)", 3, C.LandmarkMoonMs, C.LandmarkMoonFactor, year => i =>
            seen[year] = LandmarkDates.Compute(East, LandmarkBody.Moon, LimbChoice.UpperLimb, year + i + 2, year + i + 2, StonehengeClock, Stonehenge));
        foreach (var (name, year) in Epochs)
            _out.WriteLine($"  {name}: {seen[year].Events.Count} risings timed, ΔT σ {seen[year].DeltaTSigmaSeconds / 3600:F2} h");
    }

    [Fact]
    public void Venus_cycle()
    {
        // Two synodic cycles (3.2 years) with the ΔT ± σ shifts; the card's 5 cycles (8 years) cost about 2.5 times this.
        var copan = new GeoLocation(14.84, -89.14, 600);
        var arcus = new PlanetPhenomenaOptions { Rule = PlanetVisibilityRule.ArcusVisionis };
        Budget("VenusCycle (2 cycles)", 3, C.VenusMs, C.VenusFactor, year => i =>
            VenusCycle.Compute(new VenusCycleRequest(copan, year + i + 2, CalendarKind.Auto, 2, arcus, null)));
    }

    [Fact]
    public void Passage_light_round_a_solstice()
    {
        // A meridian slot at the December solstice, 5 days either side (the card's default 20 costs about 3.7 times this),
        // with the ΔT ± σ runs.
        var w = new LightWindow(179.5, 180.5, 0, 16);
        Budget("PassageLight (±5 d)", 3, C.PassageMs, C.PassageFactor, year => i =>
            PassageLight.Compute(new PassageLightRequest(Stonehenge, StonehengeClock, null, w, default, year + i + 2, DaysEitherSide: 5)));
    }

    /// <summary>
    /// The limits. Measured on the development PC (16 threads, Debug build as <c>dotnet test</c> runs it) on 2026-12-21,
    /// medians, slowest epoch first, fastest last; ceilings about 4× the slowest epoch's median on a quiet PC, factors
    /// about 2× the largest deep-time-to-present ratio measured (at least 3). Details:
    /// docs/research/perf-budget-2026-12-21.md.
    /// </summary>
    private static class C
    {
        public const double SteadyFrameMs = 5, FrameFactor = 3;           // steady 0.6–0.8 ms
        public const double FrameMs = 50;                                 // new day 7.6–10.5 ms (13.7 with the CPU busy)
        public const double CatalogMs = 60, CatalogFactor = 3;            // 8.1–11.0 ms (27.7 busy)
        public const double WhereVisibleMs = 5, WhereVisibleFactor = 3;   // 0.5–0.8 ms
        public const double CurvigramMs = 500, CurvigramFactor = 3;       // 94–124 ms
        public const double RiseAzimuthYearMs = 1000, RiseAzimuthYearFactor = 3; // 193–262 ms
        public const double LandmarkSunMs = 150, LandmarkSunFactor = 5;   // 12.7–34.8 ms; 9000 BCE 2.2–2.3× the present
        // 47–61 ms today, 444–656 ms at 9000 BCE and 9000 CE (10–13×): 353 and 304 risings timed against 23 (ΔT σ 23 h
        // and 16 h), each also timed at ΔT − σ and + σ. The factor is the rising count's ratio (15×) times 2.
        public const double LandmarkMoonMs = 2500, LandmarkMoonFactor = 30;
        public const double VenusMs = 1800, VenusFactor = 3;              // 296–456 ms
        public const double PassageMs = 1000, PassageFactor = 3;          // 93–280 ms
    }
}

/// <summary>
/// The basis speed-up of 2026-12-21 (W42: sine and cosine of each argument taken once, not once per power of u) leaves
/// the long-term corrections unchanged: values printed by the build before it (86f4a14) at six instants, Sun, Moon and
/// the seven planets corrected. On the development PC they agree to the last bit; the tolerance only allows for another
/// CPU's last-digit rounding of sine and cosine.
/// </summary>
public class LongTermFitSpeedUpTests
{
    // T (TT centuries from J2000), Sun lon, lat, rad, Moon lon, lat, then lon, lat, rad of Mercury, Venus, Mars, Jupiter,
    // Saturn, Uranus, Neptune (VSOP87 order without Earth); arcminutes and ppm.
    private static readonly double[][] Before =
    {
        new double[] { -110, 11.437677935556971, 38.45381969242969, 1704.3448295700948, 841.0501350738601, 46.357741033141295, 47.34222180804609, 6.7806665927250505, 6539.443362767833, 10.197586611435067, -50.118782274417285, 2163.5644838957483, -49.31519358828833, 21.1370660275706, -6799.542377406038, 177.2517184947337, -18.656769924004724, -18534.590501015326, -458.9371193333348, 55.88216647546444, 14597.500708925902, 23.29799083112343, 1.0190089625116001, 82.51933473131317, -4.183069801598342, -1.610392026409814, -478.818568164157 },
        new double[] { -50, 2.143111565525543, 5.598033857770332, -18.040448312655737, 105.48520644108525, 3.0959475014157563, 3.1444342097972107, -0.8467488152721855, 456.08830384959646, 2.9035348182608582, -10.828951869626692, 285.7515911333357, -3.1594498336342394, 1.5121601431848646, -816.4408716112175, 15.879738301441167, -4.508034975339141, 230.07862257782574, -7.708534970909997, 6.106115817620787, 2005.4842136547227, 0.06722646638880525, 0.005182933336516704, 421.99368920113693, -2.103564732986433, 0.9295492750765397, 62.05041409696213 },
        new double[] { -14, 0.06635679527546624, 0.1670304936941582, -12.802744858694496, 5.627762339516742, 0.33019839513157345, -0.3956020185347805, -0.9878725253569587, 211.65881469352237, 0.1425624405143879, -0.3593234314643701, -27.92579650271968, 0.00774878062226013, -0.1320876315450174, -22.14274094936051, 0.5878343863341328, 0.08977562708464142, -90.45028661449415, -2.1237251734540985, 0.20052767398544985, 372.2095777783845, 0.6980216133984228, -0.03449297005327672, -16.88627498176047, -0.4622256411924599, 0.1926627312991618, -83.54683488342518 },
        new double[] { 0.26, 0.003098142091692687, 0.0050323301199229975, 0.5226681932617832, -0.01406854839831408, 0.0048674974764777775, -0.023168614836374325, 0.002741363902934057, 4.031627316095794, 0.00042685957604142287, -0.036022707075575616, 0.9324792427513079, -0.0011091727301109915, -0.005789375350167557, 0.9718900255387789, 0.014714986049510942, -0.050063088269235445, -0.7390747729320275, -0.01976777552726237, -0.003348039594349263, -1.0409733527142049, -0.024154678125871104, 0.04651348599494573, 7.938744873294581, 0.16611373216954928, 0.141576456429272, 20.546492813131877 },
        new double[] { 10, 0.0067670449443033255, 0.23331219491656835, 6.87753232297114, 2.6372111153017768, -0.32637898605086424, -0.147402159958149, 0.20229330593742548, -8.746200181695164, 0.10712310918480938, -0.35658131368881435, 11.310160724155145, 0.019681357063017924, -0.008368925751215913, -0.0280061120685674, 0.30996632340119823, -0.5434319107041377, 116.0900004331203, -0.7132553128673735, -0.3354893188777831, 39.30577607473134, 0.4923289571382733, 0.024618064160519815, -6.17709568458239, 0.01548839791340395, -0.06622364538591397, -42.587660258705796 },
        new double[] { 70, 0.7772936633237981, -1.5743399994372682, 577.7961967858229, 105.76618054673926, 5.106728373932805, -6.015507459308724, -2.65620683276099, 905.8148051871822, 6.0973659389544075, -20.515548725328646, -81.12894815872689, 8.227431385384756, -10.268062785577708, 2722.111732534648, 3.502023162570481, 6.466135397813458, 2791.099013443208, 39.160640320852394, 4.873590205928351, -7876.494107302067, 4.097346424005087, -0.22723626480504838, 367.3903916968842, 1.1689285925199149, -0.47768086358481093, 487.7437377809962 },
    };

    [Fact]
    public void Corrections_are_the_same_as_before_the_speed_up()
    {
        foreach (var row in Before)
        {
            double T = row[0];
            var now = new List<double>();
            var s = LongTermFit.Sun(T);
            var m = LongTermFit.Moon(T);
            now.AddRange(new[] { s.Lon, s.Lat, s.Rad, m.Lon, m.Lat });
            foreach (int i in new[] { 0, 1, 3, 4, 5, 6, 7 })
            {
                var p = LongTermFit.Planet(i, T);
                now.AddRange(new[] { p.Lon, p.Lat, p.Rad });
            }
            Assert.Equal(row.Length - 1, now.Count);
            for (int k = 0; k < now.Count; k++)
                Assert.True(Math.Abs(now[k] - row[k + 1]) <= 1e-12 * Math.Max(1, Math.Abs(row[k + 1])),
                    $"T {T}, value {k}: {now[k]:R} against {row[k + 1]:R} before");
        }
    }
}
