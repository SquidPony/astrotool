using System.Globalization;
using System.Text;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>
/// One structure's orientation for a curvigram: either a sightline (true azimuth and apparent horizon altitude, each
/// with a standard deviation, reduced through <see cref="Archaeo"/>'s refraction and declination formulas) or a
/// declination given directly with its standard deviation. <see cref="LatitudeDeg"/> and, for a direct declination,
/// <see cref="ApparentAltitudeDeg"/> are still needed: the random-orientation test draws azimuths at that latitude on
/// that horizon. <see cref="Skyline"/>, when set, is the horizon the test uses instead of a level horizon at
/// <see cref="ApparentAltitudeDeg"/> (the measured sightline itself always keeps its own altitude);
/// <see cref="NullHorizonNote"/> says which horizon that is and why (<see cref="Curvigram.SiteSkyline"/>).
/// </summary>
public sealed record OrientationInput(
    string Name, double LatitudeDeg,
    double? AzimuthDeg, double AzimuthSigmaDeg,
    double ApparentAltitudeDeg, double AltitudeSigmaDeg,
    double? DeclinationDeg = null, double DeclinationSigmaDeg = 0,
    double PressureHPa = Archaeo.StandardPressureHPa, double TemperatureC = Archaeo.StandardTemperatureC,
    HorizonProfile? Skyline = null, string? NullHorizonNote = null)
{
    /// <summary>True when the declination was given directly (no azimuth).</summary>
    public bool IsDirect => AzimuthDeg is null;
}

/// <summary>The horizon the random-orientation test draws a structure's azimuths on (null: its own altitude all round)
/// and a short note saying which one and why, for the table.</summary>
public sealed record NullHorizonChoice(HorizonProfile? Skyline, string Note);

/// <summary>A structure without a saved site's skyline: its own altitude all round, or a level horizon at 0°.</summary>
public enum NullFallback { OwnAltitude, Level }

/// <summary>A structure's declination (of the horizon point, refraction removed) and its standard deviation, degrees.</summary>
public readonly record struct ReducedOrientation(double DeclinationDeg, double SigmaDeg);

/// <summary>
/// A target line for the plot, as the declination of the horizon point where it is seen (<see cref="DeclinationDeg"/>);
/// <see cref="CentreDeg"/> is the body's own geocentric declination (equal for stars and for the geocentric lunar lines).
/// <see cref="Group"/> is "sun", "moon" or "star"; <see cref="Geocentric"/> marks the lunar limits drawn without parallax.
/// </summary>
public sealed record DeclinationTarget(string Id, string Name, string Group, double DeclinationDeg, double CentreDeg,
    string Note, bool Geocentric = false);

/// <summary>Which part of the Sun's or Moon's disc is taken to stand on the horizon point.</summary>
public enum DiscLimb { Centre, Upper, Lower }

/// <summary>The declinations of an epoch that the target lines are made from (geocentric, of date).</summary>
public sealed record EpochDeclinations(SkyTime Epoch, double ObliquityDeg, double MidSpringDeg, double MidAutumnDeg,
    IReadOnlyList<(string Id, string Name, double DeclinationDeg)> Stars);

/// <summary>Settings of the random-orientation test.</summary>
public sealed record CurvigramOptions(int Simulations = 1000, ulong Seed = 1, double Confidence = 0.95, int Tails = 2,
    double StepDeg = 0.1);

/// <summary>
/// A run of grid points where the observed curvigram leaves the envelope (above it when <see cref="Excess"/>), at
/// least two points and 0.5° wide; <see cref="PValue"/> is adjusted for the search over the whole grid
/// (largest-cluster rule).
/// </summary>
public sealed record CurvigramCluster(bool Excess, double StartDeg, double EndDeg, double Score, double PValue);

/// <summary>A local maximum of the z-score curve (skyscapeR 0.2.2's "maxima").</summary>
public readonly record struct CurvigramPeak(double DeclinationDeg, double Z);

/// <summary>A row of the text table: a structure, its declination and the nearest target.</summary>
public sealed record CurvigramRow(OrientationInput Input, ReducedOrientation Reduced, DeclinationTarget? Nearest,
    double DistanceSigma);

/// <summary>
/// The curvigram on a grid and, after a test, the random-orientation envelope, z-scores and p-values.
/// Densities are sums of normal densities (each of unit area, so the curve's area is the number of structures), per degree.
/// </summary>
public sealed class CurvigramResult
{
    public required double[] X { get; init; }
    public required double[] Observed { get; init; }
    public required IReadOnlyList<ReducedOrientation> Reduced { get; init; }
    /// <summary>Data range: lowest declination − 4σ to highest + 4σ (largest σ), as skyscapeR's curvigram.</summary>
    public double DataLoDeg { get; init; }
    public double DataHiDeg { get; init; }
    public bool Tested => NullMean is not null;
    public int Simulations { get; init; }
    public ulong Seed { get; init; }
    public double Confidence { get; init; }
    public int Tails { get; init; }
    /// <summary>Mean, lower and upper bounds of the observed and simulated curves pooled (skyscapeR 2.0.0).</summary>
    public double[]? NullMean { get; init; }
    public double[]? Lower { get; init; }
    public double[]? Upper { get; init; }
    /// <summary>z = (observed − mean of the simulations) / their standard deviation; NaN where they do not vary.</summary>
    public double[]? Z { get; init; }
    public double[]? ZLower { get; init; }
    public double[]? ZUpper { get; init; }
    public double GlobalP { get; init; } = double.NaN;
    public double GlobalScore { get; init; }
    public IReadOnlyList<CurvigramCluster> Clusters { get; init; } = Array.Empty<CurvigramCluster>();
    public IReadOnlyList<CurvigramPeak> Peaks { get; init; } = Array.Empty<CurvigramPeak>();
}

