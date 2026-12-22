using System.Globalization;
using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Tests;

/// <summary>
/// Independent deep-time audit (2026-12-11), against references the corrections were not fitted to:
/// JPL Horizons DE441 at 44 new random TT instants from 9999 BCE to 9999 CE (none within 3 days of a fit or check
/// instant of scripts/data/fetch_de441_samples.py), ERFA (pyerfa) star space motion and long-term precession, and the
/// ΔT tables of Morrison, Stephenson, Hohenkerk &amp; Zawilski. Reference files and their sources:
/// Fixtures/audit/README.md. DECISIONS.md "Deep-time accuracy audit (2026-12-11)" has the measured tables.
/// </summary>
public class DeepTimeAuditTests
{
    private readonly ITestOutputHelper _out;
    public DeepTimeAuditTests(ITestOutputHelper o) => _out = o;

    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", "audit", name);

    private static IEnumerable<string[]> Rows(string name) =>
        File.ReadLines(Fixture(name)).Where(l => l.Length > 0 && l[0] != '#').Select(l => l.Split(','));

    private static double P(string s) => double.Parse(s, CultureInfo.InvariantCulture);

    private const double Deg = Math.PI / 180;

    private static double[] Unit(double raDeg, double decDeg) =>
        new[] { Math.Cos(decDeg * Deg) * Math.Cos(raDeg * Deg), Math.Cos(decDeg * Deg) * Math.Sin(raDeg * Deg), Math.Sin(decDeg * Deg) };

    private static double AngleArcmin(double[] a, double[] b)
    {
        // atan2(|a×b|, a·b): accurate for tiny angles too.
        double cx = a[1] * b[2] - a[2] * b[1], cy = a[2] * b[0] - a[0] * b[2], cz = a[0] * b[1] - a[1] * b[0];
        double dot = a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        return Math.Atan2(Math.Sqrt(cx * cx + cy * cy + cz * cz), dot) / Deg * 60;
    }

    private static double[] V(AstroVector v) => new[] { v.x, v.y, v.z };

    // ---- 1. Bodies against DE441 ----

    // Era upper bounds (astronomical years) of the accuracy table in Vendor/AstronomyEngine/README.md.
    private static readonly double[] EraEnd = { -9500, -8500, -7000, -5000, -3000, -1000, 1000, 3000, 5500, 8000, 10000 };
    private static readonly string[] EraName =
    {
        "9999-9501 BCE", "9501-8501 BCE", "8501-7001 BCE", "7001-5001 BCE", "5001-3001 BCE", "3001-1001 BCE",
        "1001 BCE-1000 CE", "1000-3000 CE", "3000-5500 CE", "5500-8000 CE", "8000-9999 CE",
    };

