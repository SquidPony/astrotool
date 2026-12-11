using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Tests;

public class PrecessionTests
{
    private readonly ITestOutputHelper _out;
    public PrecessionTests(ITestOutputHelper o) => _out = o;

    private static double Arcmin(double[] a, AstroVector b)
    {
        double n = Math.Sqrt(b.x * b.x + b.y * b.y + b.z * b.z);
        double d = (a[0] * b.x + a[1] * b.y + a[2] * b.z) / n;
        return Math.Acos(Math.Min(1, d)) * 180 / Math.PI * 60;
    }

    // Reference values: SOFA/ERFA test suite (t_erfa_c.c, t_ltpecl / t_ltpequ / t_ltp), which implement
    // Vondrák, Capitaine & Wallace 2011/2012.
    [Fact]
    public void EclipticPoleMatchesErfa()
    {
        var v = Precession.EclipticPole(-1500.0);
        Assert.Equal(0.4768625676477096525e-3, v[0], 1e-14);
        Assert.Equal(-0.4052259533091875112, v[1], 1e-14);
        Assert.Equal(0.9142164401096448012, v[2], 1e-14);
    }

    [Fact]
    public void EquatorPoleMatchesErfa()
    {
        var v = Precession.EquatorPole(-2500.0);
        Assert.Equal(-0.3586652560237326659, v[0], 1e-14);
        Assert.Equal(-0.1996978910771128475, v[1], 1e-14);
        Assert.Equal(0.9118552442250819624, v[2], 1e-14);
    }

    [Fact]
    public void MatrixMatchesErfa()
    {
        var m = Precession.Matrix(1666.666);
        double[] expected =
        {
            0.9967044141159213819, 0.7437801893193210840e-1, 0.3237624409345603401e-1,
            -0.7437802731819618167e-1, 0.9972293894454533070, -0.1205768842723593346e-2,
            -0.3237622482766575399e-1, -0.1206286039697609008e-2, 0.9994750246704010914,
        };
        for (int i = 0; i < 9; i++) Assert.Equal(expected[i], m[i], 1e-14);
    }

    [Fact]
    public void ObliquityAtJ2000IsIau2006()
    {
        // Vondrák 2011 is constrained to the IAU 2006 obliquity at J2000, 84381.406".
        Assert.Equal(84381.406, Precession.MeanObliquityDeg(2000.0) * 3600, 0.05);
    }

    [Theory]
    [InlineData(-4000.0)]
    [InlineData(-3000.0)]
    [InlineData(-1000.0)]
    [InlineData(2000.0)]
    [InlineData(3000.0)]
    public void ObliquityAgreesWithLaskar1986(double epj)
    {
        // Laskar 1986 (an independent long-term solution) and Vondrák 2011 agree to ~11" back to 4000 BCE.
        var t = SkyTime.FromAstro(AstroTime.FromTerrestrialTime((epj - 2000) * 365.25));
        double u = t.Astro.tt / 3_652_500.0; // Laskar 1986: units of 10,000 Julian years
        double[] c = { 84381.448, -4680.93, -1.55, 1999.25, -51.38, -249.67, -39.05, 7.12, 27.87, 5.79, 2.45 };
        double laskar = 0, p = 1;
        foreach (double k in c) { laskar += k * p; p *= u; }
        double diffArcsec = laskar - Precession.MeanObliquityDeg(epj) * 3600;
        _out.WriteLine($"{epj}: Laskar - Vondrak = {diffArcsec:F2}\"");
        Assert.InRange(Math.Abs(diffArcsec), 0, 15);
    }

    [Fact]
    public void AgreesWithIau2006NearPresent()
    {
        // Astronomy Engine uses IAU 2006 precession; near J2000 the two models agree to well under an arcsecond.
        foreach (double epj in new[] { 1800.0, 1900, 2000, 2100, 2200 })
        {
            var t = AstroTime.FromTerrestrialTime((epj - 2000) * 365.25);
            var z = new AstroVector(0, 0, 1, t);
            double ecl = Arcmin(Precession.EclipticPole(epj), AE.RotateVector(AE.Rotation_ECT_EQJ(t), z)) * 60;
            Assert.InRange(ecl, 0, 0.5);
        }
    }