/// <summary>
/// Declination statistics for a set of structure orientations: the curvigram (a sum of normal kernels, one per
/// structure, each with its own standard deviation; Ruggles 1999, Silva 2017 and skyscapeR 0.2.2's <c>curvigram</c>)
/// and its significance against random orientation (a Monte Carlo of uniform azimuths at each structure's latitude and
/// horizon, as skyscapeR 2.0.0's <c>randomTest</c>, Silva 2020), with the z-score curve of skyscapeR 0.2.2's
/// <c>sigTest</c>/<c>plotZscore</c>. Method, differences from skyscapeR and checks: DECISIONS.md, 2026-12-10 "Curvigrams".
/// </summary>
public static class Curvigram
{
    private const double Deg = Math.PI / 180;
    private static readonly double InvSqrt2Pi = 1 / Math.Sqrt(2 * Math.PI);

    /// <summary>Smallest kernel width (degrees): a structure given with no uncertainty at all gets this.</summary>
    public const double MinSigmaDeg = 0.05;

    /// <summary>Kernels are cut at this many standard deviations (the density there is 4·10⁻⁶ of the peak).</summary>
    public const double KernelCutSigma = 5;

    // Five-point Gauss–Hermite rule for a standard normal variable (probabilists' Hermite polynomials): nodes 0,
    // ±√(5 − √10), ±√(5 + √10); weights 8/15, (7 + 2√10)/60, (7 − 2√10)/60. Exact for polynomials up to degree 9.
    private static readonly double[] GhNode = { 0, -1.3556261799742659, 1.3556261799742659, -2.8569700138728056, 2.8569700138728056 };
    private static readonly double[] GhWeight = { 8.0 / 15, 0.22207592200561265, 0.22207592200561265, 0.011257411327720691, 0.011257411327720691 };

    /// <summary>Declination of the horizon point at azimuth/apparent altitude (Bennett refraction removed).</summary>
    public static double SightlineDeclination(double azDeg, double apparentAltDeg, double latDeg,
        double pressureHPa = Archaeo.StandardPressureHPa, double temperatureC = Archaeo.StandardTemperatureC) =>
        Archaeo.DeclinationOf(azDeg, apparentAltDeg - Archaeo.RefractionFromApparent(apparentAltDeg, pressureHPa, temperatureC), latDeg);

    /// <summary>
    /// Declination of a sightline and its standard deviation, from independent normal errors in azimuth and apparent
    /// altitude carried through the full (non-linear) reduction by 5 × 5-point Gauss–Hermite quadrature. The centre is
    /// the sightline's own declination (as the Sightline panel and the field log give it); σ is the spread of the
    /// propagated distribution. Near the azimuths where the declination turns (due north and south) that distribution is
    /// skewed and the normal kernel is an approximation.
    /// </summary>
    public static ReducedOrientation Propagate(double azDeg, double apparentAltDeg, double azSigmaDeg, double altSigmaDeg,
        double latDeg, double pressureHPa = Archaeo.StandardPressureHPa, double temperatureC = Archaeo.StandardTemperatureC)
    {
        double d0 = SightlineDeclination(azDeg, apparentAltDeg, latDeg, pressureHPa, temperatureC);
        azSigmaDeg = Math.Abs(azSigmaDeg); altSigmaDeg = Math.Abs(altSigmaDeg);
        if (azSigmaDeg == 0 && altSigmaDeg == 0) return new(d0, MinSigmaDeg);
        double m1 = 0, m2 = 0;
        for (int i = 0; i < 5; i++)
        {
            if (azSigmaDeg == 0 && i > 0) break;
            double wa = azSigmaDeg == 0 ? 1 : GhWeight[i];
            for (int j = 0; j < 5; j++)
            {
                if (altSigmaDeg == 0 && j > 0) break;
                double w = wa * (altSigmaDeg == 0 ? 1 : GhWeight[j]);
                double d = SightlineDeclination(azDeg + GhNode[i] * azSigmaDeg, apparentAltDeg + GhNode[j] * altSigmaDeg,
                    latDeg, pressureHPa, temperatureC) - d0;
                m1 += w * d; m2 += w * d * d;
            }
        }
        return new(d0, Math.Max(MinSigmaDeg, Math.Sqrt(Math.Max(0, m2 - m1 * m1))));
    }

    /// <summary>A saved sightline as a curvigram input: its azimuth, altitude, their ± (as σ), latitude and atmosphere;
    /// <paramref name="skyline"/> is the horizon the test draws its random azimuths on (null: its own altitude).</summary>
    public static OrientationInput FromMeasurement(Measurement m, string name, HorizonProfile? skyline = null) =>
        new(name, m.LatitudeDeg, m.AzimuthDeg, m.AzimuthErrDeg, m.ApparentAltitudeDeg, m.AltitudeErrDeg,
            PressureHPa: m.PressureHPa, TemperatureC: m.TemperatureC, Skyline: skyline);

    /// <summary>The curvigram inputs of a survey set: its included sightlines only, in log order (the excluded ones are
    /// listed and counted by <see cref="SurveySets"/>, not tested).</summary>
    public static List<OrientationInput> FromSurveySet(SurveySetView v, Func<Measurement, string> name, Func<Measurement, HorizonProfile?>? skyline = null) =>
        v.Included.Select(m => FromMeasurement(m, name(m), skyline?.Invoke(m))).ToList();

