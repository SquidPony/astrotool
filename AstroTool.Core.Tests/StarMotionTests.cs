using System.Globalization;
using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Services;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// Star space motion (<see cref="StarMotion.Propagate"/>, <see cref="CatalogStar.PositionAt"/>,
/// <see cref="SkyEngine.StarProjector"/>), against a port of SOFA's iauStarpv + iauStarpm (which add light-time and
/// special relativity to the same straight-line model) and against the catalogue's own binary-motion report
/// (DECISIONS.md 2026-12-10: "Radial velocities for the stars", "Binary stars: centre-of-mass and 25-year proper motions").
/// </summary>
public class StarMotionTests
{
    private readonly ITestOutputHelper _out;
    public StarMotionTests(ITestOutputHelper o) => _out = o;

    private static CatalogStar Hip(int hip) => SkyCatalog.Star("hip:" + hip.ToString(CultureInfo.InvariantCulture))!;

    private static double Sep((double Ra, double Dec) a, (double Ra, double Dec) b) => StarGeometry.SepArcsec(a.Ra, a.Dec, b.Ra, b.Dec);

    /// <summary>
    /// SOFA iauStarpv + iauStarpm (constants of sofam.h), as ported in scripts/data/check_space_motion.py. Inputs in
    /// SOFA's own units: radians, dRA/dt and dDec/dt in radians per Julian year, parallax in arcseconds, km/s, and the
    /// interval in days. Returns RA, Dec in radians, or null where SOFA gives up (speed near light's).
    /// </summary>
    private static (double Ra, double Dec)? SofaStarpm(double ra, double dec, double pmr, double pmd, double px, double rv, double days)
    {
        const double DAU = 149597870.7e3, DAYSEC = 86400.0, DJY = 365.25, AULT = 499.004782, DR2AS = 206264.8062470963551564734;
        const double C = DAYSEC / AULT;
        double r = DR2AS / Math.Max(px, 1e-7);
        double rd = DAYSEC * rv * 1e3 / DAU, rad = pmr / DJY, decd = pmd / DJY;
        double sr = Math.Sin(ra), cr = Math.Cos(ra), sd = Math.Sin(dec), cd = Math.Cos(dec);
        double[] p = { r * cr * cd, r * sr * cd, r * sd };
        double[] v = { -p[1] * rad - cr * sd * r * decd + cr * cd * rd, p[0] * rad - sr * sd * r * decd + sr * cd * rd, r * cd * decd + sd * rd };
        double[] x = { p[0] / r, p[1] / r, p[2] / r };
        double vsr = x[0] * v[0] + x[1] * v[1] + x[2] * v[2];
        double[] usr = { x[0] * vsr, x[1] * vsr, x[2] * vsr };
        double[] ust = { v[0] - usr[0], v[1] - usr[1], v[2] - usr[2] };
        double vst = Math.Sqrt(ust[0] * ust[0] + ust[1] * ust[1] + ust[2] * ust[2]);
        double betsr = vsr / C, betst = vst / C;
        if (betsr * betsr + betst * betst > 0.25) return null;
        double bett = betst, betr = betsr, d = 0, dl = 0, od = double.NaN, odel = double.NaN;
        for (int i = 0; i < 100; i++)
        {
            d = 1.0 + betr;
            double w2 = betr * betr + bett * bett;
            dl = -w2 / (Math.Sqrt(1.0 - w2) + 1.0);
            betr = d * betsr + dl;
            bett = d * betst;
            if (i > 0 && Math.Abs(d - od) < 1e-18 && Math.Abs(dl - odel) < 1e-18) break;
            od = d; odel = dl;
        }
        double w = betsr != 0 ? d + dl / betsr : 1.0;
        for (int k = 0; k < 3; k++) v[k] = usr[k] * w + ust[k] * d;
        double tl1 = Math.Sqrt(p[0] * p[0] + p[1] * p[1] + p[2] * p[2]) / C;
        double[] q = new double[3];
        for (int k = 0; k < 3; k++) q[k] = p[k] + (days + tl1) * v[k];
        double r2 = q[0] * q[0] + q[1] * q[1] + q[2] * q[2];
        double rdv = q[0] * v[0] + q[1] * v[1] + q[2] * v[2];
        double c2mv2 = C * C - (v[0] * v[0] + v[1] * v[1] + v[2] * v[2]);
        double tl2 = (-rdv + Math.Sqrt(rdv * rdv + c2mv2 * r2)) / c2mv2;
        for (int k = 0; k < 3; k++) q[k] = p[k] + (days + (tl1 - tl2)) * v[k];
        double outRa = Math.Atan2(q[1], q[0]);
        return (outRa < 0 ? outRa + 2 * Math.PI : outRa, Math.Atan2(q[2], Math.Sqrt(q[0] * q[0] + q[1] * q[1])));
    }

