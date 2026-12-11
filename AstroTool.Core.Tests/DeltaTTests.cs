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

    // ---------------------------------------------------------------------------------------------------------------
    // Huber's extrapolation error and the cautious σ (DECISIONS.md 2026-12-10 "Source check of from-memory values").
    // ---------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// NASA, "Uncertainty in Delta T" (Espenak &amp; Meeus after Huber), Table 3, past dates: the formula with
    /// M = 2500 yr counted from −500 reproduces it to the second; the future is counted from 2019 (SMH's last data).
    /// </summary>
    [Theory]
    [InlineData(-1000, 622)]
    [InlineData(-1500, 1900)]
    [InlineData(-2000, 3732)]
    [InlineData(-2500, 6094)]
    [InlineData(-3000, 8978)]
    [InlineData(-3500, 12378)]
    [InlineData(-4000, 16291)]
    [InlineData(3000, 1841)]
    public void Huber_extrapolation_error_matches_NASA_table_3(double year, double published) =>
        Assert.Equal(published, DeltaT.ExtrapolationSigmaSeconds(year), 1.0);

    [Fact]
    public void Huber_extrapolation_error_is_zero_inside_the_calibration_span_and_grows_outside()
    {
        foreach (double y in new double[] { -500, -499.5, 0, 755, 1600, 2000, 2019 })
            Assert.Equal(0, DeltaT.ExtrapolationSigmaSeconds(y));
        Assert.InRange(DeltaT.ExtrapolationSigmaSeconds(-720), 170, 176);   // 173 s, below the model's 180 s there
        // 1,500 years out on either side: Huber's "1 h" (3,732 s with M = 2500).
        Assert.InRange(DeltaT.ExtrapolationSigmaSeconds(-2000), 3700, 3760);
        Assert.InRange(DeltaT.ExtrapolationSigmaSeconds(2019 + 1500), 3700, 3760);
        double prev = 0;
        for (double y = -550; y >= -9000; y -= 50) { double s = DeltaT.ExtrapolationSigmaSeconds(y); Assert.True(s > prev, $"not growing at {y}"); prev = s; }
        prev = 0;
        for (double y = 2069; y <= 9000; y += 50) { double s = DeltaT.ExtrapolationSigmaSeconds(y); Assert.True(s > prev, $"not growing at {y}"); prev = s; }
        Assert.True(double.IsNaN(DeltaT.ExtrapolationSigmaSeconds(double.NaN)));
    }

    [Theory]
    [InlineData(Smh)]
    [InlineData(Em)]
    public void Cautious_sigma_is_the_models_inside_the_observations_and_never_smaller_outside(DeltaTModel m)
    {
        for (double y = -720; y <= 2019; y += 0.5)
            Assert.Equal(DeltaT.SigmaSeconds(m, UtOfYear(y)), DeltaT.CautiousSigmaSeconds(m, UtOfYear(y)));
        for (double y = -9000; y <= 9000; y += 7)
            Assert.True(DeltaT.CautiousSigmaSeconds(m, UtOfYear(y)) >= DeltaT.SigmaSeconds(m, UtOfYear(y)));
        foreach (double y in new double[] { -720, 2019 })
        {
            double a = DeltaT.CautiousSigmaSeconds(m, UtOfYear(y - 1e-6)), b = DeltaT.CautiousSigmaSeconds(m, UtOfYear(y + 1e-6));
            Assert.True(Math.Abs(a - b) < 1e-3, $"{m}: jump of {a - b} s at {y}");
        }
    }

    /// <summary>The σ shown to the user (SMH model): the larger of the model's and Huber's.</summary>
    [Theory]
    [InlineData(-1000, 700, 700)]       // SMH's own error
    [InlineData(-1500, 1899, 1901)]     // Huber from here back
    [InlineData(-2000, 3731, 3733)]
    [InlineData(-3000, 8977, 8979)]
    [InlineData(-5000, 7.0 * 3600, 7.2 * 3600)]
    [InlineData(3000, 1800, 1900)]
    public void Cautious_sigma_values_by_year(double year, double low, double high) =>
        Assert.InRange(DeltaT.CautiousSigmaSeconds(Smh, UtOfYear(year)), low, high);

    // ---------------------------------------------------------------------------------------------------------------
    // The lunar-ephemeris term (DECISIONS.md "ΔT lunar-ephemeris term refitted on 41 records": 0.42 s/cy² before 755).
    // ---------------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(-135, 33.3)]
    [InlineData(-708, 89.9)]
    [InlineData(-762, 96.7)]
    [InlineData(-1222, 164.2)]
    [InlineData(-2999, 591.9)]
    public void Lunar_term_has_the_refitted_values(double year, double seconds) =>
        Assert.Equal(seconds, DeltaT.LunarEphemerisCorrection(year), 0.05);

    [Fact]
    public void Lunar_term_is_zero_from_755_and_joins_smoothly()
    {
        foreach (double y in new double[] { 755, 755.0001, 1000, 2026, 9999 })
            Assert.Equal(0, DeltaT.LunarEphemerisCorrection(y));
        Assert.Equal(0, DeltaT.LunarEphemerisCorrection(double.NaN));
        // Continuous with zero slope at 755: 0.42 (h/100)² s just before it.
        double h = 1e-3;
        Assert.True(DeltaT.LunarEphemerisCorrection(755 - h) < 1e-9);
        Assert.True(DeltaT.LunarEphemerisCorrection(755 - h) / h < 1e-6);
        Assert.True(DeltaT.LunarEphemerisCorrection(754) > 0);
    }

    [Theory]
    [InlineData(Smh)]
    [InlineData(Em)]
    public void Seconds_is_the_published_value_plus_the_lunar_term(DeltaTModel m)
    {
        foreach (double y in new double[] { -5000, -2000, -708, -135, 0, 500, 754.5, 755, 1000, 1600, 2000, 2026 })
        {
            double ut = UtOfYear(y);
            Assert.Equal(DeltaT.PublishedSeconds(m, ut) + DeltaT.LunarEphemerisCorrection(DeltaT.JulianYear(ut)), DeltaT.Seconds(m, ut), 9);
        }
    }

    /// <summary>The engine inverts ΔT by iteration (TT → UT): it must converge where the term ends and far back.</summary>
    [Theory]
    [InlineData(Smh)]
    [InlineData(Em)]
    public void TT_to_UT_inversion_converges_across_755_and_at_3000_BCE(DeltaTModel m)
    {
        using (DeltaT.Use(m))
            foreach (double y in new double[] { 754.9, 754.999, 755, 755.001, 755.1, -2999, -3000.5 })
            {
                double ut = UtOfYear(y);
                var t = new AstroTime(ut);
                var back = AstroTime.FromTerrestrialTime(t.tt);
                Assert.Equal(ut, back.ut, 8);   // under a millisecond
            }
    }

    /// <summary>
    /// <see cref="DeltaT.PublishedSeconds"/> is the authors' value untouched by the refit: SMH's own table rows, and
    /// Espenak &amp; Meeus's polynomials (NASA, "Polynomial expressions for Delta T", evaluated here independently,
    /// with the engine's year count: y = 2000 at 2000 Jan 15).
    /// </summary>
    [Theory]
    [InlineData(-2000, 46000, 0.001)]
    [InlineData(0, 10440, 5)]
    [InlineData(1600, 109, 0.5)]
    [InlineData(2000, 63.81, 0.005)]
    public void Published_SMH_values_are_the_authors(double year, double published, double tolerance) =>
        Assert.InRange(DeltaT.PublishedSeconds(Smh, UtOfYear(year)), published - tolerance - 1e-9, published + tolerance + 1e-9);

    [Theory]
    [InlineData(-2000)]
    [InlineData(-708)]
    [InlineData(0)]
    [InlineData(755)]
    [InlineData(1600)]
    [InlineData(2000)]
    public void Published_EM_values_are_the_Canons_polynomials(double y)
    {
        double ut = (y - 2000) * 365.24217 + 14;
        double expected;
        if (y < -500) { double u = (y - 1820) / 100; expected = -20 + 32 * u * u; }
        else if (y < 500)
        {
            double u = y / 100;
            expected = 10583.6 - 1014.41 * u + 33.78311 * u * u - 5.952053 * Math.Pow(u, 3) - 0.1798452 * Math.Pow(u, 4)
                + 0.022174192 * Math.Pow(u, 5) + 0.0090316521 * Math.Pow(u, 6);
        }
        else if (y < 1600)
        {
            double u = (y - 1000) / 100;
            expected = 1574.2 - 556.01 * u + 71.23472 * u * u + 0.319781 * Math.Pow(u, 3) - 0.8503463 * Math.Pow(u, 4)
                - 0.005050998 * Math.Pow(u, 5) + 0.0083572073 * Math.Pow(u, 6);
        }
        else if (y < 1700) { double t = y - 1600; expected = 120 - 0.9808 * t - 0.01532 * t * t + t * t * t / 7129; }
        else
        {
            Assert.InRange(y, 1986, 2004.99);   // the 1986–2005 polynomial; other spans are not tested here
            double t = y - 2000;
            expected = 63.86 + 0.3345 * t - 0.060374 * t * t + 0.0017275 * Math.Pow(t, 3) + 0.000651814 * Math.Pow(t, 4) + 0.00002373599 * Math.Pow(t, 5);
        }
        Assert.Equal(expected, DeltaT.PublishedSeconds(Em, ut), 6);
    }

    // ---------------------------------------------------------------------------------------------------------------
    // ShiftOnThisThread (the "what if ΔT were different" scope used by the eclipse and crescent tools).
    // ---------------------------------------------------------------------------------------------------------------

    [Fact]
    public void A_shift_raises_Seconds_in_its_scope_only_and_nests()
    {
        double ut = UtOfYear(-762.5);
        double model = DeltaT.Seconds(ut), modelSmh = DeltaT.Seconds(Smh, ut), sigma = DeltaT.SigmaSeconds(ut), cautious = DeltaT.CautiousSigmaSeconds(ut);
        Assert.Equal(0, DeltaT.ShiftSecondsOnThisThread);
        double seenElsewhere = double.NaN;
        using (DeltaT.ShiftOnThisThread(600))
        {
            Assert.Equal(model + 600, DeltaT.Seconds(ut), 9);
            var t = new AstroTime(ut);
            Assert.Equal(model + 600, (t.tt - t.ut) * 86400, 3);
            using (DeltaT.ShiftOnThisThread(-250))
            {
                Assert.Equal(model - 250, DeltaT.Seconds(ut), 9);
                Assert.Equal(-250, DeltaT.ShiftSecondsOnThisThread);
            }
            Assert.Equal(model + 600, DeltaT.Seconds(ut), 9);   // the inner scope restored the outer one
            // The explicit-model overloads and the sigma functions are not shifted.
            Assert.Equal(modelSmh, DeltaT.Seconds(Smh, ut));
            Assert.Equal(sigma, DeltaT.SigmaSeconds(ut));
            Assert.Equal(cautious, DeltaT.CautiousSigmaSeconds(ut));
            var other = new Thread(() => seenElsewhere = DeltaT.Seconds(ut));
            other.Start();
            other.Join();
        }
        Assert.Equal(model, seenElsewhere, 9);   // another thread sees no shift
        Assert.Equal(model, DeltaT.Seconds(ut), 9);
        Assert.Equal(0, DeltaT.ShiftSecondsOnThisThread);
        Assert.Throws<ArgumentOutOfRangeException>(() => DeltaT.ShiftOnThisThread(double.NaN));
    }

    /// <summary>A caller's own shift scope survives <see cref="LunarCrescent.Find"/> (which shifts ΔT for its ± σ variants) and is used by it.</summary>
    [Fact]
    public void LunarCrescent_Find_keeps_a_callers_shift()
    {
        var babylon = new GeoLocation(32.55, 44.42);
        var from = SkyTime.FromCalendar(new CalendarDate(-300, 3, 1));
        var to = from.AddDays(30);
        var plain = LunarCrescent.Find(babylon, from, to, new CrescentOptions { Mornings = false });
        List<Lunation> shifted;
        using (DeltaT.ShiftOnThisThread(600))
        {
            shifted = LunarCrescent.Find(babylon, from, to, new CrescentOptions { Mornings = false });
            Assert.Equal(600, DeltaT.ShiftSecondsOnThisThread);
        }
        Assert.Equal(0, DeltaT.ShiftSecondsOnThisThread);
        Assert.Equal(plain.Count, shifted.Count);
        var a = plain[0].Evenings[0]; var b = shifted[0].Evenings[0];
        _out.WriteLine($"q {a.Q:F4} -> {b.Q:F4}; conjunction {plain[0].Conjunction} -> {shifted[0].Conjunction}");
        Assert.NotEqual(a.Q, b.Q, 3);
        // 600 s more ΔT: the conjunction (fixed in TT) falls 600 s earlier in UT.
        Assert.Equal(-600, (shifted[0].Conjunction - plain[0].Conjunction) * 86400, 1.0);
    }
}
