namespace AstroTool.Core.Sky;

/// <summary>How often a Normal Star is used (Jones 2004, as reported by Gray 2009, section 3.1).</summary>
public enum NormalStarClass
{
    /// <summary>One of the 28 used whenever the Moon or a planet passes.</summary>
    Core,
    /// <summary>Close to a core star and now and then used in its place (the other stars of Cancer, δ and π Scorpii).</summary>
    Alternate,
    /// <summary>Rare, a group of stars, or an identification that is not settled.</summary>
    Rare,
}

/// <summary>
/// One of the Babylonian "Normal Stars" (MÚL ŠID.MEŠ, <i>kakkabū minâti</i>, "counting stars": Epping's
/// "Normalsterne"): the reference stars near the ecliptic by which the Astronomical Diaries place the Moon and planets.
/// </summary>
/// <param name="Number">Running number in order of longitude (the list of the All Skies Encyclopaedia, 1–38).</param>
/// <param name="Written">The name as the Diaries write it, in sign-by-sign transliteration (logograms in capitals).</param>
/// <param name="Translation">English meaning of the name.</param>
/// <param name="Identification">Modern star, Bayer letter and constellation.</param>
/// <param name="Hip">Hipparcos number of the star used here (stars.csv); for a group, its brightest member.</param>
/// <param name="Class">Core, alternate or rare.</param>
/// <param name="InSachsHunger">In the list of 32 of Sachs &amp; Hunger, Astronomical Diaries vol. I (1988), pp. 17–19.</param>
/// <param name="Note">What to know about the identification, if anything.</param>
public sealed record NormalStar(int Number, string Written, string Translation, string Identification, int Hip,
    NormalStarClass Class, bool InSachsHunger, string? Note = null)
{
    public string Id => "hip:" + Hip.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The catalogue star (null only if stars.csv lost the row).</summary>
    public CatalogStar? Star => SkyCatalog.Star(Id);
}

/// <summary>
/// The Normal Stars with their identifications.
/// <para><b>Sources.</b> Names, translations and identifications: All Skies Encyclopaedia (IAU WGSN / S. M. Hoffmann,
/// ed.), entry "MUL2.ŠID.MEŠ" (ase.exopla.net, read 2026-12-10), which reproduces Kurtik's dictionary; its list "corresponds
/// to the list in Sachs–Hunger Diaries I, 17–19 and Hunger–Pingree 1999, 148–149 and differs from it only in nos. 28,
/// 31–32, 36–38" (those six are the additions of Roughton &amp; Canzoneri 1992 and Roughton, Steele &amp; Walker 2004).
/// Checked against J. Gray, <i>A Study of Babylonian Goal-Year Astronomy</i> (PhD thesis, Durham 2009, etheses.dur.ac.uk/101),
/// section 3.1: "the introduction to ADART Vol. I details 32 Normal Stars"; Jones (2004) counts 28 core stars; the Normal
/// Star Almanacs use 31 = the 28 plus η and γ Cancri (for δ Cancri) and δ Scorpii (for β Scorpii); the written names of
/// the four stars of Cancer and of β and δ Scorpii are given there and agree with the list here. L. Hollywood (MSc thesis,
/// Durham 2002, etheses.dur.ac.uk/3978) notes Sachs (1974) lists 31 and Hunger &amp; Pingree 32.</para>
/// <para>The names are written here with accents for sign indices (MÚL = MUL₂, šá = ša₂, ár = ar₂, ULÙ = ULU₃), the
/// convention of Sachs &amp; Hunger; the encyclopaedia writes the index numbers. Sachs &amp; Hunger read the sign of
/// Libra RÍN where the encyclopaedia has ERIN₂: the same sign.</para>
/// </summary>
public static class NormalStars
{
    private const NormalStarClass C = NormalStarClass.Core, A = NormalStarClass.Alternate, R = NormalStarClass.Rare;