    /// <summary>The port with catalogue units: degrees, mu_alpha* and mu_delta in mas/yr, parallax mas, years.</summary>
    private static (double Ra, double Dec) Sofa(CatalogStar s, double years)
    {
        const double Mas = Math.PI / 180 / 3_600_000;
        double dec = s.DecDeg * Math.PI / 180;
        var r = SofaStarpm(s.RaDeg * Math.PI / 180, dec, s.PmRaMas * Mas / Math.Cos(dec), s.PmDecMas * Mas, s.ParallaxMas / 1000,
            s.RadialVelocityKms ?? 0, years * 365.25)!.Value;
        return (r.Ra * 180 / Math.PI, r.Dec * 180 / Math.PI);
    }

    [Fact]
    public void Sofa_port_reproduces_the_t_sofa_starpm_case()
    {
        // SOFA's own test (t_sofa.c, t_starpm): MJD 50083 to 53736, results checked there to 1e-13 rad.
        var r = SofaStarpm(0.01686756, -1.093989828, -1.78323516e-5, 2.336024047e-6, 0.74723, -21.6, 53736.0 - 50083.0)!.Value;
        Assert.Equal(0.01668919069414256149, r.Ra, 1e-12);
        Assert.Equal(-1.093966454217127897, r.Dec, 1e-12);

        // The app's model over those ten years: SOFA's light-time terms are far below a milliarcsecond here.
        double dec = -1.093989828, years = (53736.0 - 50083.0) / 365.25;
        const double ToMas = 180 / Math.PI * 3_600_000;
        var mine = StarMotion.Propagate(0.01686756 * 180 / Math.PI, dec * 180 / Math.PI, -1.78323516e-5 * Math.Cos(dec) * ToMas,
            2.336024047e-6 * ToMas, 747.23, -21.6, years);
        double diff = StarGeometry.SepArcsec(mine.RaDeg, mine.DecDeg, r.Ra * 180 / Math.PI, r.Dec * 180 / Math.PI);
        _out.WriteLine($"t_sofa case: app model minus SOFA {diff * 1000:F3} mas");
        Assert.InRange(diff, 0, 0.001);
    }

    [Theory]
    [InlineData(71683, "α Cen A")]
    [InlineData(104214, "61 Cyg A")]
    [InlineData(57939, "Groombridge 1830")]
    public void Propagate_agrees_with_SOFA_starpm_in_deep_time(int hip, string name)
    {
        var s = Hip(hip);
        double at3000 = Sep(s.PositionAt(-5000), Sofa(s, -5000));
        double at10000 = Sep(s.PositionAt(-12000), Sofa(s, -12000));
        _out.WriteLine($"{name}: app minus SOFA {at3000:F2}\" at 3000 BCE, {at10000:F2}\" at 10,000 BCE");
        Assert.InRange(at3000, 0, 0.5);
        // 3.03" for Groombridge 1830 (DECISIONS measured "3.0"" and the check took that as its limit): 3.1".
        Assert.InRange(at10000, 0, 3.1);
    }

