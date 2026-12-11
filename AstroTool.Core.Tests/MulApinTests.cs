using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Tests;

/// <summary>
/// MUL.APIN's dated heliacal risings and ziqpu pairs against the sky (<see cref="MulApin"/>). Numbers: DECISIONS.md,
/// "MUL.APIN: star layer, risings and ziqpu against the sky (Opus round 12)" (console harness values).
/// </summary>
public class MulApinTests
{
    private readonly ITestOutputHelper _out;
    public MulApinTests(ITestOutputHelper o) => _out = o;

    [Fact]
    public void Ideal_days_and_wrap()
    {
        Assert.Equal(-14, new MulApinRising(0, 1, 1, MulApin.Risings[0].Group).IdealDaysFromEquinox);
        Assert.Equal(160, new MulApinRising(0, 6, 25, MulApin.Risings[0].Group).IdealDaysFromEquinox);
        Assert.Equal(-30, new MulApinRising(0, 12, 15, MulApin.Risings[0].Group).IdealDaysFromEquinox);
        Assert.Equal(0, new MulApinRising(0, 1, 15, MulApin.Risings[0].Group).IdealDaysFromEquinox);
        double half = MulApin.TropicalYear / 2;
        foreach (double d in new[] { -1000.0, -400, -183, -182, 0, 182, 183, 365.2422, 800 })
        {
            double w = MulApin.Wrap(d);
            Assert.InRange(w, -half - 1e-9, half + 1e-9);
            Assert.Equal(0, Math.IEEERemainder(w - d, MulApin.TropicalYear), 1e-9);
        }
        Assert.Equal(-182.2422, MulApin.Wrap(183), 1e-9);
    }

    [Fact]
    public void Heliacal_table_at_1000_BCE()
    {
        // Console values at 1000 BCE, 32.54°, AV offset 0, uncertain identifications left out: RMS 21.8 d with the
        // equinox at I 15 (mean +20.8), 6.6 d with the anchor free, n 31; every group rises and sets there.
        var res = MulApin.ComputeAll(-999, 32.54, 0);
        Assert.Equal(34, res.Count);
        Assert.All(res, r => Assert.NotNull(r.ComputedDays));
        var fit = MulApin.Fit(res, -999, 32.54, false);
        _out.WriteLine($"RMS {fit.Rms:F2} mean {fit.Mean:F2} free {fit.RmsFreeOffset:F2} n {fit.Count}");
        Assert.Equal(31, fit.Count);
        Assert.Equal(21.8, fit.Rms, 0.1);
        Assert.Equal(20.8, fit.Mean, 0.1);
        Assert.Equal(6.6, fit.RmsFreeOffset, 0.1);
        Assert.Equal(34, MulApin.Fit(res, -999, 32.54, true).Count);
    }

    [Fact]
    public void Scan_best_fits_progress_and_cancel()
    {
        // The card's scan: 2500 BCE – 1 CE every 25 years, 28°–40° every 0.25°. Anchor free: 625 BCE, 31.5°, RMS 6.5 d;
        // equinox fixed at I 15: best at the scan's edge, 2500 BCE.
        var reports = new List<double>();
        var fits = MulApin.Scan(-2499, 1, 25, 28, 40, 0.25, 0, false, default, new SyncProgress(reports.Add));
        var free = fits.OrderBy(f => f.RmsFreeOffset).First();
        var fixedFit = fits.OrderBy(f => f.Rms).First();
        _out.WriteLine($"{fits.Count} cells; free {free.Year} {free.LatitudeDeg} RMS {free.RmsFreeOffset:F2}; fixed {fixedFit.Year} {fixedFit.LatitudeDeg} RMS {fixedFit.Rms:F2}");
        Assert.Equal(-624, free.Year);
        Assert.Equal(31.5, free.LatitudeDeg, 1e-6);
        Assert.Equal(6.5, free.RmsFreeOffset, 0.1);
        Assert.Equal(-2499, fixedFit.Year);
        Assert.Equal(1, reports[^1], 1e-9);
        Assert.True(reports.Zip(reports.Skip(1)).All(p => p.Second > p.First));

        using var cts = new CancellationTokenSource();
        Assert.ThrowsAny<OperationCanceledException>(() =>
            MulApin.Scan(-2499, 1, 25, 28, 40, 0.25, 0, false, cts.Token, new SyncProgress(p => { if (p > 0.3) cts.Cancel(); })));
    }