    // README worst cases per era: { longitude, latitude } arcminutes; Sun and Moon geocentric, the rest heliocentric.
    private static readonly Dictionary<string, double[,]> Worst = new()
    {
        ["Sun"] = new double[,] { { 0.13, 0.02 }, { 0.13, 0.02 }, { 0.11, 0.02 }, { 0.14, 0.02 }, { 0.12, 0.02 }, { 0.10, 0.02 }, { 0.05, 0.02 }, { 0.03, 0.02 }, { 0.04, 0.02 }, { 0.11, 0.02 }, { 0.12, 0.02 } },
        ["Moon"] = new double[,] { { 2.37, 1.23 }, { 2.55, 1.54 }, { 1.35, 1.15 }, { 1.19, 0.90 }, { 0.63, 0.27 }, { 0.19, 0.14 }, { 0.08, 0.03 }, { 0.06, 0.01 }, { 0.10, 0.03 }, { 0.19, 0.08 }, { 0.40, 0.14 } },
        ["Mercury"] = new double[,] { { 0.65, 0.42 }, { 0.73, 0.46 }, { 0.59, 0.45 }, { 0.74, 0.31 }, { 0.59, 0.28 }, { 0.40, 0.23 }, { 0.48, 0.15 }, { 0.41, 0.13 }, { 0.69, 0.19 }, { 0.49, 0.28 }, { 0.61, 0.42 } },
        ["Venus"] = new double[,] { { 0.17, 0.02 }, { 0.15, 0.02 }, { 0.13, 0.02 }, { 0.17, 0.02 }, { 0.16, 0.02 }, { 0.14, 0.02 }, { 0.12, 0.02 }, { 0.10, 0.02 }, { 0.12, 0.02 }, { 0.13, 0.02 }, { 0.17, 0.02 } },
        ["Mars"] = new double[,] { { 0.77, 0.04 }, { 0.63, 0.04 }, { 0.60, 0.04 }, { 0.62, 0.04 }, { 0.57, 0.05 }, { 0.37, 0.04 }, { 0.24, 0.06 }, { 0.07, 0.04 }, { 0.35, 0.04 }, { 0.63, 0.05 }, { 0.77, 0.02 } },
        ["Jupiter"] = new double[,] { { 4.76, 0.10 }, { 2.87, 0.13 }, { 3.03, 0.13 }, { 2.14, 0.15 }, { 1.41, 0.15 }, { 0.79, 0.14 }, { 0.71, 0.13 }, { 0.29, 0.13 }, { 0.51, 0.15 }, { 1.09, 0.12 }, { 1.47, 0.15 } },
        ["Saturn"] = new double[,] { { 3.13, 0.11 }, { 2.60, 0.16 }, { 2.37, 0.18 }, { 2.05, 0.22 }, { 1.41, 0.25 }, { 1.25, 0.28 }, { 0.54, 0.32 }, { 0.22, 0.31 }, { 0.55, 0.29 }, { 0.82, 0.34 }, { 1.28, 0.31 } },
        ["Uranus"] = new double[,] { { 0.68, 0.13 }, { 0.86, 0.11 }, { 0.68, 0.12 }, { 0.73, 0.11 }, { 0.52, 0.12 }, { 0.41, 0.09 }, { 0.33, 0.07 }, { 0.14, 0.09 }, { 0.29, 0.07 }, { 0.29, 0.07 }, { 0.30, 0.05 } },
        ["Neptune"] = new double[,] { { 0.07, 0.03 }, { 0.06, 0.03 }, { 0.13, 0.03 }, { 0.28, 0.06 }, { 0.34, 0.06 }, { 0.32, 0.04 }, { 0.31, 0.04 }, { 0.27, 0.05 }, { 0.22, 0.06 }, { 0.34, 0.05 }, { 0.12, 0.04 } },
        ["Pluto"] = new double[,] { { 0.004, 0.001 }, { 0.004, 0.001 }, { 0.004, 0.001 }, { 0.004, 0.001 }, { 0.004, 0.001 }, { 0.004, 0.001 }, { 0.004, 0.001 }, { 0.004, 0.001 }, { 0.004, 0.001 }, { 0.004, 0.001 }, { 0.004, 0.001 } },
    };

    private static int Era(double jdTt)
    {
        double year = 2000 + (jdTt - 2451545.0) / 365.25;
        int i = 0;
        while (year > EraEnd[i]) i++;
        return i;
    }

    /// <summary>
    /// The documented worst case turned into a geocentric bound at this instant: the body's heliocentric worst error
    /// seen from Earth (× r/Δ) plus the Earth's own (the Sun's geocentric worst, × R/Δ). Sun and Moon: their own.
    /// </summary>
    private static double Budget(string name, int era, AstroTime t)
    {
        var w = Worst[name];
        double own = Math.Sqrt(w[era, 0] * w[era, 0] + w[era, 1] * w[era, 1]);
        if (name is "Sun" or "Moon") return own;
        var body = Enum.Parse<Body>(name);
        double r = AE.HelioVector(body, t).Length(), delta = AE.GeoVector(body, t, Aberration.None).Length();
        double R = AE.HelioVector(Body.Earth, t).Length();
        var s = Worst["Sun"];
        return own * r / delta + Math.Sqrt(s[era, 0] * s[era, 0] + s[era, 1] * s[era, 1]) * R / delta;
    }

    private sealed record BodyCheck(string Body, double JdTt, int Era, double Ephemeris, double Apparent, double Budget);