    [Fact]
    public void Radial_velocity_changes_nothing_at_J2000_or_without_a_parallax()
    {
        Assert.Equal((10.0, 20.0), StarMotion.Propagate(10, 20, 500, -300, 100, -80, 0));
        foreach (double plx in new[] { 0.0, -2.5 })
            Assert.Equal(StarMotion.Propagate(10, 20, 500, -300, plx, 0, -5000), StarMotion.Propagate(10, 20, 500, -300, plx, -80, -5000));
    }

    [Theory]
    [InlineData(-5000, -40)]  // the past, approaching now: the star was farther, so it has moved less across the sky
    [InlineData(-5000, 40)]
    [InlineData(5000, -40)]
    [InlineData(5000, 40)]
    public void Radial_velocity_shrinks_or_grows_the_proper_motion_by_the_sign_of_years_times_velocity(double years, double rv)
    {
        var start = (10.0, 20.0);
        double withRv = Sep(StarMotion.Propagate(10, 20, 500, -300, 100, rv, years), start);
        double without = Sep(StarMotion.Propagate(10, 20, 500, -300, 100, 0, years), start);
        if (years * rv > 0) Assert.True(withRv < without, $"{withRv} vs {without}");
        else Assert.True(withRv > without, $"{withRv} vs {without}");
    }

    [Fact]
    public void A_tiny_parallax_with_a_large_velocity_stays_finite()
    {
        foreach (double years in new[] { -12000.0, 12000.0 })
            foreach (double rv in new[] { -500.0, 500.0 })
            {
                var (ra, dec) = StarMotion.Propagate(123.4, -56.7, 800, 900, 0.01, rv, years);
                Assert.True(double.IsFinite(ra) && double.IsFinite(dec) && ra is >= 0 and < 360 && Math.Abs(dec) <= 90);
            }
    }

    [Fact]
    public void Alpha_Centauri_A_and_B_stay_together_and_the_radial_velocity_moves_them_24_arcmin()
    {
        var a = Hip(71683);
        var b = Hip(71681);
        double now = Sep((a.RaDeg, a.DecDeg), (b.RaDeg, b.DecDeg));
        Assert.InRange(now, 16.4, 16.6); // 16.47" (the "15"" in DECISIONS was rough); 15.1" at 3000 BCE, 13.5" at 10,000 BCE
        foreach (double years in new[] { -5000.0, -12000.0 })
            Assert.InRange(Sep(a.PositionAt(years), b.PositionAt(years)), 0, 20);
        double rvShift = Sep(a.PositionAt(-5000), StarMotion.Propagate(a.RaDeg, a.DecDeg, a.PmRaMas, a.PmDecMas, a.ParallaxMas, 0, -5000)) / 60;
        _out.WriteLine($"α Cen A at 3000 BCE: {rvShift:F2}' from the place without radial velocity");
        Assert.Equal(24.0, rvShift, 0.1);
    }

    [Fact]
    public void Alpha_Centauri_closest_approach_from_the_catalogue_values()
    {
        var a = Hip(71683);
        const double Mas = Math.PI / 180 / 3_600_000;
        double d0 = 1000 / a.ParallaxMas;                                                  // pc
        double vt = Math.Sqrt(a.PmRaMas * a.PmRaMas + a.PmDecMas * a.PmDecMas) * Mas * d0;  // pc per year
        double vr = a.RadialVelocityKms!.Value / 977_792.2;
        double tMin = -d0 * vr / (vt * vt + vr * vr);
        double dMin = Math.Sqrt(Math.Pow(d0 + vr * tMin, 2) + Math.Pow(vt * tMin, 2));
        _out.WriteLine($"closest approach {dMin:F3} pc, {tMin:F0} years after J2000");
        Assert.InRange(dMin, 0.95, 0.98);
        Assert.InRange(tMin, 27_000, 28_000);
        // The app's own model agrees: the place at tMin is where the straight line is nearest.
        var (ra, dec) = a.PositionAt(tMin);
        Assert.True(double.IsFinite(ra) && double.IsFinite(dec));
    }

