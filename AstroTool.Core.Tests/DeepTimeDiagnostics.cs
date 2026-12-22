using System.Globalization;
using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Tests;

/// <summary>
/// Developer tools for the long-term corrections (no-ops unless ASTROTOOL_DE441_DIR points at Horizons exports,
/// see scripts/data/fetch_de441_samples.py). <see cref="WriteCoefficients"/> refits the corrections against the raw
/// engine, segment by segment (<see cref="LongTermFit.SegmentEdges"/>), and rewrites
/// Vendor/AstronomyEngine/LongTermFit.Coefficients.cs when ASTROTOOL_WRITE_COEFFS=1; <see cref="ReportCheckSet"/>
/// prints raw and corrected errors for every body on the held-out epochs, by era; <see cref="CompareSegmentations"/>
/// (ASTROTOOL_SEGMENT_TRIALS="5,4,3;10,3,2") shows what other segment lengths and basis orders would leave.
/// ASTROTOOL_REPO names the checkout to write into when the assembly runs from somewhere else.
/// </summary>
public class DeepTimeDiagnostics
{
    private readonly ITestOutputHelper _out;
    public DeepTimeDiagnostics(ITestOutputHelper o) => _out = o;

    private static string? Dir => Environment.GetEnvironmentVariable("ASTROTOOL_DE441_DIR");

    /// <summary>DE441 astrometric geocentric samples: (TT days since J2000, unit vector EQJ).</summary>
    private static List<(double Tt, AstroVector V)> Load(string file)
    {
        var list = new List<(double, AstroVector)>();
        bool inData = false;
        foreach (var line in File.ReadLines(Path.Combine(Dir!, file + ".txt")))
        {
            if (line.StartsWith("$$SOE")) { inData = true; continue; }
            if (line.StartsWith("$$EOE")) break;
            if (!inData) continue;
            var p = line.Split(',');
            double jd = double.Parse(p[0], CultureInfo.InvariantCulture);
            double ra = double.Parse(p[3], CultureInfo.InvariantCulture) * Math.PI / 180;
            double dec = double.Parse(p[4], CultureInfo.InvariantCulture) * Math.PI / 180;
            double tt = jd - AstroCalendar.J2000;
            var t = AstroTime.FromTerrestrialTime(tt);
            list.Add((tt, new AstroVector(Math.Cos(dec) * Math.Cos(ra), Math.Cos(dec) * Math.Sin(ra), Math.Sin(dec), t)));
        }
        return list;
    }

    /// <summary>Engine minus DE441 in the given frame, arcminutes (dLon along the ecliptic, not times cos(lat)).</summary>
    private static (double DLon, double DLat) Diff(AstroVector mine, AstroVector theirs, RotationMatrix rot)
    {
        var a = AE.SphereFromVector(AE.RotateVector(rot, mine));
        var b = AE.SphereFromVector(AE.RotateVector(rot, theirs));
        return (((a.lon - b.lon + 540) % 360 - 180) * 60, (a.lat - b.lat) * 60);
    }

    /// <summary>Engine minus DE441 at one instant: T (TT centuries), longitude and latitude (arcmin), radius (ppm; planets only).</summary>
    private readonly record struct Err(double T, double Lon, double Lat, double Rad);

    /// <summary>DE441 position vectors (Horizons vector table: JD, date, x, y, z): (TT days since J2000, vector EQJ in AU).</summary>
    private static List<(double Tt, AstroVector V)> LoadVectors(string file)
    {
        var list = new List<(double, AstroVector)>();
        bool inData = false;
        foreach (var line in File.ReadLines(Path.Combine(Dir!, file + ".txt")))
        {
            if (line.StartsWith("$$SOE")) { inData = true; continue; }
            if (line.StartsWith("$$EOE")) break;
            if (!inData) continue;
            var p = line.Split(',');
            double tt = double.Parse(p[0], CultureInfo.InvariantCulture) - AstroCalendar.J2000;
            list.Add((tt, new AstroVector(double.Parse(p[2], CultureInfo.InvariantCulture), double.Parse(p[3], CultureInfo.InvariantCulture),
                double.Parse(p[4], CultureInfo.InvariantCulture), AstroTime.FromTerrestrialTime(tt))));
        }
        return list;
    }

