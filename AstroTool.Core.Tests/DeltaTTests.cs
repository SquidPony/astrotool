using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Tests;

/// <summary>
/// ΔT models. Reference values: "Table DT and lod -2000 to +2500 (v 2020)" by Stephenson, Morrison, Hohenkerk
/// (figshare doi:10.6084/m9.figshare.30111661), which the authors generated from the same Table S15.2020 spline.
/// </summary>
public class DeltaTTests
{
    private readonly ITestOutputHelper _out;
    public DeltaTTests(ITestOutputHelper o) => _out = o;

    private const DeltaTModel Smh = DeltaTModel.StephensonMorrisonHohenkerk;
    private const DeltaTModel Em = DeltaTModel.EspenakMeeus;

    private static double UtOfYear(double year) => (year - 2000) * 365.25;

    [Theory]
    // Spline range (-720 .. 2019): published values are rounded, tolerance is half the last digit.
    [InlineData(-500, 16940, 5)]
    [InlineData(-200, 12770, 5)]
    [InlineData(0, 10440, 5)]
    [InlineData(500, 5590, 5)]
    [InlineData(1000, 1650, 5)]
    [InlineData(1500, 290, 5)]
    [InlineData(1600, 109, 0.5)]
    [InlineData(1700, 14, 0.5)]
    [InlineData(1800, 18.4, 0.05)]
    [InlineData(1850, 9.3, 0.05)]
    [InlineData(1900, -1.98, 0.005)]
    [InlineData(1950, 28.93, 0.005)]
    [InlineData(1980, 50.36, 0.005)]
    [InlineData(2000, 63.81, 0.005)]
    [InlineData(2010, 66.06, 0.005)]
    [InlineData(2019, 69.24, 0.005)]
    // The authors' extrapolation outside the spline (the nodes of our interpolation).
    [InlineData(-2000, 46000, 0.001)]
    [InlineData(-1500, 34800, 0.001)]
    [InlineData(-1000, 25500, 0.001)]
    [InlineData(-900, 23700, 0.001)]
    [InlineData(-800, 22000, 0.001)]
    [InlineData(2030, 67, 0.001)]
    [InlineData(2100, 80, 0.001)]
    [InlineData(2500, 1000, 0.001)]
    public void SMH_matches_the_published_table(double year, double published, double tolerance)
    {
        double v = DeltaT.StephensonMorrisonHohenkerk(year);
        _out.WriteLine($"{year}: {v:F3} s (published {published})");
        Assert.InRange(v, published - tolerance - 1e-9, published + tolerance + 1e-9);
        Assert.Equal(v + DeltaT.LunarEphemerisCorrection(DeltaT.JulianYear(UtOfYear(year))), DeltaT.Seconds(Smh, UtOfYear(year)), 6);
    }

    [Theory]
    [InlineData(-2000, 1000)]
    [InlineData(-1000, 700)]
    [InlineData(-720, 180)]
    [InlineData(0, 90)]
    [InlineData(1000, 15)]
    [InlineData(1700, 5)]
    [InlineData(1900, 0.05)]
    [InlineData(2100, 10)]
    [InlineData(2500, 100)]
    public void SMH_uncertainty_is_the_published_error(double year, double published) =>
        Assert.Equal(published, DeltaT.StephensonMorrisonHohenkerkSigma(year), 9);

    [Fact]
    public void SMH_uncertainty_keeps_growing_beyond_the_table()
    {
        Assert.InRange(DeltaT.StephensonMorrisonHohenkerkSigma(-3000), 1200, 2000);
        Assert.InRange(DeltaT.StephensonMorrisonHohenkerkSigma(3000), 150, 600);
        Assert.InRange(DeltaT.StephensonMorrisonHohenkerkSigma(2026), 0.05, 2); // between 2020 (0.05) and 2030 (2)
    }

    [Fact]
    public void SMH_is_continuous_at_every_knot_and_join()
    {
        var joins = new List<double> { -2000, -720, 2019, 2500 };
        for (double k = -720; k <= 2019; k++) joins.Add(k); // includes every spline knot
        foreach (double y in joins)
        {
            double a = DeltaT.StephensonMorrisonHohenkerk(y - 1e-7), b = DeltaT.StephensonMorrisonHohenkerk(y + 1e-7);
            Assert.True(Math.Abs(a - b) < 1e-5, $"jump of {a - b:F6} s at {y}");
        }
    }

    [Fact]
    public void SMH_falls_smoothly_through_the_extrapolated_centuries()
    {
        // ΔT must decrease monotonically from 3000 BCE to 1000 CE (the Earth's rotation has been slowing throughout).
        double prev = double.MaxValue;
        for (double y = -3000; y <= 1000; y += 5)
        {
            double v = DeltaT.StephensonMorrisonHohenkerk(y);
            Assert.True(v < prev, $"not decreasing at {y}");
            prev = v;
        }
        // Long-term trend before -2000: lod slope ~ -25 s/yr there, so 3000 BCE is ~ 28,000 s more than 2000 BCE.
        Assert.InRange(DeltaT.StephensonMorrisonHohenkerk(-2999) - DeltaT.StephensonMorrisonHohenkerk(-1999), 25000, 32000);
    }