    private sealed class SyncProgress(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }

    [Fact]
    public void Ziqpu_hour_angles_at_1000_BCE()
    {
        // At 1000 BCE, 33°: the Leopard rows (Deneb standing in) −14.9, −6.7, +9.4, +33.3°; 10 of 13 within ±15°;
        // furthest the Leopard's heel (+33°) and the Standing Gods (−25°).
        var checks = MulApin.Ziqpu.Select(z => (z, c: MulApin.ZiqpuCheck(z, -999, 33))).ToList();
        foreach (var (z, c) in checks) _out.WriteLine($"{z.Month,2} {z.Day,2} {z.Culminating.Name,-22} {z.Rising.Name,-18} HA {c?.HourAngleDeg,6:F1} zd {c?.ZenithDistanceDeg,6:F1}");
        Assert.Equal(13, checks.Count);
        Assert.All(checks, x => Assert.NotNull(x.c));
        double[] leopard = { -14.9, -6.7, 9.4, 33.3 };
        for (int i = 0; i < 4; i++)
        {
            Assert.Equal("Leopard", checks[i].z.Culminating.Name);
            Assert.Equal(leopard[i], checks[i].c!.Value.HourAngleDeg, 0.1);
        }
        Assert.Equal(10, checks.Count(x => Math.Abs(x.c!.Value.HourAngleDeg) <= 15));
        var standing = checks.Single(x => x.z.Culminating.Name.StartsWith("Standing"));
        Assert.Equal(-25.0, standing.c!.Value.HourAngleDeg, 0.5);
        Assert.Equal(checks.Max(x => Math.Abs(x.c!.Value.HourAngleDeg)), Math.Abs(checks[3].c!.Value.HourAngleDeg));
    }

    [Fact]
    public void RisingDay_agrees_with_Heliacal_Find()
    {
        // The fast day-by-day model against the app's heliacal search (same classical arcus visionis) at Babylon:
        // within 1 day for 10 stars at −1400, −1000 and 0 (harness: 0.96 d at most).
        var where = new GeoLocation(32.55, 44.42);
        int[] hips = { 32349, 24608, 21421, 65474, 80763, 91262, 113368, 69673, 17702, 27989 };
        double worst = 0;
        foreach (int year in new[] { -1400, -1000, 0 })
        {
            var sun = new MulApin.SunYear(year);
            var eq = AE.Seasons(year).mar_equinox;
            foreach (int hip in hips)
            {
                var s = SkyCatalog.Star("hip:" + hip)!;
                var (ra, dec) = MulApin.PlaceOfDate(s, year);
                double av = Heliacal.DefaultArcusVisionis(s.VMag);
                double fast = MulApin.RisingDay(sun, ra, dec, where.LatitudeDeg, av)!.Value;
                var full = Heliacal.Find(s, SkyTime.FromAstro(eq).AddDays(-60), where, av);
                double slow = full.Rising!.Value.Ut - eq.ut;
                double diff = MulApin.Wrap(fast - slow);
                worst = Math.Max(worst, Math.Abs(diff));
                _out.WriteLine($"{year,6} {s.DisplayName,-12} fast {fast,7:F2} slow {slow,7:F2} diff {diff,5:F2}");
                Assert.InRange(diff, -1, 1);
            }
        }
        _out.WriteLine($"worst {worst:F2} d");
    }
}
