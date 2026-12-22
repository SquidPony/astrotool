using System.Collections.Concurrent;
using System.Globalization;

namespace AstroTool.Core.Sky;

/// <summary>
/// A star of the faint list (Tycho-2, V about 6.6 to 10; the app's file wwwroot/data/tycho2.bin, built by
/// scripts/data/build_tycho.py). RA/Dec are ICRS at epoch J2000 (degrees); proper motion mu_alpha* and mu_delta in
/// mas/yr, as coarse as the file keeps them (about 5 %). V and B−V are Johnson values approximated from the Tycho
/// BT and VT magnitudes (V to 0.01, B−V to 0.02); <see cref="BV"/> is null when the catalogue has no BT.
/// </summary>
public sealed record FaintStar(int Tyc1, int Tyc2, int Tyc3, double RaDeg, double DecDeg, double VMag, double? BV,
    double PmRaMas, double PmDecMas)
{
    public string Id => FaintStars.IdOf(Tyc1, Tyc2, Tyc3);

    /// <summary>The recommended designation, with hyphens: "TYC 1-13-1".</summary>
    public string Name => string.Create(CultureInfo.InvariantCulture, $"TYC {Tyc1}-{Tyc2}-{Tyc3}");

    /// <summary>J2000-frame direction at an epoch (Julian years since J2000). No parallax or radial velocity is known.</summary>
    public (double RaDeg, double DecDeg) PositionAt(double yearsSinceJ2000) =>
        StarMotion.Propagate(RaDeg, DecDeg, PmRaMas, PmDecMas, 0, 0, yearsSinceJ2000);
}

/// <summary>
/// The faint stars this process has been told about. The 314,000 of them live in a file only the sky view reads
/// (it fetches the file when a view goes deeper than the Hipparcos list, and never at start-up); when one is tapped or
/// searched for, the view hands its record over (<c>AstroTool.sky.faintStar</c>) and it is kept here, so the details
/// sheet and the survey photo can describe it like any other object. Ids are "tyc:R-N-C" for the star TYC R-N-C.
/// </summary>
public static class FaintStars
{
    private static readonly ConcurrentDictionary<string, FaintStar> Known = new(StringComparer.Ordinal);

    /// <summary>Faintest V in the file (see <see cref="SkyQuality.CatalogueLimit"/>).</summary>
    public const double Limit = 10.0;

    public static string IdOf(int tyc1, int tyc2, int tyc3) =>
        string.Create(CultureInfo.InvariantCulture, $"tyc:{tyc1}-{tyc2}-{tyc3}");

    /// <summary>"tyc:1-13-1" (an id), or what a person types: "TYC 1-13-1", "tyc1-13-1", "TYC 1 13 1".</summary>
    public static bool TryParse(string? text, out int tyc1, out int tyc2, out int tyc3)
    {
        tyc1 = tyc2 = tyc3 = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var s = text.AsSpan().Trim();
        if (!s.StartsWith("tyc", StringComparison.OrdinalIgnoreCase)) return false;
        s = s[3..].TrimStart(": ");
        Span<int> parts = stackalloc int[3];
        int n = 0;
        while (n < 3)
        {
            int len = 0;
            while (len < s.Length && char.IsAsciiDigit(s[len])) len++;
            if (len == 0 || len > 5) return false;
            parts[n++] = int.Parse(s[..len], NumberStyles.None, CultureInfo.InvariantCulture);
            s = s[len..];
            if (n < 3)
            {
                if (s.Length == 0 || (s[0] != '-' && s[0] != ' ')) return false;
                s = s[1..].TrimStart();
            }
        }
        if (s.Trim().Length > 0) return false;
        // The catalogue's own ranges: region 1 to 9537, running number 1 to 12121, component 1 to 4.
        if (parts[0] is < 1 or > 9537 || parts[1] is < 1 or > 12121 || parts[2] is < 1 or > 4) return false;
        (tyc1, tyc2, tyc3) = (parts[0], parts[1], parts[2]);
        return true;
    }

    public static bool IsId(string? id) => id is not null && id.StartsWith("tyc:", StringComparison.Ordinal);

    public static FaintStar? Find(string? id) => id is not null && Known.TryGetValue(id, out var s) ? s : null;

    /// <summary>
    /// Keep the record the sky view gave for <paramref name="id"/>: [RA, Dec (degrees, J2000), V, B−V (99 = unknown),
    /// proper motion in RA·cos(Dec) and in Dec (mas/yr)]. Returns null (and keeps nothing) for anything malformed.
    /// </summary>
    public static FaintStar? Remember(string? id, double[]? record)
    {
        if (!IsId(id) || !TryParse(id, out int t1, out int t2, out int t3) || IdOf(t1, t2, t3) != id) return null;
        if (record is not { Length: >= 6 } || record.Take(6).Any(x => !double.IsFinite(x))) return null;
        if (record[0] is < 0 or >= 360.0001 || Math.Abs(record[1]) > 90) return null;
        var star = new FaintStar(t1, t2, t3, record[0] % 360, record[1], record[2], record[3] > 50 ? null : record[3],
            record[4], record[5]);
        Known[id!] = star;
        return star;
    }
}
