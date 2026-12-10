namespace AstroTool.Core.Sky;

/// <summary>
/// Long-term precession of Vondrák, Capitaine &amp; Wallace (2011, A&amp;A 534, A22; corrigendum 2012, A&amp;A 541, C1):
/// the mean ecliptic pole and mean equator pole of date as unit vectors in the J2000 mean equatorial frame, valid
/// ±200,000 years from J2000 (a few arcseconds over historical time; it matches IAU 2006 near J2000). Coefficients
/// and test values as in SOFA/ERFA <c>ltpecl</c>, <c>ltpequ</c>, <c>ltp</c> (ERFA, BSD licence).
/// Frame bias (ICRS vs J2000 mean equator, 23 mas) is ignored: far below anything drawn.
/// </summary>
public static class Precession
{
    private const double Asec = Math.PI / 180 / 3600;
    private const double Eps0 = 84381.406 * Asec; // obliquity at J2000 (IAU 2006)

    // P_A, Q_A: polynomial (arcsec, powers of T centuries) and periodic terms [period (centuries), Pc, Qc, Ps, Qs].
    private static readonly double[] PPol = { 5851.607687, -0.1189000, -0.00028913, 0.000000101 };
    private static readonly double[] QPol = { -1600.886300, 1.1689818, -0.00000020, -0.000000437 };
    private static readonly double[,] PqPer =
    {
        { 708.15, -5486.751211, -684.661560, 667.666730, -5523.863691 },
        { 2309.00, -17.127623, 2446.283880, -2354.886252, -549.747450 },
        { 1620.00, -617.517403, 399.671049, -428.152441, -310.998056 },
        { 492.20, 413.442940, -356.652376, 376.202861, 421.535876 },
        { 1183.00, 78.614193, -186.387003, 184.778874, -36.776172 },
        { 622.00, -180.732815, -316.800070, 335.321713, -145.278396 },
        { 882.00, -87.676083, 198.296701, -185.138669, -34.744450 },
        { 547.00, 46.140315, 101.135679, -120.972830, 22.885731 },
    };

    // X_A, Y_A of the equator pole: same layout.
    private static readonly double[] XPol = { 5453.282155, 0.4252841, -0.00037173, -0.000000152 };
    private static readonly double[] YPol = { -73750.930350, -0.7675452, -0.00018725, 0.000000231 };
    private static readonly double[,] XyPer =
    {
        { 256.75, -819.940624, 75004.344875, 81491.287984, 1558.515853 },
        { 708.15, -8444.676815, 624.033993, 787.163481, 7774.939698 },
        { 274.20, 2600.009459, 1251.136893, 1251.296102, -2219.534038 },
        { 241.45, 2755.175630, -1102.212834, -1257.950837, -2523.969396 },
        { 2309.00, -167.659835, -2660.664980, -2966.799730, 247.850422 },
        { 492.20, 871.855056, 699.291817, 639.744522, -846.485643 },
        { 396.10, 44.769698, 153.167220, 131.600209, -1393.124055 },
        { 288.90, -512.313065, -950.865637, -445.040117, 368.526116 },
        { 231.10, -819.415595, 499.754645, 584.522874, 749.045012 },
        { 1610.00, -538.071099, -145.188210, -89.756563, 444.704518 },
        { 620.00, -189.793622, 558.116553, 524.429630, 235.934465 },
        { 157.87, -402.922932, -23.923029, -13.549067, 374.049623 },
        { 220.30, 179.516345, -165.405086, -210.157124, -171.330180 },
        { 1200.00, -9.814756, 9.344131, -44.919798, -22.899655 },
    };

    /// <summary>Julian epoch (e.g. 2000.0) of a TT instant given in days since J2000 (Astronomy Engine's <c>tt</c>).</summary>
    public static double JulianEpoch(double ttDays) => 2000.0 + ttDays / 365.25;

    private static (double A, double B) Series(double epj, double[] aPol, double[] bPol, double[,] per)
    {
        double t = (epj - 2000.0) / 100.0, a = 0, b = 0, w = 2 * Math.PI * t;
        for (int i = 0; i < per.GetLength(0); i++)
        {
            var (s, c) = Math.SinCos(w / per[i, 0]);
            a += c * per[i, 1] + s * per[i, 3];
            b += c * per[i, 2] + s * per[i, 4];
        }
        w = 1;
        for (int i = 0; i < aPol.Length; i++) { a += aPol[i] * w; b += bPol[i] * w; w *= t; }
        return (a * Asec, b * Asec);
    }

