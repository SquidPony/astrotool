using System.Text.Json;
using Xunit;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// Orientation statistics of a survey set (DECISIONS 2026-12-18 "Orientation statistics (W37)"): circular statistics of
/// azimuths against textbook values, Rao's spacing test, Kuiper's p against Stephens's percentage points, Student's t,
/// the edge cases (n &lt; 3, identical, evenly spaced, wrap-around, axial), the figures and the exports.
/// </summary>
public class OrientationStatsTests
{
    private static readonly DateTimeOffset T0 = new(2026, 6, 20, 8, 0, 0, TimeSpan.Zero);
    private static readonly GeoLocation Site = new(52.0, -1.5, 100);

    // Zar (Biostatistical Analysis, chs 26–27) worked example: eight angles with mean 99° and r = 0.82522.
    private static readonly double[] Zar = { 45, 55, 81, 96, 110, 117, 132, 154 };

    private static double CircDist(double a, double b) => Math.Abs(((a - b) % 360 + 540) % 360 - 180);

    [Fact]
    public void Zar_example_mean_r_and_rayleigh()
    {
        var c = OrientationStats.Circular(Zar);
        Assert.Equal(8, c.N);
        Assert.Equal(99, c.MeanDeg!.Value, 0);          // Zar: ā = 99°
        Assert.Equal(98.988, c.MeanDeg!.Value, 2);      // atan2 of the hand-summed sines and cosines
        Assert.Equal(0.82522, c.RBar, 4);               // Zar: r = 0.82522
        Assert.Equal(5.448, c.RayleighZ!.Value, 3);     // z = n r²
        // Zar's approximation: exp(√(1 + 32 + 4(64 − 6.60176²)) − 17) = 0.00185.
        Assert.InRange(c.RayleighP!.Value, 0.00184, 0.00187);
        Assert.Equal(Math.Sqrt(-2 * Math.Log(c.RBar)) * 180 / Math.PI, c.CircularSdDeg!.Value, 9);
    }

    [Fact]
    public void Fisher_confidence_interval_from_the_circular_standard_error()
    {
        var c = OrientationStats.Circular(Zar);
        double m = c.MeanDeg!.Value * Math.PI / 180;
        double rho2 = Zar.Average(x => Math.Cos(2 * (x * Math.PI / 180 - m)));
        double sigma = Math.Sqrt((1 - rho2) / (2 * Zar.Length * c.RBar * c.RBar));
        double half = Math.Asin(1.959964 * sigma) * 180 / Math.PI;
        Assert.Equal(sigma * 180 / Math.PI, c.StandardErrorDeg!.Value, 6);
        Assert.Equal(half, c.CiHalfWidthDeg!.Value, 4);
        Assert.Equal(c.MeanDeg!.Value - half, c.CiLowDeg!.Value, 4);
        Assert.Equal(c.MeanDeg!.Value + half, c.CiHighDeg!.Value, 4);
        Assert.False(c.CiLargeSample); // n < 25: flagged approximate
    }

    [Fact]
    public void Rao_spacing_by_hand_and_table_row()
    {
        // Spacings 10, 26, 15, 14, 7, 15, 22, 251 about λ = 45: Σ|T − λ| = 412, U = 206°.
        var r = OrientationStats.Rao(Zar);
        Assert.Equal(206, r.UDeg, 9);
        Assert.Equal(8, r.TableN);
        Assert.Equal(new[] { 224.41, 198.46, 175.68, 163.56 }, r.Critical);
        Assert.Equal(0.01, r.Alpha);                    // 198.46 < 206 < 224.41
        Assert.Equal("p < 0.01", OrientationStats.RaoPText(r));
        // Between tabulated rows the next smaller n is used (conservative), and above 1000 the last row.
        Assert.Equal(30, OrientationStats.Rao(Enumerable.Range(0, 33).Select(i => i * 10.0).ToArray()).TableN);
        Assert.Equal(1000, OrientationStats.Rao(Enumerable.Range(0, 1200).Select(i => i * 0.3).ToArray()).TableN);
        // Each column falls with n beyond the smallest samples, and the table is in n order.
        Assert.True(OrientationStats.RaoTable.Zip(OrientationStats.RaoTable.Skip(1)).All(p => p.First.N < p.Second.N));
    }

