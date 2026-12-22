using System.Globalization;
using System.Reflection;

namespace AstroTool.Core.Sky;

/// <summary>
/// A star of the main list. RA/Dec are ICRS at epoch J2000 (degrees); proper motion mu_alpha* and mu_delta in mas/yr.
/// Nearly all are Hipparcos stars. A few bright stars that Hipparcos did not observe (γ¹ Vel, η Car ...) come from
/// Tycho-2: for those <see cref="Hip"/> is <see cref="TychoIdBase"/> plus the packed Tycho-2 name
/// (scripts/data/star_fallbacks.py), <see cref="HasHip"/> is false and no parallax is known.
/// <see cref="RadialVelocityKms"/> (km/s, positive = receding) is null where no catalogue gives one; with the parallax
/// it makes <see cref="PositionAt"/> a full three-dimensional space motion (scripts/data/add_radial_velocities.py).
/// α Centauri A and B carry the motion and parallax of the pair's centre of mass, not each star's orbital motion.
/// <see cref="Variability"/> is the GCVS entry of a variable star, empty for the rest (scripts/data/add_variable_stars.py:
/// "designation;type;max;min;band;period;hipparcos_v"); Mira variables have their GCVS maximum as <see cref="VMag"/>.
/// </summary>
public sealed record CatalogStar(
    int Hip, double RaDeg, double DecDeg, double PmRaMas, double PmDecMas, double ParallaxMas,
    double VMag, double? BV, string SpectralType, int Hd,
    string ProperName, string Bayer, string Flamsteed, string ConstellationAbbr, double? RadialVelocityKms = null,
    string Variability = "")
{
    /// <summary>The GCVS designation of a variable star ("R Leo", "ο Cet"), else null.</summary>
    public string? VariableName => Variability.Length > 0 ? Variability[..Variability.IndexOf(';')] : null;

    /// <summary>
    /// The variable-star line of the star's sheet, e.g. "ο Cet: Mira type (GCVS M), V 2.0 to 10.1, period 332 days",
    /// or null.
    /// </summary>
    public string? VariabilityText
    {
        get
        {
            if (Variability.Length == 0) return null;
            var f = Variability.Split(';');
            if (f.Length < 7) return null;
            string type = VariableTypeName(f[1]);
            string band = f[4].Length == 0 ? "" : f[4] == "p" ? "photographic " : f[4] + " ";
            string range = f[3].StartsWith('(')
                ? $"{band}{Fmt(f[2])}, amplitude {Fmt(f[3].Trim('(', ')'))}"
                : f[3].Length > 0 ? $"{band}{Fmt(f[2])} to {Fmt(f[3])}" : $"{band}{Fmt(f[2])} at brightest";
            string period = f[5].Length == 0 ? "" : double.TryParse(f[5], NumberStyles.Float, CultureInfo.InvariantCulture, out var p)
                ? (p >= 10 ? $", period {p:0} days" : p >= 1 ? $", period {p:0.###} days" : $", period {p * 24:0.##} hours") : "";
            return $"{f[0]}: {type}, {range}{period}";
        }
    }

    /// <summary>
    /// Hipparcos's (mean) V when <see cref="VMag"/> is the star's GCVS maximum instead (Mira variables), else null.
    /// </summary>
    public double? HipparcosVMag
    {
        get
        {
            if (Variability.Length == 0) return null;
            var last = Variability[(Variability.LastIndexOf(';') + 1)..];
            return last.Length > 0 && double.TryParse(last, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
        }
    }

    private static string Fmt(string mag) =>
        double.TryParse(mag, NumberStyles.Float, CultureInfo.InvariantCulture, out var m) ? m.ToString("0.0#", CultureInfo.InvariantCulture) : mag;

    private static string VariableTypeName(string code)
    {
        string c = code.TrimEnd(':');
        string name = c.Split('+', '/')[0] switch
        {
            "M" => "Mira type",
            "SR" or "SRA" or "SRB" or "SRC" or "SRD" or "SRS" => "Semiregular",
            "L" or "LB" or "LC" => "Slow irregular",
            "EA" => "Algol-type eclipsing binary",
            "EB" => "β Lyrae-type eclipsing binary",
            "EW" => "W UMa-type eclipsing binary",
            "E" => "Eclipsing binary",
            "ELL" => "Ellipsoidal",
            "DCEP" or "DCEPS" or "CEP" => "Cepheid",
            "CW" or "CWA" or "CWB" => "Type II Cepheid",
            "RRAB" or "RRC" or "RR" => "RR Lyrae type",
            "RV" or "RVA" or "RVB" => "RV Tauri type",
            "DSCT" or "DSCTC" => "δ Sct type",
            "BCEP" or "BCEPS" => "β Cep type",
            "GCAS" => "γ Cas type",
            "BE" => "Be star",
            "ACV" or "ACVO" => "α² CVn type",
            "ACYG" => "α Cyg type",
            "GDOR" => "γ Dor type",
            "LPB" => "Long-period β Cep type",
            "BY" => "BY Dra type",
            "RS" => "RS CVn type",
            "SDOR" => "Luminous blue variable",
            "RCB" => "R CrB type",
            "ZAND" => "Symbiotic",
            "NR" => "Recurrent nova",
            "N" or "NA" or "NB" or "NC" => "Nova",
            "UV" or "UVN" => "Flare star",
            "INS" or "INSA" or "INSB" or "IN" or "INA" or "INB" or "INT" => "Orion type",
            "PVTEL" => "PV Tel type",
            "SXARI" => "SX Ari type",
            _ => "Variable",
        };
        return code.EndsWith(':') ? $"{name}? (GCVS {code})" : $"{name} (GCVS {code})";
    }

    /// <summary><see cref="Hip"/> values from here up are not Hipparcos numbers but packed Tycho-2 names.</summary>
    public const int TychoIdBase = 1_000_000_000;

    /// <summary>The app's id: "hip:" and the first column of stars.csv, also for the stars with no Hipparcos number.</summary>
    public string Id => "hip:" + Hip.ToString(CultureInfo.InvariantCulture);

    public bool HasHip => Hip < TychoIdBase;

    /// <summary>"TYC 8140-6534-1" for a star that is listed under its Tycho-2 name, else null.</summary>
    public string? TychoName
    {
        get
        {
            if (HasHip) return null;
            int n = Hip - TychoIdBase;
            return string.Create(CultureInfo.InvariantCulture, $"TYC {n >> 16}-{(n >> 2) & 16383}-{(n & 3) + 1}");
        }
    }

    /// <summary>The <see cref="Hip"/> value that stands for a Tycho-2 name, as stars.csv holds it.</summary>
    public static int PackTycho(int tyc1, int tyc2, int tyc3) => TychoIdBase + ((((tyc1 << 14) | tyc2) << 2) | (tyc3 - 1));

    /// <summary>"HIP 12345 · HD 6789"; for a star that is not in Hipparcos "TYC 1-2-3 · HD 6789".</summary>
    public string CatalogueIds => (TychoName ?? $"HIP {Hip}") + (Hd > 0 ? $" · HD {Hd}" : "");

    /// <summary>"Sirius", else "α CMa" / "61 Cyg", else a variable star's "R Leo", else "HIP 12345" (not in Hipparcos:
    /// "HD 68243", else the Tycho-2 name).</summary>
    public string DisplayName =>
        ProperName.Length > 0 ? ProperName :
        Bayer.Length > 0 && ConstellationAbbr.Length > 0 ? $"{Bayer} {ConstellationAbbr}" :
        Flamsteed.Length > 0 && ConstellationAbbr.Length > 0 ? $"{Flamsteed} {ConstellationAbbr}" :
        VariableName is { } variable ? variable :
        HasHip ? $"HIP {Hip}" :
        Hd > 0 ? $"HD {Hd}" : TychoName!;

    public string? Designation =>
        Bayer.Length > 0 && ConstellationAbbr.Length > 0 ? $"{Bayer} {ConstellationAbbr}" :
        Flamsteed.Length > 0 && ConstellationAbbr.Length > 0 ? $"{Flamsteed} {ConstellationAbbr}" : null;

    /// <summary>
    /// J2000-frame direction at an epoch (Julian years since J2000), by straight-line space motion: proper motion,
    /// parallax and radial velocity together (<see cref="StarMotion.Propagate"/>). Every place the app puts a star
    /// at another date goes through here or through <see cref="SkyEngine.StarProjector"/>, which does the same.
    /// </summary>
    public (double RaDeg, double DecDeg) PositionAt(double yearsSinceJ2000) =>
        StarMotion.Propagate(RaDeg, DecDeg, PmRaMas, PmDecMas, ParallaxMas, RadialVelocityKms ?? 0, yearsSinceJ2000);
}

/// <summary>
/// Rigorous straight-line space motion of a star: position and velocity vectors from parallax, proper motion and
/// radial velocity, propagated in 3D, then turned back into a direction. This is the standard model of stellar motion
/// (ESA 1997, The Hipparcos and Tycho Catalogues, vol. 1, section 1.5.5; the geometry of SOFA's iauStarpm), so the
/// proper motion grows as a star nears and its path curves on the sky (perspective acceleration). Unlike adding
/// proper motion to RA/Dec linearly, it stays correct over millennia.
/// <para>Left out, as in the Hipparcos model: light-time and relativity (SOFA's iauStarpm applies them; the difference
/// is measured in DECISIONS.md, 2026-12-10) and any acceleration (orbits of double stars, the Galaxy's pull).</para>
/// <para>A parallax of zero or below means "distance unknown": the star is put a million parsecs away and the
/// radial velocity is ignored, which is motion along a great circle at the catalogue rate. A small positive
/// parallax needs no cap: the radial term goes as v_r × t × parallax, so it fades as the parallax does, and nothing
/// is divided by a small number.</para>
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

/// <summary>
/// A deep-sky object (OpenNGC, CC BY-SA 4.0, plus Messier objects missing from it). <see cref="Id"/> is the Messier
/// number when there is one ("M31"), else the NGC/IC designation ("NGC 7000"). J2000 coordinates in degrees; size in
/// arcminutes (major × minor) with position angle in degrees from north through east.
/// </summary>
public sealed record DeepSkyObject(string Id, string Ngc, string CommonName, string Type, double? Magnitude,
    string SizeArcmin, double RaDeg, double DecDeg, double MajorArcmin = 0, double MinorArcmin = 0, double? PositionAngle = null)
{
    public string DisplayName => CommonName.Length > 0 ? $"{Id} {CommonName}" : Id;

    public bool IsMessier => Id.Length > 1 && Id[0] == 'M' && Id.Skip(1).All(char.IsDigit);

    public string TypeName => Type switch
    {
        "gc" => "Globular cluster", "oc" => "Open cluster", "pn" => "Planetary nebula", "snr" => "Supernova remnant",
        "en" => "Emission nebula", "rn" => "Reflection nebula", "bn" => "Bright nebula", "sfr" => "Star-forming region",
        "s" or "sg" => "Spiral galaxy", "e" or "eg" => "Elliptical galaxy", "i" or "ig" => "Irregular galaxy",
        "s0" or "lg" => "Lenticular galaxy", "ds" => "Double star", "as" => "Stellar association", "pos" => "Star cloud",
        "nova" => "Nova remnant", "cln" => "Nebula with star cluster",
        "gx" or "g" => "Galaxy",
        _ => Type,
    };
}

/// <summary>Bundled star and deep-sky catalogues (embedded CSV resources built by scripts/data/build_sky_data.py).</summary>
public static class SkyCatalog
{
    // Start-up needs only the naked-eye stars before the first frame, so the file (brightest first) is read in two
    // steps: the rows below BrightLimit, then the rest, which reuses the first step's records.
    private static readonly Lazy<IReadOnlyList<CatalogStar>> _bright = new(() => LoadStars(null));
    private static readonly Lazy<IReadOnlyList<CatalogStar>> _stars = new(() => LoadStars(_bright.Value));
    private static readonly Lazy<IReadOnlyList<DeepSkyObject>> _deep = new(LoadDeepSky);
    private static readonly Lazy<Dictionary<string, DeepSkyObject>> _deepById = new(() =>
    {
        var d = new Dictionary<string, DeepSkyObject>(StringComparer.OrdinalIgnoreCase);
        foreach (var o in DeepSkyObjects) { d.TryAdd(o.Id, o); if (o.Ngc.Length > 0) d.TryAdd(o.Ngc, o); }
        return d;
    });
    private static readonly Lazy<Dictionary<string, CatalogStar>> _starById = new(() => Stars.ToDictionary(s => s.Id));

    /// <summary>Stars brighter than this are the first rows of the file and load on their own (<see cref="BrightStars"/>).</summary>
    public const double BrightLimit = 6.6;

    /// <summary>All stars (V &lt; 8.0), brightest first.</summary>
    public static IReadOnlyList<CatalogStar> Stars => _stars.Value;

    /// <summary>
    /// The stars with V &lt; <see cref="BrightLimit"/>, brightest first: exactly the first rows of <see cref="Stars"/>, but
    /// without reading the fainter three quarters of the file. For start-up; everything else uses <see cref="Stars"/>.
    /// </summary>
    public static IReadOnlyList<CatalogStar> BrightStars => _bright.Value;

    /// <summary>Deep-sky objects, Messier objects first.</summary>
    public static IReadOnlyList<DeepSkyObject> DeepSkyObjects => _deep.Value;

    public static IEnumerable<DeepSkyObject> Messier => DeepSkyObjects.Where(o => o.IsMessier);

    public static CatalogStar? Star(string id) => _starById.Value.GetValueOrDefault(id);

    /// <summary>By id: "M31", "NGC 224", "IC 434".</summary>
    public static DeepSkyObject? DeepSky(string id) => _deepById.Value.GetValueOrDefault(id);

    internal static IEnumerable<string[]> ReadCsv(string resource)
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

    /// <summary>
    /// One row of stars.csv as <see cref="Stars"/> reads it: cell by cell, or through the general splitter when the row
    /// has a quoted cell. For tests and data checks; the catalogue itself does not call it.
    /// </summary>
    public static CatalogStar ParseStarRow(string line) =>
        ParseStar(line, new Dictionary<string, string>(StringComparer.Ordinal).GetAlternateLookup<ReadOnlySpan<char>>());

    private static double D(string s) => double.Parse(s, CultureInfo.InvariantCulture);
    private static double? DN(string s) => s.Length == 0 ? null : D(s);

    /// <summary>
    /// With <paramref name="head"/> null: the leading rows with V &lt; <see cref="BrightLimit"/>. With the list that call
    /// returned: every row, the leading ones taken from <paramref name="head"/> rather than parsed again.
    /// </summary>
    private static IReadOnlyList<CatalogStar> LoadStars(IReadOnlyList<CatalogStar>? head)
    {
        using var stream = typeof(SkyCatalog).Assembly.GetManifestResourceStream("AstroTool.Core.Data.stars.csv")
            ?? throw new InvalidOperationException("Missing embedded resource stars.csv");
        using var reader = new StreamReader(stream, System.Text.Encoding.UTF8, false, 1 << 16);
        var list = new List<CatalogStar>(head is null ? 10_000 : 42_000);
        if (head is not null) list.AddRange(head);
        int skip = list.Count;
        // The same few constellation and Bayer strings repeat on thousands of rows: share one instance of each.
        var shared = new Dictionary<string, string>(StringComparer.Ordinal);
        var lookup = shared.GetAlternateLookup<ReadOnlySpan<char>>();
        bool header = true;
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line[0] == '#') continue;
            if (header) { header = false; continue; }
            if (skip > 0) { skip--; continue; }
            var star = ParseStar(line, lookup);
            if (head is null && star.VMag >= BrightLimit) break;
            list.Add(star);
        }
        return list;
    }

    // hip,ra_deg,dec_deg,pmra_mas,pmdec_mas,plx_mas,vmag,bv,sptype,hd,name,bayer,flamsteed,con,rv_kms,var
    // (rv_kms and var may be empty, or missing altogether as in older files: no radial velocity, not a variable).
    // Read cell by cell from the line itself (no cell array, no strings for the numbers): this runs for every row on
    // the way to the first frame. A row with a quoted cell takes the general splitter instead.
    private static CatalogStar ParseStar(string line, Dictionary<string, string>.AlternateLookup<ReadOnlySpan<char>> shared)
    {
        if (line.Contains('"'))
        {
            var c = SplitCsv(line);
            return new CatalogStar(int.Parse(c[0], CultureInfo.InvariantCulture), D(c[1]), D(c[2]), D(c[3]), D(c[4]), D(c[5]),
                D(c[6]), DN(c[7]), c[8], c[9].Length > 0 ? int.Parse(c[9], CultureInfo.InvariantCulture) : 0,
                c[10], c[11], c[12], c[13], c.Length > 14 && c[14].Length > 0 ? D(c[14]) : null, c.Length > 15 ? c[15] : "");
        }
        var rest = line.AsSpan();
        int hip = int.Parse(Cell(ref rest), NumberStyles.Integer, CultureInfo.InvariantCulture);
        double ra = Num(Cell(ref rest)), dec = Num(Cell(ref rest)), pmRa = Num(Cell(ref rest)), pmDec = Num(Cell(ref rest));
        double plx = Num(Cell(ref rest)), vmag = Num(Cell(ref rest));
        var bvCell = Cell(ref rest);
        double? bv = bvCell.Length == 0 ? null : Num(bvCell);
        string sptype = Cell(ref rest).ToString();
        var hdCell = Cell(ref rest);
        int hd = hdCell.Length > 0 ? int.Parse(hdCell, NumberStyles.Integer, CultureInfo.InvariantCulture) : 0;
        string name = Cell(ref rest).ToString();
        string bayer = Shared(Cell(ref rest), shared), flamsteed = Cell(ref rest).ToString(), con = Shared(Cell(ref rest), shared);
        var rvCell = Cell(ref rest); // an empty span when the row ends at the constellation
        double? rv = rvCell.Length == 0 ? null : Num(rvCell);
        var varCell = Cell(ref rest); // empty for all but the variable stars (and in files from before 2026-12-10)
        string variability = varCell.Length == 0 ? "" : varCell.ToString();
        return new CatalogStar(hip, ra, dec, pmRa, pmDec, plx, vmag, bv, sptype, hd, name, bayer, flamsteed, con, rv, variability);
    }

    /// <summary>The next comma-separated cell of <paramref name="rest"/>, which moves past it. Unquoted rows only.</summary>
    private static ReadOnlySpan<char> Cell(ref ReadOnlySpan<char> rest)
    {
        int i = rest.IndexOf(',');
        var cell = i < 0 ? rest : rest[..i];
        rest = i < 0 ? default : rest[(i + 1)..];
        return cell;
    }

    private static double Num(ReadOnlySpan<char> s) => double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);

    private static string Shared(ReadOnlySpan<char> s, Dictionary<string, string>.AlternateLookup<ReadOnlySpan<char>> shared)
    {
        if (s.Length == 0) return "";
        if (shared.TryGetValue(s, out var have)) return have;
        var made = s.ToString();
        shared[s] = made;
        return made;
    }

    private static IReadOnlyList<DeepSkyObject> LoadDeepSky()
    {
        var list = new List<DeepSkyObject>();
        foreach (var c in ReadCsv("deepsky.csv"))
        {
            // id,messier,common,type,mag,maj_arcmin,min_arcmin,pa_deg,ra_deg,dec_deg
            double maj = DN(c[5]) ?? 0, min = DN(c[6]) ?? maj;
            string size = maj > 0 ? (min > 0 && Math.Abs(min - maj) > 0.05 ? $"{maj:0.#}x{min:0.#}" : $"{maj:0.#}") : "";
            string id = c[1].Length > 0 ? c[1] : c[0];
            list.Add(new DeepSkyObject(id, c[1].Length > 0 ? c[0] : "", c[2], c[3], DN(c[4]), size, D(c[8]), D(c[9]), maj, min, DN(c[7])));
        }
        // Messier objects OpenNGC does not list as NGC/IC (e.g. M40, M45): take them from the Messier table.
        var have = new HashSet<string>(list.Select(o => o.Id));
        foreach (var c in ReadCsv("messier.csv"))
        {
            if (have.Contains(c[0])) continue;
            double maj = double.TryParse(c[5].Split('x', 'X')[0], System.Globalization.NumberStyles.Float, CultureInfo.InvariantCulture, out var m) ? m : 0;
            list.Add(new DeepSkyObject(c[0], c[1], c[2], c[3], DN(c[4]), c[5], D(c[6]), D(c[7]), maj, maj));
        }
        return list.OrderBy(o => o.IsMessier ? 0 : 1).ThenBy(o => o.Magnitude ?? 99).ToList();
    }
}