    /// <summary>The declination and σ of one input.</summary>
    public static ReducedOrientation Reduce(OrientationInput o) => o.IsDirect
        ? new(o.DeclinationDeg ?? 0, Math.Max(MinSigmaDeg, Math.Abs(o.DeclinationSigmaDeg)))
        : Propagate(o.AzimuthDeg!.Value, o.ApparentAltitudeDeg, o.AzimuthSigmaDeg, o.AltitudeSigmaDeg, o.LatitudeDeg,
            o.PressureHPa, o.TemperatureC);

    /// <summary>
    /// What a structure would read if it faced azimuth <paramref name="azDeg"/> instead: its horizon there (the
    /// skyline, or its own altitude all round) and its own measurement errors (or, for a direct declination, its σ).
    /// </summary>
    public static ReducedOrientation AtAzimuth(OrientationInput o, double azDeg)
    {
        double alt = o.Skyline?.AltitudeAt(azDeg) ?? o.ApparentAltitudeDeg;
        if (o.IsDirect)
            return new(SightlineDeclination(azDeg, alt, o.LatitudeDeg, o.PressureHPa, o.TemperatureC),
                Math.Max(MinSigmaDeg, Math.Abs(o.DeclinationSigmaDeg)));
        return Propagate(azDeg, alt, o.AzimuthSigmaDeg, o.AltitudeSigmaDeg, o.LatitudeDeg, o.PressureHPa, o.TemperatureC);
    }

    /// <summary>A level horizon at 0° apparent all round (one shared instance, so a finished test's key stays the same).</summary>
    public static HorizonProfile LevelHorizon { get; } = new(new[] { (0.0, 0.0), (180.0, 0.0) });

    /// <summary>A sightline is taken as measured at a saved site when its recorded position lies within this distance of
    /// the site's (metres): the same as the GPS snap and the duplicate rule (<see cref="SavedSites.SamePlaceM"/>), so
    /// stones tens of metres apart keep their own skylines.</summary>
    public const double SiteMatchM = SavedSites.SamePlaceM;

    /// <summary>
    /// The horizon for one structure's random azimuths (review 2026-12-18 item 11): the skyline of the saved site it was
    /// measured at (the nearest within <paramref name="matchM"/> of its recorded position), else
    /// <paramref name="fallback"/>, with a note saying which and why. <paramref name="profile"/> reads a site's skyline
    /// (default <see cref="SavedSite.Profile"/>; pass a cached reader so the same skyline is the same object between
    /// calls). A row with no position (a pasted declination or azimuth) always takes the fallback.
    /// </summary>
    public static NullHorizonChoice SiteSkyline(IEnumerable<SavedSite> sites, double? latDeg, double? lonDeg,
        NullFallback fallback, Func<SavedSite, HorizonProfile?>? profile = null, double matchM = SiteMatchM)
    {
        var inv = CultureInfo.InvariantCulture;
        string Fallback(string why) => why + (fallback == NullFallback.Level ? ": level horizon at 0°" : ": its own altitude all round");
        NullHorizonChoice Fall(string why) => new(fallback == NullFallback.Level ? LevelHorizon : null, Fallback(why));
        if (latDeg is not { } lat || lonDeg is not { } lon || !double.IsFinite(lat) || !double.IsFinite(lon))
            return Fall("no position recorded");
        SavedSite? best = null;
        double bestD = double.MaxValue;
        foreach (var s in sites)
        {
            double d = SavedSites.DistanceM(s.Latitude, s.Longitude, lat, lon);
            if (d < bestD) (best, bestD) = (s, d);
        }
        if (best is null || bestD > matchM)
            return Fall(string.Create(inv, $"no saved site within {matchM:0} m"));
        string name = string.IsNullOrWhiteSpace(best.Name) ? "unnamed site" : best.Name.Trim();
        string away = bestD < 0.5 ? "" : string.Create(inv, $", {bestD:0} m away");
        var hp = (profile ?? (s => s.Profile()))(best);
        if (hp is null) return Fall($"saved site \"{name}\"{away} has no skyline saved");
        return new(hp, $"skyline of saved site \"{name}\"{away}" + (hp.Source is { Length: > 0 } src ? $" ({src})" : ""));
    }

    /// <summary>Add a normal density N(mean, σ) to a grid starting at <paramref name="lo"/> with spacing <paramref name="step"/>.</summary>
    private static void AddKernel(double[] y, double lo, double step, double mean, double sigma)
    {
        int a = Math.Max(0, (int)Math.Ceiling((mean - KernelCutSigma * sigma - lo) / step));
        int b = Math.Min(y.Length - 1, (int)Math.Floor((mean + KernelCutSigma * sigma - lo) / step));
        double k = InvSqrt2Pi / sigma;
        for (int i = a; i <= b; i++)
        {
            double u = (lo + i * step - mean) / sigma;
            y[i] += k * Math.Exp(-0.5 * u * u);
        }
    }

    private static (double Lo, double Hi) DataRange(IReadOnlyList<ReducedOrientation> r)
    {
        double maxSigma = r.Max(x => x.SigmaDeg);
        return (r.Min(x => x.DeclinationDeg) - 4 * maxSigma, r.Max(x => x.DeclinationDeg) + 4 * maxSigma);
    }

