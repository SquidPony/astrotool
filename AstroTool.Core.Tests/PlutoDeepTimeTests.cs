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
    // 5e-5 AU is 0.3″ at Pluto's distance. The last row (4190 CE) was past the first series (140 years of the integrator); it is inside the series now.
    public static readonly TheoryData<double, double, double, double, double> Reference = new()
    {
        { -3650000.5, 34.77008539855226, 34.52931976152915, 0.2279048301814150, 5e-5 },      // 7995 BCE
        { -1644000.5, -23.86301941444420, 24.89292521398905, 14.88255284327501, 5e-5 },      // 2503 BCE
        { -1100000.25, -28.98294379209011, 13.97875683789109, 13.06133213435996, 5e-5 },     // 1013 BCE
        { -760000, 10.69241358665875, 44.44448844158772, 10.61004629000179, 5e-5 },          // 82 BCE
        { -731000, -27.61971244353460, -11.47942052963452, 4.738849555113361, 5e-5 },        // 3 BCE
        { 0, -9.875352229926131, -27.97886811916256, -5.753691421761426, 5e-5 },             // J2000
        { 731000, 7.437008880332280, -29.81752963659995, -11.57589099483885, 5e-5 },         // 4001 CE
        { 800000.5, -28.78595745003332, 14.67905715573711, 13.28373348045044, 0.03 },        // 4190 CE (measured 0.007)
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
}