    [Fact]
    public void ReportDifferenceFromIau2006()
    {
        // Diagnostic: how far Astronomy Engine's IAU 2006 (P03) polynomials drift from the long-term model.
        // The equator pole here includes nutation (< 0.2'), the ecliptic pole does not depend on it.
        foreach (double epj in new[] { 3000.0, 1000, 0, -1000, -2000, -2500, -3000, -4000, -5000 })
        {
            var t = AstroTime.FromTerrestrialTime((epj - 2000) * 365.25);
            var z = new AstroVector(0, 0, 1, t);
            double ecl = Arcmin(Precession.EclipticPole(epj), AE.RotateVector(AE.Rotation_ECT_EQJ(t), z));
            double equ = Arcmin(Precession.EquatorPole(epj), AE.RotateVector(AE.Rotation_EQD_EQJ(t), z));
            _out.WriteLine($"{epj,7}: ecliptic pole {ecl:F3}'  equator pole {equ:F3}'  obliquity {Precession.MeanObliquityDeg(epj):F5}°");
        }
    }

    // ---- Sidereal time on the same precession (Precession.SiderealAdvanceArcsec) ----

    /// <summary>IAU 2006 GMST minus the Earth rotation angle, arcseconds (Capitaine, Wallace &amp; Chapront 2003).</summary>
    private static double Iau2006Advance(double t) =>
        0.014506 + ((((-0.0000000368 * t - 0.000029956) * t - 0.00000044) * t + 1.3915817) * t + 4612.156534) * t;

    [Fact]
    public void Sidereal_advance_follows_the_IAU_2006_polynomial_near_the_present()
    {
        double worst = 0;
        for (double t = -2; t <= 2.0001; t += 0.05) worst = Math.Max(worst, Math.Abs(Precession.SiderealAdvanceArcsec(t) - Iau2006Advance(t)));
        _out.WriteLine($"1800-2200: worst {worst:F5}\"");
        Assert.InRange(worst, 0, 0.0015);
    }

    /// <summary>The rate the table integrates, as Precession.AdvanceRate defines it: x·dy/dt of the frame of date (rad/century).</summary>
    private static double Rate(double t)
    {
        const double h = 0.001;
        var a = Precession.Matrix(2000 + 100 * (t - h));
        var b = Precession.Matrix(2000 + 100 * (t + h));
        return (a[0] * b[3] + a[1] * b[4] + a[2] * b[5] - (b[0] * a[3] + b[1] * a[4] + b[2] * a[5])) / (4 * h);
    }

    [Theory]
    [InlineData(-70.0)]
    [InlineData(-12.0)]
    [InlineData(8.0)]
    [InlineData(150.0)]
    public void Sidereal_advance_is_the_integral_of_the_equinox_rate(double t)
    {
        // Composite 4-point Gauss-Legendre on tenth-century pieces: far finer than the table's one-century steps.
        double[] x = { -0.8611363115940526, -0.3399810435848563, 0.3399810435848563, 0.8611363115940526 };
        double[] w = { 0.3478548451374538, 0.6521451548625461, 0.6521451548625461, 0.3478548451374538 };
        int n = (int)Math.Round(Math.Abs(t) * 10);
        double step = t / n, sum = 0;
        for (int k = 0; k < n; k++)
            for (int i = 0; i < 4; i++) sum += w[i] * Rate(step * (k + 0.5 + x[i] / 2)) * step / 2;
        double expected = 0.014506 + sum * 180 / Math.PI * 3600 - 0.00380865 * t;
        double got = Precession.SiderealAdvanceArcsec(t);
        _out.WriteLine($"T = {t}: table {got:F6}\"  direct {expected:F6}\"  difference {got - expected:E2}\"");
        Assert.InRange(Math.Abs(got - expected), 0, 0.00001);
    }