    [Fact]
    public void Present_day_values_are_plausible()
    {
        double ut = AstroCalendar.UtDays(new DateTime(2026, 1, 1));
        Assert.InRange(DeltaT.Seconds(Smh, ut), 66, 71);  // authors' prediction; observed ~69.1 s
        Assert.InRange(DeltaT.Seconds(Em, ut), 70, 80);   // Espenak-Meeus 2005-2050 polynomial overshoots
    }

    [Fact]
    public void Default_model_is_SMH_and_the_engine_uses_the_current_model()
    {
        Assert.Equal(Smh, DeltaT.DefaultModel);
        double ut = UtOfYear(-1999.5);
        foreach (var m in new[] { Smh, Em })
        {
            using (DeltaT.Use(m))
            {
                Assert.Equal(m, DeltaT.Current);
                var t = new AstroTime(ut);
                Assert.Equal(DeltaT.Seconds(m, ut), (t.tt - t.ut) * 86400, 3);
                Assert.Equal(DeltaT.Seconds(m, ut), AstroCalendar.DeltaTSeconds(ut), 9);
                var back = AstroTime.FromTerrestrialTime(t.tt);
                Assert.Equal(ut, back.ut, 9);
            }
        }
        Assert.True(Math.Abs(DeltaT.Seconds(Smh, ut) - DeltaT.Seconds(Em, ut)) > 300); // the models really differ here
    }

    [Fact]
    public async Task A_scope_is_restored_and_does_not_leak_to_other_threads()
    {
        var global = DeltaT.Model;
        var other = global == Smh ? Em : Smh;
        using var started = new ManualResetEventSlim();
        using var go = new ManualResetEventSlim();
        DeltaTModel seenElsewhere = other;
        var thread = new Thread(() => { started.Set(); go.Wait(); seenElsewhere = DeltaT.Current; });
        thread.Start();
        started.Wait();
        using (DeltaT.Use(other))
        {
            Assert.Equal(other, DeltaT.Current);
            Assert.Equal(other, await Task.Run(() => DeltaT.Current)); // flows into work started inside the scope
            go.Set();
            thread.Join();
        }
        Assert.Equal(global, seenElsewhere);
        Assert.Equal(global, DeltaT.Current);
        Assert.Equal(global, DeltaT.Model);
    }

    /// <summary>
    /// JPL Horizons gives TDB − UT = 46,064.6 s at JD 991095.25 TT (21 June 2000 BCE, see AncientSkyJplTests).
    /// SMH agrees within its 1-sigma uncertainty; Espenak-Meeus is ~600 s further away.
    /// </summary>
    [Fact]
    public void SMH_is_closer_than_Espenak_Meeus_to_JPL_at_2000_BCE()
    {
        const double jdTt = 991095.25, jpl = 46064.6;
        double Dt(DeltaTModel m)
        {
            using (DeltaT.Use(m))
            {
                var t = AstroTime.FromTerrestrialTime(jdTt - AstroCalendar.J2000);
                return (t.tt - t.ut) * 86400;
            }
        }
        double smh = Dt(Smh), em = Dt(Em);
        _out.WriteLine($"SMH {smh:F0} s, Espenak-Meeus {em:F0} s, JPL {jpl} s");
        using (DeltaT.Use(Smh))
            Assert.True(Math.Abs(smh - jpl) < AstroCalendar.DeltaTSigmaSeconds(AstroTime.FromTerrestrialTime(jdTt - AstroCalendar.J2000).ut));
        Assert.True(Math.Abs(smh - jpl) < Math.Abs(em - jpl));
    }

    /// <summary>
    /// The DE441 long-term corrections are functions of TT: at a fixed TT, geocentric positions are identical under
    /// every ΔT model (ΔT only decides which UT that TT is).
    /// </summary>
    [Theory]
    [InlineData(Body.Moon)]
    [InlineData(Body.Sun)]
    [InlineData(Body.Jupiter)]
    public void Long_term_corrections_depend_on_TT_only(Body body)
    {
        double tt = 991095.25 - AstroCalendar.J2000;
        AstroVector At(DeltaTModel m)
        {
            using (DeltaT.Use(m)) return AE.GeoVector(body, AstroTime.FromTerrestrialTime(tt), Aberration.None);
        }
        var a = At(Smh); var b = At(Em);
        // The engine steps light time with AstroTime.AddDays (on UT), so the slope of ΔT enters at the metre level
        // for the planets: 1e-9 AU is 150 m, far below a milliarcsecond.
        Assert.Equal(a.x, b.x, 9); Assert.Equal(a.y, b.y, 9); Assert.Equal(a.z, b.z, 9);
    }
}