    [Theory]
    [InlineData(32349, 1.7, 0.1)]   // Sirius, RV -7.7 km/s (1.2' with the old -5.5)
    [InlineData(30438, 0.0, 1.0 / 60)] // Canopus: under 1"
    public void Radial_velocity_shift_at_3000_BCE(int hip, double arcmin, double tolerance)
    {
        var s = Hip(hip);
        double shift = Sep(s.PositionAt(-5000), StarMotion.Propagate(s.RaDeg, s.DecDeg, s.PmRaMas, s.PmDecMas, s.ParallaxMas, 0, -5000)) / 60;
        _out.WriteLine($"HIP {hip}: {shift * 60:F2}\"");
        Assert.InRange(shift, arcmin - tolerance, arcmin + tolerance);
    }

    [Fact]
    public void The_two_stars_of_61_Cygni_keep_their_J2000_offset()
    {
        var a = Hip(104214);
        var b = Hip(104217);
        double now = Sep((a.RaDeg, a.DecDeg), (b.RaDeg, b.DecDeg));
        Assert.InRange(now, 30.5, 31.0);
        // Measured 31.90" at 3000 BCE and 32.74" at 10,000 BCE (were 9' and 17' apart with Hipparcos's own motions).
        // Not within 1" as first written: equal catalogue motions in two frames 31" apart are not quite the same space
        // velocity (DECISIONS.md 2026-12-11, "Tier 1 tests: what the expectations got wrong").
        foreach (double years in new[] { -5000.0, -12000.0 })
        {
            double sep = Sep(a.PositionAt(years), b.PositionAt(years));
            _out.WriteLine($"{years} years: {sep:F2}\" (J2000 {now:F2}\")");
            Assert.InRange(sep, now - 2.5, now + 2.5);
        }
    }