    private static List<BodyCheck> CheckBodies()
    {
        var list = new List<BodyCheck>();
        foreach (var c in Rows("horizons-de441-audit.csv"))
        {
            string name = c[0];
            double jd = P(c[1]);
            var t = AstroTime.FromTerrestrialTime(jd - 2451545.0);
            var body = Enum.Parse<Body>(name);
            // Ephemeris: ICRF astrometric direction (light-time, no aberration); the Moon against DE441's geometric vector,
            // the engine's Moon being geometric (its astrometric direction is 20″ away: Earth's motion during the light time).
            double eph = name == "Moon"
                ? AngleArcmin(V(AE.GeoVector(body, t, Aberration.None)), new[] { P(c[6]), P(c[7]), P(c[8]) })
                : AngleArcmin(V(AE.GeoVector(body, t, Aberration.None)), Unit(P(c[2]), P(c[3])));
            // Apparent of date: adds the frame (our Vondrák precession + IAU 2000B truncated nutation against Horizons').
            var app = AE.RotateVector(AE.Rotation_EQJ_EQD(t), AE.GeoVector(body, t, Aberration.Corrected));
            double appErr = AngleArcmin(V(app), Unit(P(c[4]), P(c[5])));
            int era = Era(jd);
            list.Add(new BodyCheck(name, jd, era, eph, appErr, Budget(name, era, t)));
        }
        return list;
    }

    [Fact]
    public void Bodies_stay_within_the_documented_budget_at_new_instants()
    {
        var all = CheckBodies();
        Assert.Equal(440, all.Count);
        _out.WriteLine("Per body and era, at the instant using most of its budget: ephemeris error (ICRF, arcmin) / documented geocentric budget there; then the era's largest error");
        foreach (var g in all.GroupBy(x => x.Body))
        {
            var parts = g.GroupBy(x => x.Era).OrderBy(e => e.Key).Select(e =>
            {
                var w = e.MaxBy(x => x.Ephemeris / x.Budget)!;
                return $"{EraName[e.Key]}: {w.Ephemeris:F3}/{w.Budget:F3} (max {e.Max(x => x.Ephemeris):F3})";
            });
            _out.WriteLine($"{g.Key,-8} " + string.Join("; ", parts));
        }
        foreach (var e in all.GroupBy(x => x.Era).OrderBy(e => e.Key))
        {
            var w = e.MaxBy(x => x.Ephemeris / x.Budget)!;
            _out.WriteLine($"{EraName[e.Key],-17} largest share of budget {w.Ephemeris / w.Budget:F2} ({w.Body}, {w.Ephemeris:F3}' of {w.Budget:F3}')");
        }
        // The budget is the worst of 1,310 check instants; a new random instant can land a little beyond it, but an error
        // that grows faster than documented would land far beyond. 1.25 × budget + 0.01' (0.6″ for the tiny Pluto figures).
        foreach (var x in all)
            Assert.True(x.Ephemeris <= 1.25 * x.Budget + 0.01, $"{x.Body} at JD {x.JdTt} ({EraName[x.Era]}): {x.Ephemeris:F3}' against budget {x.Budget:F3}'");
    }

