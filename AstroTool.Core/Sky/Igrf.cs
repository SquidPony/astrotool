using System.Globalization;

namespace AstroTool.Core.Sky;

/// <summary>The main geomagnetic field at a point, geodetic components in nanotesla (north, east, down).</summary>
public readonly record struct MagneticField(double NorthNt, double EastNt, double DownNt)
{
    /// <summary>Declination: the angle of magnetic north east of true north, degrees (east positive).</summary>
    public double DeclinationDeg => Math.Atan2(EastNt, NorthNt) * 180 / Math.PI;
    /// <summary>Inclination (dip), degrees, positive downwards.</summary>
    public double InclinationDeg => Math.Atan2(DownNt, HorizontalNt) * 180 / Math.PI;
    /// <summary>Horizontal intensity H, nT: what turns a compass needle.</summary>
    public double HorizontalNt => Math.Sqrt(NorthNt * NorthNt + EastNt * EastNt);
    /// <summary>Total intensity F, nT.</summary>
    public double TotalNt => Math.Sqrt(NorthNt * NorthNt + EastNt * EastNt + DownNt * DownNt);
}

/// <summary>
/// The International Geomagnetic Reference Field: Gauss coefficients for 5-year epochs (Schmidt semi-normalised,
/// nT) and a secular variation for the last five years, read from the coefficient file IAGA publishes
/// (<c>igrfNNcoeffs.txt</c>: "g/h n m" then one column per epoch and a final "SV" column in nT/yr). Between epochs
/// the coefficients are interpolated linearly, after the last one they are extrapolated with the secular variation
/// for at most five years: the rule of the IGRF itself (IAGA V-MOD; Alken et al., "International Geomagnetic Reference
/// Field: the thirteenth generation", Earth Planets Space 73, 49, 2021).
/// <para>
/// The field is synthesised as in the IGRF's own programs (BGS's igrf14.f and NOAA's Geomag): the geodetic position
/// (WGS84) is turned into geocentric radius and colatitude, the spherical-harmonic sum is taken with reference radius
/// 6371.2 km, and the geocentric north and down components are rotated back to the geodetic vertical.
/// </para>
/// <para>
/// The coefficient file is public domain (IAGA Working Group V-MOD; distributed by NOAA NCEI and BGS). It is not part of
/// this source tree until someone fetches it (<c>scripts/fetch-igrf14.ps1</c>): <see cref="Bundled"/> is null in a build
/// without it, and the app then says so rather than guessing a declination.
/// </para>
/// </summary>
public sealed class IgrfModel
{
    /// <summary>The IGRF's reference radius, km.</summary>
    public const double ReferenceRadiusKm = 6371.2;

    /// <summary>The resource name of the bundled coefficient file.</summary>
    public const string ResourceName = "AstroTool.Core.Data.igrf14coeffs.txt";

    private readonly double[] _epochs;
    private readonly double[][] _g, _h; // per epoch, indexed by Index(n, m)
    private readonly double[] _gSv, _hSv;

    /// <summary>"IGRF-14", or whatever name the file was read under.</summary>
    public string Name { get; }
    public int MaxDegree { get; }
    /// <summary>First epoch (1900.0 for IGRF-14).</summary>
    public double FirstYear => _epochs[0];
    /// <summary>End of the secular-variation interval (2030.0 for IGRF-14).</summary>
    public double LastYear => _epochs[^1] + 5;
    /// <summary>The last definitive (DGRF) epoch is not marked in the file; the IGRF's non-definitive early models run to
    /// 1940 (DGRFs start in 1945).</summary>
    public const double FirstDefinitiveYear = 1945;

    private IgrfModel(string name, int maxDegree, double[] epochs, double[][] g, double[][] h, double[] gSv, double[] hSv)
    {
        Name = name; MaxDegree = maxDegree; _epochs = epochs; _g = g; _h = h; _gSv = gSv; _hSv = hSv;
    }

    private static readonly Lazy<IgrfModel?> _bundled = new(() =>
    {
        using var s = typeof(IgrfModel).Assembly.GetManifestResourceStream(ResourceName);
        if (s == null) return null;
        using var r = new StreamReader(s);
        return Parse(r.ReadToEnd(), "IGRF-14");
    });