    public static readonly IReadOnlyList<NormalStar> All = new NormalStar[]
    {
        new(1, "MÚL KUR šá DUR nu-nu", "The bright star of the Ribbon of the Fishes", "η Piscium", 7097, C, true),
        new(2, "MÚL IGI šá SAG ḪUN", "The front star of the head of the Hired Man", "β Arietis", 8903, C, true),
        new(3, "MÚL ár šá SAG ḪUN", "The rear star of the head of the Hired Man", "α Arietis", 9884, C, true),
        new(4, "MÚL.MÚL", "The Stars (the Bristle)", "η Tauri", 17702, C, true, "Alcyone, for the Pleiades."),
        new(5, "is le₁₀", "The Jaw of the Bull", "α Tauri", 21421, C, true),
        new(6, "ŠUR GIGIR šá SI", "The northern rein of the Chariot", "β Tauri", 25428, C, true),
        new(7, "ŠUR GIGIR šá ULÙ", "The southern rein of the Chariot", "ζ Tauri", 26451, C, true),
        new(8, "MÚL IGI šá še-pit MAŠ.MAŠ", "The front star of the Twins' feet", "η Geminorum", 29655, C, true),
        new(9, "MÚL ár šá še-pit MAŠ.MAŠ", "The rear star of the Twins' feet", "μ Geminorum", 30343, C, true),
        new(10, "MAŠ.MAŠ šá SIPA", "The Twins' star near the Shepherd", "γ Geminorum", 31681, C, true),
        new(11, "MAŠ.MAŠ IGI", "The front Twin star", "α Geminorum", 36850, C, true),
        new(12, "MAŠ.MAŠ ár", "The rear Twin star", "β Geminorum", 37826, C, true),
        new(13, "MÚL IGI šá ALLA šá SI", "The front star of the Crab to the north", "η Cancri", 41909, A, true,
            "V 5.3. Used now and then in place of δ Cancri."),
        new(14, "MÚL IGI šá ALLA šá ULÙ", "The front star of the Crab to the south", "θ Cancri", 41822, A, true,
            "V 5.3. Used now and then in place of δ Cancri."),
        new(15, "MÚL ár šá ALLA šá SI", "The rear star of the Crab to the north", "γ Cancri", 42806, A, true,
            "Used now and then in place of δ Cancri."),
        new(16, "MÚL ár šá ALLA šá ULÙ", "The rear star of the Crab to the south", "δ Cancri", 42911, C, true),
        new(17, "SAG A", "The head of the Lion", "ε Leonis", 47908, C, true),
        new(18, "LUGAL", "The King", "α Leonis", 49669, C, true),
        new(19, "MÚL TUR šá 4 KÙŠ ár LUGAL", "The small star 4 cubits behind the King", "ρ Leonis", 51624, C, true),
        new(20, "GIŠ.KUN A", "The rump of the Lion", "θ Leonis", 54879, C, true),
        new(21, "GÌR ár šá A", "The rear foot of the Lion", "β Virginis", 57757, C, true),
        new(22, "DELE šá IGI ABSIN", "The single star in front of the Furrow", "γ Virginis", 61941, C, true),
        new(23, "SA₄ šá ABSIN", "The bright star of the Furrow", "α Virginis", 65474, C, true),
        new(24, "RÍN šá ULÙ", "The southern part of the Scales", "α Librae", 72622, C, true, "α² Librae, the brighter of the pair."),
        new(25, "RÍN šá SI", "The northern part of the Scales", "β Librae", 74785, C, true),
        new(26, "MÚL MURUB₄ šá SAG GÍR.TAB", "The middle star of the head of the Scorpion", "δ Scorpii", 78401, A, true,
            "Used in place of β Scorpii when a planet passes well south."),
        new(27, "MÚL e šá SAG GÍR.TAB", "The upper star of the head of the Scorpion", "β Scorpii", 78820, C, true, "β¹ Scorpii."),
        new(28, "MÚL SIG šá SAG GÍR.TAB", "The lower star of the head of the Scorpion", "π Scorpii", 78265, A, false,
            "Not in Sachs & Hunger's 32. So far south that only the Moon comes near."),
        new(29, "SI₄", "Lisi", "α Scorpii", 80763, C, true),
        new(30, "MÚL KUR šá KIR₄ šil PA", "The bright star on the tip of Pabilsag's arrow", "θ Ophiuchi", 84970, C, true),
        new(31, "4-ÀM IGI.MEŠ šá PA", "The four front stars of Pabilsag", "μ, 14, 15, 16 Sagittarii", 89341, R, false,
            "A group (Roughton & Canzoneri 1992), used for stations and eclipses more than passages; μ Sagittarii stands for it here."),
        new(32, "4-ÀM ár.MEŠ šá PA", "The four rear stars of Pabilsag", "ν¹, ν², ξ¹, ξ² Sagittarii", 93085, R, false,
            "A group (Roughton & Canzoneri 1992); ξ² Sagittarii, the brightest, stands for it here."),
        new(33, "SI MÁŠ", "The horn of the Goat-Fish", "β Capricorni", 100345, C, true),
        new(34, "MÚL IGI šá SUḪUR.MÁŠ", "The front star of the Goat-Fish", "γ Capricorni", 106985, C, true),
        new(35, "MÚL ár šá SUḪUR.MÁŠ", "The rear star of the Goat-Fish", "δ Capricorni", 107556, C, true),
        new(36, "qup-pu IGI šá GU", "The front basket of the Great One", "ψ¹ Aquarii (probably ψ¹ + ψ² + ψ³)", 114855, R, false,
            "Identification probable, not certain (Roughton, Steele & Walker 2004)."),
        // No. 37, qup-pu ár šá GU "the rear basket of the Great One", has no accepted identification and is left out.
        new(38, "DUR SIM.MAḪ", "The Ribbon of the Swallow", "ε Piscium (probably, or a group with it)", 4906, R, false,
            "Identification probable, not certain (Roughton, Steele & Walker 2004)."),
    };

    /// <summary>The 32 of Sachs &amp; Hunger (1988): the usual working list.</summary>
    public static IReadOnlyList<NormalStar> SachsHunger { get; } = All.Where(s => s.InSachsHunger).ToArray();