    /// <summary>The curvigram alone (no test), on a grid over the data range. Fast: for drawing as inputs change.</summary>
    public static CurvigramResult Curve(IReadOnlyList<OrientationInput> inputs, double stepDeg = 0.1)
    {
        if (inputs.Count == 0) throw new ArgumentException("No orientations.");
        var reduced = inputs.Select(Reduce).ToList();
        var (dlo, dhi) = DataRange(reduced);
        double lo = Math.Floor(Math.Max(-90, dlo) / stepDeg) * stepDeg, hi = Math.Ceiling(Math.Min(90, dhi) / stepDeg) * stepDeg;
        int w = (int)Math.Round((hi - lo) / stepDeg) + 1;
        var x = new double[w];
        for (int i = 0; i < w; i++) x[i] = lo + i * stepDeg;
        var y = new double[w];
        foreach (var r in reduced) AddKernel(y, lo, stepDeg, r.DeclinationDeg, r.SigmaDeg);
        return new CurvigramResult { X = x, Observed = y, Reduced = reduced, DataLoDeg = dlo, DataHiDeg = dhi };
    }

    /// <summary>
    /// The curvigram with its significance test against random orientation. For each of
    /// <see cref="CurvigramOptions.Simulations"/> simulated data sets every structure gets an azimuth drawn uniformly
    /// from 0–360° (its own random-number stream, from the seed and the simulation's number, so results do not depend
    /// on threads), keeps its latitude, horizon and measurement errors (<see cref="AtAzimuth"/>), and the simulated
    /// curvigram is summed on the same grid. Then, as skyscapeR 2.0.0: the observed and simulated curves are pooled at
    /// each declination for a pointwise envelope (quantiles at (1 − conf)/2 and 1 − (1 − conf)/2 for two tails, conf for
    /// one); each curve's departures beyond it, divided by the pooled standard deviation, are summed; the global p-value
    /// is (b + 1)/(B + 1) with b the simulations scoring at least as high (ties count). Clusters: runs of departures at
    /// least two points and 0.5° wide, each compared with the largest cluster of every simulation. The z-score curve is
    /// skyscapeR 0.2.2's: (observed − mean of the simulations)/their standard deviation.
    /// </summary>
    public static CurvigramResult Test(IReadOnlyList<OrientationInput> inputs, CurvigramOptions options,
        Action<double>? progress = null, CancellationToken cancel = default)
    {
        if (inputs.Count == 0) throw new ArgumentException("No orientations.");
        int nsims = Math.Max(2, options.Simulations);
        double step = options.StepDeg;
        var reduced = inputs.Select(Reduce).ToList();
        var (dlo, dhi) = DataRange(reduced);

        // Grid: everything the observed and any simulated curve can reach (scan each structure round the horizon).
        double lo = dlo, hi = dhi;
        foreach (var o in inputs)
            for (double az = 0; az < 360; az += 0.5)
            {
                var r = AtAzimuth(o, az);
                lo = Math.Min(lo, r.DeclinationDeg - KernelCutSigma * r.SigmaDeg - 0.5);
                hi = Math.Max(hi, r.DeclinationDeg + KernelCutSigma * r.SigmaDeg + 0.5);
            }
        lo = Math.Floor(Math.Max(-90, lo) / step) * step;
        hi = Math.Ceiling(Math.Min(90, hi) / step) * step;
        int w = (int)Math.Round((hi - lo) / step) + 1;
        var x = new double[w];
        for (int i = 0; i < w; i++) x[i] = lo + i * step;
        var observed = new double[w];
        foreach (var r in reduced) AddKernel(observed, lo, step, r.DeclinationDeg, r.SigmaDeg);

        // Simulations (about 90 % of the time).
        var sims = new float[nsims][];
        int done = 0;
        var po = new ParallelOptions { CancellationToken = cancel };
        // A cancelled token stops the loops with OperationCanceledException (ParallelOptions.CancellationToken).
        Parallel.For(0, nsims, po, () => new double[w], (s, _, buf) =>
        {
            Array.Clear(buf);
            var rng = new SplitMix64(options.Seed, (ulong)s);
            foreach (var o in inputs)
            {
                var r = AtAzimuth(o, 360 * rng.NextDouble());
                AddKernel(buf, lo, step, r.DeclinationDeg, r.SigmaDeg);
            }
            var row = new float[w];
            for (int i = 0; i < w; i++) row[i] = (float)buf[i];
            sims[s] = row;
            int n = Interlocked.Increment(ref done);
            if (n % 20 == 0) progress?.Invoke(0.9 * n / nsims);
            return buf;
        }, _ => { });

        // Envelope, pooled statistics and z at each declination.
        double conf = Math.Clamp(options.Confidence, 0.5, 0.9999);
        int tails = options.Tails == 1 ? 1 : 2;
        double pUp = tails == 2 ? 1 - (1 - conf) / 2 : conf, pDown = (1 - conf) / 2;
        var mean = new double[w]; var upper = new double[w]; var lower = new double[w]; var sd = new double[w];
        var z = new double[w]; var zUp = new double[w]; var zDown = new double[w];
        var constant = new bool[w];
        Parallel.For(0, w, po, () => new double[nsims + 1], (k, _, v) =>
        {
            double sm = 0;
            for (int s = 0; s < nsims; s++) { v[s] = sims[s][k]; sm += v[s]; }
            sm /= nsims;
            double ss = 0;
            for (int s = 0; s < nsims; s++) ss += (v[s] - sm) * (v[s] - sm);
            double simSd = Math.Sqrt(ss / (nsims - 1));
            v[nsims] = observed[k];
            Array.Sort(v);
            if (v[0] == v[nsims])
            {
                constant[k] = true;
                mean[k] = upper[k] = lower[k] = v[0];
            }
            else
            {
                double pm = 0;
                foreach (var t in v) pm += t;
                pm /= v.Length;
                double ps = 0;
                foreach (var t in v) ps += (t - pm) * (t - pm);
                mean[k] = pm;
                sd[k] = Math.Sqrt(ps / (v.Length - 1));
                upper[k] = Quantile7(v, pUp);
                lower[k] = tails == 2 ? Quantile7(v, pDown) : double.NegativeInfinity;
            }
            if (simSd > 0)
            {
                z[k] = (observed[k] - sm) / simSd;
                zUp[k] = (upper[k] - sm) / simSd;
                zDown[k] = tails == 2 ? (lower[k] - sm) / simSd : double.NaN;
            }
            else z[k] = zUp[k] = zDown[k] = double.NaN;
            return v;
        }, _ => { });
        progress?.Invoke(0.93);

        double[] Score(Func<int, double> y)
        {
            var sc = new double[w];
            for (int k = 0; k < w; k++)
            {
                if (constant[k]) continue;
                double v = y(k);
                if (v > upper[k]) sc[k] = (v - upper[k]) / sd[k];
                else if (tails == 2 && v < lower[k]) sc[k] = (v - lower[k]) / sd[k];
            }
            return sc;
        }
        List<(int A, int B, double Sum)> Runs(double[] sc)
        {
            var runs = new List<(int, int, double)>();
            foreach (int sign in new[] { 1, -1 })
            {
                int k = 0;
                while (k < w)
                {
                    if (Math.Sign(sc[k]) != sign) { k++; continue; }
                    int a = k; double sum = 0;
                    while (k < w && Math.Sign(sc[k]) == sign) sum += sc[k++];
                    int b = k - 1;
                    if (b > a && x[b] - x[a] >= 0.5 - 1e-9) runs.Add((a, b, Math.Abs(sum)));
                }
            }
            return runs;
        }

        var obsScore = Score(k => observed[k]);
        double obsGlobal = obsScore.Sum(Math.Abs);
        var obsRuns = Runs(obsScore);
        int globalCount = 0;
        var localCount = new int[obsRuns.Count];
        Parallel.For(0, nsims, po, s =>
        {
            var row = sims[s];
            var sc = Score(k => row[k]);
            if (sc.Sum(Math.Abs) >= obsGlobal) Interlocked.Increment(ref globalCount);
            double max = 0;
            foreach (var r in Runs(sc)) max = Math.Max(max, r.Sum);
            for (int i = 0; i < obsRuns.Count; i++)
                if (max >= obsRuns[i].Sum) Interlocked.Increment(ref localCount[i]);
        });
        progress?.Invoke(0.99);

        double P(int b) => (b + 1.0) / (nsims + 1.0);
        var clusters = obsRuns.Select((r, i) => new CurvigramCluster(obsScore[r.A] > 0, x[r.A], x[r.B], r.Sum, P(localCount[i])))
            .OrderBy(c => c.StartDeg).ToList();

        // Maxima of the z-score curve inside the data range, refined by a parabola through three grid points; only
        // where the observed curvigram is at least 2 % of its highest (a z of the far tails means nothing).
        double ymax = observed.Max();
        var peaks = new List<CurvigramPeak>();
        for (int k = 1; k < w - 1; k++)
        {
            if (x[k] < dlo || x[k] > dhi || double.IsNaN(z[k - 1]) || double.IsNaN(z[k]) || double.IsNaN(z[k + 1])) continue;
            if (!(z[k] > z[k - 1] && z[k] >= z[k + 1]) || observed[k] < 0.02 * ymax) continue;
            double den = z[k - 1] - 2 * z[k] + z[k + 1];
            double off = den < 0 ? Math.Clamp(0.5 * (z[k - 1] - z[k + 1]) / den, -0.5, 0.5) : 0;
            peaks.Add(new CurvigramPeak(x[k] + off * step, z[k] - 0.25 * (z[k - 1] - z[k + 1]) * off));
        }

        return new CurvigramResult
        {
            X = x, Observed = observed, Reduced = reduced, DataLoDeg = dlo, DataHiDeg = dhi,
            Simulations = nsims, Seed = options.Seed, Confidence = conf, Tails = tails,
            NullMean = mean, Lower = tails == 2 ? lower : null, Upper = upper, Z = z, ZUpper = zUp, ZLower = tails == 2 ? zDown : null,
            GlobalP = P(globalCount), GlobalScore = obsGlobal, Clusters = clusters, Peaks = peaks,
        };
    }