    /// <summary>IGRF-14 from the coefficient file built into the app, or null when this build does not carry it.</summary>
    public static IgrfModel? Bundled => _bundled.Value;

    public static int Index(int n, int m) => n * (n + 1) / 2 + m;

    /// <summary>Read an IAGA coefficient file. Throws <see cref="FormatException"/> when it is not one.</summary>
    public static IgrfModel Parse(string text, string name)
    {
        var inv = CultureInfo.InvariantCulture;
        double[]? epochs = null;
        var rows = new List<(char Gh, int N, int M, double[] V)>();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith("c/s", StringComparison.Ordinal)) continue;
            var f = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (f[0] == "g/h")
            {
                // "g/h n m 1900.0 1905.0 … 2025.0 2025-30": the last column is the secular variation.
                epochs = f.Skip(3).Take(f.Length - 4).Select(x => double.Parse(x, inv)).ToArray();
                continue;
            }
            if (epochs == null || (f[0] != "g" && f[0] != "h") || f.Length != epochs.Length + 4)
                throw new FormatException($"not an IGRF coefficient line: \"{line}\"");
            rows.Add((f[0][0], int.Parse(f[1], inv), int.Parse(f[2], inv), f.Skip(3).Select(x => double.Parse(x, inv)).ToArray()));
        }
        if (epochs == null || epochs.Length < 2 || rows.Count == 0) throw new FormatException("no IGRF coefficients found");
        for (int i = 1; i < epochs.Length; i++)
            if (Math.Abs(epochs[i] - epochs[i - 1] - 5) > 1e-9) throw new FormatException("IGRF epochs are not 5 years apart");
        int nmax = rows.Max(r => r.N);
        int size = Index(nmax, nmax) + 1;
        var g = epochs.Select(_ => new double[size]).ToArray();
        var h = epochs.Select(_ => new double[size]).ToArray();
        double[] gSv = new double[size], hSv = new double[size];
        foreach (var (gh, n, m, v) in rows)
        {
            if (n < 1 || m < 0 || m > n) throw new FormatException($"bad degree/order {n} {m}");
            int k = Index(n, m);
            for (int e = 0; e < epochs.Length; e++) (gh == 'g' ? g : h)[e][k] = v[e];
            (gh == 'g' ? gSv : hSv)[k] = v[^1];
        }
        return new IgrfModel(name, nmax, epochs, g, h, gSv, hSv);
    }

    /// <summary>True when the model covers this decimal year (IGRF-14: 1900.0 to 2030.0).</summary>
    public bool Covers(double year) => year >= FirstYear && year <= LastYear;

    /// <summary>The field at a place (geodetic WGS84 latitude and longitude, height above the ellipsoid) and decimal
    /// year, or null outside the model's years.</summary>
    public MagneticField? Field(double latDeg, double lonDeg, double heightM, double year)
    {
        if (!Covers(year) || !double.IsFinite(latDeg) || !double.IsFinite(lonDeg) || Math.Abs(latDeg) > 90) return null;
        var (g, h) = CoefficientsAt(year);
        // Geodetic to geocentric (as in igrf14.f): a, b of WGS84 in km.
        const double a = 6378.137, b = 6356.752314245;
        double a2 = a * a, b2 = b * b, alt = heightM / 1000;
        double ct = Math.Sin(latDeg * Math.PI / 180), st = Math.Cos(latDeg * Math.PI / 180); // cos, sin of colatitude
        double one = a2 * st * st, two = b2 * ct * ct, three = one + two, rho = Math.Sqrt(three);
        double r = Math.Sqrt(alt * (alt + 2 * rho) + (a2 * one + b2 * two) / three);
        double cd = (alt + rho) / r, sd = (a2 - b2) / rho * ct * st / r;
        double ctc = ct * cd - st * sd, stc = st * cd + ct * sd;
        var (x, y, z) = Synthesise(g, h, MaxDegree, r, Math.Atan2(stc, ctc), lonDeg * Math.PI / 180);
        return new MagneticField(x * cd + z * sd, y, z * cd - x * sd);
    }

    private (double[] G, double[] H) CoefficientsAt(double year)
    {
        int last = _epochs.Length - 1;
        if (year >= _epochs[last])
        {
            double dt = year - _epochs[last];
            return (_g[last].Select((v, k) => v + _gSv[k] * dt).ToArray(), _h[last].Select((v, k) => v + _hSv[k] * dt).ToArray());
        }
        int i = Math.Clamp((int)Math.Floor((year - _epochs[0]) / 5), 0, last - 1);
        double w = (year - _epochs[i]) / 5;
        return (_g[i].Select((v, k) => v + (_g[i + 1][k] - v) * w).ToArray(), _h[i].Select((v, k) => v + (_h[i + 1][k] - v) * w).ToArray());
    }

    /// <summary>
    /// The field of Gauss coefficients <paramref name="g"/>, <paramref name="h"/> (indexed by <see cref="Index"/>) at
    /// geocentric radius r (km), colatitude θ and east longitude φ (radians): geocentric north X = −B_θ, east Y = B_φ,
    /// down Z = −B_r, in nT. Schmidt semi-normalised associated Legendre functions by the usual recursions (e.g.
    /// Langel, "The main field", in Geomagnetism vol. 1, ed. Jacobs, 1987).
    /// </summary>
    public static (double X, double Y, double Z) Synthesise(double[] g, double[] h, int nmax, double r, double theta, double phi)
    {
        double c = Math.Cos(theta), s = Math.Sin(theta);
        int size = Index(nmax, nmax) + 1;
        var p = new double[size];
        var dp = new double[size];
        p[0] = 1; dp[0] = 0;
        for (int n = 1; n <= nmax; n++)
        {
            for (int m = 0; m <= n; m++)
            {
                int k = Index(n, m);
                if (m == n)
                {
                    int kk = Index(n - 1, n - 1);
                    if (n == 1) { p[k] = s; dp[k] = c; }
                    else
                    {
                        double f = Math.Sqrt((2.0 * n - 1) / (2.0 * n));
                        p[k] = f * s * p[kk];
                        dp[k] = f * (c * p[kk] + s * dp[kk]);
                    }
                }
                else
                {
                    int k1 = Index(n - 1, m);
                    double k2 = n >= 2 && m <= n - 2 ? 1 : 0;
                    double p2 = k2 > 0 ? p[Index(n - 2, m)] : 0, dp2 = k2 > 0 ? dp[Index(n - 2, m)] : 0;
                    double root = Math.Sqrt((double)n * n - (double)m * m), root2 = Math.Sqrt((double)(n - 1) * (n - 1) - (double)m * m);
                    p[k] = ((2.0 * n - 1) * c * p[k1] - root2 * p2) / root;
                    dp[k] = ((2.0 * n - 1) * (c * dp[k1] - s * p[k1]) - root2 * dp2) / root;
                }
            }
        }

        double ratio = ReferenceRadiusKm / r;
        double br = 0, bt = 0, bp = 0;
        double rn = ratio * ratio; // (a/r)^(n+2) starts at n = 1: (a/r)^3 after the first multiply
        for (int n = 1; n <= nmax; n++)
        {
            rn *= ratio;
            double sr = 0, st = 0, sp = 0;
            for (int m = 0; m <= n; m++)
            {
                int k = Index(n, m);
                double cm = Math.Cos(m * phi), sm = Math.Sin(m * phi);
                double gh = g[k] * cm + h[k] * sm;
                sr += gh * p[k];
                st += gh * dp[k];
                sp += m * (g[k] * sm - h[k] * cm) * p[k];
            }
            br += (n + 1) * rn * sr;
            bt -= rn * st;
            bp += rn * sp;
        }
        // B_φ = −(1/(r sin θ)) ∂V/∂φ; near the poles (sin θ → 0) the sum carries a factor sin θ for every m ≥ 1 term,
        // so dividing is safe except exactly at a pole, where the east component is taken as 0 (declination undefined).
        double bphi = Math.Abs(s) < 1e-12 ? 0 : bp / s;
        return (-bt, bphi, -br);
    }
}