    /// <summary>
    /// Sun: direction from the geocentric astrometric RA/Dec (for the Sun the same as the geometric direction to
    /// 0.001″), distance from Earth's heliocentric vector at the same instants.
    /// </summary>
    private static List<Err> SunErrors(string set)
    {
        var rot = AE.Rotation_EQJ_ECL();
        var earth = LoadVectors(set + "-h399");
        return Load(set + "-10").Select((s, i) =>
        {
            if (Math.Abs(earth[i].Tt - s.Tt) > 1e-6) throw new InvalidOperationException("Sun and Earth samples are not at the same instants");
            var t = AstroTime.FromTerrestrialTime(s.Tt);
            var (dl, db) = Diff(AE.GeoVector(Body.Sun, t, Aberration.None), s.V, rot);
            return new Err(s.Tt / 36525, dl, db, (AE.HelioVector(Body.Earth, t).Length() / earth[i].V.Length() - 1) * 1e6);
        }).ToList();
    }

    /// <summary>
    /// Moon errors against the geometric geocentric vector, in the given frame of each instant (the ecliptic of
    /// date for the fit, as the lunar theory works and where the correction is applied).
    /// </summary>
    private static List<Err> MoonErrors(string set, Func<AstroTime, RotationMatrix> frame) =>
        LoadVectors(set + "-g301").Select(s =>
        {
            var t = AstroTime.FromTerrestrialTime(s.Tt);
            var (dl, db) = Diff(AE.GeoMoon(t), s.V, frame(t));
            return new Err(s.Tt / 36525, dl, db, 0);
        }).ToList();

    private static readonly (int Index, string File, Body Body)[] Planets =
    {
        (0, "h199", Body.Mercury), (1, "h299", Body.Venus), (3, "h4", Body.Mars), (4, "h5", Body.Jupiter),
        (5, "h6", Body.Saturn), (6, "h7", Body.Uranus), (7, "h8", Body.Neptune),
    };

    /// <summary>Engine minus DE441 heliocentric errors (arcmin lon/lat, ppm radius).</summary>
    private static List<Err> HelioErrors(string file, Body body)
    {
        var rot = AE.Rotation_EQJ_ECL();
        var list = new List<Err>();
        bool inData = false;
        foreach (var line in File.ReadLines(Path.Combine(Dir!, file + ".txt")))
        {
            if (line.StartsWith("$$SOE")) { inData = true; continue; }
            if (line.StartsWith("$$EOE")) break;
            if (!inData) continue;
            var p = line.Split(',');
            double tt = double.Parse(p[0], CultureInfo.InvariantCulture) - AstroCalendar.J2000;
            var t = AstroTime.FromTerrestrialTime(tt);
            var theirs = new AstroVector(double.Parse(p[2], CultureInfo.InvariantCulture), double.Parse(p[3], CultureInfo.InvariantCulture),
                double.Parse(p[4], CultureInfo.InvariantCulture), t);
            var a = AE.SphereFromVector(AE.RotateVector(rot, AE.HelioVector(body, t)));
            var b = AE.SphereFromVector(AE.RotateVector(rot, theirs));
            list.Add(new Err(tt / 36525, ((a.lon - b.lon + 540) % 360 - 180) * 60, (a.lat - b.lat) * 60, (a.dist / b.dist - 1) * 1e6));
        }
        return list;
    }

    /// <summary>Raw-engine errors of every body on the "fit" or "check" epochs. Keys: sun, moon, 0…7 (VSOP index).</summary>
    private static Dictionary<string, List<Err>> RawErrors(string set)
    {
        bool was = AE.RawEngineOnThisThread;
        AE.RawEngineOnThisThread = true;
        try
        {
            var d = new Dictionary<string, List<Err>> { ["sun"] = SunErrors(set), ["moon"] = MoonErrors(set, AE.Rotation_EQJ_ECT) };
            foreach (var (index, file, body) in Planets) d[index.ToString(CultureInfo.InvariantCulture)] = HelioErrors(set + "-" + file, body);
            return d;
        }
        finally { AE.RawEngineOnThisThread = was; }
    }

    private static double[] Basis(string key, bool latitude, double T, double from, double to, int degree, int order)
    {
        double u = LongTermFit.Scaled(T, from, to);
        return key switch
        {
            "sun" => LongTermFit.SunBasis(T, u, degree, order),
            "moon" => LongTermFit.MoonBasis(T, u, latitude, degree, order),
            _ => LongTermFit.PlanetBasis(int.Parse(key, CultureInfo.InvariantCulture), T, u, degree, order),
        };
    }