    [Fact]
    public void Apparent_places_of_date_differ_from_Horizons_by_a_rotation_of_the_frame_only()
    {
        // Horizons' apparent places are in its own frame of date (not Vondrák 2011); the engine uses Vondrák and a 5-term
        // IAU 2000B nutation. At each instant the ten bodies' differences (Horizons minus engine) are fitted with one small
        // rotation ω (d = ω × u): what remains is the ephemeris, which must then match the ICRF comparison above.
        // The rotation itself is the difference between the two frames of date, split into the tilt of the pole and the
        // turn about it (the equinox).
        var byInstant = new Dictionary<double, List<(double[] Ours, double[] Theirs, double[] EphemerisPart)>>();
        foreach (var c in Rows("horizons-de441-audit.csv"))
        {
            double jd = P(c[1]);
            var t = AstroTime.FromTerrestrialTime(jd - 2451545.0);
            var body = Enum.Parse<Body>(c[0]);
            var rot = AE.Rotation_EQJ_EQD(t);
            var app = AE.RotateVector(rot, AE.GeoVector(body, t, Aberration.Corrected));
            double n = app.Length();
            double[] ours = { app.x / n, app.y / n, app.z / n };
            // The ephemeris part of the difference (Horizons minus engine, ICRF), turned into the frame of date: taken off
            // first, so the rotation fitted is the frames' alone and not pulled by Jupiter's or the Moon's own errors.
            var astro = AE.GeoVector(body, t, Aberration.None);
            double m = astro.Length();
            var theirs = c[0] == "Moon" ? Normalised(new[] { P(c[6]), P(c[7]), P(c[8]) }) : Unit(P(c[2]), P(c[3]));
            var e = AE.RotateVector(rot, new AstroVector(theirs[0] - astro.x / m, theirs[1] - astro.y / m, theirs[2] - astro.z / m, t));
            if (!byInstant.TryGetValue(jd, out var l)) byInstant[jd] = l = new();
            l.Add((ours, Unit(P(c[4]), P(c[5])), new[] { e.x, e.y, e.z }));
        }
        var eras = new Dictionary<int, (double Tilt, double Turn, double Residual)>();
        foreach (var (jd, l) in byInstant)
        {
            // Least squares for ω in d = ω × u: with M = −[u]ₓ, MᵀM = I − u uᵀ and Mᵀ d = u × d.
            var a = new double[3, 3];
            var b = new double[3];
            var ds = new List<double[]>();
            foreach (var (u, h, ep) in l)
            {
                double[] d = { h[0] - u[0] - ep[0], h[1] - u[1] - ep[1], h[2] - u[2] - ep[2] };
                ds.Add(d);
                for (int i = 0; i < 3; i++)
                    for (int j = 0; j < 3; j++)
                        a[i, j] += (i == j ? 1 : 0) - u[i] * u[j];
                b[0] += u[1] * d[2] - u[2] * d[1]; b[1] += u[2] * d[0] - u[0] * d[2]; b[2] += u[0] * d[1] - u[1] * d[0];
            }
            var w = Solve3(a, b);
            double tilt = Math.Sqrt(w[0] * w[0] + w[1] * w[1]) / Deg * 60, turn = Math.Abs(w[2]) / Deg * 60;
            double residual = 0;
            for (int k = 0; k < l.Count; k++)
            {
                var u = l[k].Ours;
                double[] r = { ds[k][0] - (w[1] * u[2] - w[2] * u[1]), ds[k][1] - (w[2] * u[0] - w[0] * u[2]), ds[k][2] - (w[0] * u[1] - w[1] * u[0]) };
                residual = Math.Max(residual, Math.Sqrt(r[0] * r[0] + r[1] * r[1] + r[2] * r[2]) / Deg * 60);
            }
            int era = Era(jd);
            var x = eras.GetValueOrDefault(era);
            eras[era] = (Math.Max(x.Tilt, tilt), Math.Max(x.Turn, turn), Math.Max(x.Residual, residual));
        }
        foreach (var (era, e) in eras.OrderBy(x => x.Key))
            _out.WriteLine($"{EraName[era],-17} Horizons' frame of date vs ours: pole tilt up to {e.Tilt:F3}', turn about the pole up to {e.Turn:F3}'; what no rotation explains, worst body: {e.Residual * 60:F2}″");
        foreach (var (era, e) in eras)
        {
            // Measured 2026-12-11: tilt 1.49', turn 3.18' at 9999-9501 BCE (0.36', 0.64' at 5001-3001 BCE; 0.01', 0.03'
            // at 1000-3000 CE), growing smoothly with |t|; residual 0.65-0.69″ in every era (the Moon: Horizons' apparent
            // Moon against the engine's geometric one). A pure rotation: the frames differ, not the ephemeris or the
            // aberration. A frame of date that went wrong (e.g. the old IAU 2006 polynomial: 3.6' in the pole alone at
            // 5000 BCE) breaks these.
            Assert.True(e.Tilt < 2.0 && e.Turn < 4.0, $"{EraName[era]}: tilt {e.Tilt:F3}', turn {e.Turn:F3}'");
            Assert.True(e.Residual < 0.025, $"{EraName[era]}: residual {e.Residual * 60:F2}″");
        }
    }

