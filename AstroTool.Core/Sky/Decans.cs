using System.Globalization;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>One decan of the T or K family of lists (names and numbers: Ancient Egyptian Astronomy database).</summary>
/// <param name="N">Position in the database's order.</param>
/// <param name="T">Number in the T list (diagonal star tables), with its letter ("1a", "12a"), or null.</param>
/// <param name="K">Number in the K list, or null.</param>
/// <param name="Group">Id of the identified group (<see cref="Decans.Groups"/>), or null if none was read.</param>
/// <param name="BookOfNut">The Book of Nut's civil date of its "birth" (Lull 2018, Table 3), or null.</param>
public sealed record Decan(int N, string Name, string? T, string? K, string Gloss, string GlossSource, string? Group,
    string? BookOfNut)
{
    /// <summary>Whole number of <see cref="T"/> (the letter dropped), or null.</summary>
    public int? TNumber => Decans.LeadingInt(T);
    public int? KNumber => Decans.LeadingInt(K);
}

/// <summary>An author's identification of a decan group.</summary>
public sealed record DecanView(string Who, string Ident, string Source, int[] Hips)
{
    public IEnumerable<CatalogStar> CatalogStars => Decans.StarsOf(Hips);
}

/// <summary>An identified group of stars and the decans it stands for.</summary>
/// <param name="Hips">The default identification's stars (empty when it is only a region, or not drawn).</param>
/// <param name="Cert">"firm", "probable" or "uncertain" (definitions: <see cref="Decans"/>).</param>
public sealed record DecanGroup(string Id, string[] DecanNames, string Ident, string Cert, string Who, string Source,
    int[] Hips, DecanView[] Others, bool Region)
{
    public IEnumerable<CatalogStar> CatalogStars => Decans.StarsOf(Hips);
    public bool Uncertain => Cert == "uncertain";
}

/// <summary>One decan's computed heliacal rising against Sirius and the schemes.</summary>
/// <param name="RisingDay">Days after the true vernal equinox of the first morning rising of the group's first star;
/// null if no star of the group rises and sets there (or the group is not identified with stars).</param>
/// <param name="AfterSirius">Days after Sirius's computed heliacal rising, 0 to one year.</param>
/// <param name="TransitAfterSirius">Days after Sirius at which the star culminates at the same hour of the night:
/// its right ascension east of Sirius as a fraction of the year (0 to one year).</param>
/// <param name="IdealT">10 days a step in the T list from spdt (T29), modulo 360; null without a T number.</param>
/// <param name="IdealK">The same in the K list from spdt (K36).</param>
/// <param name="BookOfNut">The Book of Nut's civil-calendar days after Sirius's "birth" (IV prt 16), the five
/// epagomenal days counted; null if it gives no date.</param>
public sealed record DecanResult(Decan Decan, DecanGroup? Group, double? RisingDay, double? AfterSirius, CatalogStar? Star,
    double ArcusVisionisDeg, double? TransitAfterSirius, int? IdealT, int? IdealK, int? BookOfNut, CalendarDate? Date);

/// <summary>
/// The Egyptian decans with the identifications published for them, and their heliacal risings at an epoch and latitude
/// against the 10-day spacing of the diagonal star tables and the Book of Nut's dates.
/// <para><b>Data.</b> <c>Decans.Data.cs</c> and the sky layer's <c>wwwroot/data/decans.json</c> are written by
/// <c>scripts/skycultures/build_decans.py</c>, which lists the sources (Lull 2018; Leitz 1995 and Belmonte &amp; Lull
/// 2023 as cited by Lull or the IAU All Skies Encyclopaedia; the Stellarium "egyptian" figures after Belmonte; names,
/// order and T/K numbers from the Ancient Egyptian Astronomy database). Certainty: <b>firm</b> agreed across the
/// sources read; <b>probable</b> stated without a query by its author but disputed by another; <b>uncertain</b>
/// hedged by its author, known only from a figure without wording, or only a region.</para>
/// <para><b>Model.</b> The heliacal rising is MUL.APIN's fast form of <see cref="Heliacal.Find"/> (classical arcus
/// visionis, star at true altitude 0°, AV by magnitude plus an offset; within a day of <see cref="Heliacal.Find"/>,
/// DECISIONS.md): <see cref="MulApin.RisingDay"/>. A group rises with the first of its stars (all the stars of the
/// default identification). Which event the decans' "birth" and the tables' 10-day steps meant (rising, or culmination
/// as Symons 2007 argues for the diagonal tables) is open: both spacings are given.</para>
/// </summary>
public static partial class Decans
{
    public const string SiriusGroup = "spdt";
    private const int SiriusT = 29, SiriusK = 36;