    /// <summary>Coefficients (lon, lat, radius) of one body on one segment, from the samples within the segment widened by the blend.</summary>
    private static (double[] Lon, double[] Lat, double[] Rad) FitSegment(string key, List<Err> errors, double from, double to,
        int degree = LongTermFit.PolynomialDegree, int order = LongTermFit.ModulationOrder)
    {
        var inside = errors.Where(e => e.T >= from - LongTermFit.SegmentBlend && e.T <= to + LongTermFit.SegmentBlend).ToList();
        var rl = inside.Select(e => Basis(key, false, e.T, from, to, degree, order)).ToList();
        var rb = key == "moon" ? inside.Select(e => Basis(key, true, e.T, from, to, degree, order)).ToList() : rl;
        return (LinFit(rl, inside.Select(e => e.Lon).ToArray()), LinFit(rb, inside.Select(e => e.Lat).ToArray()),
            key == "moon" ? Array.Empty<double>() : LinFit(rl, inside.Select(e => e.Rad).ToArray()));
    }

    private static readonly double[] Eras = { LongTermFit.MinT, -115, -105, -90, -70, -50, -30, -10, 10, 35, 60, LongTermFit.MaxT };

    private static string EraName(int i)
    {
        static string Y(double t) { int y = (int)Math.Floor(2000 + 100 * t); return y <= 0 ? $"{1 - y} BCE" : $"{y} CE"; }
        return $"{Y(Eras[i])} to {Y(Eras[i + 1])}";
    }

    private static string Stats(IEnumerable<Err> d)
    {
        var l = d.ToList();
        if (l.Count == 0) return "(no samples)";
        return $"lon rms {Math.Sqrt(l.Average(x => x.Lon * x.Lon)),7:F2}' max {l.Max(x => Math.Abs(x.Lon)),7:F2}'   lat rms {Math.Sqrt(l.Average(x => x.Lat * x.Lat)),6:F2}' max {l.Max(x => Math.Abs(x.Lat)),6:F2}'   dist rms {Math.Sqrt(l.Average(x => x.Rad * x.Rad)),6:F0} max {l.Max(x => Math.Abs(x.Rad)),6:F0} ppm  ({l.Count})";
    }

    /// <summary>
    /// Independent check: raw and corrected errors on the held-out random epochs, by era (end to end through the
    /// engine): geocentric Sun and Moon in the J2000 ecliptic, heliocentric planets; distance = Earth-Sun for the Sun.
    /// </summary>
    [Fact]
    public void ReportCheckSet()
    {
        if (string.IsNullOrEmpty(Dir) || !File.Exists(Path.Combine(Dir, "check-g301.txt"))) return;
        var names = new Dictionary<string, string> { ["sun"] = "Sun", ["moon"] = "Moon" };
        foreach (var (index, _, body) in Planets) names[index.ToString(CultureInfo.InvariantCulture)] = body + "*";
        foreach (bool raw in new[] { true, false })
        {
            AE.RawEngineOnThisThread = raw;
            try
            {
                var ecl = AE.Rotation_EQJ_ECL();
                var all = new Dictionary<string, List<Err>>
                {
                    // Sun and Moon both in the J2000 ecliptic here: what an observer of the sky sees.
                    ["sun"] = SunErrors("check"),
                    ["moon"] = MoonErrors("check", _ => ecl),
                };
                foreach (var (index, file, body) in Planets) all[index.ToString(CultureInfo.InvariantCulture)] = HelioErrors("check-" + file, body);
                for (int i = 0; i < Eras.Length - 1; i++)
                {
                    _out.WriteLine($"--- {(raw ? "raw" : "corrected")}, {EraName(i)}");
                    foreach (var (key, name) in names)
                        _out.WriteLine($"{name,-8} {Stats(all[key].Where(e => e.T >= Eras[i] && e.T < Eras[i + 1]))}");
                }
            }
            finally { AE.RawEngineOnThisThread = false; }
        }
        _out.WriteLine("(* heliocentric)");
    }

