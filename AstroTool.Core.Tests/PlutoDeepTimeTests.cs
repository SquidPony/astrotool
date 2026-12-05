using System.Diagnostics;
using CosineKitty;
using Xunit;
using Xunit.Abstractions;

namespace AstroTool.Core.Tests;

/// <summary>
/// Pluto outside Astronomy Engine's 0000-4000 state table: cached extension segments (AstroTool patch) must match the
/// upstream crawl (reference values below were produced by the unpatched code) and be fast after the first call.
/// </summary>
public class PlutoDeepTimeTests
{
    private readonly ITestOutputHelper _out;
    public PlutoDeepTimeTests(ITestOutputHelper output) { _out = output; }

    // tt (days from J2000), heliocentric EQJ x, y, z (AU) from the upstream per-call crawl.
    public static readonly TheoryData<double, double, double, double> Reference = new()
    {
        { -3650000.5, 38.63749839581833, 29.064236289909406, -2.5972286245142056 },
        { -1644000.5, -24.10196891123196, 24.460670762581938, 14.820183413985598 },
        { -1100000.25, -29.05659170442044, 13.693756624226337, 12.994852450501378 },
        { -760000, 10.657942476919953, 44.452633782475345, 10.622785102566757 },
        { -731000, -27.60274851299079, -11.516620904001666, 4.722150418110486 },
        { 731000, 7.391137278037794, -29.834582773464696, -11.568674436503645 },
        { 800000.5, -27.16790512684171, 19.72249695270349, 14.346324412379806 },    };

    [Theory]
    [MemberData(nameof(Reference))]
    public void ExtensionMatchesUpstreamCrawl(double tt, double x, double y, double z)
    {
        var v = Astronomy.HelioVector(Body.Pluto, AstroTime.FromTerrestrialTime(tt));
        double d = Math.Sqrt((v.x - x) * (v.x - x) + (v.y - y) * (v.y - y) + (v.z - z) * (v.z - z));
        _out.WriteLine($"tt {tt}: |diff| {d:E2} AU");
        Assert.True(d < 1e-5, $"Pluto at tt {tt} differs from the upstream crawl by {d:E2} AU");
    }

    [Fact]
    public void RepeatedAncientCallsAreFast()
    {
        double tt = -1_644_000.5;  // about 2500 BCE
        Astronomy.HelioVector(Body.Pluto, AstroTime.FromTerrestrialTime(tt));  // builds the segments once
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 50; i++) Astronomy.HelioVector(Body.Pluto, AstroTime.FromTerrestrialTime(tt + i * 0.7));
        _out.WriteLine($"50 calls: {sw.ElapsedMilliseconds} ms");
        Assert.True(sw.ElapsedMilliseconds < 2000, $"50 cached calls took {sw.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void ReadyCheckReportsTheCrawlWithoutDoingIt()
    {
        // Further back than any other test asks for, so nothing has crawled this far yet.
        double tt = -3_700_000.5;
        Assert.True(Astronomy.PlutoReadyAt(0));                 // inside the state table
        Assert.False(Astronomy.PlutoReadyAt(tt));
        Astronomy.WarmPluto(tt);
        Assert.True(Astronomy.PlutoReadyAt(tt));
        Assert.True(Astronomy.PlutoReadyAt(tt + 10_000));       // nearer the table: covered by the same crawl
    }

    [Fact]
    public void ContinuousAcrossSegmentEdges()
    {
        // Segment edges sit every 29200 days from tt -730000; check position steps stay smooth across a few of them.
        foreach (double edge in new[] { -730000.0, -759200.0, -788400.0, 730000.0, 759200.0 })
        {
            var a = Astronomy.HelioVector(Body.Pluto, AstroTime.FromTerrestrialTime(edge - 0.5));
            var b = Astronomy.HelioVector(Body.Pluto, AstroTime.FromTerrestrialTime(edge + 0.5));
            double step = Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y) + (a.z - b.z) * (a.z - b.z));
            Assert.InRange(step, 1e-4, 5e-3);  // Pluto moves ~0.002-0.004 AU/day relative to the Sun
        }
    }
}