    /// <summary>Jones's 28 core stars: Sachs &amp; Hunger's 32 less η, θ and γ Cancri and δ Scorpii.</summary>
    public static IReadOnlyList<NormalStar> Core { get; } = All.Where(s => s.Class == NormalStarClass.Core).ToArray();

    /// <summary>The Normal Star entry of a catalogue star, if it is one.</summary>
    public static NormalStar? ByHip(int hip) => All.FirstOrDefault(s => s.Hip == hip);
}

/// <summary>
/// The cubit (KÙŠ, <i>ammatu</i>) and finger (ŠU.SI, <i>ubānu</i>) as measures of arc in the Diaries.
/// <para><b>Sources</b> (read 2026-12-10; none is the primary publication, each reports it):
/// A. Sachs (1974), quoted in Hollywood (2002, p. 12): distances are "given in cubits of 2° and fingerbreadths of 5′".
/// F. Rochberg, <i>The Heavenly Writing</i> (2004), as quoted: "12 fingers = 1°"; the cubit is measured by some texts
/// "as 30 fingers, others as 24 fingers", so it "was reckoned variously as 2° or 2½°", while the Diaries' distances
/// suggest "something just a little more than 2°". Gray (2009, p. 20): "1 cubit = 24 fingers ... from the mathematical
/// texts a cubit was intended to be an arc of 2°; evidence from the astronomical texts is that it was in practice around
/// 2.3°" (citing Jones 2004). Bremner (2025, britastro.org) on Jones's 1049 planetary passages: mean 2.3° of latitude
/// per cubit, "between the two ancient norms of 2° and 2.5°", smallest recorded step 1 finger = 1/24 cubit.</para>
/// </summary>
/// <param name="Key">Short key for the selector.</param>
/// <param name="Name">What the selector shows.</param>
/// <param name="DegreesPerCubit">Arc of one cubit.</param>
/// <param name="FingersPerCubit">24 in the Diaries; 30 for the 2½° cubit of 5′ fingers.</param>
/// <param name="Source">One line on where the value comes from.</param>
public sealed record CubitMeasure(string Key, string Name, double DegreesPerCubit, int FingersPerCubit, string Source)
{
    public double DegreesPerFinger => DegreesPerCubit / FingersPerCubit;

    public static readonly CubitMeasure Empirical = new("2.3", "2.3° · 24 fingers", 2.3, 24,
        "What the Diaries' planetary passages give on average (Jones 2004, as reported by Gray 2009 and Bremner 2025); finger 5.75′.");
    public static readonly CubitMeasure Norm2 = new("2", "2° · 24 fingers", 2.0, 24,
        "The norm of the mathematical texts: 12 fingers to the degree, finger 5′ (Sachs 1974; Rochberg 2004).");
    public static readonly CubitMeasure Norm2Half = new("2.5", "2½° · 30 fingers", 2.5, 30,
        "The other ancient norm: a cubit of 30 fingers of 5′ (Rochberg 2004).");
    public static readonly CubitMeasure Norm2Half24 = new("2.5/24", "2½° · 24 fingers", 2.5, 24,
        "2½° divided into the Diaries' 24 fingers; finger 6.25′.");

    public static readonly CubitMeasure Fatoohi22 = new("2.2", "2.2° · 24 fingers", 2.2, 24,
        "Fatoohi & Stephenson (1998, Archiv für Orientforschung 44/45), as given by Fatoohi (1998) pp. 8 and 17; finger 0.092°.");

    public static readonly IReadOnlyList<CubitMeasure> Presets = new[] { Empirical, Fatoohi22, Norm2, Norm2Half, Norm2Half24 };

    /// <summary>A cubit of any size with 24 fingers.</summary>
    public static CubitMeasure Custom(double degreesPerCubit) =>
        new("custom", FormattableString.Invariant($"{degreesPerCubit:0.##}° · 24 fingers"), degreesPerCubit, 24, "Your own value.");

    /// <summary>
    /// "1 cubit 4 fingers", "2½ cubits", "6 fingers", "½ finger": the arc rounded to the nearest finger (half a finger
    /// under 3 fingers), written the way the Diaries' translations write it. The sign is ignored.
    /// </summary>
    public string Format(double degrees)
    {
        double fingers = Math.Abs(degrees) / DegreesPerFinger;
        if (double.IsNaN(fingers)) return "?";
        double rounded = fingers < 3 ? Math.Round(fingers * 2) / 2 : Math.Round(fingers);
        if (rounded == 0) return "less than ¼ finger";
        int whole = (int)Math.Floor(rounded / FingersPerCubit);
        double rest = rounded - whole * FingersPerCubit;
        string f = rest == 0 ? "" : rest == 0.5 ? "½ finger" : rest == 1 ? "1 finger"
            : (rest % 1 == 0 ? rest.ToString("0", Inv) : Math.Floor(rest).ToString("0", Inv) + "½") + " fingers";
        if (whole == 0) return f;
        if (rest * 2 == FingersPerCubit) return whole + "½ cubits";
        string c = whole == 1 ? "1 cubit" : whole + " cubits";
        return f.Length == 0 ? c : c + " " + f;
    }

    private static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;
}