    /// <summary>
    /// Pluto against DE441 on the held-out instants of scripts/data/build_pluto_fit.py (pluto-check-h9.txt: heliocentric
    /// geometric ICRF vectors of the Pluto system barycentre, 3,000 instants), by era: the engine's
    /// <c>HelioVector(Pluto)</c>, i.e. the DE441 series minus the Sun's barycentric place from the corrected giant
    /// planets. Direction in arcminutes, distance in ppm. A no-op without the samples.
    /// </summary>
    [Fact]
    public void ReportPluto()
    {
        if (string.IsNullOrEmpty(Dir) || !File.Exists(Path.Combine(Dir, "pluto-check-h9.txt"))) return;
        var errors = LoadVectors("pluto-check-h9").Select(s =>
        {
            var mine = AE.HelioVector(Body.Pluto, AstroTime.FromTerrestrialTime(s.Tt));
            double cos = (mine.x * s.V.x + mine.y * s.V.y + mine.z * s.V.z) / (mine.Length() * s.V.Length());
            return (T: s.Tt / 36525, Arcmin: Math.Acos(Math.Min(1, cos)) * 180 / Math.PI * 60, Ppm: (mine.Length() / s.V.Length() - 1) * 1e6);
        }).ToList();
        for (int i = 0; i < Eras.Length - 1; i++)
        {
            var e = errors.Where(x => x.T >= Eras[i] && x.T < Eras[i + 1]).ToList();
            if (e.Count == 0) continue;
            _out.WriteLine($"{EraName(i),-26} direction rms {Math.Sqrt(e.Average(x => x.Arcmin * x.Arcmin)):F4}' max {e.Max(x => x.Arcmin):F4}'   " +
                           $"distance rms {Math.Sqrt(e.Average(x => x.Ppm * x.Ppm)):F2} max {e.Max(x => Math.Abs(x.Ppm)):F2} ppm  ({e.Count})");
        }
    }

    /// <summary>
    /// What other choices would leave: for each trial (number of equal segments, polynomial degree, modulation order)
    /// fit on the "fit" epochs and print the residuals on the "check" epochs, all eras and 3000 BCE onward.
    /// </summary>
    [Fact]
    public void CompareSegmentations()
    {
        string? ask = Environment.GetEnvironmentVariable("ASTROTOOL_SEGMENT_TRIALS");
        if (string.IsNullOrEmpty(Dir) || string.IsNullOrEmpty(ask)) return;
        var fit = RawErrors("fit");
        var check = RawErrors("check");
        // ASTROTOOL_SEGMENT_TRIALS = "segments,degree,order;…" (e.g. "5,4,3;10,3,2").
        var trials = ask.Split(';').Select(x => x.Split(',').Select(int.Parse).ToArray()).Select(x => (Segments: x[0], Degree: x[1], Order: x[2])).ToArray();
        foreach (var (n, degree, order) in trials)
        {
            _out.WriteLine($"=== {n} segments of {(LongTermFit.MaxT - LongTermFit.MinT) / n:F1} centuries, degree {degree}, modulation order {order}");
            foreach (var key in fit.Keys)
            {
                var res = new List<Err>();
                for (int k = 0; k < n; k++)
                {
                    double from = LongTermFit.MinT + (LongTermFit.MaxT - LongTermFit.MinT) * k / n, to = LongTermFit.MinT + (LongTermFit.MaxT - LongTermFit.MinT) * (k + 1) / n;
                    var (cl, cb, cr) = FitSegment(key, fit[key], from, to, degree, order);
                    foreach (var e in check[key].Where(e => e.T >= from && e.T < to))
                    {
                        var bl = Basis(key, false, e.T, from, to, degree, order);
                        var bb = key == "moon" ? Basis(key, true, e.T, from, to, degree, order) : bl;
                        res.Add(e with { Lon = e.Lon - bl.Zip(cl, (x, c) => x * c).Sum(), Lat = e.Lat - bb.Zip(cb, (x, c) => x * c).Sum(), Rad = e.Rad - bl.Zip(cr, (x, c) => x * c).Sum() });
                    }
                }
                _out.WriteLine($"{key,-5} all: {Stats(res)}   5000-3000 BCE: {Stats(res.Where(e => e.T >= -70 && e.T < -50))}   from 3000 BCE: {Stats(res.Where(e => e.T >= -50))}");
            }
        }
    }

