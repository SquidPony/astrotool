using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Tests;

/// <summary>
/// Accuracy of Astronomy Engine across history, against JPL Horizons DE441 (fetched 2026-12-03), geocentric,
/// at the same Terrestrial Time. Splits the error into the ephemeris itself (astrometric J2000 / ICRF) and the
/// frame of date (apparent RA/Dec, which adds precession and nutation). These epochs were not used for fitting.
/// </summary>
public class DeepTimeAccuracyTests
{
    private readonly ITestOutputHelper _out;
    public DeepTimeAccuracyTests(ITestOutputHelper o) => _out = o;

    private static double Sep(double ra1, double dec1, double ra2, double dec2)
    {
        double dra = ((ra1 - ra2 + 540) % 360 - 180) * Math.Cos(dec2 * Math.PI / 180);
        return Math.Sqrt(dra * dra + (dec1 - dec2) * (dec1 - dec2)) * 60;
    }

    [Theory]
        [InlineData(2086308.0, "Sun", 302.445638328, -20.209174948, 287.677407055, -22.571809497)]
        [InlineData(2086308.0, "Moon", 209.235683413, -11.156793696, 196.126102992, -6.018713975)]
        [InlineData(2086308.0, "Venus", 336.799072219, -11.483098957, 323.321769703, -16.311846466)]
        [InlineData(2086308.0, "Jupiter", 285.455267456, -22.745406148, 270.306519969, -23.511080363)]
        [InlineData(1721058.0, "Sun", 309.271820378, -18.771456626, 279.817700075, -23.385929229)]
        [InlineData(1721058.0, "Moon", 9.737857604, 9.112356664, 344.226347542, -1.960385636)]
        [InlineData(1721058.0, "Venus", 267.245505477, -21.812300584, 237.804139822, -18.463481753)]
        [InlineData(1721058.0, "Jupiter", 187.731273665, -1.762721079, 162.122390307, 9.280126918)]
        [InlineData(1538432.0, "Sun", 311.599644335, -18.233608729, 274.759602738, -23.681253321)]
        [InlineData(1538432.0, "Moon", 271.645910313, -24.097705934, 234.320736688, -20.016422162)]
        [InlineData(1538432.0, "Venus", 306.065585655, -20.271227851, 268.669859987, -24.400195847)]
        [InlineData(1538432.0, "Jupiter", 128.873322644, 19.460902854, 91.709897686, 24.258196879)]
        [InlineData(1356001.0, "Sun", 143.274962794, 14.812257517, 99.995244801, 23.489578946)]
        [InlineData(1356001.0, "Moon", 220.858573554, -15.931259803, 181.634644667, -0.534492358)]
        [InlineData(1356001.0, "Venus", 108.465046385, 16.754806586, 65.258446069, 15.814795079)]
        [InlineData(1356001.0, "Jupiter", 97.888194964, 23.145455845, 53.331450777, 18.984221524)]
        [InlineData(991095.25, "Sun", 129.136913557, 19.055099499, 69.610717919, 22.580749179)]
        [InlineData(991095.25, "Moon", 251.563396361, -18.894650845, 197.299418359, -3.251283480)]
        [InlineData(991095.25, "Venus", 80.262297228, 20.307650915, 24.775485590, 6.936962416)]
        [InlineData(991095.25, "Jupiter", 14.190075912, 4.470505771, 322.440090651, -16.788793175)]
        [InlineData(625885.0, "Sun", 171.995465808, 3.654027075, 103.217499265, 23.455962692)]
        [InlineData(625885.0, "Moon", 227.473123899, -19.799913737, 162.307703486, 6.040581510)]
        [InlineData(625885.0, "Venus", 197.353192024, -6.252470212, 132.172628745, 19.490062897)]
        [InlineData(625885.0, "Jupiter", 241.490972309, -20.315738333, 175.241002705, 3.309756259)]
    public void Report(double jdTt, string name, double astRa, double astDec, double appRa, double appDec)
    {
        var body = Enum.Parse<Body>(name);
        var t = AstroTime.FromTerrestrialTime(jdTt - AstroCalendar.J2000);
        var geo = AE.GeoVector(body, t, Aberration.None);
        var ast = AE.EquatorFromVector(geo);
        var app = AE.EquatorFromVector(AE.RotateVector(AE.Rotation_EQJ_EQD(t), AE.GeoVector(body, t, Aberration.Corrected)));
        double e1 = Sep(ast.ra * 15, ast.dec, astRa, astDec);
        double e2 = Sep(app.ra * 15, app.dec, appRa, appDec);
        var d = AstroCalendar.FromJulianDay(jdTt);
        _out.WriteLine($"{AstroCalendar.YearText(d.Year),9} {name,-8} ephemeris {e1,7:F2}'   of-date {e2,7:F2}'   frame-only {e2 - e1,7:F2}'");
        // Measured 2026-12-11 on the refit of 2026-12-10 (worst of these six epochs, to 3000 BCE): ephemeris Sun 0.06',
        // Moon 0.29', Venus 0.08', Jupiter 0.36'; of date Sun 0.22', Moon 0.21', Venus 0.19', Jupiter 0.50' (of date
        // adds the difference between Horizons' long-term frame and Vondrák's, 0.16' at 3000 BCE). Limits were 0.3',
        // 2.5', 0.6', 3.5' of date (2026-12-03 fit).
        double ephemerisLimit = name switch { "Sun" => 0.1, "Moon" => 0.45, "Venus" => 0.15, _ => 0.55 };
        double limit = name switch { "Sun" => 0.3, "Moon" => 0.35, "Venus" => 0.3, _ => 0.75 };
        Assert.True(e1 < ephemerisLimit, $"{name} at {AstroCalendar.YearText(d.Year)}: ephemeris {e1:F2}' (limit {ephemerisLimit}')");
        Assert.True(e2 < limit, $"{name} at {AstroCalendar.YearText(d.Year)}: {e2:F2}' (limit {limit}')");
    }