    /// <summary>Unit vector of the mean ecliptic pole of date in the J2000 mean equatorial frame (ERFA <c>ltpecl</c>).</summary>
    public static double[] EclipticPole(double epj)
    {
        var (p, q) = Series(epj, PPol, QPol, PqPer);
        double w = Math.Sqrt(Math.Max(0, 1 - p * p - q * q)), s = Math.Sin(Eps0), c = Math.Cos(Eps0);
        return new[] { p, -q * c - w * s, -q * s + w * c };
    }

    // The engine asks for the matrix and the obliquity of the same instant, often several times: remember the two
    // poles of the last epoch on each thread. The arrays are private to this class and never changed.
    [ThreadStatic] private static double[]? _lastEquatorPole, _lastEclipticPole;
    [ThreadStatic] private static double _lastEpoch;

    private static (double[] Equator, double[] Ecliptic) Poles(double epj)
    {
        if (_lastEquatorPole == null || _lastEpoch != epj)
        {
            _lastEclipticPole = EclipticPole(epj);
            _lastEquatorPole = EquatorPole(epj);
            _lastEpoch = epj;
        }
        return (_lastEquatorPole, _lastEclipticPole!);
    }

    /// <summary>Unit vector of the mean equator pole of date (the mean celestial pole) in the J2000 frame (ERFA <c>ltpequ</c>).</summary>
    public static double[] EquatorPole(double epj)
    {
        var (x, y) = Series(epj, XPol, YPol, XyPer);
        return new[] { x, y, Math.Sqrt(Math.Max(0, 1 - x * x - y * y)) };
    }

    /// <summary>
    /// Precession matrix (row-major 3x3) taking J2000 mean equatorial vectors to the mean equator and equinox of date
    /// (ERFA <c>ltp</c>): rows are the equinox of date, the 90° point and the pole, all in J2000 coordinates.
    /// </summary>
    public static double[] Matrix(double epj)
    {
        var (pe, pc) = Poles(epj);
        var x = Unit(Cross(pe, pc));
        var y = Cross(pe, x);
        return new[] { x[0], x[1], x[2], y[0], y[1], y[2], pe[0], pe[1], pe[2] };
    }

    /// <summary>Mean obliquity of the ecliptic of date, degrees: the angle between the two poles.</summary>
    public static double MeanObliquityDeg(double epj)
    {
        var (pe, pc) = Poles(epj);
        // atan2 of |cross| and dot: accurate at every angle.
        return Math.Atan2(Norm(Cross(pe, pc)), pe[0] * pc[0] + pe[1] * pc[1] + pe[2] * pc[2]) * 180 / Math.PI;
    }

    /// <summary>The equinox of date (ascending node of the ecliptic on the equator) in J2000 coordinates.</summary>
    public static double[] Equinox(double epj) => Unit(Cross(EquatorPole(epj), EclipticPole(epj)));

    /// <summary>
    /// Longitude and latitude (degrees) on the mean ecliptic and equinox of date of a direction given in the J2000
    /// equatorial frame (need not be a unit vector).
    /// </summary>
    public static (double LonDeg, double LatDeg) EclipticOfDate(double[] j2000, double epj)
    {
        var (equatorPole, pole) = Poles(epj);
        var x = Unit(Cross(equatorPole, pole));
        var y = Cross(pole, x);
        var v = Unit(j2000);
        double lon = Math.Atan2(Dot(v, y), Dot(v, x)) * 180 / Math.PI;
        return ((lon + 360) % 360, Math.Asin(Math.Clamp(Dot(v, pole), -1, 1)) * 180 / Math.PI);
    }

    // ---- Sidereal time on the same precession ----

    private static readonly object AdvanceLock = new();
    // [0] = precession in right ascension accumulated since J2000 (radians), [1] = its rate (radians per century),
    // at t = +k (forward) or -k (backward) centuries. Grown on demand, replaced whole (readers need no lock).
    private static volatile double[][]? _advanceForward, _advanceBackward;
    private const int AdvanceLimit = 2000; // centuries: the model's stated range

