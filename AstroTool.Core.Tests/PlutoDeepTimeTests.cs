using System.Diagnostics;
using CosineKitty;
using Xunit;
using Xunit.Abstractions;

namespace AstroTool.Core.Tests;

/// <summary>
/// Pluto from the DE441 series (AstroTool patch, 9999 BCE – 9999 CE since 2026-12-10, 9551 BCE – 4050 CE before: Vendor/AstronomyEngine/PlutoFit.cs) and from the
/// engine's integrator beyond it, which starts at the series' end states and remembers its steps.
/// Reference values changed on purpose 2026-12-10: they were the stock engine's own crawl from its 0000–4000 state
/// table (up to 1.5° from DE441 in deep time); they are now JPL Horizons DE441 heliocentric positions of the Pluto
/// system barycentre (geometric, ICRF) at the same instants.
/// </summary>
public class PlutoDeepTimeTests
{
    private readonly ITestOutputHelper _out;
    public PlutoDeepTimeTests(ITestOutputHelper output) { _out = output; }

    // tt (days from J2000), heliocentric EQJ x, y, z (AU) from JPL Horizons (DE441), tolerance (AU).
    // 5e-5 AU is 0.3″ at Pluto's distance. The last row (4190 CE) was past the first series (140 years of the integrator,
    // tolerance 0.03 AU); it is inside the series since the 2026-12-10 refit and has the series' tolerance.
    public static readonly TheoryData<double, double, double, double, double> Reference = new()
    {
        { -3650000.5, 34.77008539855226, 34.52931976152915, 0.2279048301814150, 5e-5 },      // 7995 BCE
        { -1644000.5, -23.86301941444420, 24.89292521398905, 14.88255284327501, 5e-5 },      // 2503 BCE
        { -1100000.25, -28.98294379209011, 13.97875683789109, 13.06133213435996, 5e-5 },     // 1013 BCE
        { -760000, 10.69241358665875, 44.44448844158772, 10.61004629000179, 5e-5 },          // 82 BCE
        { -731000, -27.61971244353460, -11.47942052963452, 4.738849555113361, 5e-5 },        // 3 BCE
        { 0, -9.875352229926131, -27.97886811916256, -5.753691421761426, 5e-5 },             // J2000
        { 731000, 7.437008880332280, -29.81752963659995, -11.57589099483885, 5e-5 },         // 4001 CE
        { 800000.5, -28.78595745003332, 14.67905715573711, 13.28373348045044, 5e-5 },        // 4190 CE
    };

    [Theory]
    [MemberData(nameof(Reference))]
    public void MatchesDe441(double tt, double x, double y, double z, double tolerance)
    {
        var v = Astronomy.HelioVector(Body.Pluto, AstroTime.FromTerrestrialTime(tt));
        double d = Math.Sqrt((v.x - x) * (v.x - x) + (v.y - y) * (v.y - y) + (v.z - z) * (v.z - z));
        _out.WriteLine($"tt {tt}: |diff| {d:E2} AU");
        Assert.True(d < tolerance, $"Pluto at tt {tt} differs from DE441 by {d:E2} AU");
    }