    internal static int? LeadingInt(string? s)
    {
        if (string.IsNullOrEmpty(s)) return null;
        int i = 0;
        while (i < s.Length && char.IsDigit(s[i])) i++;
        return i == 0 ? null : int.Parse(s[..i], CultureInfo.InvariantCulture);
    }

    internal static IEnumerable<CatalogStar> StarsOf(int[] hips) =>
        hips.Select(h => SkyCatalog.Star("hip:" + h.ToString(CultureInfo.InvariantCulture))).OfType<CatalogStar>();

    public static DecanGroup? GroupOf(Decan d) => d.Group == null ? null : Groups.FirstOrDefault(g => g.Id == d.Group);

    private static readonly string[] Seasons = { "ꜣḫt", "prt", "šmw" };
    private static readonly string[] Romans = { "I", "II", "III", "IV" };

    /// <summary>Day of the civil year (0 = I ꜣḫt 1; 360–364 the epagomenal days) of a date written "IV šmw 26".</summary>
    public static int CivilDay(string date)
    {
        var p = date.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (p.Length != 3) throw new FormatException(date);
        int m = Array.IndexOf(Romans, p[0]), s = Array.IndexOf(Seasons, p[1]);
        int day = int.Parse(p[2], CultureInfo.InvariantCulture);
        if (m < 0 || s < 0 || day < 1 || day > 30) throw new FormatException(date);
        return (s * 4 + m) * 30 + day - 1;
    }

    /// <summary>Civil-calendar days from <paramref name="from"/> forward to <paramref name="to"/> (365-day year).</summary>
    public static int CivilDaysBetween(string from, string to) => ((CivilDay(to) - CivilDay(from)) % 365 + 365) % 365;

    public static int? IdealFromSirius(int? number, int sirius) => number is { } n ? 10 * (((n - sirius) % 36 + 36) % 36) : null;

    private static double Mod(double v, double y) => ((v % y) + y) % y;

    /// <summary>First morning rising of the group's first star (days after the vernal equinox) and that star.</summary>
    public static (double? Day, CatalogStar? Star, double Av) FirstRising(IEnumerable<CatalogStar> stars, MulApin.SunYear sun,
        double year, double latDeg, double avOffset)
    {
        var all = new List<(double d, CatalogStar s, double av)>();
        foreach (var s in stars)
        {
            var (ra, dec) = MulApin.PlaceOfDate(s, year);
            double av = Heliacal.DefaultArcusVisionis(s.VMag) + avOffset;
            if (MulApin.RisingDay(sun, ra, dec, latDeg, av) is { } d) all.Add((d, s, av));
        }
        if (all.Count == 0) return (null, null, 0);
        // "First" against the circular mean of the group's dates, so the year's wrap does not decide.
        double y = MulApin.TropicalYear;
        double cx = all.Sum(a => Math.Cos(2 * Math.PI * a.d / y)), cy = all.Sum(a => Math.Sin(2 * Math.PI * a.d / y));
        double mean = Math.Atan2(cy, cx) / (2 * Math.PI) * y;
        var first = all.MinBy(a => MulApin.Wrap(a.d - mean));
        return (Mod(first.d, y), first.s, first.av);
    }

