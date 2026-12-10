using CosineKitty;

namespace AstroTool.Core.Sky;

/// <summary>Which ΔT (TT − UT) model the engine uses.</summary>
public enum DeltaTModel
{
    /// <summary>
    /// Stephenson, Morrison &amp; Hohenkerk 2016 with the Morrison et al. 2021 "Addendum 2020" spline: fitted to
    /// Babylonian, Chinese, Greek, Arab and European eclipse and occultation records, −720 to 2019.
    /// </summary>
    StephensonMorrisonHohenkerk = 0,

    /// <summary>Espenak &amp; Meeus 2006 polynomials (Five Millennium Canon), built on Morrison &amp; Stephenson 2004.</summary>
    EspenakMeeus = 1,
}

/// <summary>
/// ΔT = TT − UT, in seconds, as a function of UT days since J2000 (Astronomy Engine's <c>AstroTime.ut</c>).
/// The vendored engine calls <see cref="Seconds(double)"/> for every UT↔TT conversion, so the model chosen here
/// applies to all positions, rise/set and event searches.
/// <para>
/// Thread safety: <see cref="Model"/> is the process-wide choice (the app's setting; atomic, volatile).
/// <see cref="Use"/> overrides it for the current logical call context only (an <see cref="AsyncLocal{T}"/>, so it
/// flows into tasks started inside the scope and never leaks to other threads); tests use that so they can run in
/// parallel. Each <see cref="AstroTime"/> fixes its TT when created, so a calculation that is running while the
/// setting changes finishes consistently on whichever model its times were built with.
/// </para>
/// </summary>
public static class DeltaT
{
    /// <summary>
    /// Default: SMH 2016/2020. It is the current reference reconstruction from the historical record (HM Nautical
    /// Almanac Office), comes with published uncertainties, is the model Skyfield uses, and at 2000 BCE agrees with
    /// JPL Horizons' TDB − UT (46,065 s) to ~100 s, where Espenak–Meeus differs by ~600 s.
    /// </summary>
    public const DeltaTModel DefaultModel = DeltaTModel.StephensonMorrisonHohenkerk;

    private static int _model = (int)DefaultModel;
    private static readonly AsyncLocal<DeltaTModel?> Scoped = new();