    /// <summary>R's default quantile (type 7) of sorted values.</summary>
    private static double Quantile7(double[] sorted, double p)
    {
        double h = (sorted.Length - 1) * p;
        int i = (int)Math.Floor(h);
        if (i >= sorted.Length - 1) return sorted[^1];
        return sorted[i] + (h - i) * (sorted[i + 1] - sorted[i]);
    }

    /// <summary>A small, fast, reproducible random-number generator (SplitMix64, Steele, Lea &amp; Flood 2014).</summary>
    private struct SplitMix64
    {
        private ulong _state;
        public SplitMix64(ulong seed, ulong stream) { _state = seed * 0x9E3779B97F4A7C15UL ^ (stream + 1) * 0xD1B54A32D192ED03UL; Next(); }
        public ulong Next()
        {
            ulong z = _state += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
        /// <summary>Uniform on [0, 1).</summary>
        public double NextDouble() => (Next() >> 11) * (1.0 / (1UL << 53));
    }

    // ---------------------------------------------------------------- target lines

    /// <summary>
    /// The epoch's declinations for the lines: mean obliquity (Vondrák et al. 2011), the Sun halfway in time between
    /// the solstices (<see cref="Archaeo.TimeMidpoints"/>) and the chosen stars' declinations of date (space motion,
    /// precession and nutation, as the Sightline panel).
    /// </summary>
    public static EpochDeclinations AtEpoch(SkyTime epoch, IEnumerable<CatalogStar> stars)
    {
        var mid = Archaeo.TimeMidpoints(epoch);
        var toDate = AE.Rotation_EQJ_EQD(epoch.Astro);
        var list = new List<(string, string, double)>();
        foreach (var s in stars)
        {
            var (ra, de) = s.PositionAt(epoch.Astro.tt / 365.25);
            var v = AE.RotateVector(toDate, new AstroVector(Math.Cos(de * Deg) * Math.Cos(ra * Deg),
                Math.Cos(de * Deg) * Math.Sin(ra * Deg), Math.Sin(de * Deg), epoch.Astro));
            list.Add((s.Id, s.DisplayName, Math.Asin(Math.Clamp(v.z / v.Length(), -1, 1)) / Deg));
        }
        return new EpochDeclinations(epoch, Archaeo.MeanObliquity(epoch), mid.SpringMidSolsticeDeg, mid.AutumnMidSolsticeDeg, list);
    }

