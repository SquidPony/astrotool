using System.Diagnostics;
using CosineKitty;
using Xunit;
using Xunit.Abstractions;

namespace AstroTool.Core.Tests;

/// <summary>
/// Pluto outside Astronomy Engine's 0000-4000 state table: cached extension segments (AstroTool patch) must match the
/// upstream crawl (reference values below were produced by the unpatched per-call routine, CalcPlutoOneWay) and be
/// fast after the first call. The crawl is pulled by the Sun and the four giant planets, so the values depend on the
/// long-term planet corrections: regenerated 2026-12-09 for the segmented refit (the earlier values at 7993 BCE and
/// 4190 CE had been computed with Jupiter and Saturn tens of degrees out of place, beyond the old fitted span).
/// </summary>
public class PlutoDeepTimeTests
{
    private readonly ITestOutputHelper _out;
    public PlutoDeepTimeTests(ITestOutputHelper output) { _out = output; }

    // tt (days from J2000), heliocentric EQJ x, y, z (AU) from the upstream per-call crawl.
    public static readonly TheoryData<double, double, double, double> Reference = new()
    {
        { -3650000.5, 35.009587551873665, 34.2771591932814, 0.07828023518972625 },
        { -1644000.5, -24.100630573066653, 24.462721726957906, 14.820428002803464 },
        { -1100000.25, -29.056282057199947, 13.694774412908785, 12.9950798949049 },
        { -760000, 10.658023401423392, 44.45257416148895, 10.622747329962236 },
        { -731000, -27.602746671515224, -11.51662027288407, 4.722150995759645 },
        { 731000, 7.394975802533988, -29.82329861340489, -11.56495286889478 },
        { 800000.5, -28.76894738304881, 14.741963465542325, 13.298224708130482 },
    };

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