    // ---- LongTermFit: the coefficient file, joins between segments, and beyond the fitted span ----

    [Fact]
    public void Every_segment_has_coefficients_that_fit_the_basis()
    {
        // A mismatch either turns the corrections off without a word (wrong segment count) or throws on first use.
        Assert.Equal(LongTermFit.SegmentEdges.Length - 1, LongTermFit.Segments.Length);
        Assert.Equal(LongTermFit.MinT, LongTermFit.SegmentEdges[0]);
        Assert.Equal(LongTermFit.MaxT, LongTermFit.SegmentEdges[^1]);
        int sun = LongTermFit.SunBasis(0, 0).Length, moonLon = LongTermFit.MoonBasis(0, 0, false).Length, moonLat = LongTermFit.MoonBasis(0, 0, true).Length;
        foreach (var s in LongTermFit.Segments)
        {
            Assert.Equal((sun, sun, sun), (s.SunLon.Length, s.SunLat.Length, s.SunRad.Length));
            Assert.Equal((moonLon, moonLat), (s.MoonLon.Length, s.MoonLat.Length));
            Assert.Equal(8, s.PlanetLon.Length);
            for (int i = 0; i < 8; i++)
            {
                int n = i == 2 ? 0 : LongTermFit.PlanetBasis(i, 0, 0).Length; // index 2 is the Earth: corrected through the Sun
                Assert.Equal((n, n, n), (s.PlanetLon[i].Length, s.PlanetLat[i].Length, s.PlanetRad[i].Length));
            }
            Assert.All(s.SunLon.Concat(s.MoonLon).Concat(s.PlanetLon.SelectMany(x => x)), c => Assert.True(double.IsFinite(c)));
        }
    }

    /// <summary>Every correction LongTermFit gives at T (arcminutes; distances in ppm), labelled.</summary>
    private static IEnumerable<(string Name, double Value)> Corrections(double T)
    {
        var s = LongTermFit.Sun(T);
        yield return ("Sun lon", s.Lon); yield return ("Sun lat", s.Lat); yield return ("Sun rad", s.Rad);
        var m = LongTermFit.Moon(T);
        yield return ("Moon lon", m.Lon); yield return ("Moon lat", m.Lat);
        foreach (int i in new[] { 0, 1, 3, 4, 5, 6, 7 })
        {
            var p = LongTermFit.Planet(i, T);
            yield return ($"planet {i} lon", p.Lon); yield return ($"planet {i} lat", p.Lat); yield return ($"planet {i} rad", p.Rad);
        }
    }

    [Fact]
    public void Corrections_are_continuous_at_every_inner_edge_and_blend_limit()
    {
        // The change over the 1e-7 century (5 minutes) across each point, less the mean of the changes over the
        // 5 minutes either side, must stay under 1e-3' (or 1e-3 ppm): a jump between segments, or at the start or
        // end of a blend, would show here. The plain change is not the measure: the corrections really move that
        // fast in deep time (Mercury's radius correction, 1 ppm in 5 minutes at 7500 BCE, through its fast terms).
        const double h = 0.5e-7;
        double worst = 0;
        string at = "";
        for (int k = 1; k < LongTermFit.SegmentEdges.Length - 1; k++)
            foreach (double x in new[] { LongTermFit.SegmentEdges[k] - LongTermFit.SegmentBlend, LongTermFit.SegmentEdges[k], LongTermFit.SegmentEdges[k] + LongTermFit.SegmentBlend })
            {
                var f = new[] { -3 * h, -h, h, 3 * h }.Select(d => Corrections(x + d).ToList()).ToArray();
                for (int i = 0; i < f[0].Count; i++)
                {
                    double left = f[1][i].Value - f[0][i].Value, mid = f[2][i].Value - f[1][i].Value, right = f[3][i].Value - f[2][i].Value;
                    double step = Math.Abs(mid - (left + right) / 2);
                    if (step > worst) { worst = step; at = $"{f[0][i].Name} at T = {x}"; }
                }
            }
        _out.WriteLine($"largest step {worst:E2} ({at})");
        Assert.True(worst < 1e-3, $"{worst:E2} ({at})");
    }