    [Fact]
    public void RepeatedAncientCallsAreFast()
    {
        double tt = -1_644_000.5;  // about 2500 BCE
        Astronomy.HelioVector(Body.Pluto, AstroTime.FromTerrestrialTime(tt));
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 50; i++) Astronomy.HelioVector(Body.Pluto, AstroTime.FromTerrestrialTime(tt + i * 0.7));
        _out.WriteLine($"50 calls: {sw.ElapsedMilliseconds} ms");
        Assert.True(sw.ElapsedMilliseconds < 2000, $"50 calls took {sw.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void ReadyCheckReportsTheCrawlWithoutDoingIt()
    {
        // Before the series (it starts at tt -4,382,159.9 = April 9999 BCE) and further back than any other test asks for,
        // so nothing has crawled this far yet.
        double tt = -4_500_000.5;
        Assert.True(Astronomy.PlutoReadyAt(0));                 // inside the series
        Assert.True(Astronomy.PlutoReadyAt(-3_700_000.5));      // 8130 BCE: inside the series, no crawl
        Assert.False(Astronomy.PlutoReadyAt(tt));
        Astronomy.WarmPluto(tt);
        Assert.True(Astronomy.PlutoReadyAt(tt));
        Assert.True(Astronomy.PlutoReadyAt(tt + 10_000));       // nearer the series: covered by the same crawl

        // Now that this crawl exists, the hand-over at the series' start can be checked too (see
        // State_predicts_the_next_day_across_the_series_end_and_its_inner_edges): one day predicted from the state
        // inside the series lands within 1e-6 AU of the integrator's first day.
        const double start = -4_382_159.925;
        var inside = Astronomy.HelioState(Body.Pluto, AstroTime.FromTerrestrialTime(start + 0.5));
        var outside = Astronomy.HelioVector(Body.Pluto, AstroTime.FromTerrestrialTime(start - 0.5));
        double r = Math.Sqrt(inside.x * inside.x + inside.y * inside.y + inside.z * inside.z);
        double k2 = -0.5 * 2.959122082855911e-4 / (r * r * r);
        double dx = inside.x - inside.vx + k2 * inside.x - outside.x, dy = inside.y - inside.vy + k2 * inside.y - outside.y,
            dz = inside.z - inside.vz + k2 * inside.z - outside.z;
        double miss = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        _out.WriteLine($"series start: miss {miss:E2} AU");
        Assert.True(miss < 1e-6, $"{miss:E2} AU");
    }

    [Fact]
    public void ContinuousAcrossSegmentEdges()
    {
        // The series has 200 pieces of 36,520.434375 days from tt -4,382,159.925 to +2,921,926.95 (edges changed on
        // purpose 2026-12-10: the first series ran from -4,218,637.5 to +748,762.5 in pieces of 36,525 days); the
        // integrator takes over at both ends. Position steps stay smooth across the ends and across an inner edge.
        foreach (double edge in new[] { -4382159.925, -4382159.925 + 40 * 36520.434375, -730000.0, 18262.5, 2921926.95 })
        {
            var a = Astronomy.HelioVector(Body.Pluto, AstroTime.FromTerrestrialTime(edge - 0.5));
            var b = Astronomy.HelioVector(Body.Pluto, AstroTime.FromTerrestrialTime(edge + 0.5));
            double step = Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y) + (a.z - b.z) * (a.z - b.z));
            Assert.InRange(step, 1e-4, 5e-3);  // Pluto moves ~0.002-0.004 AU/day relative to the Sun
        }
    }

    private const double SeriesStart = -4_382_159.925, SeriesEnd = 2_921_926.95, Piece = 36_520.434375;

    private static double Dist(AstroVector a, AstroVector b) =>
        Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y) + (a.z - b.z) * (a.z - b.z));

    private static AstroVector Pos(StateVector s) => new(s.x, s.y, s.z, s.t);

    [Fact]
    public void State_predicts_the_next_day_across_the_series_end_and_its_inner_edges()
    {
        // End: the series hands over to the integrator, which starts from the series' own end state (measured 1e-7 AU).
        // Inner edges: independent fits meeting to 1e-5 AU (measured 3e-6 to 1e-5). The far side of the series' start
        // would set off the crawl that ReadyCheckReportsTheCrawlWithoutDoingIt must find undone, so that test checks the
        // start once it has done the crawl itself.
        var edges = new List<(double Tt, double Limit)> { (SeriesEnd, 1e-6) };
        for (int k = 1; k < 200; k += 13) edges.Add((SeriesStart + k * Piece, 5e-5));
        foreach (var (edge, limit) in edges)
        {
            var before = Astronomy.HelioState(Body.Pluto, AstroTime.FromTerrestrialTime(edge - 0.5));
            var after = Astronomy.HelioState(Body.Pluto, AstroTime.FromTerrestrialTime(edge + 0.5));
            // One day on from the state before, with the Sun's pull (about 2e-7 AU/day² at Pluto).
            double r = Math.Sqrt(before.x * before.x + before.y * before.y + before.z * before.z);
            double k2 = -0.5 * 2.959122082855911e-4 / (r * r * r);
            var predicted = new AstroVector(before.x + before.vx + k2 * before.x, before.y + before.vy + k2 * before.y,
                before.z + before.vz + k2 * before.z, after.t);
            double miss = Dist(predicted, Pos(after));
            _out.WriteLine($"edge tt {edge}: miss {miss:E2} AU");
            Assert.True(miss < limit, $"edge tt {edge}: {miss:E2} AU");
        }
    }

    [Theory]
    [InlineData(-1_644_000.5)]     // 2503 BCE, inside the series
    [InlineData(18_262.5)]         // 2050, inside
    [InlineData(3_050_000.25)]     // 10,350 CE: the integrator beyond the series' end
    public void HelioState_matches_HelioVector_and_its_velocity_is_the_rate_of_its_position(double tt)
    {
        var t = AstroTime.FromTerrestrialTime(tt);
        var s = Astronomy.HelioState(Body.Pluto, t);
        var v = Astronomy.HelioVector(Body.Pluto, t);
        Assert.True(Dist(Pos(s), v) < 1e-12, $"HelioState and HelioVector differ by {Dist(Pos(s), v):E2} AU");
        var a = Astronomy.HelioVector(Body.Pluto, AstroTime.FromTerrestrialTime(tt - 1));
        var b = Astronomy.HelioVector(Body.Pluto, AstroTime.FromTerrestrialTime(tt + 1));
        double dv = Math.Sqrt(Math.Pow(s.vx - (b.x - a.x) / 2, 2) + Math.Pow(s.vy - (b.y - a.y) / 2, 2) + Math.Pow(s.vz - (b.z - a.z) / 2, 2));
        _out.WriteLine($"tt {tt}: velocity minus central difference {dv:E2} AU/day");
        // Measured 3e-10 (2050), 1.1e-8 (2503 BCE), 2.3e-9 (integrator). Not 1e-9 as first written: the Sun's
        // barycentric velocity comes from VSOP87's derivatives, which leave out the rate of the long-term correction
        // of the giant planets (DECISIONS.md 2026-12-11, "Tier 1 tests"). 1e-8 AU/day is 3e-6 of Pluto's speed.
        Assert.True(dv < 3e-8, $"{dv:E2} AU/day");
    }

    [Theory]
    [InlineData(-3_650_000.5)]
    [InlineData(0)]
    [InlineData(731_000)]
    public void Barycentric_Pluto_minus_barycentric_Sun_is_heliocentric_Pluto(double tt)
    {
        var t = AstroTime.FromTerrestrialTime(tt);
        var p = Astronomy.BaryState(Body.Pluto, t);
        var sun = Astronomy.BaryState(Body.Sun, t);
        var h = Astronomy.HelioState(Body.Pluto, t);
        foreach (var (x, y) in new[] { (p.x - sun.x, h.x), (p.y - sun.y, h.y), (p.z - sun.z, h.z), (p.vx - sun.vx, h.vx), (p.vy - sun.vy, h.vy), (p.vz - sun.vz, h.vz) })
            Assert.InRange(x - y, -1e-12, 1e-12);
    }

    [Fact]
    public void Raw_engine_still_gives_the_stock_Pluto()
    {
        static AstroVector Raw(double tt)
        {
            Astronomy.RawEngineOnThisThread = true;
            try { return Astronomy.HelioVector(Body.Pluto, AstroTime.FromTerrestrialTime(tt)); }
            finally { Astronomy.RawEngineOnThisThread = false; }
        }
        static double Deg(AstroVector a, AstroVector b) =>
            Math.Acos(Math.Min(1, (a.x * b.x + a.y * b.y + a.z * b.z) / (a.Length() * b.Length()))) * 180 / Math.PI;

        // At J2000 the stock state table is close to DE441 (the row above); the series is closer still.
        var raw = Raw(0);
        var de441 = new AstroVector(-9.875352229926131, -27.97886811916256, -5.753691421761426, raw.t);
        double rawOff = Dist(raw, de441), seriesOff = Dist(Astronomy.HelioVector(Body.Pluto, raw.t), de441);
        _out.WriteLine($"J2000: stock {rawOff:E2} AU, series {seriesOff:E2} AU from DE441");
        Assert.True(rawOff > 0 && rawOff < 2e-3);
        Assert.True(seriesOff < rawOff);

        // 1000 BCE: the stock engine crawls back from year 0 (DECISIONS: 16'/43' RMS/worst for 1001-1 BCE).
        double tt = -1_096_000.5;
        double apart = Deg(Raw(tt), Astronomy.HelioVector(Body.Pluto, AstroTime.FromTerrestrialTime(tt)));
        _out.WriteLine($"1000 BCE: stock minus series {apart * 60:F1}'");
        Assert.InRange(apart, 0.4, 1.0);
    }

    /// <summary>
    /// The raw engine's Pluto is the stock engine's bit for bit: the values below were printed ("R" format) by the build
    /// before the Pluto series (commit 59ed037's parent) with RawEngineOnThisThread set, and the current build gave
    /// the same doubles at all five instants on 2026-12-17 (DECISIONS 2026-12-17 "Tier 1 tests, remaining lines").
    /// J2000 is a node of the stock state table; 1000 CE and 1000 BCE are reached by its integrator.
    /// </summary>
    [Theory]
    [InlineData(0.0, -9.875369580774, -27.978926224737, -5.753711824704)]                                          // J2000
    [InlineData(-365237.0, -19.088391798218023, -22.66065072221088, -1.3134633813055248)]                           // 1000 CE Jan 1
    [InlineData(-365054.5, -18.62809283081263, -23.033455958746526, -1.5678931284304563)]                          // 1000 CE Jul 2
    [InlineData(-1096000.5, -30.623532439415836, 1.4955115984770024, 9.675641419834966)]                           // 1001 BCE
    [InlineData(10000.25, 20.579589757529448, -25.590211903720693, -14.186049144749349)]                           // 2027
    public void Raw_engine_Pluto_is_the_previous_builds_stock_Pluto_bit_for_bit(double tt, double x, double y, double z)
    {
        Astronomy.RawEngineOnThisThread = true;
        try
        {
            var v = Astronomy.HelioVector(Body.Pluto, AstroTime.FromTerrestrialTime(tt));
            Assert.Equal((x, y, z), (v.x, v.y, v.z));
        }
        finally { Astronomy.RawEngineOnThisThread = false; }
    }

    [Fact]
    public void Two_threads_in_the_crawl_beyond_the_series_get_the_single_threaded_answer()
    {
        // Beyond the series' end (the far side of its start belongs to ReadyCheckReportsTheCrawlWithoutDoingIt).
        double[] tts = { 3_400_000.5, 3_399_000.25 };
        var got = new AstroVector[2];
        using var go = new ManualResetEventSlim();
        var threads = Enumerable.Range(0, 2).Select(i => new Thread(() =>
        {
            go.Wait();
            got[i] = Astronomy.HelioVector(Body.Pluto, AstroTime.FromTerrestrialTime(tts[i]));
        })).ToList();
        threads.ForEach(t => t.Start());
        go.Set();
        threads.ForEach(t => t.Join());
        for (int i = 0; i < 2; i++)
        {
            var again = Astronomy.HelioVector(Body.Pluto, AstroTime.FromTerrestrialTime(tts[i]));
            Assert.Equal((again.x, again.y, again.z), (got[i].x, got[i].y, got[i].z));
            Assert.InRange(again.Length(), 29.5, 49.6);
        }
    }

    /// <summary>
    /// DECISIONS 2026-12-10: 9-10 µs per HelioVector(Pluto) in Release on this PC (14-15 before the series). The plain
    /// (Debug) test run is about four times slower (40 µs measured 2026-12-11), so by default (best of five batches, 1000 µs) this only guards against
    /// a return of the crawl (milliseconds); the 15 µs limit applies with ASTROTOOL_BENCH=1, meant for
    /// <c>ASTROTOOL_BENCH=1 dotnet test -c Release --filter Deep_time_calls_are_fast</c>.
    /// </summary>
    [Fact]
    public void Deep_time_calls_are_fast()
    {
        var rng = new Random(1);
        var times = Enumerable.Range(0, 20_000)
            .Select(_ => AstroTime.FromTerrestrialTime(SeriesStart + 100 + rng.NextDouble() * (SeriesEnd - SeriesStart - 200))).ToArray();
        // Warm up: a first pass lets the JIT's tiered compilation reach optimised code (a cold pass measured 4x slower).
        foreach (var t in times) Astronomy.HelioVector(Body.Pluto, t);
        Thread.Sleep(300);
        foreach (var t in times) Astronomy.HelioVector(Body.Pluto, t);
        // Best of five batches: the suite runs in parallel and the PC may be busy with other work, so a single pass can read
        // several times slow (214 µs seen 2026-12-11 with the CPU at 100 % from other processes). The default guard only has
        // to catch the old crawl (milliseconds per call); the strict limit is for an idle PC with ASTROTOOL_BENCH=1.
        double us = double.MaxValue;
        for (int batch = 0; batch < 5; batch++)
        {
            var sw = Stopwatch.StartNew();
            foreach (var t in times) Astronomy.HelioVector(Body.Pluto, t);
            us = Math.Min(us, sw.Elapsed.TotalMilliseconds * 1000 / times.Length);
        }
        _out.WriteLine($"{us:F1} µs per call (best of 5)");
        double limit = Environment.GetEnvironmentVariable("ASTROTOOL_BENCH") == "1" ? 15 : 1000;
        Assert.True(us < limit, $"{us:F1} µs per call (limit {limit})");
    }
}