    /// <summary>
    /// Rate at which the mean equinox moves back along the moving mean equator, measured against a point of the
    /// equator that does not rotate about the pole (the celestial intermediate origin): x·dy/dt for the frame of date
    /// (x to the equinox, y 90° east of it). Radians per century, about 4612″.
    /// </summary>
    private static double AdvanceRate(double t)
    {
        const double h = 0.001;
        var a = Matrix(2000 + 100 * (t - h));
        var b = Matrix(2000 + 100 * (t + h));
        return (a[0] * b[3] + a[1] * b[4] + a[2] * b[5] - (b[0] * a[3] + b[1] * a[4] + b[2] * a[5])) / (4 * h);
    }

    private static double[][] AdvanceTable(bool forward, int need)
    {
        var tab = forward ? _advanceForward : _advanceBackward;
        if (tab != null && tab[0].Length > need) return tab;
        lock (AdvanceLock)
        {
            tab = forward ? _advanceForward : _advanceBackward;
            int have = tab?[0].Length ?? 0;
            if (have > need) return tab!;
            int n = Math.Min(need + 33, AdvanceLimit + 2);
            var sum = new double[n];
            var rate = new double[n];
            if (have > 0) { Array.Copy(tab![0], sum, have); Array.Copy(tab[1], rate, have); }
            else { rate[0] = AdvanceRate(0); have = 1; }
            double s = forward ? 1 : -1;
            // Four-point Gauss-Legendre per century: the shortest period in the series is 158 centuries.
            const double x1 = 0.5 * 0.3399810435848563, x2 = 0.5 * 0.8611363115940526;
            const double w1 = 0.5 * 0.6521451548625461, w2 = 0.5 * 0.3478548451374538;
            for (int k = have; k < n; k++)
            {
                double mid = s * (k - 0.5);
                sum[k] = sum[k - 1] + s * (w1 * (AdvanceRate(mid - x1) + AdvanceRate(mid + x1))
                                         + w2 * (AdvanceRate(mid - x2) + AdvanceRate(mid + x2)));
                rate[k] = AdvanceRate(s * k);
            }
            tab = new[] { sum, rate };
            if (forward) _advanceForward = tab; else _advanceBackward = tab;
            return tab;
        }
    }

    /// <summary>
    /// Greenwich mean sidereal time minus the Earth rotation angle, in arcseconds, at TT <paramref name="t"/>
    /// Julian centuries from J2000: the precession in right ascension accumulated since J2000 under this model, plus
    /// the IAU 2006 value at J2000 (0.014506″). It is the integral of the equinox's motion along the equator relative
    /// to the non-rotating origin, so hour angles stay consistent with <see cref="Matrix"/> at any epoch, less
    /// 0.0038087″ per century: the slow turn of that origin caused by nutation (the secular term of the CIO locator
    /// s, IERS Conventions 2010 eq. 5.16), which the IAU expression also contains. Near J2000 it follows the IAU 2006
    /// polynomial of Capitaine, Wallace &amp; Chapront (2003): within 0.0015″ from 1800 to 2200, 0.01″ at 1500.
    /// The integral is tabulated per century on first use and interpolated (cubic Hermite).
    /// </summary>
    public static double SiderealAdvanceArcsec(double t)
    {
        double tau = Math.Min(Math.Abs(t), AdvanceLimit), over = Math.Abs(t) - tau;
        bool forward = t >= 0;
        int k = Math.Min((int)tau, AdvanceLimit - 1);
        var tab = AdvanceTable(forward, k + 1);
        double u = tau - k, s = forward ? 1 : -1;
        double p0 = tab[0][k], p1 = tab[0][k + 1], m0 = s * tab[1][k], m1 = s * tab[1][k + 1];
        double u2 = u * u, u3 = u2 * u;
        double v = (2 * u3 - 3 * u2 + 1) * p0 + (u3 - 2 * u2 + u) * m0 + (-2 * u3 + 3 * u2) * p1 + (u3 - u2) * m1;
        v += over * m1; // beyond the model's range: carry on at the last rate
        return 0.014506 + v / Asec - 0.00380865 * t;
    }

    private static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];

    private static double[] Cross(double[] a, double[] b) =>
        new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };

    private static double Norm(double[] v) => Math.Sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]);

    private static double[] Unit(double[] v) { double n = Norm(v); return new[] { v[0] / n, v[1] / n, v[2] / n }; }
}