    private static double SepArcmin(AstroVector a, AstroVector b) =>
        Math.Acos(Math.Min(1, (a.x * b.x + a.y * b.y + a.z * b.z) / (a.Length() * b.Length()))) * 180 / Math.PI * 60;

    [Theory]
    [InlineData(-90.0)]
    [InlineData(-65.0)]
    [InlineData(-40.0)]
    [InlineData(-15.0)]
    public void Moon_and_Saturn_move_smoothly_through_a_segment_edge(double T)
    {
        // The hour across the edge moves each body by the mean of the hours either side, to 0.05'.
        foreach (var body in new[] { Body.Moon, Body.Saturn })
        {
            AstroVector At(double hours) => AE.GeoVector(body, AstroTime.FromTerrestrialTime(T * 36525 + hours / 24), Aberration.None);
            double before = SepArcmin(At(-1.5), At(-0.5)), across = SepArcmin(At(-0.5), At(0.5)), after = SepArcmin(At(0.5), At(1.5));
            double kink = Math.Abs(across - (before + after) / 2);
            _out.WriteLine($"{body} at T = {T}: {across:F4}' in the hour across, kink {kink:E2}'");
            Assert.True(kink < 0.05, $"{body} at T = {T}: {kink:F4}'");
        }
    }

    [Theory]
    [InlineData(-125.0)]   // 10,500 BCE
    [InlineData(85.0)]     // 10,500 CE
    public void Beyond_the_fitted_span_the_giant_planets_stay_near_the_raw_engine(double T)
    {
        // The old fit, held at its edge, ran Jupiter and Saturn tens of degrees off within decades (over 100° near 5000 BCE).
        var t = AstroTime.FromTerrestrialTime(T * 36525);
        foreach (var body in new[] { Body.Jupiter, Body.Saturn })
        {
            var fitted = AE.HelioVector(body, t);
            AE.RawEngineOnThisThread = true;
            AstroVector raw;
            try { raw = AE.HelioVector(body, t); }
            finally { AE.RawEngineOnThisThread = false; }
            double apart = SepArcmin(fitted, raw) / 60;
            _out.WriteLine($"{body} at T = {T}: {apart:F2}° from the raw engine");
            Assert.InRange(apart, 0, 20);
        }
    }

    [Fact]
    public void Sun_and_Moon_corrections_stay_bounded_far_beyond_the_span()
    {
        // Their periodic terms keep turning beyond MinT with the time variable of the polynomial and of the amplitudes
        // held at the edge (u = -1), so each basis function stays within ±1 and the correction within the sum of the
        // first segment's coefficients' sizes. Were u to run on, u⁴ would be 10⁴ times larger at 20,000 BCE.
        var first = LongTermFit.Segments[0];
        double Bound(double[] c) => c.Sum(Math.Abs);
        double sunLon = Bound(first.SunLon), sunLat = Bound(first.SunLat), moonLon = Bound(first.MoonLon), moonLat = Bound(first.MoonLat);
        double sunSeen = 0, moonSeen = 0;
        for (double T = -220; T < -219; T += 0.00137)
        {
            var s = LongTermFit.Sun(T);
            var m = LongTermFit.Moon(T);
            Assert.True(Math.Abs(s.Lon) <= sunLon && Math.Abs(s.Lat) <= sunLat && Math.Abs(m.Lon) <= moonLon && Math.Abs(m.Lat) <= moonLat, $"T = {T}");
            sunSeen = Math.Max(sunSeen, Math.Abs(s.Lon)); moonSeen = Math.Max(moonSeen, Math.Abs(m.Lon));
        }
        _out.WriteLine($"20,000 BCE: Sun up to {sunSeen:F2}' (bound {sunLon:F0}'), Moon up to {moonSeen:F0}' (bound {moonLon:F0}'); " +
                       $"at 9999 BCE Sun {LongTermFit.Sun(LongTermFit.MinT).Lon:F2}', Moon {LongTermFit.Moon(LongTermFit.MinT).Lon:F0}'");
    }
}

/// <summary>Tests that change process-wide state run alone, after the parallel ones.</summary>
[CollectionDefinition(nameof(AloneCollection), DisableParallelization = true)]
public class AloneCollection;

[Collection(nameof(AloneCollection))]
public class LongTermFitMismatchTests
{
    [Fact]
    public void A_coefficient_file_that_does_not_fit_the_basis_throws_a_clear_error()
    {
        // The last segment (8000-9999 CE), which no other test asks for; restored at once.
        var segment = LongTermFit.Segments[^1];
        var kept = segment.SunLon;
        segment.SunLon = kept[..^1];
        try
        {
            var e = Assert.Throws<InvalidOperationException>(() => LongTermFit.Sun(70));
            Assert.Contains("does not match the basis", e.Message);
        }
        finally { segment.SunLon = kept; }
        Assert.True(double.IsFinite(LongTermFit.Sun(70).Lon));
    }
}
