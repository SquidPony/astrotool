using System.Globalization;

namespace AstroTool.Core.Sky;

/// <summary>One name a culture gives a star or a small group of stars.</summary>
/// <param name="CultureId">Source id: a Stellarium sky culture id, "iau_wgsn", "mulapin" or "decans".</param>
/// <param name="Culture">Display name of the culture ("Māori", "Arabic (IAU name)").</param>
/// <param name="Name">The name in Latin letters (transliteration, or the name itself).</param>
/// <param name="Native">The name in its own script, or "" when it is written in Latin letters.</param>
/// <param name="Meaning">An English translation as the source gives it, or "".</param>
/// <param name="Hips">Hipparcos numbers of the stars the name refers to (one, or an asterism's stars).</param>
/// <param name="RefersTo">What the name refers to in words ("" = the star itself).</param>
/// <param name="Evidence">The source's class for the culture (traditional, ethnographic, historical, single…).</param>
/// <param name="Certainty">The source's own label ("firm", "probable", "uncertain"), or "as given by …".</param>
/// <param name="Source">Citation, with the per-name reference where the source has one.</param>
/// <param name="Licence">"CC BY 4.0", "CC BY", "CC BY-SA 4.0" or "CC BY-SA 3.0".</param>
public sealed record StarCultureName(string CultureId, string Culture, string Region, string Period, string Evidence,
    string Name, string Native, string Meaning, int[] Hips, string RefersTo, string Certainty, string Note,
    string Source, string Licence)
{
    /// <summary>The name refers to more than one star (an asterism or group).</summary>
    public bool IsGroup => Hips.Length > 1;

    /// <summary>A short certainty tag for lists: the source's own word, else "as given".</summary>
    public string CertaintyTag => Certainty is "firm" or "probable" or "uncertain" ? Certainty
        : CultureId == "norse_edda" ? "reconstruction" : "as given";

    public IEnumerable<CatalogStar> CatalogStars =>
        Hips.Select(h => SkyCatalog.Star("hip:" + h.ToString(CultureInfo.InvariantCulture))).OfType<CatalogStar>();
}

/// <summary>
/// "Names in other cultures": a small bundled table of star names by culture, each with its source, licence, the
/// source's class for the culture and a certainty label.
/// <para><b>Data.</b> <c>Data/StarNames/star-names-cc-by.csv</c> (CC BY 4.0 / CC BY) and
/// <c>Data/StarNames/star-names-cc-by-sa.csv</c> (CC BY-SA, kept apart with its own licence notice), written by
/// <c>scripts/skycultures/build_star_names.py</c> from pinned Stellarium sky cultures, the IAU WGSN's table and the
/// app's own MUL.APIN and decan identifications. The folder's README lists the sources, their SHA-256 and what was
/// left out (ND, NC and GPL sky cultures, withdrawn cultures) and why.</para>
/// <para>The list is partial: bright stars only, and some communities restrict their knowledge.</para>
/// </summary>
public static class StarNames
{
    public const string ByFile = "star-names-cc-by.csv", BySaFile = "star-names-cc-by-sa.csv";

    /// <summary>Licences a row may carry: the ones that allow adaptation in this app.</summary>
    public static readonly IReadOnlySet<string> AllowedLicences =
        new HashSet<string>(StringComparer.Ordinal) { "CC BY 4.0", "CC BY", "CC BY-SA 4.0", "CC BY-SA 3.0" };

    /// <summary>Shown wherever the names are listed.</summary>
    public const string PartialNote =
        "A partial list: names of bright stars from sources whose licence lets them be reused here. Many cultures are " +
        "missing, and some communities restrict parts of their sky knowledge; only what was published openly is shown.";

    private static readonly Lazy<IReadOnlyList<StarCultureName>> _all = new(Load);
    private static readonly Lazy<ILookup<int, StarCultureName>> _byHip =
        new(() => All.SelectMany(n => n.Hips.Distinct().Select(h => (h, n))).ToLookup(x => x.h, x => x.n));

    public static IReadOnlyList<StarCultureName> All => _all.Value;

    /// <summary>Names that refer to the star (alone or as one of a group), single-star names first.</summary>
    public static IReadOnlyList<StarCultureName> ForStar(int hip) =>
        _byHip.Value[hip].OrderBy(n => n.IsGroup).ThenBy(n => CultureOrder(n.CultureId)).ToList();

    /// <summary>Names for an app star id ("hip:32349"); empty for anything else.</summary>
    public static IReadOnlyList<StarCultureName> ForId(string? id) =>
        id != null && id.StartsWith("hip:", StringComparison.Ordinal) &&
        int.TryParse(id.AsSpan(4), NumberStyles.Integer, CultureInfo.InvariantCulture, out var hip)
            ? ForStar(hip) : Array.Empty<StarCultureName>();

    /// <summary>The cultures in the table: (id, display name, row count), in a fixed order.</summary>
    public static IReadOnlyList<(string Id, string Name, int Count)> Cultures =>
        All.GroupBy(n => n.CultureId).OrderBy(g => CultureOrder(g.Key))
            .Select(g => (g.Key, g.Key == "iau_wgsn" ? "IAU names (origin)" : g.First().Culture, g.Count())).ToList();

    /// <summary>Stars with at least one name, brightest first.</summary>
    public static IReadOnlyList<CatalogStar> Stars =>
        _byHip.Value.Select(g => SkyCatalog.Star("hip:" + g.Key.ToString(CultureInfo.InvariantCulture)))
            .OfType<CatalogStar>().OrderBy(s => s.VMag).ToList();

    // Ancient written sources first, then Asia, the Pacific, Australia, the Americas, Europe, the IAU last.
    private static readonly string[] Order =
    {
        "mulapin", "decans", "indian_nakshatras", "indian", "chinese_song_dynasty", "chinese", "mongolian", "russian_siberian",
        "hawaiian_starlines", "ruanui_sky_tahiti_and_society_islands", "maori", "samoan", "tongan", "anutan", "vanuatu_netwar",
        "boorong", "seri", "norse_edda", "iau_wgsn",
    };

    private static int CultureOrder(string id) { int i = Array.IndexOf(Order, id); return i < 0 ? Order.Length : i; }

    private static IReadOnlyList<StarCultureName> Load() =>
        Parse(ByFile).Concat(Parse(BySaFile)).ToList();

    /// <summary>Rows of one bundled file (for tests: <see cref="ByFile"/> or <see cref="BySaFile"/>).</summary>
    public static IEnumerable<StarCultureName> Parse(string file)
    {
        foreach (var c in SkyCatalog.ReadCsv("StarNames." + file))
        {
            if (c.Length != 14) throw new FormatException($"{file}: {c.Length} cells, expected 14: {string.Join(",", c)}");
            var hips = c[8].Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(h => int.Parse(h, NumberStyles.Integer, CultureInfo.InvariantCulture)).ToArray();
            yield return new StarCultureName(c[0], c[1], c[2], c[3], c[4], c[5], c[6], c[7], hips, c[9], c[10], c[11], c[12], c[13]);
        }
    }

    /// <summary>"Name (native) — meaning" for a compact line.</summary>
    public static string Label(StarCultureName n)
    {
        var s = n.Native.Length > 0 && n.Native != n.Name ? $"{n.Name} ({n.Native})" : n.Name;
        return n.Meaning.Length > 0 ? $"{s} · “{n.Meaning}”" : s;
    }
}