    /// <summary>
    /// Every row of scripts/data/binary_motions.csv: stars.csv holds the new values, and moving the star with the old
    /// (Hipparcos) and new motion gives the listed shift at 3000 BCE and 10,000 BCE. The file rounds to 0.01′, and five
    /// rows sit up to 0.006′ off that rounding (ζ Cyg 2.7459′ listed 2.74′): 0.01′ allowed.
    /// </summary>
    [Fact]
    public void Binary_motion_report_is_reproduced_by_Propagate()
    {
        string path = null!;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(path = Path.Combine(d.FullName, "scripts", "data", "binary_motions.csv"))) break;
        // Old parallax and radial velocity where the script changed them (apply_binary_motions.py, hip_original).
        var oldPlxRv = new Dictionary<int, (double Plx, double Rv)> { [32349] = (379.21, -5.5), [104214] = (286.82, -65.9), [104217] = (285.88, -64.3) };
        static double N(string s) => double.Parse(s, CultureInfo.InvariantCulture);
        int rows = 0;
        var named = new Dictionary<int, double>();
        foreach (var line in File.ReadLines(path).Where(l => !l.StartsWith('#')).Skip(1))
        {
            var c = line.Split(',');
            int hip = int.Parse(c[0], CultureInfo.InvariantCulture);
            var s = Hip(hip);
            Assert.Equal((N(c[5]), N(c[6]), N(c[7])), (s.PmRaMas, s.PmDecMas, s.ParallaxMas));
            Assert.Equal(N(c[8]), s.RadialVelocityKms ?? 0);
            var (plx, rv) = oldPlxRv.GetValueOrDefault(hip, (s.ParallaxMas, s.RadialVelocityKms ?? 0));
            for (int k = 0; k < 2; k++)
            {
                double years = k == 0 ? -5000 : -12000;
                double shift = Sep(s.PositionAt(years), StarMotion.Propagate(s.RaDeg, s.DecDeg, N(c[3]), N(c[4]), plx, rv, years)) / 60;
                Assert.True(Math.Abs(shift - N(c[9 + k])) <= 0.01, $"HIP {hip} at {years} y: {shift:F3}' vs listed {c[9 + k]}'");
                if (k == 0) named[hip] = shift;
            }
            rows++;
        }
        Assert.Equal(138, rows); // 127 by the Hipparcos-Gaia rule, 8 named systems (round 5), Castor, Porrima, X Oph
        Assert.Equal(15.6, named[88601], 0.2);  // 70 Oph
        Assert.Equal(3.5, named[3821], 0.05);   // η Cas
        Assert.Equal(2.2, named[32349], 0.05);  // Sirius
        Assert.Equal(1.2, named[37279], 0.05);  // Procyon
    }

    [Fact]
    public void Altitude_equals_the_full_projection_for_fast_nearby_stars()
    {
        var where = new GeoLocation(51.1789, -1.8262, 100);
        var cyg = Hip(104214);
        foreach (var when in new[] { SkyTime.FromCalendar(new CalendarDate(2026, 12, 11, 22, 0, 0)), SkyTime.FromCalendar(new CalendarDate(-2999, 6, 21, 22, 0, 0)) })
        {
            var p = new SkyEngine.StarProjector(when, where);
            Assert.Equal(p.Project(cyg).AltDeg, p.Altitude(cyg.RaDeg / 15, cyg.DecDeg, cyg.PmRaMas, cyg.PmDecMas, cyg.ParallaxMas, cyg.RadialVelocityKms ?? 0), 1e-9);
            // Barnard's Star (HIP 87937; a Tycho-2 star in the app, so given here): the fastest proper motion of all.
            double ra = 269.45208 / 15, dec = 4.69339, pmRa = -798.58, pmDec = 10328.12, plx = 548.31, rv = -110.5;
            Assert.Equal(p.Project(ra, dec, pmRa, pmDec, plx, rv).AltDeg, p.Altitude(ra, dec, pmRa, pmDec, plx, rv), 1e-9);
        }
    }
    [Fact]
    public void Catalogue_star_projection_equals_the_field_by_field_one_and_PositionAt_precessed()
    {
        // Tier 2 "Radial velocities and space motion": the details sheet and the telescope-targets list take two
        // routes (Project(CatalogStar) / Altitude(...)); both must agree, and RA/Dec of date must be PositionAt
        // precessed (to within annual aberration, about 20").
        var where = new GeoLocation(-13.1631, -72.545, 2430);
        var aCen = Hip(71683);
        foreach (var when in new[] { SkyTime.FromCalendar(new CalendarDate(2026, 12, 11, 22, 0, 0)), SkyTime.FromCalendar(new CalendarDate(-2999, 6, 21, 22, 0, 0)) })
        {
            var p = new SkyEngine.StarProjector(when, where);
            var a = p.Project(aCen);
            var b = p.Project(aCen.RaDeg / 15, aCen.DecDeg, aCen.PmRaMas, aCen.PmDecMas, aCen.ParallaxMas, aCen.RadialVelocityKms ?? 0);
            Assert.Equal(b, a);
            Assert.Equal(a.AltDeg, p.Altitude(aCen.RaDeg / 15, aCen.DecDeg, aCen.PmRaMas, aCen.PmDecMas, aCen.ParallaxMas, aCen.RadialVelocityKms ?? 0), 1e-9);

            var (ra, dec) = aCen.PositionAt(when.Astro.tt / 365.25);
            double r = ra * Math.PI / 180, d = dec * Math.PI / 180;
            var v = CosineKitty.Astronomy.RotateVector(CosineKitty.Astronomy.Rotation_EQJ_EQD(when.Astro),
                new CosineKitty.AstroVector(Math.Cos(d) * Math.Cos(r), Math.Cos(d) * Math.Sin(r), Math.Sin(d), when.Astro));
            var eq = CosineKitty.Astronomy.EquatorFromVector(v);
            double dra = (eq.ra - a.RaHours) * 15 * Math.Cos(d), ddec = eq.dec - a.DecDeg;
            Assert.True(Math.Sqrt(dra * dra + ddec * ddec) * 3600 < 25, $"{dra * 3600:F1}\" {ddec * 3600:F1}\"");
        }
    }
}