    private static double[] Normalised(double[] v)
    {
        double n = Math.Sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]);
        return new[] { v[0] / n, v[1] / n, v[2] / n };
    }

    private static double[] Solve3(double[,] a, double[] b)
    {
        double Det(double[,] m) =>
            m[0, 0] * (m[1, 1] * m[2, 2] - m[1, 2] * m[2, 1]) - m[0, 1] * (m[1, 0] * m[2, 2] - m[1, 2] * m[2, 0]) + m[0, 2] * (m[1, 0] * m[2, 1] - m[1, 1] * m[2, 0]);
        double det = Det(a);
        var x = new double[3];
        for (int k = 0; k < 3; k++)
        {
            var m = (double[,])a.Clone();
            for (int i = 0; i < 3; i++) m[i, k] = b[i];
            x[k] = Det(m) / det;
        }
        return x;
    }

    // ---- 2. Stars: space motion and precession against ERFA ----

    private static readonly int[] MerriotYears = { -2999, -1999, -999, 1, 500, 1000, 2000, 3000, 3800, 4000, 4500, 5000, 6000 };

    [Fact]
    public void Stars_of_date_agree_with_ERFA_starpm_and_ltpb()
    {
        double worstSpace = 0, worstDate = 0;
        foreach (var c in Rows("erfa-stars.csv"))
        {
            var star = SkyCatalog.Star("hip:" + c[1]) ?? throw new InvalidOperationException(c[1]);
            double epj = P(c[3]);
            var (ra, dec) = star.PositionAt(epj - 2000);
            double space = AngleArcmin(Unit(ra, dec), Unit(P(c[4]), P(c[5]))) * 60;
            var (rd, dd) = Merriot2014.MeanOfDate(star, epj);
            double date = AngleArcmin(Unit(rd, dd), Unit(P(c[6]), P(c[7]))) * 60;
            _out.WriteLine($"{c[0],-9} {c[2],6}: space motion {space:F4}″, mean of date {date:F4}″ (δ ERFA {P(c[7]):F5}°, ours {dd:F5}°)");
            worstSpace = Math.Max(worstSpace, space);
            worstDate = Math.Max(worstDate, date);
            // Space motion: SOFA adds light-time (≤ 0.01″ for these stars at ±11,000 years). Of date: plus the frame bias
            // (ERFA ltpb has it, Precession.Matrix leaves it out: 0.023″ at most).
            Assert.True(space < 0.05, $"{c[0]} {c[2]}: {space:F4}″");
            Assert.True(date < 0.1, $"{c[0]} {c[2]}: {date:F4}″");
        }
        _out.WriteLine($"worst: space motion {worstSpace:F4}″, mean of date {worstDate:F4}″");
    }

    [Fact]
    public void Capella_culmination_for_Merriot_Table_6_1_agrees_with_ERFA()
    {
        var erfa = Rows("erfa-stars.csv").Where(c => c[0] == "Capella").ToDictionary(c => int.Parse(c[2], CultureInfo.InvariantCulture), c => P(c[7]));
        foreach (int y in MerriotYears)
        {
            double upperErfa = 90 - Math.Abs(Merriot2014.LatitudeDeg - erfa[y]);
            var ours = Merriot2014.Capella(y, Merriot2014.LatitudeDeg, 1013.25);
            var her = Merriot2014.CapellaTable.First(r => r.Year == y);
            _out.WriteLine($"{her.Label,-50} upper culmination ERFA {upperErfa:F4}°, ours {ours.UpperAltDeg:F4}° (diff {(ours.UpperAltDeg - upperErfa) * 3600:+0.00;-0.00}″), Merriot {her.ZenithAltDeg:F3}°; lower ERFA {erfa[y] + Merriot2014.LatitudeDeg - 90:F3}°, ours {ours.LowerTrueAltDeg:F3}°, Merriot {her.NorthAltDeg:F3}°");
            Assert.InRange(Math.Abs(ours.UpperAltDeg - upperErfa) * 3600, 0, 0.1);
        }
    }

    // ---- 3. The precession matrix against ERFA ltp / ltpb; the engine's true-of-date frame against ltpb × nutation ----

    private static double[] Row(double[] m, int r) => new[] { m[3 * r], m[3 * r + 1], m[3 * r + 2] };

    [Fact]
    public void Precession_matrix_agrees_with_ERFA_ltp_at_every_epoch()
    {
        foreach (var c in Rows("erfa-precession.csv"))
        {
            double epj = P(c[0]);
            var ltp = c.Skip(1).Take(9).Select(P).ToArray();
            var ltpb = c.Skip(10).Take(9).Select(P).ToArray();
            var ours = Precession.Matrix(epj);
            double pole = AngleArcmin(Row(ours, 2), Row(ltp, 2)) * 60, eqx = AngleArcmin(Row(ours, 0), Row(ltp, 0)) * 60;
            double poleB = AngleArcmin(Row(ours, 2), Row(ltpb, 2)) * 60, eqxB = AngleArcmin(Row(ours, 0), Row(ltpb, 0)) * 60;
            _out.WriteLine($"{epj,8}: vs ltp pole {pole:E1}″ equinox {eqx:E1}″; vs ltpb (with frame bias) pole {poleB:F4}″ equinox {eqxB:F4}″");
            Assert.True(pole < 1e-6 && eqx < 1e-6, $"{epj}: {pole}″ {eqx}″");
            Assert.True(poleB < 0.03 && eqxB < 0.03, $"{epj}: {poleB}″ {eqxB}″");
        }
    }

    [Fact]
    public void True_of_date_frame_against_ERFA_with_IAU_2000B_and_2000A_nutation()
    {
        // The engine's equator of date = Vondrák precession × a 5-term IAU 2000B nutation (NOVAS low-accuracy) on linear
        // fundamental arguments. Against ERFA ltpb × the full IAU 2000B (77 terms, linear arguments too) and × IAU 2000A
        // (1,365 terms, polynomial arguments). Far from J2000 the two ERFA models part (their arguments differ by tens of
        // degrees at ±10,000 years), so the nutation itself is uncertain by several arcseconds there: below every other error.
        double worstB = 0, worstA = 0;
        foreach (var c in Rows("erfa-precession.csv"))
        {
            double epj = P(c[0]);
            var ltpb = c.Skip(10).Take(9).Select(P).ToArray();
            double eps = Precession.MeanObliquityDeg(epj) * Deg;
            var t = AstroTime.FromTerrestrialTime((epj - 2000) * 365.25);
            var rot = AE.Rotation_EQJ_EQD(t).rot;
            // RotateVector: out[r] = Σc rot[c, r] in[c], so row r of the matrix is rot[·, r].
            double[] EngineRow(int r) => new[] { rot[0, r], rot[1, r], rot[2, r] };
            (double Pole, double Equinox) Against(int col)
            {
                var m = Mul(NutationMatrix(eps, P(c[col]) * Deg / 3600, P(c[col + 1]) * Deg / 3600), ltpb);
                return (AngleArcmin(EngineRow(2), Row(m, 2)) * 60, AngleArcmin(EngineRow(0), Row(m, 0)) * 60);
            }
            var a = Against(19);
            var b = Against(21);
            _out.WriteLine($"{epj,8}: vs 2000B pole {b.Pole:F3}″ equinox {b.Equinox:F3}″; vs 2000A pole {a.Pole:F3}″ equinox {a.Equinox:F3}″ (2000A Δψ {P(c[19]):F2}″ Δε {P(c[20]):F2}″; 2000B Δψ {P(c[21]):F2}″ Δε {P(c[22]):F2}″)");
            worstB = Math.Max(worstB, Math.Max(b.Pole, b.Equinox));
            worstA = Math.Max(worstA, Math.Max(a.Pole, a.Equinox));
            // Measured 2026-12-11: 0.11″ / 0.22″ worst against 2000B (the 5-term truncation), 3.4″ / 6.2″ against 2000A.
            Assert.True(b.Pole < 0.3 && b.Equinox < 0.5, $"{epj}: vs 2000B {b.Pole:F3}″ {b.Equinox:F3}″");
            Assert.True(a.Pole < 10 && a.Equinox < 15, $"{epj}: vs 2000A {a.Pole:F3}″ {a.Equinox:F3}″");
        }
        _out.WriteLine($"worst: {worstB:F3}″ against 2000B, {worstA:F3}″ against 2000A");
    }

    private static double[] NutationMatrix(double eps, double dpsi, double deps)
    {
        // ERFA numat: R1(−(ε+Δε)) · R3(−Δψ) · R1(ε).
        return Mul(R1(-(eps + deps)), Mul(R3(-dpsi), R1(eps)));
    }

    private static double[] R1(double a)
    {
        double s = Math.Sin(a), c = Math.Cos(a);
        return new[] { 1, 0, 0, 0, c, s, 0, -s, c };
    }

    private static double[] R3(double a)
    {
        double s = Math.Sin(a), c = Math.Cos(a);
        return new[] { c, s, 0, -s, c, 0, 0, 0, 1 };
    }

    private static double[] Mul(double[] a, double[] b)
    {
        var r = new double[9];
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
                r[3 * i + j] = a[3 * i] * b[j] + a[3 * i + 1] * b[3 + j] + a[3 * i + 2] * b[6 + j];
        return r;
    }

    // ---- 4. ΔT against the authors' tables ----

    [Fact]
    public void DeltaT_matches_the_authors_table_and_spline()
    {
        int n = 0;
        foreach (var c in Rows("smh2016-deltat.csv"))
        {
            double year = P(c[0]);
            double ut = (year - 2000) * 365.25;
            double ours = DeltaT.PublishedSeconds(DeltaTModel.StephensonMorrisonHohenkerk, ut);
            double used = DeltaT.Seconds(DeltaTModel.StephensonMorrisonHohenkerk, ut);
            string line = $"{year,7}: ours {ours,10:F2} s (app {used,10:F2}, lunar term {used - ours:F2})";
            // The app's value differs from the published one by the documented lunar-ephemeris term only.
            Assert.Equal(DeltaT.LunarEphemerisCorrection(year), used - ours, 6);
            if (c[3].Length > 0)
            {
                double spline = P(c[3]);
                line += $"  spline {spline,10:F3} (diff {ours - spline:+0.000;-0.000})";
                // Inside −720…2019 the app evaluates Table S15 itself; it closes the 1 ms rounding gaps between rows.
                Assert.InRange(ours - spline, -0.003, 0.003);
            }
            if (c[1].Length > 0)
            {
                double table = P(c[1]), err = P(c[2]);
                line += $"  table {table,8} ± {err} (diff {ours - table:+0.0;-0.0})";
                // The table is the spline rounded (10 s in antiquity) and, outside it, the authors' extrapolation, which the app
                // interpolates; its −700 row is 200 s off their own spline (a known typo, DeltaT.cs). Elsewhere within 6 s.
                if (year != -700) Assert.InRange(Math.Abs(ours - table), 0, year < -720 ? 1 : 6);
            }
            _out.WriteLine(line);
            n++;
        }
        Assert.Equal(50, n);
    }

    // ---- 5. Calendar at the edges: Horizons' own date for each audit instant ----

    [Fact]
    public void Calendar_dates_of_the_audit_instants_match_Horizons()
    {
        var months = new[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
        int n = 0;
        foreach (var c in Rows("horizons-calendar.csv"))
        {
            double jd = P(c[0]);
            string h = c[1].Trim();               // "B.C. 9948-Nov-08 01:21:12.9600" / "A.D. 8963-Jan-05 17:36:05.7600"
            bool bc = h.StartsWith("B.C.");
            var parts = h[5..].Split(' ');
            var ymd = parts[0].Split('-');
            int year = int.Parse(ymd[0], CultureInfo.InvariantCulture);
            int astronomical = bc ? 1 - year : year;
            int month = Array.IndexOf(months, ymd[1]) + 1, day = int.Parse(ymd[2], CultureInfo.InvariantCulture);
            var d = AstroCalendar.FromJulianDay(jd);
            var hms = parts[1].Split(':');
            double seconds = int.Parse(hms[0], CultureInfo.InvariantCulture) * 3600 + int.Parse(hms[1], CultureInfo.InvariantCulture) * 60 + P(hms[2]);
            Assert.Equal((astronomical, month, day), (d.Year, d.Month, d.Day));
            Assert.InRange(Math.Abs(d.Hour * 3600 + d.Minute * 60 + d.Second - seconds), 0, 0.002);
            Assert.Equal(jd, AstroCalendar.JulianDay(d), 6);
            n++;
        }
        Assert.Equal(44, n);
    }

    [Theory]
    [InlineData(-119.977)]
    [InlineData(-100.0)]
    [InlineData(79.998)]
    public void Time_scales_keep_their_precision_at_the_edges(double T)
    {
        // At 4.4 million days from J2000 a double holds a day to 1e-9 (80 µs): TT → UT → TT must come back to that.
        double tt = T * 36525 + 0.123456789;
        var t = AstroTime.FromTerrestrialTime(tt);
        Assert.Equal(tt, t.tt);
        var back = new AstroTime(t.ut);
        _out.WriteLine($"T = {T}: ΔT {(t.tt - t.ut) * 86400:F1} s, TT → UT → TT off by {(back.tt - tt) * 86400e6:F1} µs");
        Assert.InRange(Math.Abs(back.tt - tt) * 86400, 0, 1e-3);
    }
}