    [Fact]
    public void Kuiper_asymptotic_tail_matches_Stephens_percentage_points()
    {
        // Stephens (1970): upper percentage points of the modified V*: 10 % 1.620, 5 % 1.747, 1 % 2.001.
        Assert.Equal(0.10, OrientationStats.KuiperQ(1.620), 3);
        Assert.Equal(0.05, OrientationStats.KuiperQ(1.747), 3);
        Assert.Equal(0.01, OrientationStats.KuiperQ(2.001), 3);
        Assert.Equal(1, OrientationStats.KuiperQ(0.3));
        // V by hand: four values at 0, 0.1, 0.2, 0.3 of the circle: D+ = max(i/n − uᵢ) = 1 − 0.3 = 0.7, D− = 0.
        var (v, _) = OrientationStats.Kuiper(new[] { 0.0, 36, 72, 108 });
        Assert.Equal(0.7, v, 9);
    }

    [Fact]
    public void Student_t_quantiles()
    {
        Assert.Equal(12.706, OrientationStats.StudentTQuantile(0.975, 1), 3);
        Assert.Equal(2.228, OrientationStats.StudentTQuantile(0.975, 10), 3);
        Assert.Equal(2.042, OrientationStats.StudentTQuantile(0.975, 30), 3);
        Assert.Equal(1.984, OrientationStats.StudentTQuantile(0.975, 100), 3);
        Assert.Equal(-2.228, OrientationStats.StudentTQuantile(0.025, 10), 3);
    }

    [Fact]
    public void Fewer_than_three_values()
    {
        var none = OrientationStats.Circular(Array.Empty<double>());
        Assert.Equal(0, none.N);
        Assert.Null(none.MeanDeg);
        Assert.Equal("n = 0: no sightlines to analyse.", OrientationStats.SummaryLine(new OrientationReport(none, null)));

        var one = OrientationStats.Circular(new[] { 370.0 });
        Assert.Equal(10, one.MeanDeg!.Value, 9);
        Assert.Equal(1, one.RBar, 12);
        Assert.Null(one.RayleighP);
        Assert.Null(one.Rao);
        Assert.Null(one.CiHalfWidthDeg);

        var two = OrientationStats.Circular(new[] { 80.0, 100 });
        Assert.Equal(90, two.MeanDeg!.Value, 9);
        Assert.Null(two.RayleighZ);
        Assert.Null(two.Rao);
        Assert.Null(two.KuiperV);
        string line = OrientationStats.SummaryLine(new OrientationReport(two, null));
        Assert.Contains("too few for the tests", line);
        Assert.DoesNotContain("CI", line);
    }

    [Fact]
    public void All_identical()
    {
        var c = OrientationStats.Circular(Enumerable.Repeat(123.0, 10));
        Assert.Equal(123, c.MeanDeg!.Value, 9);
        Assert.Equal(1, c.RBar, 12);
        Assert.Equal(0, c.CircularSdDeg!.Value, 5);
        Assert.Equal(0, c.CiHalfWidthDeg!.Value, 5);
        Assert.Equal(10, c.RayleighZ!.Value, 9);
        Assert.Equal(Math.Exp(Math.Sqrt(41) - 21), c.RayleighP!.Value, 12); // positive, not clamped to 0
        Assert.True(c.RayleighP > 0);
        Assert.Equal(324, c.Rao!.UDeg, 9); // spacings 0 ×9 and 360: ½(9·36 + 324)
        Assert.Equal(0.001, c.Rao.Alpha);
        Assert.True(c.KuiperP < 1e-6);
    }

