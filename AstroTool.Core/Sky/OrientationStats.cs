using System.Globalization;
using System.Text;

namespace AstroTool.Core.Sky;

/// <summary>
/// Rao's spacing test result: U in degrees, the row of the critical-value table used (the largest tabulated n not above
/// the sample's: conservative), that row's critical values at α = 0.001, 0.01, 0.05, 0.10, and the smallest of those
/// α at which U is significant (null: p &gt; 0.10).
/// </summary>
public sealed record RaoSpacing(double UDeg, int TableN, IReadOnlyList<double> Critical, double? Alpha);

/// <summary>
/// Circular statistics of a set of azimuths (DECISIONS 2026-12-18 "Orientation statistics (W37)"). For axial data
/// (<see cref="Axial"/>) every statistic is of the doubled angles; <see cref="MeanDeg"/>, the circular standard
/// deviation and the confidence interval are halved back (an axis 0–180°, read also as its opposite), while
/// <see cref="RBar"/> and the tests are those of the doubled angles. Null fields: not defined for these data or too
/// few values.
/// </summary>
public sealed record CircularStatistics
{
    public int N { get; init; }
    public bool Axial { get; init; }
    /// <summary>Mean direction (axial: mean axis 0–180°); null when R̄ is zero (no mean direction).</summary>
    public double? MeanDeg { get; init; }
    /// <summary>Mean resultant length R̄, 0–1.</summary>
    public double RBar { get; init; }
    /// <summary>Circular standard deviation √(−2 ln R̄) (Mardia and Jupp 2000), degrees; null when R̄ = 0.</summary>
    public double? CircularSdDeg { get; init; }
    /// <summary>Circular standard error σ̂ = √[(1 − ρ̂₂)/(2nR̄²)] (Fisher 1993), degrees.</summary>
    public double? StandardErrorDeg { get; init; }
    /// <summary>Half-width of the 95 % confidence interval of the mean, arcsin(1.96 σ̂) (Fisher 1993); null when
    /// 1.96 σ̂ ≥ 1 (the interval is the whole circle) or n &lt; 2.</summary>
    public double? CiHalfWidthDeg { get; init; }
    public double? RayleighZ { get; init; }
    public double? RayleighP { get; init; }
    public RaoSpacing? Rao { get; init; }
    /// <summary>Kuiper's V and its p from Stephens's (1970) modified statistic; null below <see cref="OrientationStats.KuiperMinN"/>.</summary>
    public double? KuiperV { get; init; }
    public double? KuiperP { get; init; }

    public double? CiLowDeg => MeanDeg is { } m && CiHalfWidthDeg is { } h ? OrientationStats.Wrap(m - h, Axial ? 180 : 360) : null;
    public double? CiHighDeg => MeanDeg is { } m && CiHalfWidthDeg is { } h ? OrientationStats.Wrap(m + h, Axial ? 180 : 360) : null;
    /// <summary>Fisher (1993) advises the large-sample interval for n ≥ 25; below that it is approximate.</summary>
    public bool CiLargeSample => N >= 25;
}

/// <summary>Statistics of declinations, an ordinary linear quantity, each with its ± (as one σ).</summary>
public sealed record LinearStatistics(int N, double Mean, double Sd, double Se, double T975, double CiLow, double CiHigh,
    double WeightedMean, double WeightedSe, double? Mswd, double Median, double Min, double Max);

/// <summary>A survey set's (or any list's) orientation statistics: azimuths, declinations and the plain-English line.</summary>
public sealed record OrientationReport(CircularStatistics Azimuth, LinearStatistics? Declination)
{
    public string Summary => OrientationStats.SummaryLine(this);
}

