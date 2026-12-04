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