    [Fact]
    public void Evenly_spaced_has_no_mean_and_tests_find_nothing()
    {
        var c = OrientationStats.Circular(Enumerable.Range(0, 12).Select(i => i * 30.0));
        Assert.True(c.RBar < 1e-9);
        Assert.Null(c.MeanDeg);
        Assert.Null(c.CircularSdDeg);
        Assert.Equal(1, c.RayleighP!.Value, 9);
        Assert.Equal(0, c.Rao!.UDeg, 9);
        Assert.Null(c.Rao.Alpha);
        Assert.Equal(1, c.KuiperP!.Value, 9);
        string line = OrientationStats.SummaryLine(new OrientationReport(c, null));
        Assert.Contains("no mean direction (R̄ = 0)", line);
        Assert.Contains("Rao U = 0.0°, p > 0.10", line);
    }

    [Fact]
    public void Wrap_around_north()
    {
        var c = OrientationStats.Circular(new[] { 350.0, 10, 355, 5, -2 });
        Assert.True(CircDist(c.MeanDeg!.Value, 359.6) < 0.01); // atan2(Σ sin, Σ cos) = −0.403°
        Assert.InRange(c.MeanDeg!.Value, 0, 360);
        Assert.True(c.CiLowDeg > 300);   // the interval crosses north: 35x–00x
        Assert.True(c.CiHighDeg < 30);
        Assert.Contains("95% CI 3", OrientationStats.CiText(c));
        // Same as the data turned by 180°.
        var turned = OrientationStats.Circular(new[] { 170.0, 190, 175, 185, 178 });
        Assert.Equal(c.RBar, turned.RBar, 12);
        Assert.Equal(c.MeanDeg!.Value - 180, turned.MeanDeg!.Value, 9);
    }

    [Fact]
    public void Axial_doubles_the_angles_and_halves_back()
    {
        var az = new[] { 10.0, 190, 20, 200, 15, 195 };
        var dir = OrientationStats.Circular(az);
        Assert.True(dir.RBar < 0.01); // as directions the two ends cancel
        var ax = OrientationStats.Circular(az, axial: true);
        Assert.True(ax.Axial);
        Assert.Equal(15, ax.MeanDeg!.Value, 9);
        Assert.Equal((4 * Math.Cos(10 * Math.PI / 180) + 2) / 6, ax.RBar, 12);
        Assert.Equal(Math.Sqrt(-2 * Math.Log(ax.RBar)) * 180 / Math.PI / 2, ax.CircularSdDeg!.Value, 9);
        Assert.Equal("15.0°/195.0°", OrientationStats.MeanText(ax));
        Assert.StartsWith("n = 6 (axial), mean axis 15.0°/195.0°", OrientationStats.SummaryLine(new OrientationReport(ax, null)));
        Assert.True(ax.RayleighP < 0.05);
        // An axis near north wraps on 0–180.
        var nearNorth = OrientationStats.Circular(new[] { 178.0, 2, 358, 182 }, axial: true);
        Assert.True(Math.Min(nearNorth.MeanDeg!.Value, 180 - nearNorth.MeanDeg!.Value) < 1e-9);
    }

    [Fact]
    public void Declination_statistics()
    {
        var d = OrientationStats.Linear(new[] { (1.0, 0.5), (2.0, 0.5), (3.0, 0.5) })!;
        Assert.Equal(3, d.N);
        Assert.Equal(2, d.Mean, 12);
        Assert.Equal(1, d.Sd, 12);
        Assert.Equal(4.303, d.T975, 3);
        Assert.Equal(2 - 4.30265 / Math.Sqrt(3), d.CiLow, 4);
        Assert.Equal(2, d.WeightedMean, 12);
        Assert.Equal(0.5 / Math.Sqrt(3), d.WeightedSe, 12);
        Assert.Equal(4, d.Mswd!.Value, 9); // (1 + 0 + 1) / 0.25 / 2
        Assert.Equal(2, d.Median);
        Assert.Null(OrientationStats.Linear(Array.Empty<(double, double)>()));
        var one = OrientationStats.Linear(new[] { (-12.0, 0.0) })!;
        Assert.Null(one.Mswd);
        Assert.Equal(1 * Curvigram.MinSigmaDeg, one.WeightedSe, 12); // σ floored as the curvigram's
    }