    /// <summary>
    /// Declination of the horizon point (apparent altitude <paramref name="apparentAltDeg"/>, refraction removed) on
    /// which a disc whose centre has geocentric declination <paramref name="centreDecDeg"/> is seen with its centre
    /// (<paramref name="limbOffsetDeg"/> = 0), upper limb (+semi-diameter) or lower limb (−semi-diameter), with
    /// horizontal parallax <paramref name="parallaxDeg"/>: the inverse of the Sightline panel's limb declinations.
    /// Null if that declination never reaches the horizon at this latitude.
    /// </summary>
    public static double? HorizonPointDeclination(double centreDecDeg, double latDeg, double apparentAltDeg,
        double limbOffsetDeg, double parallaxDeg, double pressureHPa = Archaeo.StandardPressureHPa,
        double temperatureC = Archaeo.StandardTemperatureC)
    {
        double hPoint = apparentAltDeg - Archaeo.RefractionFromApparent(apparentAltDeg, pressureHPa, temperatureC);
        double hc = hPoint - limbOffsetDeg;
        double hg = hc + Math.Asin(Math.Sin(parallaxDeg * Deg) * Math.Cos(hc * Deg)) / Deg;
        if (Archaeo.AzimuthAt(centreDecDeg, latDeg, hg, rising: true) is not { } az) return null;
        return Archaeo.DeclinationOf(az, hPoint, latDeg);
    }

    /// <summary>
    /// Target lines for a latitude and horizon altitude: solstices, the astronomical equinox and the two mid-points in
    /// time between the solstices (Sun, with the chosen limb); the four mean lunar standstill limits ε ± i as seen here
    /// (mean parallax 57.0′, chosen limb) and/or geocentric; and the chosen stars. Lines that never meet this horizon
    /// are left out.
    /// </summary>
    public static List<DeclinationTarget> Lines(EpochDeclinations e, double latDeg, double apparentAltDeg, DiscLimb limb,
        bool moonAsSeen = true, bool moonGeocentric = true, double pressureHPa = Archaeo.StandardPressureHPa,
        double temperatureC = Archaeo.StandardTemperatureC)
    {
        double eps = e.ObliquityDeg, inc = Archaeo.LunarInclination;
        int sign = limb switch { DiscLimb.Upper => 1, DiscLimb.Lower => -1, _ => 0 };
        string limbText = limb switch { DiscLimb.Upper => "upper limb", DiscLimb.Lower => "lower limb", _ => "centre" };
        var list = new List<DeclinationTarget>();
        void Sun(string id, string name, double dec, string note)
        {
            if (HorizonPointDeclination(dec, latDeg, apparentAltDeg, sign * Archaeo.SunSemiDiameter, Archaeo.SolarParallax,
                    pressureHPa, temperatureC) is { } d)
                list.Add(new(id, name, "sun", d, dec, $"{note}; Sun's {limbText} on the horizon"));
        }
        Sun("sol-n", "June solstice", eps, "δ = +ε");
        Sun("mid-spring", "Mid-point Dec→Jun", e.MidSpringDeg, "Sun halfway in time from the December to the June solstice");
        Sun("equinox", "Equinox", 0, "Astronomical equinox, δ = 0");
        Sun("mid-autumn", "Mid-point Jun→Dec", e.MidAutumnDeg, "Sun halfway in time from the June to the December solstice");
        Sun("sol-s", "December solstice", -eps, "δ = −ε");
        foreach (var (id, name, dec) in new[]
        {
            ("major-n", "Major standstill N", eps + inc), ("minor-n", "Minor standstill N", eps - inc),
            ("minor-s", "Minor standstill S", -(eps - inc)), ("major-s", "Major standstill S", -(eps + inc)),
        })
        {
            if (moonGeocentric)
                list.Add(new(id + "-geo", name + " (geocentric)", "moon", dec, dec,
                    "Mean limit ε ± i, no parallax (monthly extremes swing ±0.15° about it)", Geocentric: true));
            if (moonAsSeen && HorizonPointDeclination(dec, latDeg, apparentAltDeg, sign * Archaeo.MoonSemiDiameter,
                    Archaeo.LunarParallax, pressureHPa, temperatureC) is { } d)
                list.Add(new(id, name, "moon", d, dec,
                    $"Mean limit ε ± i seen from the site: mean parallax 57.0′, Moon's {limbText} on the horizon"));
        }
        foreach (var (id, name, dec) in e.Stars)
            list.Add(new("star-" + id, name, "star", dec, dec, "Star's declination of date at the epoch"));
        return list;
    }