    [Fact]
    public void WriteCoefficients()
    {
        if (string.IsNullOrEmpty(Dir) || Environment.GetEnvironmentVariable("ASTROTOOL_WRITE_COEFFS") != "1") return;
        var fit = RawErrors("fit");
        // 12 significant digits: the largest coefficients are a few thousand, so this keeps 1e-8 arcminute.
        static string Arr(double[] c) => "new double[] { " + string.Join(", ", c.Select(x => x.ToString("G12", CultureInfo.InvariantCulture))) + " }";
        static string Jag(double[][] a) => "new double[][] { " + string.Join(", ", a.Select(Arr)) + " }";
        var lines = new List<string>
        {
            "// Generated by AstroTool.Core.Tests/DeepTimeDiagnostics.WriteCoefficients from JPL Horizons DE441 samples",
            $"// ({fit["sun"].Count} random epochs, JD {fit["sun"].Min(e => e.T) * 36525 + AstroCalendar.J2000:F1} to {fit["sun"].Max(e => e.T) * 36525 + AstroCalendar.J2000:F1} TT; scripts/data/fetch_de441_samples.py).",
            "// One entry per segment of LongTermFit.SegmentEdges. Units: arcminutes; planet radius in parts per million. Do not edit.",
            "namespace CosineKitty",
            "{",
            "    public static partial class LongTermFit",
            "    {",
            "        public static readonly Segment[] Segments = new Segment[]",
            "        {",
        };
        for (int k = 0; k < LongTermFit.SegmentEdges.Length - 1; k++)
        {
            double from = LongTermFit.SegmentEdges[k], to = LongTermFit.SegmentEdges[k + 1];
            var sun = FitSegment("sun", fit["sun"], from, to);
            var moon = FitSegment("moon", fit["moon"], from, to);
            var pl = new double[8][]; var pb = new double[8][]; var pr = new double[8][];
            for (int i = 0; i < 8; i++) pl[i] = pb[i] = pr[i] = Array.Empty<double>();
            foreach (var (index, _, _) in Planets)
                (pl[index], pb[index], pr[index]) = FitSegment(index.ToString(CultureInfo.InvariantCulture), fit[index.ToString(CultureInfo.InvariantCulture)], from, to);
            lines.Add($"            new Segment // T = {from.ToString(CultureInfo.InvariantCulture)} to {to.ToString(CultureInfo.InvariantCulture)} centuries");
            lines.Add("            {");
            lines.Add($"                SunLon = {Arr(sun.Lon)},");
            lines.Add($"                SunLat = {Arr(sun.Lat)},");
            lines.Add($"                SunRad = {Arr(sun.Rad)},");
            lines.Add($"                MoonLon = {Arr(moon.Lon)},");
            lines.Add($"                MoonLat = {Arr(moon.Lat)},");
            lines.Add($"                PlanetLon = {Jag(pl)},");
            lines.Add($"                PlanetLat = {Jag(pb)},");
            lines.Add($"                PlanetRad = {Jag(pr)},");
            lines.Add("            },");
        }
        lines.AddRange(new[] { "        };", "    }", "}", "" });
        var path = Path.Combine(FindRepo(), "AstroTool.Core", "Vendor", "AstronomyEngine", "LongTermFit.Coefficients.cs");
        File.WriteAllText(path, string.Join("\n", lines));
        _out.WriteLine("wrote " + path);
    }

    /// <summary>The checkout this test assembly was built from: the nearest folder above it holding ".git", which is a folder in a main checkout and a file in a git worktree.</summary>
    internal static string FindRepo()
    {
        string? given = Environment.GetEnvironmentVariable("ASTROTOOL_REPO"); // when run from outside the checkout
        if (!string.IsNullOrEmpty(given)) return given;
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !Directory.Exists(Path.Combine(d.FullName, ".git")) && !File.Exists(Path.Combine(d.FullName, ".git"))) d = d.Parent;
        return d?.FullName ?? throw new InvalidOperationException("repo root not found");
    }

    /// <summary>
    /// Least squares by the normal equations on columns scaled to unit length, with a very small ridge (1e-9 of each
    /// column's own weight) so nearly dependent columns (a slow resonant term against the polynomial) cannot produce
    /// huge cancelling coefficients.
    /// </summary>
    public static double[] LinFit(List<double[]> rows, double[] y)
    {
        int n = rows[0].Length;
        var scale = new double[n];
        for (int c = 0; c < n; c++)
        {
            double s = 0;
            foreach (var r in rows) s += r[c] * r[c];
            scale[c] = s > 0 ? Math.Sqrt(s) : 1;
        }
        var a = new double[n, n + 1];
        for (int i = 0; i < rows.Count; i++)
            for (int r = 0; r < n; r++)
            {
                double xr = rows[i][r] / scale[r];
                for (int c = 0; c < n; c++) a[r, c] += xr * rows[i][c] / scale[c];
                a[r, n] += xr * y[i];
            }
        for (int c = 0; c < n; c++) a[c, c] += 1e-9;
        for (int c = 0; c < n; c++)
        {
            int piv = c;
            for (int r = c + 1; r < n; r++) if (Math.Abs(a[r, c]) > Math.Abs(a[piv, c])) piv = r;
            for (int k = 0; k <= n; k++) (a[c, k], a[piv, k]) = (a[piv, k], a[c, k]);
            for (int r = 0; r < n; r++)
            {
                if (r == c) continue;
                double f = a[r, c] / a[c, c];
                for (int k = c; k <= n; k++) a[r, k] -= f * a[c, k];
            }
        }
        var x = new double[n];
        for (int r = 0; r < n; r++) x[r] = a[r, n] / a[r, r] / scale[r];
        return x;
    }
}
