using System.Globalization;
using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Tests;

/// <summary>
/// Developer tools for the long-term corrections (no-ops unless ASTROTOOL_DE441_DIR points at Horizons exports,
/// see scripts/data/fetch_de441_samples.ps1). <see cref="WriteCoefficients"/> refits the corrections against the raw
/// engine and rewrites Vendor/AstronomyEngine/LongTermFit.Coefficients.cs when ASTROTOOL_WRITE_COEFFS=1;
/// <see cref="Report"/> prints raw and corrected errors for every body.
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

    private static (double[] Lon, double[] Lat) FitSun(List<(double Tt, AstroVector V)> s)
    {
        var rot = AE.Rotation_EQJ_ECL();
        var rows = new List<double[]>(); var yl = new List<double>(); var yb = new List<double>();
        foreach (var (tt, v) in s)
        {
            var t = AstroTime.FromTerrestrialTime(tt);
            var (dl, db) = Diff(AE.GeoVector(Body.Sun, t, Aberration.None), v, rot);
            rows.Add(LongTermFit.SunBasis(tt / 36525)); yl.Add(dl); yb.Add(db);
        }
        return (LinFit(rows, yl.ToArray()), LinFit(rows, yb.ToArray()));
    }

    private static (double[] Lon, double[] Lat) FitMoon(List<(double Tt, AstroVector V)> s)
    {
        var rl = new List<double[]>(); var rb = new List<double[]>(); var yl = new List<double>(); var yb = new List<double>();
        foreach (var (tt, v) in s)
        {
            var t = AstroTime.FromTerrestrialTime(tt);
            var (dl, db) = Diff(AE.GeoMoon(t), v, AE.Rotation_EQJ_ECT(t)); // ecliptic of date, as the lunar theory works
            double T = tt / 36525;
            rl.Add(LongTermFit.MoonBasis(T, false)); rb.Add(LongTermFit.MoonBasis(T, true)); yl.Add(dl); yb.Add(db);
        }
        return (LinFit(rl, yl.ToArray()), LinFit(rb, yb.ToArray()));
    }

    private static readonly (int Index, string File, Body Body)[] Planets =
    {
        (0, "h199", Body.Mercury), (1, "h299", Body.Venus), (3, "h4", Body.Mars), (4, "h5", Body.Jupiter),
        (5, "h6", Body.Saturn), (6, "h7", Body.Uranus), (7, "h8", Body.Neptune),
    };

    /// <summary>Raw-engine heliocentric error vs DE441 (arcmin lon/lat, ppm radius) fitted on the planet basis.</summary>
    private static (double[] Lon, double[] Lat, double[] Rad, double RmsLon, double RmsLat) FitPlanet(int index, string file, Body body)
    {
        var (rows, yl, yb, yr) = HelioErrors(index, file, body);
        var cl = LinFit(rows, yl.ToArray()); var cb = LinFit(rows, yb.ToArray()); var cr = LinFit(rows, yr.ToArray());
        double Rms(double[] c, List<double> y) => Math.Sqrt(rows.Select((r, i) => y[i] - r.Zip(c, (x, k) => x * k).Sum()).Average(v => v * v));
        return (cl, cb, cr, Rms(cl, yl), Rms(cb, yb));
    }

    /// <summary>Engine minus DE441 heliocentric errors (arcmin lon/lat, ppm radius) with the planet basis rows.</summary>
    private static (List<double[]> Rows, List<double> Lon, List<double> Lat, List<double> Rad) HelioErrors(int index, string file, Body body)
    {
        var rot = AE.Rotation_EQJ_ECL();
        var rows = new List<double[]>(); var yl = new List<double>(); var yb = new List<double>(); var yr = new List<double>();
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
            rows.Add(LongTermFit.PlanetBasis(index, tt / 36525));
            yl.Add(((a.lon - b.lon + 540) % 360 - 180) * 60);
            yb.Add((a.lat - b.lat) * 60);
            yr.Add((a.dist / b.dist - 1) * 1e6);
        }
        return (rows, yl, yb, yr);
    }

    /// <summary>Independent check: raw and corrected errors on the held-out random epochs.</summary>
    [Fact]
    public void ReportCheckSet()
    {
        if (string.IsNullOrEmpty(Dir) || !File.Exists(Path.Combine(Dir, "check-301.txt"))) return;
        void Line(string name, bool raw, IEnumerable<(double L, double B)> d)
        {
            var l = d.ToList();
            _out.WriteLine($"{name,-8} {(raw ? "raw      " : "corrected")}: lon rms {Math.Sqrt(l.Average(x => x.L * x.L)),6:F2}' max {l.Max(x => Math.Abs(x.L)),6:F2}'   lat rms {Math.Sqrt(l.Average(x => x.B * x.B)),6:F2}' max {l.Max(x => Math.Abs(x.B)),6:F2}'");
        }
        foreach (bool raw in new[] { true, false })
        {
            AE.RawEngineOnThisThread = raw;
            try
            {
                var ecl = AE.Rotation_EQJ_ECL();
                Line("Sun", raw, Load("check-10").Select(s => Diff(AE.GeoVector(Body.Sun, AstroTime.FromTerrestrialTime(s.Tt), Aberration.None), s.V, ecl)));
                Line("Moon", raw, Load("check-301").Select(s => Diff(AE.GeoVector(Body.Moon, AstroTime.FromTerrestrialTime(s.Tt), Aberration.None), s.V, ecl)));
                foreach (var (index, file, body) in Planets)
                {
                    var (_, yl, yb, _) = HelioErrors(index, "check-" + file, body);
                    Line(body + "*", raw, yl.Zip(yb));
                }
            }
            finally { AE.RawEngineOnThisThread = false; }
        }
        _out.WriteLine("(* heliocentric)");
    }

    [Fact]
    public void WriteCoefficients()
    {
        if (string.IsNullOrEmpty(Dir) || Environment.GetEnvironmentVariable("ASTROTOOL_WRITE_COEFFS") != "1") return;
        AE.RawEngineOnThisThread = true;
        try
        {
            var (sunLon, sunLat) = FitSun(Load("fit-10"));
            var (moonLon, moonLat) = FitMoon(Load("fit-301"));
            var pl = new double[8][]; var pb = new double[8][]; var pr = new double[8][];
            for (int i = 0; i < 8; i++) pl[i] = pb[i] = pr[i] = Array.Empty<double>();
            foreach (var (index, file, body) in Planets)
            {
                var f = FitPlanet(index, "fit-" + file, body);
                (pl[index], pb[index], pr[index]) = (f.Lon, f.Lat, f.Rad);
                _out.WriteLine($"{body}: heliocentric residual after fit lon {f.RmsLon:F3}' lat {f.RmsLat:F3}'");
            }
            string Jag(double[][] a) => "{ " + string.Join(", ", a.Select(c => "new double[] " + Arr(c))) + " }";
            static string Arr(double[] c) => "{ " + string.Join(", ", c.Select(x => x.ToString("R", CultureInfo.InvariantCulture))) + " }";
            var path = Path.Combine(FindRepo(), "AstroTool.Core", "Vendor", "AstronomyEngine", "LongTermFit.Coefficients.cs");
            var text = string.Join("\n", new[]
            {
                "// Generated by AstroTool.Core.Tests/DeepTimeDiagnostics.WriteCoefficients from JPL Horizons DE441 samples",
                "// (geocentric astrometric, every 3653 days, JD 625673.7 to 2817152.3 TT). Units: arcminutes. Do not edit.",
                "namespace CosineKitty",
                "{",
                "    public static partial class LongTermFit",
                "    {",
                $"        public static readonly double[] SunLonCoefficients = new double[] {Arr(sunLon)};",
                $"        public static readonly double[] SunLatCoefficients = new double[] {Arr(sunLat)};",
                $"        public static readonly double[] MoonLonCoefficients = new double[] {Arr(moonLon)};",
                $"        public static readonly double[] MoonLatCoefficients = new double[] {Arr(moonLat)};",
                $"        public static readonly double[][] PlanetLonCoefficients = new double[][] {Jag(pl)};",
                $"        public static readonly double[][] PlanetLatCoefficients = new double[][] {Jag(pb)};",
                $"        public static readonly double[][] PlanetRadCoefficients = new double[][] {Jag(pr)};",
                "    }",
                "}",
                "",
            });
            File.WriteAllText(path, text);
            _out.WriteLine("wrote " + path);
        }
        finally { AE.RawEngineOnThisThread = false; }
    }

    private static string FindRepo()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !Directory.Exists(Path.Combine(d.FullName, ".git"))) d = d.Parent;
        return d?.FullName ?? throw new InvalidOperationException("repo root not found");
    }

    public static IEnumerable<object[]> Bodies() =>
        new[] { ("10", "Sun"), ("301", "Moon"), ("199", "Mercury"), ("299", "Venus"), ("4", "Mars"), ("5", "Jupiter"), ("6", "Saturn") }
            .Select(x => new object[] { x.Item1, x.Item2 });

    [Theory]
    [MemberData(nameof(Bodies))]
    public void Report(string file, string name)
    {
        if (string.IsNullOrEmpty(Dir) || !File.Exists(Path.Combine(Dir, file + ".txt"))) return;
        var body = Enum.Parse<Body>(name);
        var rot = AE.Rotation_EQJ_ECL();
        var samples = Load(file);
        foreach (bool raw in new[] { true, false })
        {
            AE.RawEngineOnThisThread = raw;
            try
            {
                var d = samples.Select(s => Diff(AE.GeoVector(body, AstroTime.FromTerrestrialTime(s.Tt), Aberration.None), s.V, rot)).ToList();
                double rl = Math.Sqrt(d.Average(x => x.DLon * x.DLon)), rb = Math.Sqrt(d.Average(x => x.DLat * x.DLat));
                double ml = d.Max(x => Math.Abs(x.DLon)), mb = d.Max(x => Math.Abs(x.DLat));
                _out.WriteLine($"{name,-8} {(raw ? "raw      " : "corrected")}: lon rms {rl,6:F2}' max {ml,6:F2}'   lat rms {rb,6:F2}' max {mb,6:F2}'");
            }
            finally { AE.RawEngineOnThisThread = false; }
        }
    }

    public static double[] LinFit(List<double[]> rows, double[] y)
    {
        int n = rows[0].Length;
        var a = new double[n, n + 1];
        for (int i = 0; i < rows.Count; i++)
            for (int r = 0; r < n; r++)
            {
                for (int c = 0; c < n; c++) a[r, c] += rows[i][r] * rows[i][c];
                a[r, n] += rows[i][r] * y[i];
            }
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
        for (int r = 0; r < n; r++) x[r] = a[r, n] / a[r, r];
        return x;
    }
}