    /// <summary>The target nearest a structure, and the distance in units of its σ (signed: structure − target).</summary>
    public static (DeclinationTarget? Target, double DistanceSigma) Nearest(ReducedOrientation r, IEnumerable<DeclinationTarget> targets)
    {
        DeclinationTarget? best = null;
        double bestD = double.MaxValue;
        foreach (var t in targets)
        {
            double d = Math.Abs(r.DeclinationDeg - t.DeclinationDeg);
            if (d < bestD) { bestD = d; best = t; }
        }
        return best is null ? (null, double.NaN) : (best, (r.DeclinationDeg - best.DeclinationDeg) / r.SigmaDeg);
    }

    // ---------------------------------------------------------------- input and output text

    /// <summary>
    /// Read a pasted list (tab, comma or semicolon separated; '#' comments). With a header row, columns are found by
    /// name (name/site/id, az/azimuth, az σ (sd, sigma, err, unc), alt/altitude, alt σ, dec/declination, dec σ, lat,
    /// pressure, temperature), so the field log's own CSV can be pasted back. Without one: name, azimuth, ± azimuth,
    /// altitude [, ± altitude [, latitude]]; or name, declination [, ± declination]. The name may be left out.
    /// </summary>
    public static (List<OrientationInput> Rows, List<string> Problems) ParseList(string text, double latitudeDeg,
        double defaultAzSigma, double defaultAltSigma, double defaultDecSigma, double nullAltitudeDeg)
    {
        var rows = new List<OrientationInput>();
        var problems = new List<string>();
        Dictionary<string, int>? cols = null;
        int lineNo = 0;
        foreach (var raw in text.Replace("\r", "").Split('\n'))
        {
            lineNo++;
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith("//")) continue;
            char sep = line.Contains('\t') ? '\t' : line.Contains(';') ? ';' : line.Contains(',') ? ',' : ' ';
            var f = Split(line, sep);
            // A header row has no numbers at all (a structure called "Dec. tomb" must not be taken for one).
            if (cols is null && rows.Count == 0 && f.All(s => !TryNum(s, sep, out _)) && Header(f) is { } h)
            {
                cols = h;
                continue;
            }
            try
            {
                OrientationInput? row = cols is null
                    ? Positional(f, sep, rows.Count + 1, latitudeDeg, defaultAzSigma, defaultAltSigma, defaultDecSigma, nullAltitudeDeg)
                    : Named(f, sep, cols, rows.Count + 1, latitudeDeg, defaultAzSigma, defaultAltSigma, defaultDecSigma, nullAltitudeDeg);
                if (row is null) { problems.Add($"Line {lineNo}: not enough numbers."); continue; }
                if (Check(row) is { } why) { problems.Add($"Line {lineNo}: {why}."); continue; }
                rows.Add(row);
            }
            catch (FormatException ex) { problems.Add($"Line {lineNo}: {ex.Message}"); }
        }
        return (rows, problems);
    }

    private static string? Check(OrientationInput r)
    {
        if (!(Math.Abs(r.LatitudeDeg) < 89.9)) return "latitude must be between −89.9° and 89.9°";
        if (r.IsDirect)
            return r.DeclinationDeg is { } d && Math.Abs(d) <= 90 ? null : "declination must be between −90° and 90°";
        if (!double.IsFinite(r.AzimuthDeg!.Value)) return "azimuth is not a number";
        if (!(r.ApparentAltitudeDeg > -5 && r.ApparentAltitudeDeg < 80)) return "altitude must be between −5° and 80°";
        if (!(r.AzimuthSigmaDeg <= 30 && r.AltitudeSigmaDeg <= 10)) return "uncertainty too large (± azimuth up to 30°, ± altitude up to 10°)";
        return null;
    }

    private static OrientationInput? Positional(string[] f, char sep, int n, double lat, double azS, double altS, double decS, double nullAlt)
    {
        string name = $"Row {n}";
        IEnumerable<string> rest = f;
        if (f.Length > 0 && !TryNum(f[0], sep, out _)) { name = f[0]; rest = f.Skip(1); }
        var v = rest.Where(s => s.Length > 0).Select(s => Num(s, sep)).ToList();
        return v.Count switch
        {
            1 => new OrientationInput(name, lat, null, 0, nullAlt, 0, v[0], decS),
            2 => new OrientationInput(name, lat, null, 0, nullAlt, 0, v[0], Math.Abs(v[1])),
            3 => new OrientationInput(name, lat, Wrap(v[0]), Math.Abs(v[1]), v[2], altS),
            4 => new OrientationInput(name, lat, Wrap(v[0]), Math.Abs(v[1]), v[2], Math.Abs(v[3])),
            >= 5 => new OrientationInput(name, v[4], Wrap(v[0]), Math.Abs(v[1]), v[2], Math.Abs(v[3])),
            _ => null,
        };
    }

    private static OrientationInput? Named(string[] f, char sep, Dictionary<string, int> c, int n, double lat, double azS,
        double altS, double decS, double nullAlt)
    {
        string? Get(string key) => c.TryGetValue(key, out int i) && i < f.Length && f[i].Length > 0 ? f[i] : null;
        double? Opt(string key) => Get(key) is { } s ? Num(s, sep) : null;
        string name = Get("name") ?? $"Row {n}";
        double la = Opt("lat") ?? lat;
        double p = Opt("p") ?? Archaeo.StandardPressureHPa, t = Opt("t") ?? Archaeo.StandardTemperatureC;
        if (Opt("az") is { } az)
            return new OrientationInput(name, la, Wrap(az), Math.Abs(Opt("azs") ?? azS), Opt("alt") ?? 0, Math.Abs(Opt("alts") ?? altS),
                PressureHPa: p, TemperatureC: t);
        if (Opt("dec") is { } dec)
            return new OrientationInput(name, la, null, 0, nullAlt, 0, dec, Math.Abs(Opt("decs") ?? decS), p, t);
        return null;
    }

