using AstroTool.Core.Sky;
using Xunit;

namespace AstroTool.Core.Tests;

/// <summary>
/// Skyline traced by sweeping the phone (W35): binning by azimuth, the latest pass winning, undo, gaps never
/// interpolated across, the wrap at north, the per-point ± and the merge into a mixed-source profile. Constructed cases.
/// </summary>
public class SkylineTraceTests
{
    // Sweep from a to b (clockwise when a < b, else anticlockwise) with readings every 0.1°, altitude f(az).
    private static void Sweep(SkylineTrace t, double a, double b, Func<double, double> f, double sigma = 1.0)
    {
        int n = (int)Math.Round(Math.Abs(b - a) / 0.1);
        for (int i = 0; i <= n; i++)
        {
            double az = a + (b - a) * i / n;
            t.Add(az, f(az), sigma);
        }
    }

    [Fact]
    public void ReadingsAreBinnedEveryHalfDegreeAndAveragedWithinAPass()
    {
        var t = new SkylineTrace();
        Assert.True(t.Add(10.1, 2.0, 1));
        Assert.False(t.Add(10.3, 3.0, 1.5)); // same bin, same pass: averaged
        Assert.True(t.Add(10.6, 2.5, 1));
        var p = t.Points();
        Assert.Equal(2, p.Count);
        Assert.Equal(10.2, p[0].Az, 9);
        Assert.Equal(2.5, p[0].Alt, 9);
        Assert.Equal(1.5, p[0].AzSigmaDeg, 9); // the largest heading ± of its readings
        Assert.Equal(2, p[0].Readings);
    }

    [Fact]
    public void ALaterPassOverTheSameAzimuthsReplacesTheEarlierOne()
    {
        var t = new SkylineTrace();
        Sweep(t, 100, 110, _ => 1.0);
        Sweep(t, 108, 104, _ => 2.0); // back over part of it
        foreach (var q in t.Points())
            Assert.Equal(q.Az >= 104 && q.Az < 108.5 ? 2.0 : 1.0, q.Alt, 9);
    }

    [Fact]
    public void BreakStartsANewPassInTheSameBin()
    {
        var t = new SkylineTrace();
        t.Add(50.1, 1, 1);
        t.Break();
        Assert.True(t.Add(50.2, 3, 1));
        Assert.Equal(3, t.Points()[0].Alt, 9);
    }

    [Fact]
    public void UndoTakesBackTheLastDegreesAndRestoresWhatTheyReplaced()
    {
        var t = new SkylineTrace();
        Sweep(t, 100, 110, _ => 1.0);
        Sweep(t, 110, 115, _ => 1.0);
        int before = t.Count;
        double undone = t.Undo(2);
        Assert.Equal(2, undone, 9);
        Assert.Equal(before - 4, t.Count);
        Assert.True(t.Points().Max(p => p.Az) < 113.5);

        var r = new SkylineTrace();
        Sweep(r, 100, 105, _ => 1.0);
        r.Break();
        Sweep(r, 105, 102, _ => 4.0); // redo the end: seven new passes, 105° down to 102°
        Assert.Equal(3.5, r.Undo(3.5), 9);
        Assert.All(r.Points(), q => Assert.Equal(1.0, q.Alt, 9)); // the first pass is back
    }

    [Fact]
    public void GapsWiderThanTheLimitSplitTheTraceAndAreNotInterpolated()
    {
        var t = new SkylineTrace();
        Sweep(t, 80, 90, _ => 2.0);
        Sweep(t, 95, 100, _ => 3.0); // a 5° gap
        Sweep(t, 101.5, 104, _ => 3.0); // a 1.5° gap: joined
        var runs = t.Runs();
        Assert.Equal(2, runs.Count);
        Assert.InRange(runs[0].FromAz, 80, 80.5);
        Assert.InRange(runs[0].ToAz, 89.5, 90.5);
        Assert.InRange(runs[1].FromAz, 95, 95.5);
        Assert.InRange(runs[1].ToAz, 103.5, 104.5);

        // Saved over a level horizon, the gap shows the horizon below, not a line from 2° to 3°.
        var m = SkylineTrace.Merge(null, SkylineTrace.Layers(runs, "measured by phone sweep (test)"));
        Assert.True(m.LevelBaseAdded);
        Assert.Equal(0, m.Profile.AltitudeAt(92.5), 9);
        Assert.Equal(2, m.Profile.AltitudeAt(85), 9);
        Assert.Equal(3, m.Profile.AltitudeAt(97), 9);
        Assert.Equal(3, m.Profile.AltitudeAt(102), 9); // the narrow gap is interpolated
        Assert.Equal(0, m.Profile.AltitudeAt(200), 9);
    }

    [Fact]
    public void AStretchAcrossNorthIsOneRun()
    {
        var t = new SkylineTrace();
        Sweep(t, 350, 370, az => 1 + 0.1 * (az - 350));
        var runs = t.Runs();
        var r = Assert.Single(runs);
        Assert.False(r.AllRound);
        Assert.InRange(r.FromAz, 350, 350.5);
        Assert.InRange(r.ToAz, 9.5, 10.1);
        Assert.InRange(r.Length, 19.4, 20.1);
        var m = SkylineTrace.Merge(null, SkylineTrace.Layers(runs, "measured by phone sweep (test)"));
        Assert.Equal(2.0, m.Profile.AltitudeAt(0), 1);
        Assert.Equal(0, m.Profile.AltitudeAt(180), 9);
    }