    /// <summary>The process-wide model (the user's setting).</summary>
    public static DeltaTModel Model
    {
        get => (DeltaTModel)Volatile.Read(ref _model);
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            Volatile.Write(ref _model, (int)value);
        }
    }

    /// <summary>The model in effect here: a <see cref="Use"/> scope if one is active, else <see cref="Model"/>.</summary>
    public static DeltaTModel Current => Scoped.Value ?? Model;

    /// <summary>Use <paramref name="model"/> in this call context until the returned scope is disposed.</summary>
    public static IDisposable Use(DeltaTModel model)
    {
        if (!Enum.IsDefined(model)) throw new ArgumentOutOfRangeException(nameof(model));
        var previous = Scoped.Value;
        Scoped.Value = model;
        return new Scope(previous);
    }

    private sealed class Scope(DeltaTModel? previous) : IDisposable
    {
        private bool _done;
        public void Dispose()
        {
            if (_done) return;
            _done = true;
            Scoped.Value = previous;
        }
    }

    /// <summary>ΔT in seconds for the current model, plus this thread's shift if one is set (<see cref="ShiftOnThisThread(double)"/>).</summary>
    public static double Seconds(double ut) => Seconds(Current, ut) + _shiftSeconds;

    [ThreadStatic] private static double _shiftSeconds;

    /// <summary>Seconds added to ΔT on this thread (0 unless inside a <see cref="ShiftOnThisThread(double)"/> scope).</summary>
    public static double ShiftSecondsOnThisThread => _shiftSeconds;

    /// <summary>
    /// Adds <paramref name="seconds"/> to the engine's ΔT on this thread until the returned scope is disposed: every
    /// <see cref="AstroTime"/> created meanwhile, and so every position, rise/set and search, uses ΔT + shift. For
    /// "what if ΔT were different" sweeps (see <see cref="HistoricalEclipses"/>, which uses the equivalent rotation
    /// of the site and is checked against this). A thread-static, not an AsyncLocal (it is read on every UT↔TT
    /// conversion): use it in synchronous code only and dispose it on the thread that opened it. The explicit-model
    /// overloads and the sigma functions are not shifted.
    /// </summary>
    public static IDisposable ShiftOnThisThread(double seconds)
    {
        if (!double.IsFinite(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
        double previous = _shiftSeconds;
        _shiftSeconds = seconds;
        return new ShiftScope(previous);
    }

    private sealed class ShiftScope(double previous) : IDisposable
    {
        public void Dispose() => _shiftSeconds = previous;
    }

    /// <summary>ΔT (s) of <paramref name="model"/> as the app uses it: the published value plus <see cref="LunarEphemerisCorrection"/>.</summary>
    public static double Seconds(DeltaTModel model, double ut) =>
        PublishedSeconds(model, ut) + LunarEphemerisCorrection(JulianYear(ut));

    /// <summary>ΔT (s) exactly as the model's authors give it (no correction for the lunar ephemeris).</summary>
    public static double PublishedSeconds(DeltaTModel model, double ut) => model switch
    {
        DeltaTModel.EspenakMeeus => Astronomy.DeltaT_EspenakMeeus(ut),
        _ => StephensonMorrisonHohenkerk(JulianYear(ut)),
    };

    /// <summary>Last year with a lunar-ephemeris correction, and its size: b·((year₀ − year)/100)² seconds before year₀.</summary>
    public const double LunarCorrectionEndYear = 755, LunarCorrectionSecondsPerCentury2 = 0.42;

    /// <summary>
    /// Seconds added to a published ΔT so that it goes with the Moon this app computes (the engine fitted to JPL DE441).
    /// <para>
    /// A ΔT from ancient eclipses is the clock offset that puts the <i>authors'</i> Moon where the record needs it, so it
    /// belongs to their lunar ephemeris. Both models here rest on the same one before the telescope: the analytical
    /// theory "j = 2" with a tidal acceleration of −26″/cy² (Morrison &amp; Stephenson 2004, which Espenak &amp; Meeus
    /// fitted; Stephenson, Morrison &amp; Hohenkerk 2016 §3a, who use DE430 only after 1600). The DE441 Moon runs behind
    /// that one in antiquity, so the same record needs a larger ΔT here. Measured, not derived from the two theories'
    /// nominal accelerations (those are not comparable between theories): for 41 solar-eclipse records of SMH 2016's
    /// tables S10 and S11 (709 BCE to 1575 CE; 14 at sites printed in their supplement, 27 at the records' well-known
    /// sites, accepted where both limits or a critical one reproduce) the app's central-path ΔT limits were compared
    /// with theirs, 75 limits in all. Ours minus theirs: 0 ± 13 s (mean, scatter of one record) for the 21 records
    /// after 800 CE; +8 to +17 s for four of 702–822; +20 to +40 s around the turn of the era; +70 to +100 s for
    /// 709–431 BCE (+45 at 601 BCE). b·((755 − year)/100)² with b = 0.42 s/cy² leaves a mean residual of 0 s and an RMS of 16 s per
    /// record (11 s for the 14 printed sites); b is good to about ± 0.06 (0.38 by least squares, 0.46 by least absolute
    /// residuals, 0.48 from the printed sites alone) and the end year to a few centuries (600 to 950 fit alike). Round 5
    /// had 0.53 from three of these records and an indirect comparison with the Five Millennium Canon. Later than 755
    /// nothing is added. Before 709 BCE it is an extrapolation (590 s at 3000 BCE, against an uncertainty of ΔT itself
    /// of hours). The Canon's own term −0.000012932 (y − 1955)² s converts to <i>its</i> ephemeris (ELP-2000/82) and
    /// is not used. See DECISIONS.md 2026-12-10 "ΔT lunar-ephemeris term refitted on 41 records".
    /// </para>
    /// </summary>
    public static double LunarEphemerisCorrection(double year)
    {
        if (!(year < LunarCorrectionEndYear)) return 0; // also NaN
        double c = (LunarCorrectionEndYear - year) / 100;
        return LunarCorrectionSecondsPerCentury2 * c * c;
    }

    /// <summary>Approximate 1-sigma uncertainty of ΔT in seconds for the current model.</summary>
    public static double SigmaSeconds(double ut) => SigmaSeconds(Current, ut);

    public static double SigmaSeconds(DeltaTModel model, double ut) => model switch
    {
        DeltaTModel.EspenakMeeus => EspenakMeeusSigma(2000 + ut / 365.25),
        _ => StephensonMorrisonHohenkerkSigma(JulianYear(ut)),
    };

    /// <summary>First and last year of the observations behind both models (SMH spline: −720 to 2019).</summary>
    public const double ObservedFromYear = -720, ObservedToYear = 2019;

    /// <summary>
    /// Calibration year of <see cref="ExtrapolationSigmaSeconds"/> for the past: −500, as Espenak and Meeus take it
    /// (the future is counted from <see cref="ObservedToYear"/>, where they had 2005, the end of their data).
    /// </summary>
    public const double ExtrapolationPastCalibrationYear = -500;

    /// <summary>
    /// Standard error (s) of ΔT extrapolated N years beyond the calibration year, by P.J. Huber's Brownian-motion
    /// model of the length of day, in the form Espenak and Meeus print it (Five Millennium Canon of Solar Eclipses,
    /// NASA/TP-2006-214141; https://eclipse.gsfc.nasa.gov/SEhelp/uncertainty2004.html, citing Huber 2000 in
    /// "Astronomical Amusements"): σ = 365.25 · N · √((N·Q/3)(1 + N/M)) / 1000 s, Q = 0.058 ms²/yr, M = 2500 yr
    /// (the span of the observations, −500 to +2000). Past dates reproduce their Table 3: 622 s at −1000, 3,732 s
    /// at −2000, 8,978 s at −3000, 16,291 s at −4000. Huber's journal version (J. Geodesy 80, 2006, 283–303) says
    /// "1 h" for 1,500 years in its abstract: this gives 1.04 h. It grows faster than the t² scaling of
    /// <see cref="SigmaSeconds(double)"/>: 2.5 h at 3000 BCE, 7 h at 5000 BCE.
    /// See DECISIONS.md 2026-12-10 "Source check of from-memory values".
    /// </summary>
    public static double ExtrapolationSigmaSeconds(double year)
    {
        if (double.IsNaN(year)) return double.NaN;
        double n = year < ExtrapolationPastCalibrationYear ? ExtrapolationPastCalibrationYear - year
            : year > ObservedToYear ? year - ObservedToYear : 0;
        const double q = 0.058, m = 2500;
        return 0.36525 * n * Math.Sqrt(n * q / 3 * (1 + n / m));
    }

    /// <summary>
    /// The uncertainty to show the user: the larger of the model's own figure (<see cref="SigmaSeconds(double)"/>)
    /// and Huber's extrapolation error (<see cref="ExtrapolationSigmaSeconds"/>). Inside −720…2019 it is the model's
    /// (from −720 to −500 Huber's figure is not zero but stays below both models').
    /// </summary>
    public static double CautiousSigmaSeconds(double ut) => CautiousSigmaSeconds(Current, ut);

    public static double CautiousSigmaSeconds(DeltaTModel model, double ut) =>
        Math.Max(SigmaSeconds(model, ut), ExtrapolationSigmaSeconds(JulianYear(ut)));

    public static string Name(DeltaTModel model) => model switch
    {
        DeltaTModel.EspenakMeeus => "Espenak & Meeus 2006",
        _ => "Stephenson, Morrison & Hohenkerk 2016 (2020 update)",
    };

    /// <summary>Short label for readouts.</summary>
    public static string ShortName(DeltaTModel model) => model switch
    {
        DeltaTModel.EspenakMeeus => "Espenak–Meeus 2006",
        _ => "SMH 2016/2020",
    };

    public static string Description(DeltaTModel model) => model switch
    {
        DeltaTModel.EspenakMeeus =>
            "Polynomials from NASA's Five Millennium Canon of Solar Eclipses, based on Morrison & Stephenson 2004; " +
            "−20 + 32u² (u = centuries from 1820) outside −500…2150. Uncertainty here: an approximation of their 0.8u² s." + LunarNote,
        _ =>
            "Cubic spline fitted to ancient and medieval eclipse timings and occultations, −720 to 2019 (Proc. R. Soc. A " +
            "472:20160404; Addendum 2020, 478:20200776). Outside that range, the authors' extrapolated table −2000…2500 " +
            "with their error estimates, then their long-term trend (parabola 32.5 t² plus the 1,500-year oscillation)." + LunarNote,
    };

    private const string LunarNote =
        " Before 755 CE a small term is added (0.42 s × centuries before 755, squared: 97 s at 763 BCE) so the value " +
        "goes with this app's Moon (JPL DE441) and not the authors' lunar theory.";

    /// <summary>Julian epoch year (2000.0 = J2000) for UT days since J2000.</summary>
    public static double JulianYear(double ut) => 2000.0 + ut / 365.25;

    // ---------------------------------------------------------------------------------------------------------------
    // Stephenson, Morrison & Hohenkerk.
    // Sources (authors' own figshare deposits, fetched 2026-12-03):
    //  * Spline: "Table S15: The Polynomial Coefficients for DT -720.0 to 2019.0  v. 2020", Table-S15.2020.txt,
    //    doi:10.6084/m9.figshare.29920388 - the coefficients of L.V. Morrison, F.R. Stephenson, C.Y. Hohenkerk and
    //    M. Zawilski, "Addendum 2020 to 'Measurement of the Earth's rotation: 720 BC to AD 2015'", Proc. R. Soc. A 478
    //    (2021), doi:10.1098/rspa.2020.0776; original analysis F.R. Stephenson, L.V. Morrison and C.Y. Hohenkerk,
    //    Proc. R. Soc. A 472:20160404 (2016), doi:10.1098/rspa.2016.0404. For K_i <= Y <= K_i+1:
    //    t = (Y - K_i)/(K_i+1 - K_i), DT = a0 + a1 t + a2 t^2 + a3 t^3 seconds.
    //  * Outside -720..2019 and all uncertainties: "Table DT and lod -2000 to +2500 (v 2020)",
    //    Table-DT-lod4500yrs.2020.txt, doi:10.6084/m9.figshare.30111661 (DT, its error, lod and its error). We
    //    interpolate its DT values with cubic Hermite segments whose slopes are its lod values
    //    (dDT/dyear [s] = 0.36525 lod [ms]), joined to the spline ends with the spline's own value and slope.
    //    The table's -800 row (22,000 s, lod -48 ms) and the spline's -720 end (20,372 s, lod -44.2 ms) imply a mean
    //    slope of -20.4 s/yr between them, steeper than either end (the extrapolation was not made to join the spline
    //    exactly); the Hermite segment there absorbs that ~280 s mismatch, well inside the table's 400 s error. (Its
    //    -700 row, 20,250 s, is 200 s off the spline it says it was computed from, which gives 20,050 s: a typo.)
    //  * Before -2000 and after 2500: the 2016 paper's long-term trend, eq. (4.1) DT = -320 + 32.5 t^2 s plus the
    //    integral of the 1,500-year lod oscillation of eq. (5.1), lod = 1.78 t - 4.0 sin(2 pi t / 15) ms (t in
    //    centuries from 1825), shifted to meet the table at its ends. The paper calls this extrapolation "somewhat
    //    conjectural"; the uncertainty beyond the table is our extension (the table's edge error scaled by t^2).
    // ---------------------------------------------------------------------------------------------------------------

    /// <summary>ΔT (s) by Stephenson, Morrison &amp; Hohenkerk 2016/2020 for a (Julian) decimal year.</summary>
    public static double StephensonMorrisonHohenkerk(double year)
    {
        if (double.IsNaN(year)) return double.NaN;
        if (year < PastNodes[0, 0]) return PastNodes[0, 1] + LongTerm(year) - LongTerm(PastNodes[0, 0]);
        if (year < SplineK[0]) return Hermite(PastNodes, year);
        if (year <= SplineK[^1]) return Spline(year);
        int last = FutureNodes.GetLength(0) - 1;
        if (year <= FutureNodes[last, 0]) return Hermite(FutureNodes, year);
        return FutureNodes[last, 1] + LongTerm(year) - LongTerm(FutureNodes[last, 0]);
    }

    /// <summary>1-sigma uncertainty (s) of <see cref="StephensonMorrisonHohenkerk"/>, from the authors' table.</summary>
    public static double StephensonMorrisonHohenkerkSigma(double year)
    {
        if (double.IsNaN(year)) return double.NaN;
        if (year <= SigmaYear[0]) return SigmaTable[0] * Sq(Centuries1825(year) / Centuries1825(SigmaYear[0]));
        if (year >= SigmaYear[^1]) return SigmaTable[^1] * Sq(Centuries1825(year) / Centuries1825(SigmaYear[^1]));
        int i = Array.BinarySearch(SigmaYear, year);
        if (i >= 0) return SigmaTable[i];
        i = ~i - 1;
        double f = (year - SigmaYear[i]) / (SigmaYear[i + 1] - SigmaYear[i]);
        return SigmaTable[i] + f * (SigmaTable[i + 1] - SigmaTable[i]);
    }

    private static double Sq(double x) => x * x;
    private static double Centuries1825(double year) => (year - 1825) / 100;

    /// <summary>Long-term trend of the 2016 paper: 32.5 t² + the integral of the −4.0 sin(2πt/15) ms lod oscillation.</summary>
    private static double LongTerm(double year)
    {
        double t = Centuries1825(year);
        const double oscillation = 4.0e-3 * 36525 * 15 / (2 * Math.PI); // ms of lod -> s of ΔT: 348.8 s
        return 32.5 * t * t + oscillation * Math.Cos(2 * Math.PI * t / 15);
    }

    private static double Spline(double year)
    {
        int i = Array.BinarySearch(SplineK, year);
        if (i < 0) i = ~i - 1;
        if (i >= SplineK.Length - 1) i = SplineK.Length - 2;
        double t = (year - SplineK[i]) / (SplineK[i + 1] - SplineK[i]);
        double v = SplineA[i, 0] + t * (SplineA[i, 1] + t * (SplineA[i, 2] + t * SplineA[i, 3]));
        // The published coefficients are rounded to 1 ms, so neighbouring rows meet with gaps of up to ~2 ms. Close
        // them (linearly across the row): the engine inverts ΔT by iteration, which never converges across a jump.
        if (i < SplineK.Length - 2)
        {
            double end = SplineA[i, 0] + SplineA[i, 1] + SplineA[i, 2] + SplineA[i, 3];
            v += t * (SplineA[i + 1, 0] - end);
        }
        return v;
    }

    /// <summary>Cubic Hermite through rows of { year, ΔT s, dΔT/dyear s }.</summary>
    private static double Hermite(double[,] n, double year)
    {
        int i = 0, last = n.GetLength(0) - 1;
        while (i < last - 1 && year > n[i + 1, 0]) i++;
        double h = n[i + 1, 0] - n[i, 0], s = (year - n[i, 0]) / h;
        double s2 = s * s, s3 = s2 * s;
        return (2 * s3 - 3 * s2 + 1) * n[i, 1] + (s3 - 2 * s2 + s) * h * n[i, 2]
             + (-2 * s3 + 3 * s2) * n[i + 1, 1] + (s3 - s2) * h * n[i + 1, 2];
    }

    /// <summary>lod (ms) to the slope of ΔT (s per year).</summary>
    private const double LodToSlope = 0.36525;

    // Table S15 v. 2020: knots K_i (years) and a0..a3 (s) for each interval.
    private static readonly double[] SplineK =
    {
        -720, -100, 400, 1000, 1150, 1300, 1500, 1600, 1650, 1720, 1800, 1810,
        1820, 1830, 1840, 1850, 1855, 1860, 1865, 1870, 1875, 1880, 1885, 1890,
        1895, 1900, 1905, 1910, 1915, 1920, 1925, 1930, 1935, 1940, 1945, 1950,
        1953, 1956, 1959, 1962, 1965, 1968, 1971, 1974, 1977, 1980, 1983, 1986,
        1989, 1992, 1995, 1998, 2001, 2004, 2007, 2010, 2013, 2016, 2019,
    };

    private static readonly double[,] SplineA =
    {
        { 20371.848, -9999.586, 776.247, 409.160 },
        { 11557.668, -5822.270, 1303.151, -503.433 },
        { 6535.116, -5671.519, -298.291, 1085.087 },
        { 1650.393, -753.210, 184.811, -25.346 },
        { 1056.647, -459.628, 108.771, -24.641 },
        { 681.149, -421.345, 61.953, -29.414 },
        { 292.343, -192.841, -6.572, 16.197 },
        { 109.127, -78.697, 10.505, 3.018 },
        { 43.952, -68.089, 38.333, -2.127 },
        { 12.068, 2.507, 41.731, -37.939 },
        { 18.367, -3.481, -1.126, 1.918 },
        { 15.678, 0.021, 4.629, -3.812 },
        { 16.516, -2.157, -6.806, 3.250 },
        { 10.804, -6.018, 2.944, -0.096 },
        { 7.634, -0.416, 2.658, -0.539 },
        { 9.338, 1.642, 0.261, -0.883 },
        { 10.357, -0.486, -2.389, 1.558 },
        { 9.040, -0.591, 2.284, -2.477 },
        { 8.255, -3.456, -5.148, 2.720 },
        { 2.371, -5.593, 3.011, -0.914 },
        { -1.126, -2.314, 0.269, -0.039 },
        { -3.210, -1.893, 0.152, 0.563 },
        { -4.388, 0.101, 1.842, -1.438 },
        { -3.884, -0.531, -2.474, 1.871 },
        { -5.017, 0.134, 3.138, -0.232 },
        { -1.977, 5.715, 2.443, -1.257 },
        { 4.923, 6.828, -1.329, 0.720 },
        { 11.142, 6.330, 0.831, -0.825 },
        { 17.479, 5.518, -1.643, 0.262 },
        { 21.617, 3.020, -0.856, 0.008 },
        { 23.789, 1.333, -0.831, 0.127 },
        { 24.418, 0.052, -0.449, 0.142 },
        { 24.164, -0.419, -0.022, 0.702 },
        { 24.426, 1.645, 2.086, -1.106 },
        { 27.050, 2.499, -1.232, 0.614 },
        { 28.932, 1.127, 0.220, -0.277 },
        { 30.002, 0.737, -0.610, 0.631 },
        { 30.760, 1.409, 1.282, -0.799 },
        { 32.652, 1.577, -1.115, 0.507 },
        { 33.621, 0.868, 0.406, 0.199 },
        { 35.093, 2.275, 1.002, -0.414 },
        { 37.956, 3.035, -0.242, 0.202 },
        { 40.951, 3.157, 0.364, -0.229 },
        { 44.244, 3.199, -0.323, 0.172 },
        { 47.291, 3.069, 0.193, -0.192 },
        { 50.361, 2.878, -0.384, 0.081 },
        { 52.936, 2.354, -0.140, -0.165 },
        { 54.984, 1.577, -0.637, 0.448 },
        { 56.373, 1.648, 0.708, -0.276 },
        { 58.453, 2.235, -0.121, 0.110 },
        { 60.678, 2.324, 0.210, -0.313 },
        { 62.898, 1.804, -0.729, 0.109 },
        { 64.083, 0.674, -0.402, 0.199 },
        { 64.553, 0.466, 0.194, -0.017 },
        { 65.197, 0.804, 0.144, -0.084 },
        { 66.061, 0.839, -0.109, 0.128 },
        { 66.920, 1.007, 0.277, -0.095 },
        { 68.109, 1.277, -0.007, -0.139 },
    };

    // Authors' extrapolated table: { year, ΔT s, lod ms } -> { year, ΔT s, slope s/yr }, joined to the spline ends.
    private static readonly double[,] PastNodes = Nodes(new double[,]
    {
        { -2000, 46000, -69 }, { -1900, 43500, -66 }, { -1800, 41200, -63 }, { -1700, 38900, -60 },
        { -1600, 36800, -57 }, { -1500, 34800, -54 }, { -1400, 32900, -52 }, { -1300, 31000, -51 },
        { -1200, 29100, -50 }, { -1100, 27300, -50 }, { -1000, 25500, -49 }, { -900, 23700, -49 },
        { -800, 22000, -48 },
    }, splineEndAtStart: false);

    private static readonly double[,] FutureNodes = Nodes(new double[,]
    {
        { 2020, 69.00, 0.1 }, { 2030, 67, 0.2 }, { 2040, 68, 0.3 }, { 2050, 70, 0.5 }, { 2100, 80, 1 },
        { 2200, 160, 3 }, { 2300, 330, 6 }, { 2400, 610, 9 }, { 2500, 1000, 12 },
    }, splineEndAtStart: true);

    private static double[,] Nodes(double[,] table, bool splineEndAtStart)
    {
        int n = table.GetLength(0);
        var r = new double[n + 1, 3];
        int o = splineEndAtStart ? 1 : 0;
        for (int i = 0; i < n; i++)
        {
            r[i + o, 0] = table[i, 0];
            r[i + o, 1] = table[i, 1];
            r[i + o, 2] = table[i, 2] * LodToSlope;
        }
        int e = splineEndAtStart ? 0 : n;
        int k = splineEndAtStart ? SplineK.Length - 2 : 0;
        double h = SplineK[k + 1] - SplineK[k], t = splineEndAtStart ? 1 : 0;
        r[e, 0] = splineEndAtStart ? SplineK[^1] : SplineK[0];
        r[e, 1] = SplineA[k, 0] + t * (SplineA[k, 1] + t * (SplineA[k, 2] + t * SplineA[k, 3]));
        r[e, 2] = (SplineA[k, 1] + t * (2 * SplineA[k, 2] + t * 3 * SplineA[k, 3])) / h;
        return r;
    }

    // Error column of the authors' table at the years where it changes (linear in between).
    private static readonly double[] SigmaYear =
    {
        -2000, -1700, -1600, -1000, -900, -800, -720, -700, -600, -500, -400, -300, -200, -100, 0, 100, 200, 300, 400,
        500, 600, 700, 800, 900, 1000, 1610, 1620, 1650, 1660, 1670, 1680, 1720, 1730, 1760, 1770, 1790, 1800, 1801,
        1802, 1804, 1805, 1808, 1809, 1830, 1831, 1870, 1871, 2020, 2030, 2040, 2050, 2100, 2200, 2300, 2400, 2500,
    };

    private static readonly double[] SigmaTable =
    {
        1000, 1000, 700, 700, 400, 400, 180, 170, 160, 150, 130, 120, 110, 100, 90, 80, 70, 60, 50,
        40, 40, 30, 25, 20, 15, 15, 20, 20, 15, 10, 5, 5, 2, 2, 1, 1, 0.5, 0.5,
        0.4, 0.4, 0.3, 0.3, 0.2, 0.2, 0.1, 0.1, 0.05, 0.05, 2, 4, 6, 10, 20, 30, 50, 100,
    };

    // ---------------------------------------------------------------------------------------------------------------
    // Espenak & Meeus: the values are Astronomy Engine's DeltaT_EspenakMeeus. Their Canon gives no error model; this
    // approximates Morrison & Stephenson's 0.8 u^2 s (u in centuries from 1820) for ancient dates, about a second in
    // the telescopic era, growing again into the unknown future.
    // ---------------------------------------------------------------------------------------------------------------
    private static double EspenakMeeusSigma(double year)
    {
        if (year >= 1955 && year <= 2030) return 0.1;
        if (year > 2030) { double tf = (year - 2030) / 100; return Math.Max(1, 30 * tf * tf + 10 * tf); }
        if (year >= 1600) return Math.Max(0.5, (1955 - year) / 30);
        double t = (year - 1820) / 100;
        return Math.Max(20, 0.8 * t * t);
    }
}