    /// <summary>All decans at an epoch (astronomical year) and latitude; unidentified ones have null results.</summary>
    public static IReadOnlyList<DecanResult> ComputeAll(int year, double latDeg, double avOffset)
    {
        var sun = new MulApin.SunYear(year);
        double y = MulApin.TropicalYear;
        var sirius = Groups.First(g => g.Id == SiriusGroup);
        var (sDay, sStar, _) = FirstRising(sirius.CatalogStars, sun, year, latDeg, avOffset);
        double sRa = sStar != null ? MulApin.PlaceOfDate(sStar, year).Ra : double.NaN;
        double? equinoxUt = EquinoxUt(year);
        string siriusNut = All.First(d => d.Group == SiriusGroup).BookOfNut!;
        var cache = new Dictionary<string, (double? Day, CatalogStar? Star, double Av)>();
        var list = new List<DecanResult>();
        foreach (var d in All)
        {
            var g = GroupOf(d);
            (double? Day, CatalogStar? Star, double Av) r = (null, null, 0);
            if (g != null && g.Hips.Length > 0 && !cache.TryGetValue(g.Id, out r))
                cache[g.Id] = r = FirstRising(g.CatalogStars, sun, year, latDeg, avOffset);
            double? after = r.Day is { } rd && sDay is { } sd ? Mod(rd - sd, y) : null;
            double? transit = r.Star != null && !double.IsNaN(sRa) ? Mod(MulApin.PlaceOfDate(r.Star, year).Ra - sRa, 360) / 360 * y : null;
            int? nut = d.BookOfNut != null ? CivilDaysBetween(siriusNut, d.BookOfNut) : null;
            CalendarDate? date = r.Day is { } day && equinoxUt is { } eq ? AstroCalendar.FromUtDays(eq + day) : null;
            list.Add(new DecanResult(d, g, r.Day, after, r.Star, r.Av, transit,
                IdealFromSirius(d.TNumber, SiriusT), IdealFromSirius(d.KNumber, SiriusK), nut, date));
        }
        return list;
    }

    /// <summary>UT days of the true March equinox of the year, or null if the search fails.</summary>
    public static double? EquinoxUt(int year)
    {
        try { return AE.Seasons(year).mar_equinox.ut; }
        catch (Exception) { return null; }
    }

    /// <summary>Differences (days) between consecutive identified decans along a list (T or K), against 10 days a step.</summary>
    public static IReadOnlyList<(DecanResult From, DecanResult To, int Steps, double Computed)> Spacing(
        IReadOnlyList<DecanResult> results, bool kList)
    {
        var seq = results
            .Where(r => r.AfterSirius != null && (kList ? r.Decan.KNumber : r.Decan.TNumber) != null)
            .GroupBy(r => r.Group!.Id).Select(g => g.First())   // one row per group (wšꜣty bkꜣty, ḫnwy share stars)
            .OrderBy(r => kList ? r.IdealK : r.IdealT).ToList();
        var outl = new List<(DecanResult, DecanResult, int, double)>();
        for (int i = 1; i < seq.Count; i++)
        {
            int a = (kList ? seq[i - 1].IdealK : seq[i - 1].IdealT)!.Value, b = (kList ? seq[i].IdealK : seq[i].IdealT)!.Value;
            if (b == a) continue;
            outl.Add((seq[i - 1], seq[i], (b - a) / 10, MulApin.Wrap(seq[i].AfterSirius!.Value - seq[i - 1].AfterSirius!.Value)));
        }
        return outl;
    }

    /// <summary>Which scheme to compare the computed days after Sirius with.</summary>
    public enum Scheme { TList, KList, BookOfNut }

    /// <summary>Computed − scheme (days after Sirius, wrapped), for the rising and for the same-hour culmination.</summary>
    public sealed record Comparison(int N, double MeanRise, double RmsRise, double MeanTransit, double RmsTransit);

    /// <summary>
    /// Mean and RMS of computed − scheme over the identified decans other than Sirius. For the lists one row per group
    /// (decans that share stars count once); the Book of Nut names each of its decans once.
    /// </summary>
    public static Comparison? Compare(IReadOnlyList<DecanResult> results, Scheme scheme)
    {
        int? Of(DecanResult r) => scheme switch { Scheme.TList => r.IdealT, Scheme.KList => r.IdealK, _ => r.BookOfNut };
        var rows = results.Where(r => r.AfterSirius != null && r.Decan.Group != SiriusGroup && Of(r) != null);
        if (scheme != Scheme.BookOfNut) rows = rows.GroupBy(r => r.Group!.Id).Select(g => g.First());
        var list = rows.ToList();
        if (list.Count == 0) return null;
        var rise = list.Select(r => MulApin.Wrap(r.AfterSirius!.Value - Of(r)!.Value)).ToList();
        var culm = list.Where(r => r.TransitAfterSirius != null).Select(r => MulApin.Wrap(r.TransitAfterSirius!.Value - Of(r)!.Value)).ToList();
        static double Rms(List<double> v) => v.Count == 0 ? double.NaN : Math.Sqrt(v.Average(d => d * d));
        return new Comparison(list.Count, rise.Average(), Rms(rise), culm.Count > 0 ? culm.Average() : double.NaN, Rms(culm));
    }
}