    [Fact]
    public void Summary_line_reads_like_a_results_sentence()
    {
        var c = OrientationStats.Circular(Zar);
        var r = new OrientationReport(c, OrientationStats.Linear(new[] { (-12.25, 0.5), (-10.0, 0.5), (-14.5, 0.5) }));
        string line = r.Summary;
        Assert.StartsWith("n = 8, mean az 99.0° (95% CI ", line);
        Assert.Contains(", R̄ = 0.83, circular SD ", line);
        Assert.Contains("; Rayleigh z = 5.45, p = 0.002; Rao U = 206.0°, p < 0.01; Kuiper V = ", line);
        Assert.Contains("; declination mean −12.3° (SD 2.3°, 95% CI ", line);
        Assert.EndsWith(".", line);
        Assert.Equal("p < 0.001", OrientationStats.PText(0.0004));
        Assert.Equal("p = 0.42", OrientationStats.PText(0.4234));
        string methods = OrientationStats.MethodsText(r);
        Assert.Contains("Russell and Levitin 1995", methods);
        Assert.Contains("Fisher advises it for n ≥ 25", methods);
        Assert.EndsWith(line, methods);
        string csv = OrientationStats.ToCsv(r, "Selection: x.");
        Assert.StartsWith("statistic,value,note\nn,8,\ndata,directional,\nmean_azimuth_deg,98.98", csv);
        Assert.Contains("\nrao_u_deg,206,", csv);
        Assert.Contains("\nrao_p,< 0.01,\"Russell and Levitin 1995 Table II, row n = 8\"\n", csv);
        Assert.Contains("\nselection,,Selection: x.\n", csv);
    }

    [Fact]
    public void Rose_counts_svg_and_equal_area()
    {
        var counts = OrientationStats.RoseCounts(new[] { 5.0, 7, 95, 359 }, 10, axial: false);
        Assert.Equal(36, counts.Length);
        Assert.Equal(2, counts[0]);
        Assert.Equal(1, counts[9]);
        Assert.Equal(1, counts[35]);
        var axial = OrientationStats.RoseCounts(new[] { 5.0 }, 15, axial: true);
        Assert.Equal(24, axial.Length);
        Assert.Equal(1, axial[0]);
        Assert.Equal(1, axial[12]); // 185° as well

        var data = new[] { 5.0, 6, 7, 8, 95 };
        var stats = OrientationStats.Circular(data);
        string ea = OrientationStats.RoseSvg(data, 10, equalArea: true, stats);
        string lin = OrientationStats.RoseSvg(data, 10, equalArea: false, stats);
        Assert.StartsWith("<svg", ea);
        Assert.Equal(2, ea.Split("<path d=\"M160 160").Length - 1); // two petals
        // The bin with 1 of a largest 4: radius 120·√(1/4) = 60 equal-area, 120/4 = 30 linear.
        Assert.Contains("A60 60 0 0 1", ea);
        Assert.Contains("A30 30 0 0 1", lin);
        Assert.Contains("equal-area", ea);
    }

    [Fact]
    public void Declination_histogram_marks_the_epoch_lines()
    {
        var epoch = Curvigram.AtEpoch(new SkyTime(AstroCalendar.UtDays(new CalendarDate(-2500, 7, 1, 0, 0, 0, CalendarKind.Julian))), Array.Empty<CatalogStar>());
        var lines = Curvigram.Lines(epoch, 52, 0.5, DiscLimb.Centre, moonAsSeen: true, moonGeocentric: false);
        string svg = OrientationStats.DeclinationHistogramSvg(new[] { -24.0, -23.5, 0.2, 23.9 }, 2, lines);
        Assert.Contains("June solstice", svg);
        Assert.Contains("Equinox", svg);
        Assert.Contains("Major standstill N", svg);
        Assert.Equal(3, svg.Split("<rect x=").Length - 2); // frame + 3 bars (−24 and −23.5 share a bin)
    }