    // ---- The engine on the long-term precession ----

    /// <summary>The engine's rotation as a row-major matrix (it applies rot[i, j] as out[j] = Σ rot[i, j] in[i]).</summary>
    private static double[] RowMajor(RotationMatrix r)
    {
        var m = new double[9];
        for (int j = 0; j < 3; j++) for (int i = 0; i < 3; i++) m[3 * j + i] = r.rot[i, j];
        return m;
    }

    private static double[] Times(double[] a, double[] b, bool transposeB)
    {
        var m = new double[9];
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
                for (int k = 0; k < 3; k++) m[3 * i + j] += a[3 * i + k] * (transposeB ? b[3 * j + k] : b[3 * k + j]);
        return m;
    }

    [Theory]
    [InlineData(-2999.5)]   // 3000 BCE
    [InlineData(-4999.5)]
    [InlineData(2026.9)]
    public void Engine_equator_of_date_is_Vondrak_precession_times_nutation(double epj)
    {
        var t = AstroTime.FromTerrestrialTime((epj - 2000) * 365.25);
        var r = RowMajor(AE.Rotation_EQJ_EQD(t));
        var p = Precession.Matrix(epj);
        // N = R P^T must be the engine's nutation matrix, built from the mean obliquity of the same model:
        // rows (cos ψ, -sin ψ cos εm, -sin ψ sin εm), (sin ψ cos εt, ...), (sin ψ sin εt, ...).
        var n = Times(r, p, transposeB: true);
        double em = Math.Atan(n[2] / n[1]), et = Math.Atan(n[6] / n[3]);
        double psi = Math.Asin(-n[1] / Math.Cos(em));
        _out.WriteLine($"{epj}: Δψ {psi * 206264.806:F2}\"  Δε {(et - em) * 206264.806:F2}\"  εm {em * 180 / Math.PI:F6}°");
        Assert.Equal(Precession.MeanObliquityDeg(epj), em * 180 / Math.PI, 1e-9);
        Assert.InRange(Math.Abs(psi) * 206264.806, 0, 20);
        Assert.InRange(Math.Abs(et - em) * 206264.806, 0, 10);
        double cp = Math.Cos(psi), sp = Math.Sin(psi), cm = Math.Cos(em), sm = Math.Sin(em), ct = Math.Cos(et), st = Math.Sin(et);
        double[] expected =
        {
            cp, -sp * cm, -sp * sm,
            sp * ct, cp * cm * ct + sm * st, cp * sm * ct - cm * st,
            sp * st, cp * cm * st - sm * ct, cp * sm * st + cm * ct,
        };
        for (int i = 0; i < 9; i++) Assert.Equal(expected[i], n[i], 1e-10);   // 1e-10 rad = 20 µas; IAU 2006 is 1.5e-4 off at 3000 BCE
        // And the way back is the transpose.
        var back = RowMajor(AE.Rotation_EQD_EQJ(t));
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) Assert.Equal(r[3 * j + i], back[3 * i + j], 1e-15);
    }

    [Fact]
    public void Iau2006_switch_restores_the_stock_matrix_obliquity_and_sidereal_time_and_switches_back()
    {
        static double PoleArcmin(double[] a, double[] b) =>
            Math.Acos(Math.Min(1, a[6] * b[6] + a[7] * b[7] + a[8] * b[8])) * 180 / Math.PI * 60;
        static double TrueObliquity(AstroTime t) => Math.Atan2(AE.Rotation_EQD_ECT(t).rot[2, 1], AE.Rotation_EQD_ECT(t).rot[1, 1]) * 180 / Math.PI;
        foreach (var (epj, poleMin, poleMax) in new[] { (-2999.0, 0.3, 0.7), (-4999.0, 3.0, 4.2), (2100.0, 0.0, 0.0001) })
        {
            double tt = (epj - 2000) * 365.25, T = tt / 36525;
            var vondrak = RowMajor(AE.Rotation_EQJ_EQD(AstroTime.FromTerrestrialTime(tt)));
            double epsV = TrueObliquity(AstroTime.FromTerrestrialTime(tt)), gastV = AE.SiderealTime(AstroTime.FromTerrestrialTime(tt));
            double[] iau;
            double epsI, gastI;
            AE.Iau2006PrecessionOnThisThread = true;
            try
            {
                iau = RowMajor(AE.Rotation_EQJ_EQD(AstroTime.FromTerrestrialTime(tt)));
                epsI = TrueObliquity(AstroTime.FromTerrestrialTime(tt));
                gastI = AE.SiderealTime(AstroTime.FromTerrestrialTime(tt));   // a fresh AstroTime: sidereal time is cached in it
            }
            finally { AE.Iau2006PrecessionOnThisThread = false; }
            double pole = PoleArcmin(vondrak, iau);
            _out.WriteLine($"{epj}: IAU 2006 pole {pole * 60:F4}\" from Vondrák");
            Assert.InRange(pole, poleMin, poleMax);
            // Obliquity: the stock IAU 2006 polynomial against Vondrák's (nutation in obliquity is the same in both).
            double iauObliquity = (84381.406 + (-46.836769 + (-0.0001831 + (0.00200340 + (-0.000000576 - 0.0000000434 * T) * T) * T) * T) * T) / 3600;
            Assert.Equal(iauObliquity - Precession.MeanObliquityDeg(epj), epsI - epsV, 1e-10);
            // Sidereal time: the polynomial against the integrated advance, and the equation of the equinoxes
            // (Δψ cos εm) with the other mean obliquity (Δψ from the nutation matrix, as in the test above).
            double em = Precession.MeanObliquityDeg(epj) * Math.PI / 180;
            double psiArcsec = -Times(vondrak, Precession.Matrix(epj), transposeB: true)[1] / Math.Cos(em) * 206264.806;
            double eqeq = psiArcsec * (Math.Cos(iauObliquity * Math.PI / 180) - Math.Cos(em));
            double dHours = ((gastI - gastV + 12) % 24 + 24) % 24 - 12;
            Assert.Equal((Iau2006Advance(T) - Precession.SiderealAdvanceArcsec(T) + eqeq) / 54000, dHours, 1e-10);
            // Switched back: exactly the long-term values again.
            Assert.Equal(vondrak, RowMajor(AE.Rotation_EQJ_EQD(AstroTime.FromTerrestrialTime(tt))));
            Assert.Equal(gastV, AE.SiderealTime(AstroTime.FromTerrestrialTime(tt)));
        }
    }

    [Theory]
    [InlineData(-2999.0, 20.0, 180.0)]
    [InlineData(-2999.0, 75.0, 0.0)]
    [InlineData(-4999.0, 20.0, 180.0)]
    [InlineData(-4999.0, 75.0, 0.0)]
    public void A_star_at_the_sidereal_time_is_on_the_meridian(double epj, double decDeg, double azimuth)
    {
        var obs = new Observer(51.1789, -1.8262, 100);
        var t = AstroTime.FromTerrestrialTime((epj - 2000) * 365.25 + 0.3);
        double lst = (AE.SiderealTime(t) + obs.longitude / 15 + 24) % 24;   // local apparent sidereal time, hours
        var ofDate = new AstroVector(Math.Cos(decDeg * Math.PI / 180) * Math.Cos(lst * Math.PI / 12),
            Math.Cos(decDeg * Math.PI / 180) * Math.Sin(lst * Math.PI / 12), Math.Sin(decDeg * Math.PI / 180), t);
        var j2000 = AE.RotateVector(AE.Rotation_EQD_EQJ(t), ofDate);
        var hor = AE.HorizonFromVector(AE.RotateVector(AE.Rotation_EQJ_HOR(t, obs), j2000), Refraction.None);
        double dAz = ((hor.lon - azimuth + 540) % 360 - 180) * 3600;
        _out.WriteLine($"{epj} dec {decDeg}: azimuth off by {dAz:F4}\"");
        Assert.InRange(Math.Abs(dAz), 0, 0.01);
    }

    /// <summary>
    /// JPL Horizons (DE441), fetched 2026-12-03: geocentric, TT, quantities 2 and 31 (apparent RA/Dec of date,
    /// observer ecliptic longitude/latitude of date). Horizons refers "of date" quantities more than 200 years from
    /// J2000 to Owen's (1990) long-term precession, a model independent of Vondrák 2011.
    /// </summary>
    public static readonly TheoryData<string, double, double, double, double, double> Horizons = new()
    {
        // body, JD TT, apparent RA (deg), apparent Dec, ecliptic lon of date, ecliptic lat of date
        { "Sun", 630000.5, 199.070274235, -8.284176513, 200.7303240, -0.0001225 },
        { "Sun", 800000.5, 1.337960679, 0.595074155, 1.4643045, 0.0001145 },
        { "Sun", 991095.25, 69.610717919, 22.580749179, 71.2349389, 0.0001445 },
        { "Venus", 630000.5, 230.478370801, -20.731420246, 233.4569306, -1.7007661 },
        { "Venus", 800000.5, 42.683375420, 19.954479791, 46.2156195, 3.0312769 },
        { "Venus", 991095.25, 24.775485590, 6.936962416, 25.4652701, -3.3423981 },
    };

    private static double[] Unit(AstroVector v)
    {
        double n = v.Length();
        return new[] { v.x / n, v.y / n, v.z / n };
    }

    [Theory]
    [MemberData(nameof(Horizons))]
    public void EclipticOfDateMatchesHorizons(string name, double jdTt, double raApp, double decApp, double lon, double lat)
    {
        var body = Enum.Parse<Body>(name);
        var t = AstroTime.FromTerrestrialTime(jdTt - AstroCalendar.J2000);
        double epj = Precession.JulianEpoch(t.tt);
        var (myLon, myLat) = Precession.EclipticOfDate(Unit(AE.GeoVector(body, t, Aberration.Corrected)), epj);
        double dLon = ((myLon - lon + 540) % 360 - 180) * 60, dLat = (myLat - lat) * 60;
        // For contrast: the J2000 ecliptic latitude, and Astronomy Engine's own (IAU 2006) apparent RA/Dec of date.
        var j2000 = AE.RotateVector(AE.Rotation_EQJ_ECL(), AE.GeoVector(body, t, Aberration.Corrected));
        double latJ2000 = Math.Asin(j2000.z / j2000.Length()) * 180 / Math.PI;
        var app = AE.RotateVector(AE.Rotation_EQJ_EQD(t), AE.GeoVector(body, t, Aberration.Corrected));
        var sph = AE.EquatorFromVector(app);
        double dRa = ((sph.ra * 15 - raApp + 540) % 360 - 180) * Math.Cos(decApp * Math.PI / 180) * 60, dDec = (sph.dec - decApp) * 60;
        _out.WriteLine($"{name} JD {jdTt}: ecliptic of date dLon {dLon:F2}' dLat {dLat:F2}' | J2000 ecliptic lat off {(latJ2000 - lat) * 60:F1}' | " +
                       $"engine RA/Dec of date dRA {dRa:F2}' dDec {dDec:F2}'");
        // Horizons' longitude is from the true equinox (nutation up to 0.3'), ours from the mean equinox.
        Assert.InRange(Math.Abs(dLon), 0, 0.6);
        Assert.InRange(Math.Abs(dLat), 0, 0.2);
    }
}