    [Fact]
    public void AFullCircleIsOneAllRoundRunWithNoLevelBase()
    {
        var t = new SkylineTrace();
        Sweep(t, 0, 360, az => 2 + Math.Sin(az * Math.PI / 180));
        var r = Assert.Single(t.Runs());
        Assert.True(r.AllRound);
        var m = SkylineTrace.Merge(null, SkylineTrace.Layers(t.Runs(), "measured by phone sweep (test)"));
        Assert.False(m.LevelBaseAdded);
        Assert.Single(m.Profile.Layers);
        Assert.Equal(3, m.Profile.AltitudeAt(90), 1);
    }

    [Fact]
    public void PointErrorCombinesTiltWithSlopeTimesHeadingError()
    {
        var t = new SkylineTrace();
        Sweep(t, 100, 110, _ => 1.0, sigma: 2);
        Assert.All(SkylineTrace.WithErrors(t.Runs()[0]), p => Assert.Equal(0.5, p.Err!.Value, 3)); // level skyline: tilt only

        var s = new SkylineTrace();
        Sweep(s, 100, 110, az => 0.5 * (az - 100), sigma: 2); // 0.5° of altitude per degree of azimuth
        var mid = SkylineTrace.WithErrors(s.Runs()[0])[10];
        Assert.Equal(Math.Sqrt(0.25 + 1.0), mid.Err!.Value, 2); // √(0.5² + (0.5 × 2)²)

        var cliff = new SkylineTrace();
        Sweep(cliff, 100, 110, az => az < 105 ? 0 : 40, sigma: 3);
        Assert.All(SkylineTrace.WithErrors(cliff.Runs()[0]), p => Assert.True(p.Err <= SkylineTrace.MaxPointErrDeg));
    }

    [Fact]
    public void MergeReplacesInsideTheTracedArcAndKeepsTheRestOfTheProfile()
    {
        var terrain = HorizonProfile.FromLayers(new[]
        {
            HorizonLayer.Create(HorizonSourceKind.Terrain, "terrain model: test", new[] { new HorizonPoint(0, 1), new HorizonPoint(120, 1), new HorizonPoint(240, 1) }, 0.3),
            HorizonLayer.Create(HorizonSourceKind.Measured, "measured with theodolite", new[] { new HorizonPoint(200, 4), new HorizonPoint(210, 4) }, 0.05, 200, 210),
        });
        var t = new SkylineTrace();
        Sweep(t, 80, 100, _ => 2.5);
        var label = SkylineTrace.Label(1.2, 0.5, null, new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc));
        Assert.StartsWith("measured by phone sweep", label);
        var m = SkylineTrace.Merge(terrain, SkylineTrace.Layers(t.Runs(), label));
        Assert.Equal(3, m.Profile.Layers.Count);
        Assert.Equal(HorizonSourceKind.Measured, m.Profile.Layers[2].Kind);
        Assert.Equal(2.5, m.Profile.AltitudeAt(90), 9);
        Assert.Equal(1, m.Profile.AltitudeAt(150), 9);
        Assert.Equal(4, m.Profile.AltitudeAt(205), 9); // the theodolite span is kept
        Assert.Equal(new[] { "terrain model: test" }, m.Replaced);
        Assert.Equal(1.5, m.MaxChangeDeg!.Value, 9);
        Assert.Equal(0.5, m.Profile.UncertaintyAt(90)!.Value, 3);
        Assert.Contains(label, m.Profile.At(90).Source);

        // Stored and read back with its sources and ±.
        var back = HorizonProfile.Parse(m.Profile.ToStorageText());
        Assert.Equal(3, back.Layers.Count);
        Assert.Equal(label, back.Layers[2].Label);
        Assert.Equal(2.5, back.AltitudeAt(90), 6);
    }

    [Fact]
    public void ANewSweepOverAnEarlierOneDropsTheEarlierButKeepsOtherSources()
    {
        var base0 = HorizonProfile.FromLayers(new[]
        {
            HorizonLayer.Create(HorizonSourceKind.Terrain, "terrain model: test", new[] { new HorizonPoint(0, 1), new HorizonPoint(180, 1) }),
            HorizonLayer.Create(HorizonSourceKind.Measured, "measured with theodolite", new[] { new HorizonPoint(85, 4), new HorizonPoint(95, 4) }, 0.05, 85, 95),
        });
        var first = new SkylineTrace();
        Sweep(first, 84, 96, _ => 2);
        var once = SkylineTrace.Merge(base0, SkylineTrace.Layers(first.Runs(), SkylineTrace.LabelPrefix + " (first)")).Profile;
        var second = new SkylineTrace();
        Sweep(second, 80, 100, _ => 3);
        var m = SkylineTrace.Merge(once, SkylineTrace.Layers(second.Runs(), SkylineTrace.LabelPrefix + " (second)"));
        Assert.Equal(1, m.PrunedSweeps);
        Assert.Equal(3, m.Profile.Layers.Count); // terrain, theodolite (covered but kept), second sweep
        Assert.Contains(m.Profile.Layers, l => l.Label == "measured with theodolite");
        Assert.Equal(3, m.Profile.AltitudeAt(90), 9);
    }

    [Fact]
    public void ImplausibleReadingsAreRefused()
    {
        var t = new SkylineTrace();
        Assert.False(t.Add(double.NaN, 1, 1));
        Assert.False(t.Add(10, 85, 1));
        Assert.Equal(0, t.Count);
        Assert.Empty(t.Runs());
        Assert.Throws<ArgumentException>(() => SkylineTrace.Merge(null, Array.Empty<HorizonLayer>()));
    }
}