/// <summary>
/// Standard reportable orientation statistics for a group of measured structures: circular statistics of the azimuths
/// (mean direction, R̄, circular standard deviation, 95 % confidence interval, Rayleigh, Rao's spacing and Kuiper's
/// tests of uniformity, optionally for axial data), linear statistics of the declinations, a rose diagram and a
/// declination histogram (plain SVG), and the summary line and methods sentence for a paper. Declinations and their σ
/// come from <see cref="Curvigram.Reduce"/>, as the curvigram's.
/// </summary>
public static class OrientationStats
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private const double Rad = Math.PI / 180;
    private const double Z975 = 1.959963984540054;

    /// <summary>Fewest values for the Rayleigh test (and the confidence interval to be shown at all).</summary>
    public const int RayleighMinN = 3;
    /// <summary>Fewest values for Rao's spacing test (the table starts at 4).</summary>
    public const int RaoMinN = 4;
    /// <summary>Fewest values for Kuiper's test: our conservative choice, the p-value being asymptotic.</summary>
    public const int KuiperMinN = 8;

    /// <summary>The α levels of <see cref="RaoTable"/>'s columns.</summary>
    public static readonly double[] RaoAlphas = { 0.001, 0.01, 0.05, 0.10 };

    /// <summary>
    /// Critical values of Rao's spacing U (degrees) at α = 0.001, 0.01, 0.05, 0.10: Russell and Levitin (1995), "An
    /// expanded table of probability values for Rao's spacing test", Communications in Statistics – Simulation and
    /// Computation 24(4): 879–888, Table II, as carried by pycircstat and the R package circular.
    /// </summary>
    public static readonly (int N, double C001, double C01, double C05, double C10)[] RaoTable =
    {
        (4, 247.32, 221.14, 186.45, 168.02), (5, 245.19, 211.93, 183.44, 168.66), (6, 236.81, 206.79, 180.65, 166.30),
        (7, 229.46, 202.55, 177.83, 165.05), (8, 224.41, 198.46, 175.68, 163.56), (9, 219.52, 195.27, 173.68, 162.36),
        (10, 215.44, 192.37, 171.98, 161.23), (11, 211.87, 189.88, 170.45, 160.24), (12, 208.69, 187.66, 169.09, 159.33),
        (13, 205.87, 185.68, 167.87, 158.50), (14, 203.33, 183.90, 166.76, 157.75), (15, 201.04, 182.28, 165.75, 157.06),
        (16, 198.96, 180.81, 164.83, 156.43), (17, 197.05, 179.46, 163.98, 155.84), (18, 195.29, 178.22, 163.20, 155.29),
        (19, 193.67, 177.08, 162.47, 154.78), (20, 192.17, 176.01, 161.79, 154.31), (21, 190.78, 175.02, 161.16, 153.86),
        (22, 189.47, 174.10, 160.56, 153.44), (23, 188.25, 173.23, 160.01, 153.05), (24, 187.11, 172.41, 159.48, 152.68),
        (25, 186.03, 171.64, 158.99, 152.32), (26, 185.01, 170.92, 158.52, 151.99), (27, 184.05, 170.23, 158.07, 151.67),
        (28, 183.14, 169.58, 157.65, 151.37), (29, 182.28, 168.96, 157.25, 151.08), (30, 181.45, 168.38, 156.87, 150.80),
        (35, 177.88, 165.81, 155.19, 149.59), (40, 174.99, 163.73, 153.82, 148.60), (45, 172.58, 162.00, 152.68, 147.76),
        (50, 170.54, 160.53, 151.70, 147.05), (75, 163.60, 155.49, 148.34, 144.56), (100, 159.45, 152.46, 146.29, 143.03),
        (150, 154.51, 148.84, 143.83, 141.18), (200, 151.56, 146.67, 142.35, 140.06), (300, 148.06, 144.09, 140.57, 138.71),
        (400, 145.96, 142.54, 139.50, 137.89), (500, 144.54, 141.48, 138.77, 137.33), (600, 143.48, 140.70, 138.23, 136.91),
        (700, 142.66, 140.09, 137.80, 136.59), (800, 142.00, 139.60, 137.46, 136.33), (900, 141.45, 139.19, 137.18, 136.11),
        (1000, 140.99, 138.84, 136.94, 135.92),
    };

    internal static double Wrap(double x, double period) => ((x % period) + period) % period;

    // ---------------------------------------------------------------- circular

    /// <summary>Circular statistics of azimuths in degrees (any range; wrapped to 0–360). With <paramref name="axial"/>
    /// the angles are doubled first (structures without a known front).</summary>
    public static CircularStatistics Circular(IEnumerable<double> azimuthsDeg, bool axial = false)
    {
        int k = axial ? 2 : 1;
        var a = azimuthsDeg.Where(double.IsFinite).Select(x => Wrap(k * x, 360)).ToArray();
        int n = a.Length;
        if (n == 0) return new CircularStatistics { N = 0, Axial = axial };
        double c = 0, s = 0;
        foreach (var x in a) { c += Math.Cos(x * Rad); s += Math.Sin(x * Rad); }
        double rbar = Math.Min(1, Math.Sqrt(c * c + s * s) / n);
        bool hasMean = rbar > 1e-9;
        double mean = hasMean ? Wrap(Math.Atan2(s, c) / Rad, 360) : double.NaN;

        double? sd = null, se = null, half = null;
        if (hasMean)
        {
            sd = Math.Sqrt(-2 * Math.Log(rbar)) / Rad / k;
            if (n >= 2)
            {
                double rho2 = a.Sum(x => Math.Cos(2 * (x - mean) * Rad)) / n;
                double sigma = Math.Sqrt(Math.Max(0, 1 - rho2) / (2 * n * rbar * rbar)); // radians, of the (doubled) angles
                se = sigma / Rad / k;
                if (Z975 * sigma < 1) half = Math.Asin(Z975 * sigma) / Rad / k;
            }
        }

        double? z = null, p = null;
        if (n >= RayleighMinN)
        {
            z = n * rbar * rbar;
            p = RayleighP(n, rbar);
        }
        double? v = null, vp = null;
        if (n >= KuiperMinN) (v, vp) = Kuiper(a);
        return new CircularStatistics
        {
            N = n, Axial = axial, MeanDeg = hasMean ? mean / k : null, RBar = rbar, CircularSdDeg = sd,
            StandardErrorDeg = se, CiHalfWidthDeg = half, RayleighZ = z, RayleighP = p,
            Rao = n >= RaoMinN ? Rao(a) : null, KuiperV = v, KuiperP = vp,
        };
    }

    /// <summary>
    /// The Rayleigh test's p for n values with mean resultant length R̄: P ≈ exp[√(1 + 4n + 4(n² − R²)) − (1 + 2n)],
    /// R = nR̄ (Zar 1999, Biostatistical Analysis 4th ed. p. 617, after Greenwood and Durand 1955): the small-sample
    /// corrected approximation; unlike the series in exp(−Z) it never goes negative.
    /// </summary>
    public static double RayleighP(int n, double rbar)
    {
        double r = n * rbar;
        double p = Math.Exp(Math.Sqrt(1 + 4.0 * n + 4 * ((double)n * n - r * r)) - (1 + 2.0 * n));
        return Math.Clamp(p, 0, 1);
    }

    /// <summary>Rao's spacing test of angles in degrees (0–360): U = ½ Σ |Tᵢ − 360/n| over the n spacings, the
    /// wrap-around one included (Batschelet 1981; Rao 1976).</summary>
    public static RaoSpacing Rao(IReadOnlyList<double> anglesDeg)
    {
        var a = anglesDeg.Select(x => Wrap(x, 360)).OrderBy(x => x).ToArray();
        int n = a.Length;
        double lambda = 360.0 / n, sum = 0;
        for (int i = 0; i < n; i++)
        {
            double t = i < n - 1 ? a[i + 1] - a[i] : 360 - a[n - 1] + a[0];
            sum += Math.Abs(t - lambda);
        }
        double u = sum / 2;
        var row = RaoTable.LastOrDefault(r => r.N <= n);
        if (row.N == 0) return new RaoSpacing(u, 0, Array.Empty<double>(), null);
        var crit = new[] { row.C001, row.C01, row.C05, row.C10 };
        double? alpha = null;
        for (int j = 0; j < crit.Length; j++) if (u > crit[j]) { alpha = RaoAlphas[j]; break; }
        return new RaoSpacing(u, row.N, crit, alpha);
    }

    /// <summary>Kuiper's V of angles in degrees against the uniform distribution on the circle, and its p from
    /// Stephens's (1970) modified V* = V(√n + 0.155 + 0.24/√n) and the asymptotic distribution
    /// Q(λ) = 2 Σ (4j²λ² − 1) exp(−2j²λ²) (Kuiper 1960; Press et al., Numerical Recipes 3rd ed. §14.3.4).</summary>
    public static (double V, double P) Kuiper(IReadOnlyList<double> anglesDeg)
    {
        var u = anglesDeg.Select(x => Wrap(x, 360) / 360).OrderBy(x => x).ToArray();
        int n = u.Length;
        double dPlus = 0, dMinus = 0;
        for (int i = 0; i < n; i++)
        {
            dPlus = Math.Max(dPlus, (i + 1.0) / n - u[i]);
            dMinus = Math.Max(dMinus, u[i] - (double)i / n);
        }
        double v = dPlus + dMinus;
        double sq = Math.Sqrt(n);
        return (v, KuiperQ(v * (sq + 0.155 + 0.24 / sq)));
    }

    /// <summary>The asymptotic upper tail of Kuiper's statistic, Q(λ) = 2 Σⱼ (4j²λ² − 1) exp(−2j²λ²) (1 below λ = 0.4,
    /// where the sum is 1 to many places).</summary>
    public static double KuiperQ(double lambda)
    {
        if (lambda < 0.4) return 1;
        double sum = 0, l2 = lambda * lambda;
        for (int j = 1; j <= 100; j++)
        {
            double term = (4.0 * j * j * l2 - 1) * Math.Exp(-2.0 * j * j * l2);
            sum += term;
            if (Math.Abs(term) < 1e-12 * Math.Abs(sum) && j > 2) break;
        }
        return Math.Clamp(2 * sum, 0, 1);
    }

    // ---------------------------------------------------------------- linear

    /// <summary>Statistics of values each with a ± (one σ, floored at <see cref="Curvigram.MinSigmaDeg"/> for the
    /// weights): mean, sample SD, standard error, 95 % interval of the mean from Student's t, the inverse-variance weighted
    /// mean and its standard error, the MSWD (reduced χ², n ≥ 2: above 1 the scatter is larger than the ± explain),
    /// median and range. Null for no values.</summary>
    public static LinearStatistics? Linear(IEnumerable<(double Value, double Sigma)> values)
    {
        var v = values.Where(x => double.IsFinite(x.Value)).ToArray();
        int n = v.Length;
        if (n == 0) return null;
        double mean = v.Average(x => x.Value);
        double sd = n > 1 ? Math.Sqrt(v.Sum(x => (x.Value - mean) * (x.Value - mean)) / (n - 1)) : 0;
        double se = sd / Math.Sqrt(n);
        double t = n > 1 ? StudentTQuantile(0.975, n - 1) : double.NaN;
        double half = n > 1 ? t * se : double.NaN;
        double sw = 0, swx = 0;
        foreach (var (x, s) in v)
        {
            double sig = Math.Max(Curvigram.MinSigmaDeg, double.IsFinite(s) ? Math.Abs(s) : 0);
            double w = 1 / (sig * sig);
            sw += w; swx += w * x;
        }
        double wmean = swx / sw;
        double? mswd = null;
        if (n > 1)
        {
            double chi = 0;
            foreach (var (x, s) in v)
            {
                double sig = Math.Max(Curvigram.MinSigmaDeg, double.IsFinite(s) ? Math.Abs(s) : 0);
                chi += (x - wmean) * (x - wmean) / (sig * sig);
            }
            mswd = chi / (n - 1);
        }
        var sorted = v.Select(x => x.Value).OrderBy(x => x).ToArray();
        double median = n % 2 == 1 ? sorted[n / 2] : (sorted[n / 2 - 1] + sorted[n / 2]) / 2;
        return new LinearStatistics(n, mean, sd, se, t, mean - half, mean + half, wmean, 1 / Math.Sqrt(sw), mswd, median,
            sorted[0], sorted[^1]);
    }

    /// <summary>Student's t quantile (bisection on the distribution function through the regularized incomplete beta,
    /// Press et al., Numerical Recipes 3rd ed. §6.4 and §6.14).</summary>
    public static double StudentTQuantile(double p, int df)
    {
        if (df < 1) return double.NaN;
        if (p == 0.5) return 0;
        if (p < 0.5) return -StudentTQuantile(1 - p, df);
        double lo = 0, hi = 1;
        while (StudentTCdf(hi, df) < p) hi *= 2;
        for (int i = 0; i < 200 && hi - lo > 1e-12 * Math.Max(1, hi); i++)
        {
            double mid = (lo + hi) / 2;
            if (StudentTCdf(mid, df) < p) lo = mid; else hi = mid;
        }
        return (lo + hi) / 2;
    }

    /// <summary>P(T ≤ t) for Student's t with <paramref name="df"/> degrees of freedom.</summary>
    public static double StudentTCdf(double t, int df)
    {
        double x = df / (df + t * t);
        double tail = 0.5 * IncompleteBeta(df / 2.0, 0.5, x);
        return t >= 0 ? 1 - tail : tail;
    }

    private static double IncompleteBeta(double a, double b, double x)
    {
        if (x <= 0) return 0;
        if (x >= 1) return 1;
        double front = Math.Exp(LogGamma(a + b) - LogGamma(a) - LogGamma(b) + a * Math.Log(x) + b * Math.Log(1 - x));
        return x < (a + 1) / (a + b + 2) ? front * BetaCf(a, b, x) / a : 1 - front * BetaCf(b, a, 1 - x) / b;
    }

    private static double BetaCf(double a, double b, double x)
    {
        const double tiny = 1e-300;
        double qab = a + b, qap = a + 1, qam = a - 1, c = 1, d = 1 - qab * x / qap;
        if (Math.Abs(d) < tiny) d = tiny;
        d = 1 / d;
        double h = d;
        for (int m = 1; m <= 300; m++)
        {
            int m2 = 2 * m;
            double aa = m * (b - m) * x / ((qam + m2) * (a + m2));
            d = 1 + aa * d; if (Math.Abs(d) < tiny) d = tiny;
            c = 1 + aa / c; if (Math.Abs(c) < tiny) c = tiny;
            d = 1 / d; h *= d * c;
            aa = -(a + m) * (qab + m) * x / ((a + m2) * (qap + m2));
            d = 1 + aa * d; if (Math.Abs(d) < tiny) d = tiny;
            c = 1 + aa / c; if (Math.Abs(c) < tiny) c = tiny;
            d = 1 / d;
            double del = d * c;
            h *= del;
            if (Math.Abs(del - 1) < 1e-15) break;
        }
        return h;
    }

    private static double LogGamma(double x)
    {
        // Lanczos (g = 7, n = 9).
        double[] g = { 0.99999999999980993, 676.5203681218851, -1259.1392167224028, 771.32342877765313,
            -176.61503916999185, 12.507343278686905, -0.13857109526572012, 9.9843695780195716e-6, 1.5056327351493116e-7 };
        if (x < 0.5) return Math.Log(Math.PI / Math.Abs(Math.Sin(Math.PI * x))) - LogGamma(1 - x);
        x -= 1;
        double sum = g[0];
        for (int i = 1; i < 9; i++) sum += g[i] / (x + i);
        double t = x + 7.5;
        return 0.5 * Math.Log(2 * Math.PI) + (x + 0.5) * Math.Log(t) - t + Math.Log(sum);
    }

    // ---------------------------------------------------------------- a survey set

    /// <summary>The statistics of a survey set's included sightlines (excluded ones are not analysed): true azimuths,
    /// and declinations with the σ the curvigram gives them.</summary>
    public static OrientationReport ForSurveySet(SurveySetView v, bool axial = false) =>
        For(v.Included, axial);

    /// <summary>The statistics of these sightlines.</summary>
    public static OrientationReport For(IEnumerable<Measurement> sightlines, bool axial = false)
    {
        var list = sightlines.ToList();
        var circ = Circular(list.Select(m => m.AzimuthDeg), axial);
        var lin = Linear(list.Select(m => (m.DeclinationDeg, Curvigram.Reduce(Curvigram.FromMeasurement(m, "")).SigmaDeg)));
        return new OrientationReport(circ, lin);
    }

    /// <summary>
    /// The selection guard shown next to the statistics: whether the rules were written before the first sightline,
    /// amended, and how many were excluded. A significance test means little on a hand-picked set.
    /// </summary>
    public static string SelectionNote(SurveySetView v)
    {
        var set = v.Set;
        var parts = new List<string>();
        if (set.Rules.Count == 0 || set.Rules[0].Rules.IsBlank) parts.Add("no inclusion rules were written down");
        else if (v.FirstJoinedUtc is { } f)
            parts.Add(set.Rules[0].WrittenUtc <= f ? "rules written before the first sightline" : "rules written after the first sightline was measured");
        if (set.Rules.Count > 1) parts.Add($"rules amended {(set.Rules.Count - 1).ToString(Inv)}×");
        parts.Add(SurveySets.CountLine(v));
        parts.Add(set.IsClosed ? "set closed" : "set still open");
        string s = string.Join("; ", parts);
        return "Selection: " + char.ToUpperInvariant(s[0]) + s[1..] + ".";
    }

    // ---------------------------------------------------------------- text

    private static string D1(double x) => x.ToString("0.0", Inv);
    private static string Signed(double x) => (x < 0 ? "−" : "+") + Math.Abs(x).ToString("0.0", Inv);

    /// <summary>"p &lt; 0.001", "p = 0.012", "p = 0.42".</summary>
    public static string PText(double p) => p < 0.001 ? "p < 0.001" : p < 0.1 ? "p = " + p.ToString("0.000", Inv) : "p = " + p.ToString("0.00", Inv);

    /// <summary>Rao's p as the table gives it: "p &lt; 0.01", or "p &gt; 0.10".</summary>
    public static string RaoPText(RaoSpacing r) => r.Alpha is { } a ? "p < " + a.ToString(a < 0.1 ? "0.###" : "0.00", Inv) : "p > 0.10";

    /// <summary>The mean as written: "97.4°", or for an axis "17.4°/197.4°".</summary>
    public static string MeanText(CircularStatistics c) => c.MeanDeg is not { } m ? "undefined"
        : c.Axial ? $"{D1(m)}°/{D1(m + 180)}°" : $"{D1(m)}°";

    /// <summary>"95% CI 91.2–103.6°", "95% CI undefined".</summary>
    public static string CiText(CircularStatistics c) => c.CiLowDeg is { } lo && c.CiHighDeg is { } hi
        ? $"95% CI {D1(lo)}–{D1(hi)}°" : "95% CI undefined";

    /// <summary>
    /// The results line for a paper: "n = 23, mean az 97.4° (95% CI 91.2–103.6°), R̄ = 0.81, circular SD 37.2°; Rayleigh
    /// z = 15.08, p &lt; 0.001; Rao U = 182.3°, p &lt; 0.01; Kuiper V = 0.512, p &lt; 0.001; declination mean −12.3° (SD 8.1°,
    /// 95% CI −15.8° to −8.8°)".
    /// </summary>
    public static string SummaryLine(OrientationReport r)
    {
        var c = r.Azimuth;
        if (c.N == 0) return "n = 0: no sightlines to analyse.";
        var sb = new StringBuilder();
        sb.Append(Inv, $"n = {c.N}{(c.Axial ? " (axial)" : "")}");
        if (c.MeanDeg is null) sb.Append(", no mean direction (R̄ = 0)");
        else
        {
            sb.Append(c.Axial ? ", mean axis " : ", mean az ").Append(MeanText(c));
            if (c.N >= RayleighMinN) sb.Append(" (").Append(CiText(c)).Append(')');
            sb.Append(", R̄ = ").Append(c.RBar.ToString("0.00", Inv));
            if (c.CircularSdDeg is { } sd && c.N >= 2) sb.Append(", circular SD ").Append(D1(sd)).Append('°');
        }
        if (c.RayleighZ is { } z && c.RayleighP is { } p) sb.Append("; Rayleigh z = ").Append(z.ToString("0.00", Inv)).Append(", ").Append(PText(p));
        else sb.Append(Inv, $"; too few for the tests (Rayleigh needs {RayleighMinN}, Rao {RaoMinN})");
        if (c.Rao is { } rao) sb.Append("; Rao U = ").Append(D1(rao.UDeg)).Append("°, ").Append(RaoPText(rao));
        if (c.KuiperV is { } v && c.KuiperP is { } vp) sb.Append("; Kuiper V = ").Append(v.ToString("0.000", Inv)).Append(", ").Append(PText(vp));
        if (r.Declination is { } d)
        {
            sb.Append("; declination mean ").Append(Signed(d.Mean)).Append('°');
            if (d.N > 1) sb.Append(" (SD ").Append(D1(d.Sd)).Append("°, 95% CI ").Append(Signed(d.CiLow)).Append("° to ").Append(Signed(d.CiHigh)).Append("°)");
        }
        return sb.Append('.').ToString();
    }

    /// <summary>The methods-and-results sentences for the survey set's methods paragraph: which statistics, from
    /// which sources, then <see cref="SummaryLine"/>.</summary>
    public static string MethodsText(OrientationReport r)
    {
        var c = r.Azimuth;
        string data = c.Axial
            ? "as axial data (orientations without a known front: angles doubled, the mean axis, circular standard deviation and interval halved back; R̄ and the tests are of the doubled angles)"
            : "as directional data";
        string ci = c.CiLargeSample ? "" : " (Fisher advises it for n ≥ 25; with fewer it is approximate)";
        return $"Azimuths were summarised {data} with the mean direction and mean resultant length R̄ and the circular standard deviation √(−2 ln R̄) (Mardia and Jupp 2000), "
             + $"a 95% confidence interval of the mean from the circular standard error (Fisher 1993, large-sample interval{ci}), "
             + "and tested against uniformity with the Rayleigh test (p from the small-sample approximation in Zar 1999, after Greenwood and Durand 1955), "
             + "Rao's spacing test (critical values of Russell and Levitin 1995)"
             + (c.KuiperV is null ? "" : " and Kuiper's test (Stephens's 1970 modified statistic)")
             + "; declinations by their mean, standard deviation and Student's t interval, and the mean weighted by 1/σ². "
             + "Results: " + SummaryLine(r);
    }

    /// <summary>The statistics as CSV (statistic, value, note), numbers in plain invariant form.</summary>
    public static string ToCsv(OrientationReport r, string? selection = null)
    {
        var c = r.Azimuth;
        var sb = new StringBuilder("statistic,value,note\n");
        void Row(string k, double? v, string note = "", string fmt = "0.####")
        {
            sb.Append(k).Append(',').Append(v is { } x && double.IsFinite(x) ? x.ToString(fmt, Inv) : "").Append(',').Append(Csv(note)).Append('\n');
        }
        Row("n", c.N);
        sb.Append("data,").Append(c.Axial ? "axial" : "directional").Append(",\n");
        Row(c.Axial ? "mean_axis_deg" : "mean_azimuth_deg", c.MeanDeg, c.Axial ? "axis; also read +180" : "");
        Row("rbar", c.RBar, c.Axial ? "of the doubled angles" : "mean resultant length");
        Row("circular_sd_deg", c.CircularSdDeg, "sqrt(-2 ln Rbar), Mardia and Jupp 2000");
        Row("circular_se_deg", c.StandardErrorDeg, "Fisher 1993");
        Row("ci95_low_deg", c.CiLowDeg, c.CiLargeSample ? "Fisher 1993 large-sample" : "Fisher 1993 large-sample; approximate for n < 25");
        Row("ci95_high_deg", c.CiHighDeg);
        Row("rayleigh_z", c.RayleighZ, "n Rbar^2");
        Row("rayleigh_p", c.RayleighP, "Zar 1999 approximation (Greenwood and Durand 1955)", "0.######");
        Row("rao_u_deg", c.Rao?.UDeg);
        sb.Append("rao_p,").Append(c.Rao is { } rao ? Csv(RaoPText(rao).Replace("p ", "")) : "").Append(',')
          .Append(c.Rao is { } rr ? Csv($"Russell and Levitin 1995 Table II, row n = {rr.TableN.ToString(Inv)}") : "").Append('\n');
        Row("kuiper_v", c.KuiperV);
        Row("kuiper_p", c.KuiperP, "Stephens 1970 modified V*, asymptotic", "0.######");
        if (r.Declination is { } d)
        {
            Row("dec_n", d.N);
            Row("dec_mean_deg", d.Mean);
            Row("dec_sd_deg", d.Sd);
            Row("dec_ci95_low_deg", d.N > 1 ? d.CiLow : null, "Student's t");
            Row("dec_ci95_high_deg", d.N > 1 ? d.CiHigh : null);
            Row("dec_weighted_mean_deg", d.WeightedMean, "weights 1/sigma^2");
            Row("dec_weighted_se_deg", d.WeightedSe);
            Row("dec_mswd", d.Mswd, "reduced chi-square about the weighted mean");
            Row("dec_median_deg", d.Median);
            Row("dec_min_deg", d.Min);
            Row("dec_max_deg", d.Max);
        }
        sb.Append("summary,,").Append(Csv(SummaryLine(r))).Append('\n');
        if (selection != null) sb.Append("selection,,").Append(Csv(selection)).Append('\n');
        return sb.ToString();
    }

    private static string Csv(string s) => s.IndexOfAny(new[] { ',', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;

    // ---------------------------------------------------------------- figures

    /// <summary>Counts per bin of <paramref name="binDeg"/> from 0° (axial: each value counted at both ends).</summary>
    public static int[] RoseCounts(IEnumerable<double> azimuthsDeg, double binDeg, bool axial)
    {
        int bins = (int)Math.Round(360 / binDeg);
        var counts = new int[bins];
        foreach (var a in azimuthsDeg.Where(double.IsFinite))
        {
            counts[(int)(Wrap(a, 360) / binDeg) % bins]++;
            if (axial) counts[(int)(Wrap(a + 180, 360) / binDeg) % bins]++;
        }
        return counts;
    }

    /// <summary>
    /// A rose diagram of azimuths (north up, clockwise), bins of <paramref name="binDeg"/> from 0°. With
    /// <paramref name="equalArea"/> a petal's radius goes as the square root of its count, so its area is proportional
    /// to the count (Fisher 1993 §2.2); otherwise the radius is proportional (which overstates the larger bins). The
    /// mean direction is drawn with length R̄.
    /// </summary>
    public static string RoseSvg(IReadOnlyList<double> azimuthsDeg, double binDeg, bool equalArea, CircularStatistics stats)
    {
        const double size = 320, cx = 160, cy = 160, rmax = 120;
        var counts = RoseCounts(azimuthsDeg, binDeg, stats.Axial);
        int max = Math.Max(1, counts.Max());
        double Radius(double count) => rmax * (equalArea ? Math.Sqrt(count / max) : count / max);
        (double X, double Y) P(double az, double r) => (cx + r * Math.Sin(az * Rad), cy - r * Math.Cos(az * Rad));

        var sb = new StringBuilder();
        sb.Append(Inv, $"<svg class=\"path-sketch\" viewBox=\"0 0 {size} {size}\" role=\"img\" aria-label=\"Rose diagram of azimuths, {binDeg}° bins{(equalArea ? ", equal-area" : "")}\">");
        // Rings at a quarter, half, three quarters and all of the largest count, labelled with the count.
        foreach (var f in new[] { 0.25, 0.5, 0.75, 1.0 })
        {
            double r = Radius(f * max);
            sb.Append(Inv, $"<circle cx=\"{cx}\" cy=\"{cy}\" r=\"{F(r)}\" fill=\"none\" stroke=\"#22314d\"/>");
            sb.Append(Inv, $"<text x=\"{F(cx + 3)}\" y=\"{F(cy - r - 2)}\" fill=\"#8fa6c6\" font-size=\"9\">{(f * max).ToString("0.#", Inv)}</text>");
        }
        for (int az = 0; az < 360; az += 30)
        {
            var (x0, y0) = P(az, rmax);
            var (x1, y1) = P(az, rmax + 5);
            sb.Append(Inv, $"<line x1=\"{F(x0)}\" y1=\"{F(y0)}\" x2=\"{F(x1)}\" y2=\"{F(y1)}\" stroke=\"#8fa6c6\"/>");
            string label = az switch { 0 => "N", 90 => "E", 180 => "S", 270 => "W", _ => az.ToString(Inv) };
            var (tx, ty) = P(az, rmax + 16);
            sb.Append(Inv, $"<text x=\"{F(tx)}\" y=\"{F(ty + 3)}\" fill=\"#8fa6c6\" font-size=\"10\" text-anchor=\"middle\">{label}</text>");
        }
        for (int i = 0; i < counts.Length; i++)
        {
            if (counts[i] == 0) continue;
            double r = Radius(counts[i]), a0 = i * binDeg, a1 = a0 + binDeg;
            var (x0, y0) = P(a0, r);
            var (x1, y1) = P(a1, r);
            string title = $"{a0.ToString("0", Inv)}–{a1.ToString("0", Inv)}°: {counts[i].ToString(Inv)}";
            sb.Append(Inv, $"<path d=\"M{cx} {cy}L{F(x0)} {F(y0)}A{F(r)} {F(r)} 0 0 1 {F(x1)} {F(y1)}Z\" fill=\"rgba(255,179,92,0.55)\" stroke=\"#ffb35c\" stroke-width=\"1\"><title>{title}</title></path>");
        }
        if (stats.MeanDeg is { } m)
        {
            foreach (var dir in stats.Axial ? new[] { m, m + 180 } : new[] { m })
            {
                var (x, y) = P(dir, stats.RBar * rmax);
                sb.Append(Inv, $"<line x1=\"{cx}\" y1=\"{cy}\" x2=\"{F(x)}\" y2=\"{F(y)}\" stroke=\"#ffffff\" stroke-width=\"2\"><title>mean {MeanText(stats)}, R̄ {stats.RBar.ToString("0.00", Inv)}</title></line>");
                sb.Append(Inv, $"<circle cx=\"{F(x)}\" cy=\"{F(y)}\" r=\"2.5\" fill=\"#ffffff\"/>");
            }
            if (stats.CiLowDeg is { } lo && stats.CiHalfWidthDeg is { } h)
            {
                foreach (var start in stats.Axial ? new[] { lo, lo + 180 } : new[] { lo })
                {
                    double rr = rmax + 3;
                    var (x0, y0) = P(start, rr);
                    var (x1, y1) = P(start + 2 * h, rr);
                    sb.Append(Inv, $"<path d=\"M{F(x0)} {F(y0)}A{F(rr)} {F(rr)} 0 {(2 * h > 180 ? 1 : 0)} 1 {F(x1)} {F(y1)}\" fill=\"none\" stroke=\"#ffffff\" stroke-width=\"2.5\"><title>{CiText(stats)}</title></path>");
                }
            }
        }
        sb.Append("</svg>");
        return sb.ToString();
    }

    /// <summary>
    /// A histogram of declinations in bins of <paramref name="binDeg"/> (aligned to multiples of it), with
    /// <paramref name="lines"/> (the epoch's solstice, equinox, mid-point and lunar standstill declinations from
    /// <see cref="Curvigram.Lines"/>) marked in the curvigram's colours.
    /// </summary>
    public static string DeclinationHistogramSvg(IReadOnlyList<double> declinationsDeg, double binDeg, IReadOnlyList<DeclinationTarget> lines)
    {
        const double W = 640, XL = 40, XR = 630, PT = 16, PB = 206, H = 240;
        var d = declinationsDeg.Where(double.IsFinite).ToArray();
        double lo = d.Length > 0 ? d.Min() : -30, hi = d.Length > 0 ? d.Max() : 30;
        foreach (var l in lines) { lo = Math.Min(lo, l.DeclinationDeg); hi = Math.Max(hi, l.DeclinationDeg); }
        lo = Math.Max(-90, Math.Floor((lo - binDeg) / binDeg) * binDeg);
        hi = Math.Min(90, Math.Ceiling((hi + binDeg) / binDeg) * binDeg);
        int bins = Math.Max(1, (int)Math.Round((hi - lo) / binDeg));
        var counts = new int[bins];
        foreach (var x in d) counts[Math.Clamp((int)Math.Floor((x - lo) / binDeg), 0, bins - 1)]++;
        int max = Math.Max(1, counts.Max());
        double Px(double v) => XL + (v - lo) / (hi - lo) * (XR - XL);
        double Py(double c) => PB - c / max * (PB - PT - 30);

        var sb = new StringBuilder();
        sb.Append("<div class=\"data-wrap\">");
        sb.Append(Inv, $"<svg class=\"path-sketch\" style=\"max-width:none;min-width:600px\" viewBox=\"0 0 {W} {H}\" role=\"img\" aria-label=\"Histogram of declinations, {binDeg}° bins, with solstice, equinox and lunar standstill declinations\">");
        sb.Append(Inv, $"<rect x=\"{XL}\" y=\"{PT}\" width=\"{XR - XL}\" height=\"{PB - PT}\" fill=\"none\" stroke=\"#22314d\"/>");
        double span = hi - lo, tick = span > 60 ? 10 : span > 24 ? 5 : 2;
        for (double v = Math.Ceiling(lo / tick) * tick; v <= hi + 1e-9; v += tick)
        {
            sb.Append(Inv, $"<line x1=\"{F(Px(v))}\" y1=\"{PB}\" x2=\"{F(Px(v))}\" y2=\"{PB + 4}\" stroke=\"#8fa6c6\"/>");
            Text(sb, Px(v), PB + 15, "#8fa6c6", 10, v.ToString("+0;−0;0", Inv), "middle");
        }
        Text(sb, (XL + XR) / 2, PB + 28, "#8fa6c6", 10, "Declination (°)", "middle");
        int ct = max > 20 ? 5 : max > 8 ? 2 : 1;
        for (int c = 0; c <= max; c += ct)
        {
            sb.Append(Inv, $"<line x1=\"{XL - 4}\" y1=\"{F(Py(c))}\" x2=\"{XL}\" y2=\"{F(Py(c))}\" stroke=\"#8fa6c6\"/>");
            Text(sb, XL - 6, Py(c) + 3, "#8fa6c6", 9, c.ToString(Inv), "end");
        }
        for (int i = 0; i < bins; i++)
        {
            if (counts[i] == 0) continue;
            double a = lo + i * binDeg;
            sb.Append(Inv, $"<rect x=\"{F(Px(a) + 0.5)}\" y=\"{F(Py(counts[i]))}\" width=\"{F(Math.Max(1, Px(a + binDeg) - Px(a) - 1))}\" height=\"{F(PB - Py(counts[i]))}\" fill=\"rgba(255,179,92,0.55)\" stroke=\"#ffb35c\"><title>{Signed(a)}° to {Signed(a + binDeg)}°: {counts[i].ToString(Inv)}</title></rect>");
        }
        var placed = new List<double>();
        foreach (var t in lines.OrderBy(l => l.DeclinationDeg))
        {
            double x = Px(t.DeclinationDeg);
            string colour = t.Group switch { "sun" => "#ffcc55", "moon" => "#7fc4ff", _ => "#ff9ad5" };
            string dash = t.Geocentric ? " stroke-dasharray=\"2 3\"" : "";
            string title = System.Net.WebUtility.HtmlEncode($"{t.Name}: {Signed(t.DeclinationDeg)}° ({t.Note})");
            sb.Append(Inv, $"<line x1=\"{F(x)}\" y1=\"{PT}\" x2=\"{F(x)}\" y2=\"{PB}\" stroke=\"{colour}\" stroke-width=\"1\" opacity=\"0.8\"{dash}><title>{title}</title></line>");
            if (placed.Any(p => Math.Abs(p - x) < 11)) continue;
            placed.Add(x);
            sb.Append(Inv, $"<text transform=\"translate({F(x - 2)},{PT + 4}) rotate(-90)\" fill=\"{colour}\" font-size=\"9\" text-anchor=\"end\">{System.Net.WebUtility.HtmlEncode(t.Name)}</text>");
        }
        sb.Append("</svg></div>");
        return sb.ToString();
    }

    private static void Text(StringBuilder sb, double x, double y, string fill, int size, string text, string anchor) =>
        sb.Append(Inv, $"<text x=\"{F(x)}\" y=\"{F(y)}\" fill=\"{fill}\" font-size=\"{size}\" text-anchor=\"{anchor}\">{System.Net.WebUtility.HtmlEncode(text)}</text>");

    private static string F(double v) => v.ToString("0.#", Inv);
}