    // ------------------------------------------------------------------ a survey set

    private static Measurement M(double az, string note = "") =>
        Measurements.Reduce(new SkyTime(9473.25), Site, "Hut circle", az, 0.5, 1.0, 0.25, "manual", note);

    private static SurveySetView View(bool exclude, SurveyRules? rules = null, DateTimeOffset? written = null)
    {
        var set = SurveySets.Create("Valley huts", rules ?? new SurveyRules { StructureType = "every hut" }, written ?? T0, "s1");
        var log = new List<Measurement> { M(300, "outside") };
        for (int i = 0; i < 6; i++) log.Add(SurveySets.Join(M(80 + 5 * i, $"Hut {i + 1}"), set, T0.AddHours(1 + i)));
        if (exclude)
        {
            var r = SurveySets.Exclude(set, log[1], "robbed out", T0.AddDays(1), out _)!.Value;
            set = r.Set; log[1] = r.Measurement;
        }
        return SurveySets.View(set, log);
    }

    [Fact]
    public void Survey_set_statistics_use_the_included_sightlines_and_report_the_selection()
    {
        var v = View(exclude: true);
        var r = OrientationStats.ForSurveySet(v);
        Assert.Equal(5, r.Azimuth.N);
        Assert.Equal(95, r.Azimuth.MeanDeg!.Value, 6); // 85, 90, 95, 100, 105
        Assert.Equal(5, r.Declination!.N);
        Assert.Equal(v.Included.Average(m => m.DeclinationDeg), r.Declination.Mean, 9);
        Assert.Equal("Selection: Rules written before the first sightline; 6 measured, 1 excluded (robbed out); set still open.", OrientationStats.SelectionNote(v));
        Assert.Equal("Selection: No inclusion rules were written down; 6 measured, none excluded; set still open.",
            OrientationStats.SelectionNote(View(false, new SurveyRules())));
        Assert.StartsWith("Selection: Rules written after the first sightline was measured;",
            OrientationStats.SelectionNote(View(false, written: T0.AddDays(2))));
    }

    [Fact]
    public void Exports_carry_the_statistics_without_changing_the_rest()
    {
        var v = View(exclude: false);
        string json = SurveySetExport.ToGeoJson(v, new FieldSite("Valley", 52, -1.5, 100), 1000, T0);
        using var doc = JsonDocument.Parse(json);
        var st = doc.RootElement.GetProperty("astrotool").GetProperty("surveySet").GetProperty("orientationStatistics");
        Assert.Equal(6, st.GetProperty("n").GetInt32());
        Assert.Equal("directional", st.GetProperty("data").GetString());
        Assert.Equal(92.5, st.GetProperty("meanDeg").GetDouble(), 3);
        Assert.StartsWith("n = 6, mean az 92.5°", st.GetProperty("summary").GetString());
        Assert.Equal(6, st.GetProperty("declination").GetProperty("n").GetInt32());

        var axial = OrientationStats.ForSurveySet(v, axial: true);
        using var doc2 = JsonDocument.Parse(SurveySetExport.ToGeoJson(v, null, 1000, T0, axial));
        Assert.Equal("axial", doc2.RootElement.GetProperty("astrotool").GetProperty("surveySet").GetProperty("orientationStatistics").GetProperty("data").GetString());

        string plain = MethodsParagraph.Write(v, "1", DeltaTModel.EspenakMeeus);
        string with = MethodsParagraph.Write(v, "1", DeltaTModel.EspenakMeeus, OrientationStats.ForSurveySet(v));
        Assert.StartsWith(plain + " Azimuths were summarised as directional data", with);
        Assert.EndsWith(OrientationStats.ForSurveySet(v).Summary, with);
    }
}