    private static Dictionary<string, int>? Header(string[] f)
    {
        var c = new Dictionary<string, int>();
        for (int i = 0; i < f.Length; i++)
        {
            string h = f[i].ToLowerInvariant().Replace(" ", "");
            if (h.Contains("moon") || h.Contains("min") || h.Contains("max")) continue;
            bool err = h.Contains("sd") || h.Contains("sig") || h.Contains("err") || h.Contains("unc") || h.Contains('±')
                       || h.Contains("+-") || h.Contains('σ');
            string? key =
                h.StartsWith("lat") ? "lat" :
                h.Contains("press") ? "p" :
                h.StartsWith("temp") ? "t" :
                h.Contains("az") ? (err ? "azs" : "az") :
                h.Contains("alt") ? (err ? "alts" : "alt") :
                h.Contains("dec") ? (err ? "decs" : "dec") :
                h.Contains("name") || h == "id" || h.Contains("structure") || h.Contains("label") ? "name" :
                h == "site" ? "site" : null;
            if (key != null) c.TryAdd(key, i);
        }
        if (!c.ContainsKey("name") && c.TryGetValue("site", out int site)) c["name"] = site;
        return c.ContainsKey("az") || c.ContainsKey("dec") ? c : null;
    }

    private static double Wrap(double az) => ((az % 360) + 360) % 360;

    private static string[] Split(string line, char sep)
    {
        if (sep == ' ') return line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var list = new List<string>();
        var sb = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char ch = line[i];
            if (quoted)
            {
                if (ch == '"' && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                else if (ch == '"') quoted = false;
                else sb.Append(ch);
            }
            else if (ch == '"') quoted = true;
            else if (ch == sep) { list.Add(sb.ToString().Trim()); sb.Clear(); }
            else sb.Append(ch);
        }
        list.Add(sb.ToString().Trim());
        return list.ToArray();
    }

    private static bool TryNum(string s, char sep, out double v)
    {
        s = s.Trim().Replace('−', '-').Replace("°", "").Replace("+", "");
        // Where the comma does not separate fields it is a decimal comma: semicolon lists, and the tab-separated text a
        // spreadsheet copies on a system that writes 112,5.
        if (sep != ',') s = s.Replace(',', '.');
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && double.IsFinite(v);
    }

    private static double Num(string s, char sep) =>
        TryNum(s, sep, out var v) ? v : throw new FormatException($"\"{s}\" is not a number.");

    /// <summary>
    /// The text table: one row per structure (tab separated), declination ± σ, nearest target and the distance in σ,
    /// after a few '#' lines with the settings and, if tested, the p-values, clusters and peaks.
    /// </summary>
    public static string TableText(IReadOnlyList<CurvigramRow> rows, CurvigramResult? test, IEnumerable<string> settingsLines)
    {
        var inv = CultureInfo.InvariantCulture;
        static string S(double v, string f) => v.ToString(f, CultureInfo.InvariantCulture);
        var sb = new StringBuilder();
        foreach (var l in settingsLines) sb.Append("# ").AppendLine(l);
        if (test is { Tested: true })
        {
            sb.AppendLine(string.Create(inv,
                $"# Random-orientation test: {test.Simulations} simulations, seed {test.Seed}, {test.Confidence * 100:0.#}% envelope, {(test.Tails == 2 ? "two" : "one")}-tailed; global p = {test.GlobalP:0.####}"));
            foreach (var c in test.Clusters)
                sb.AppendLine(string.Create(inv,
                    $"# {(c.Excess ? "Excess" : "Deficit")} {c.StartDeg:+0.0;-0.0}° to {c.EndDeg:+0.0;-0.0}°: adjusted p = {c.PValue:0.####}"));
            foreach (var p in test.Peaks)
                sb.AppendLine(string.Create(inv, $"# z-score peak at {p.DeclinationDeg:+0.00;-0.00}°: {p.Z:0.00}σ"));
        }
        sb.AppendLine("name\tlatitude_deg\tazimuth_deg\taz_sd_deg\tapparent_altitude_deg\talt_sd_deg\tdeclination_deg\tdec_sd_deg\tnearest_target\ttarget_dec_deg\tdistance_sd\ttest_horizon");
        foreach (var r in rows)
        {
            var o = r.Input;
            sb.AppendLine(string.Join('\t',
                o.Name.Replace('\t', ' '), S(o.LatitudeDeg, "F4"),
                o.AzimuthDeg is { } a ? S(a, "F2") : "", o.IsDirect ? "" : S(o.AzimuthSigmaDeg, "F2"),
                o.IsDirect ? "" : S(o.ApparentAltitudeDeg, "F2"), o.IsDirect ? "" : S(o.AltitudeSigmaDeg, "F2"),
                S(r.Reduced.DeclinationDeg, "F2"), S(r.Reduced.SigmaDeg, "F2"),
                r.Nearest?.Name ?? "", r.Nearest is { } t ? S(t.DeclinationDeg, "F2") : "",
                double.IsFinite(r.DistanceSigma) ? S(r.DistanceSigma, "+0.0;-0.0") : "",
                (o.NullHorizonNote ?? "").Replace('\t', ' ')));
        }
        return sb.ToString();
    }
}
