using System.Globalization;
using System.Reflection;

namespace AstroTool.Core.Sky;

/// <summary>A Hipparcos star. RA/Dec are ICRS at epoch J2000 (degrees); proper motion mu_alpha* and mu_delta in mas/yr.</summary>
public sealed record CatalogStar(
    int Hip, double RaDeg, double DecDeg, double PmRaMas, double PmDecMas, double ParallaxMas,
    double VMag, double? BV, string SpectralType, int Hd,
    string ProperName, string Bayer, string Flamsteed, string ConstellationAbbr)
{
    public string Id => "hip:" + Hip.ToString(CultureInfo.InvariantCulture);

    /// <summary>"Sirius", else "α CMa" / "61 Cyg", else "HIP 12345".</summary>
    public string DisplayName =>
        ProperName.Length > 0 ? ProperName :
        Bayer.Length > 0 && ConstellationAbbr.Length > 0 ? $"{Bayer} {ConstellationAbbr}" :
        Flamsteed.Length > 0 && ConstellationAbbr.Length > 0 ? $"{Flamsteed} {ConstellationAbbr}" :
        $"HIP {Hip}";

    public string? Designation =>
        Bayer.Length > 0 && ConstellationAbbr.Length > 0 ? $"{Bayer} {ConstellationAbbr}" :
        Flamsteed.Length > 0 && ConstellationAbbr.Length > 0 ? $"{Flamsteed} {ConstellationAbbr}" : null;

    /// <summary>J2000-frame direction at an epoch (Julian years since J2000), by straight-line space motion.</summary>
    public (double RaDeg, double DecDeg) PositionAt(double yearsSinceJ2000) =>
        StarMotion.Propagate(RaDeg, DecDeg, PmRaMas, PmDecMas, ParallaxMas, 0, yearsSinceJ2000);
}

/// <summary>
/// Rigorous straight-line space motion of a star (the method of SOFA's starpm): position and velocity vectors from
/// parallax, proper motion and radial velocity, propagated in 3D, then turned back into a direction. Unlike adding
/// proper motion to RA/Dec linearly, this stays correct over millennia (arcminutes better for fast stars over 5,000 years).
/// </summary>
public static class StarMotion
{
    private const double MasToRad = Math.PI / 180.0 / 3_600_000.0;
    private const double KmsToPcPerYear = 1.0 / 977_792.2;

    public static (double RaDeg, double DecDeg) Propagate(double raDeg, double decDeg, double pmRaMas, double pmDecMas,
        double parallaxMas, double radialVelocityKms, double years)
    {
        if (years == 0) return (raDeg, decDeg);
        double ra = raDeg * Math.PI / 180, dec = decDeg * Math.PI / 180;
        double cr = Math.Cos(ra), sr = Math.Sin(ra), cd = Math.Cos(dec), sd = Math.Sin(dec);
        double dist = parallaxMas > 0 ? 1000.0 / parallaxMas : 1e6; // parsecs; unknown distance -> far away
        double vr = parallaxMas > 0 ? radialVelocityKms * KmsToPcPerYear : 0;
        double ma = pmRaMas * MasToRad * dist, md = pmDecMas * MasToRad * dist; // pc per year
        // Unit vectors: p (towards the star), east (increasing RA), north (increasing Dec).
        double px = cd * cr, py = cd * sr, pz = sd;
        double ex = -sr, ey = cr;
        double nx = -sd * cr, ny = -sd * sr, nz = cd;
        double x = dist * px + years * (ma * ex + md * nx + vr * px);
        double y = dist * py + years * (ma * ey + md * ny + vr * py);
        double z = dist * pz + years * (md * nz + vr * pz);
        double outRa = Math.Atan2(y, x) * 180 / Math.PI;
        if (outRa < 0) outRa += 360;
        return (outRa, Math.Atan2(z, Math.Sqrt(x * x + y * y)) * 180 / Math.PI);
    }
}

/// <summary>A deep-sky object (currently the Messier catalogue). J2000 coordinates in degrees.</summary>
public sealed record DeepSkyObject(string Id, string Ngc, string CommonName, string Type, double? Magnitude,
    string SizeArcmin, double RaDeg, double DecDeg)
{
    public string DisplayName => CommonName.Length > 0 ? $"{Id} {CommonName}" : Id;

    public string TypeName => Type switch
    {
        "gc" => "Globular cluster", "oc" => "Open cluster", "pn" => "Planetary nebula", "snr" => "Supernova remnant",
        "en" => "Emission nebula", "rn" => "Reflection nebula", "bn" => "Bright nebula", "sfr" => "Star-forming region",
        "s" or "sg" => "Spiral galaxy", "e" or "eg" => "Elliptical galaxy", "i" or "ig" => "Irregular galaxy",
        "s0" or "lg" => "Lenticular galaxy", "ds" => "Double star", "as" => "Asterism", "pos" => "Star cloud",
        "gx" or "g" => "Galaxy",
        _ => Type,
    };
}

/// <summary>Bundled star and deep-sky catalogues (embedded CSV resources built by scripts/data/build_sky_data.py).</summary>
public static class SkyCatalog
{
    private static readonly Lazy<IReadOnlyList<CatalogStar>> _stars = new(LoadStars);
    private static readonly Lazy<IReadOnlyList<DeepSkyObject>> _messier = new(LoadMessier);
    private static readonly Lazy<Dictionary<string, CatalogStar>> _starById = new(() => Stars.ToDictionary(s => s.Id));

    /// <summary>All stars to V 6.5, brightest first.</summary>
    public static IReadOnlyList<CatalogStar> Stars => _stars.Value;

    public static IReadOnlyList<DeepSkyObject> Messier => _messier.Value;

    public static CatalogStar? Star(string id) => _starById.Value.GetValueOrDefault(id);

    public static DeepSkyObject? DeepSky(string id) => Messier.FirstOrDefault(m => m.Id == id);

    private static IEnumerable<string[]> ReadCsv(string resource)
    {
        using var stream = typeof(SkyCatalog).Assembly.GetManifestResourceStream("AstroTool.Core.Data." + resource)
            ?? throw new InvalidOperationException("Missing embedded resource " + resource);
        using var reader = new StreamReader(stream);
        bool header = true;
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line[0] == '#') continue;
            if (header) { header = false; continue; }
            yield return SplitCsv(line);
        }
    }

    private static string[] SplitCsv(string line)
    {
        var cells = new List<string>();
        var sb = new System.Text.StringBuilder();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else sb.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { cells.Add(sb.ToString()); sb.Clear(); }
            else sb.Append(c);
        }
        cells.Add(sb.ToString());
        return cells.ToArray();
    }

    private static double D(string s) => double.Parse(s, CultureInfo.InvariantCulture);
    private static double? DN(string s) => s.Length == 0 ? null : D(s);

    private static IReadOnlyList<CatalogStar> LoadStars() => ReadCsv("stars.csv")
        .Select(c => new CatalogStar(int.Parse(c[0], CultureInfo.InvariantCulture), D(c[1]), D(c[2]), D(c[3]), D(c[4]), D(c[5]),
            D(c[6]), DN(c[7]), c[8], c[9].Length > 0 ? int.Parse(c[9], CultureInfo.InvariantCulture) : 0,
            c[10], c[11], c[12], c[13]))
        .ToList();

    private static IReadOnlyList<DeepSkyObject> LoadMessier() => ReadCsv("messier.csv")
        .Select(c => new DeepSkyObject(c[0], c[1], c[2], c[3], DN(c[4]), c[5], D(c[6]), D(c[7])))
        .ToList();
}
