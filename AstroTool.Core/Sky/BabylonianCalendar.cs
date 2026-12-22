using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>Where the numbering of a Babylonian year comes from.</summary>
public enum BabylonianYearBasis
{
    /// <summary>Parker and Dubberstein's table, 626 BCE – 76 CE (their intercalations, attested or inferred).</summary>
    Table,
    /// <summary>After 76 CE: the regular 19-year cycle carried on beyond the last tablets (extrapolated).</summary>
    Cycle,
    /// <summary>Before 626 BCE: no table. Nisannu estimated from the spring equinox; not a historical intercalation.</summary>
    Estimated,
}

/// <summary>A Babylonian year, numbered by the Seleucid Era (SE 1 = the year beginning in spring 311 BCE).</summary>
/// <param name="SeYear">Seleucid Era year; 0 and below before 311 BCE (SE 0 = 312/311 BCE).</param>
/// <param name="IntercalaryAfter">6 (Ulūlu II follows Ulūlu), 12 (Addaru II follows Addaru) or null (12 months).</param>
public sealed record BabylonianYear(int SeYear, int? IntercalaryAfter, BabylonianYearBasis Basis)
{
    /// <summary>Astronomical year (0 = 1 BCE) in which the year's Nisannu falls.</summary>
    public int NisannuYear => SeYear - 311;
    public int MonthCount => IntercalaryAfter == null ? 12 : 13;
    /// <summary>"Nebuchadnezzar II 37", "Seleucus I 5" … where P&amp;D's table and van Gent's king list give one; else null.</summary>
    public string? Reign => BabylonianCalendar.Reign(SeYear);
    /// <summary>Arsacid Era year (SE − 64), used beside SE in the later texts; null before AE 1.</summary>
    public int? ArsacidYear => SeYear > 64 ? SeYear - 64 : null;
}

/// <summary>
/// A day of the Babylonian calendar. The day runs from sunset to sunset at the calendar's place (Babylon); day 1 of a
/// month begins at the sunset of the first evening the crescent passes the chosen rule.
/// </summary>
/// <param name="Month">1 = Nisannu … 12 = Addaru; with <paramref name="Intercalary"/> 6 = Ulūlu II, 12 = Addaru II.</param>
/// <param name="MonthStart">The sunset that began day 1.</param>
/// <param name="DayStart">The sunset that began this day.</param>
/// <param name="MonthLength">29 or 30 (days to the next month's day 1).</param>
/// <param name="MonthForced">Day 1 was set by the 29-or-30-day rule, not by the crescent rule itself.</param>
public sealed record BabylonianDate(BabylonianYear Year, int Month, bool Intercalary, int Day, SkyTime MonthStart,
    SkyTime DayStart, int? MonthLength, bool MonthForced)
{
    /// <summary>Lunation number (Meeus ch. 49 count) of the month: months are counted forward by it (Goal-Year periods).</summary>
    public long Lunation { get; init; }

    /// <summary>"I", "VI₂", "XII₂" …</summary>
    public string MonthNumeral => BabylonianCalendar.Numeral(Month, Intercalary);
    /// <summary>"I Nisannu", "XII₂ Addaru II".</summary>
    public string MonthName => BabylonianCalendar.MonthText(Month, Intercalary);

    /// <summary>A table cell: "14 I Nbk II 37", "3 XII₂ SE 5", "14 I SE 400 (cycle)", "14 I c. 700 BCE?".</summary>
    public string Short => $"{Day} {MonthNumeral} {BabylonianCalendar.YearShort(Year)}";

    /// <summary>"14 I Nisannu, Nebuchadnezzar II year 37 (SE −256, Nisannu in 568 BCE)".</summary>
    public string Long => $"{Day} {MonthName}, {BabylonianCalendar.YearLong(Year)}";
}

/// <summary>
/// The Babylonian lunar calendar: months from the first crescent (<see cref="LunarCrescent"/>), numbered by the
/// intercalations of Parker and Dubberstein, <i>Babylonian Chronology 626 B.C.–A.D. 75</i> (1956; read through the
/// table of R. H. van Gent's Babylonian calendar converter, which follows its 4th edition, 1971).
/// <list type="bullet">
/// <item>626–500 BCE (SE −314 to −188): the intercalary years as P&amp;D give them, Addaru II or Ulūlu II, irregular.</item>
/// <item>499 BCE – 76 CE: the 19-year cycle (Britton: in use from about 498 BCE): Addaru II in SE years ≡ 1, 4, 7, 9, 12,
///   15 (mod 19), Ulūlu II in years ≡ 18; P&amp;D's four departures from it (447/446, 428/427, 386/385 and 385/384 BCE)
///   are kept.</item>
/// <item>After 76 CE the cycle is carried on (no tablets); before 626 BCE Nisannu is estimated as the month whose
///   conjunction falls from 8.4 days before to 21.1 days after the spring equinox, the spread of P&amp;D's Nisannus
///   626–500 BCE. Both are marked.</item>
/// </list>
/// Day 1 is not taken from P&amp;D but computed: the first evening at Babylon that passes the chosen crescent rule,
/// with months of 29 or 30 days. P&amp;D's day 1 is the Julian date after that evening (their 23 April 568 BCE = our
/// evening of 22 April). Lunations are tied to the table through P&amp;D's first Nisannu (5 April 626 BCE): the n-th
/// month of the table is the n-th conjunction after the one before that date.
/// <para>Not thread-safe; one instance per search. CPU-bound (about 20 ms for each half-year of months touched).</para>
/// </summary>
public sealed class BabylonianCalendar
{
    /// <summary>Babylon as Stephenson's studies place it: 32.55° N, 44.42° E.</summary>
    public static readonly GeoLocation Babylon = new(32.55, 44.42, 0);

    /// <summary>First and last Seleucid Era year of P&amp;D's table (626/625 BCE to 75/76 CE).</summary>
    public const int FirstTableYear = -314, LastTableYear = 386;
    /// <summary>First SE year from which the table follows the 19-year cycle (499/498 BCE).</summary>
    public const int FirstCycleYear = -187;

    private const double Synodic = 29.530588861, MeanNewMoonTt = 5.09766; // Meeus, Astronomical Algorithms 49.1 (TT days from J2000)
    /// <summary>Lunation (counted as in Meeus ch. 49, 0 = 6 Jan 2000) of P&amp;D's Nisannu of SE −314 (5 April 626 BCE).</summary>
    private const long AnchorLunation = -32464;
    private const int Block = 6;

    // P&D's intercalary years before the cycle (SE year: 6 = Ulūlu II, 12 = Addaru II).
    private const string PreCycle =
        "-312:12 -309:6 -307:12 -304:6 -302:12 -299:6 -295:6 -294:12 -291:6 -288:6 -286:6 -284:6 -282:12 -279:12 " +
        "-276:12 -272:6 -270:12 -267:12 -265:12 -262:6 -260:12 -257:12 -252:6 -251:12 -248:12 -245:12 -243:12 -241:12 " +
        "-238:12 -234:6 -232:12 -229:12 -225:6 -224:12 -221:12 -218:6 -215:6 -213:12 -210:12 -207:6 -205:12 -202:12 " +
        "-199:6 -197:12 -194:12 -191:6 -188:12";
    // P&D's departures from the cycle after 499 BCE (0 = no intercalation).
    private static readonly Dictionary<int, int> CycleExceptions = new() { [-134] = 12, [-115] = 12, [-73] = 12, [-72] = 0 };

    private static readonly Dictionary<int, int> PreCycleMap = PreCycle.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Select(p => p.Split(':')).ToDictionary(p => int.Parse(p[0]), p => int.Parse(p[1]));

    /// <summary>The intercalation of a year: 6, 12 or null, and what it rests on.</summary>
    public static BabylonianYear YearInfo(int se)
    {
        if (se < FirstTableYear) return new BabylonianYear(se, EstimatedIntercalation(se), BabylonianYearBasis.Estimated);
        int? k;
        if (se < FirstCycleYear) k = PreCycleMap.TryGetValue(se, out var v) ? v : null;
        else if (CycleExceptions.TryGetValue(se, out var x)) k = x == 0 ? null : x;
        else k = CycleIntercalation(se);
        return new BabylonianYear(se, k, se > LastTableYear ? BabylonianYearBasis.Cycle : BabylonianYearBasis.Table);
    }

    /// <summary>The late Babylonian 19-year cycle by SE year: Addaru II in 1, 4, 7, 9, 12, 15, Ulūlu II in 18 (mod 19).</summary>
    public static int? CycleIntercalation(int se) => (((se % 19) + 19) % 19) switch
    {
        1 or 4 or 7 or 9 or 12 or 15 => 12,
        18 => 6,
        _ => null,
    };

    // ---------------------------------------------------------------- lunation ↔ month

    private static readonly object LabelGate = new();
    private static readonly Dictionary<int, long> EstimatedNisannu = new(); // SE year → lunation of its Nisannu (before the table)

    /// <summary>Lunation of the Nisannu of SE year <paramref name="se"/>.</summary>
    public static long NisannuLunation(int se)
    {
        lock (LabelGate)
        {
            if (EstimatedNisannu.TryGetValue(se, out var cached)) return cached;
            long n;
            if (se >= FirstTableYear)
            {
                n = AnchorLunation;
                for (int y = FirstTableYear; y < se; y++) n += YearInfo(y).MonthCount;
            }
            else
            {
                // First conjunction (mean, TT) at or after the equinox − 8.4 days.
                double eq = SpringEquinoxTt(se - 311);
                n = (long)Math.Ceiling((eq - 8.4 - MeanNewMoonTt) / Synodic);
            }
            EstimatedNisannu[se] = n;
            return n;
        }
    }

    /// <summary>
    /// Lunation of month <paramref name="month"/> (1–12; <paramref name="intercalary"/> for VI₂ or XII₂) of SE year
    /// <paramref name="se"/>. A second month the year does not have is taken as the ordinary month of that name.
    /// </summary>
    public static long MonthLunation(int se, int month, bool intercalary)
    {
        int? extra = YearInfo(se).IntercalaryAfter;
        long n = NisannuLunation(se) + Math.Clamp(month, 1, 12) - 1;
        if (extra is { } x && (month > x || (month == x && intercalary))) n++;
        return n;
    }

    private static int? EstimatedIntercalation(int se) => NisannuLunation(se + 1) - NisannuLunation(se) >= 13 ? 12 : null;

    private static double SpringEquinoxTt(int astronomicalYear)
    {
        var from = new AstroTime(AstroCalendar.UtDays(new CalendarDate(astronomicalYear, 2, 1, 0, 0, 0, CalendarKind.Julian)));
        var eq = AE.SearchSunLongitude(0, from, 120);
        return eq?.tt ?? from.tt + 50;
    }

    /// <summary>The year, month and intercalary flag of lunation <paramref name="lunation"/>.</summary>
    public static (BabylonianYear Year, int Month, bool Intercalary) Label(long lunation)
    {
        // Rough year from the mean year length, then step to the right one.
        int se = FirstTableYear + (int)Math.Floor((lunation - AnchorLunation) / 12.368);
        long n0 = NisannuLunation(se);
        while (lunation < n0) { se--; n0 = NisannuLunation(se); }
        while (true)
        {
            long n1 = NisannuLunation(se + 1);
            if (lunation < n1) break;
            se++;
            n0 = n1;
        }
        var year = YearInfo(se);
        int i = (int)(lunation - n0); // 0-based month index within the year
        if (se + 1 == FirstTableYear && year.Basis == BabylonianYearBasis.Estimated)
        {
            // The last estimated year runs into the table's first Nisannu: it may hold 11 to 14 months.
            if (i >= 12) return (year, 12, true);
            return (year, i + 1, false);
        }
        return year.IntercalaryAfter switch
        {
            6 when i == 6 => (year, 6, true),
            6 when i > 6 => (year, i, false),
            12 when i == 12 => (year, 12, true),
            _ => (year, Math.Min(i + 1, 12), false),
        };
    }

    /// <summary>Lunation number (Meeus) of the conjunction at <paramref name="conjunctionUt"/> (UT days from J2000).</summary>
    public static long LunationOf(double conjunctionUt) =>
        (long)Math.Round((conjunctionUt + DeltaT.Seconds(conjunctionUt) / 86400 - MeanNewMoonTt) / Synodic);

    private static double MeanConjunctionUt(long k)
    {
        double tt = MeanNewMoonTt + Synodic * k;
        return tt - DeltaT.Seconds(tt) / 86400;
    }

    // ---------------------------------------------------------------- dating

    private readonly GeoLocation _site;
    private readonly CrescentCriterion _criterion;
    private readonly bool _thirty;
    private readonly CrescentOptions _options;
    private readonly Dictionary<long, List<(long K, MonthStart Start)>> _blocks = new();

    public CrescentCriterion Criterion => _criterion;
    public GeoLocation Site => _site;

    /// <param name="criterion">The crescent rule that begins a month. Default Indian/Schoch: P&amp;D computed with Schoch's
    /// criterion, and it gives their day 1 in 8,114 of their 8,670 months (93.6 %; Yallop A–B 92.3 %).</param>
    /// <param name="thirtyDayRule">Months of 29 or 30 days whatever the sky does (as the Babylonians kept them).</param>
    /// <param name="site">Where the crescent is watched and the day begins; default Babylon.</param>
    public BabylonianCalendar(CrescentCriterion criterion = CrescentCriterion.Indian, bool thirtyDayRule = true, GeoLocation? site = null)
    {
        _criterion = criterion;
        _thirty = thirtyDayRule;
        _site = site ?? Babylon;
        _options = new CrescentOptions { Mornings = false, Physical = criterion == CrescentCriterion.Schaefer, DeltaTVariants = false };
    }

    /// <summary>The month (day 1) of lunation <paramref name="k"/> at this calendar's site.</summary>
    public MonthStart? MonthOf(long k, CancellationToken ct = default)
    {
        long b = (long)Math.Floor((double)k / Block);
        if (!_blocks.TryGetValue(b, out var list))
        {
            // One lunation before the block, so that the 29-or-30-day rule has a month to count from.
            double from = MeanConjunctionUt(b * Block - 1) - 2.5;
            double to = MeanConjunctionUt(b * Block + Block) - 2.5;
            var lunations = LunarCrescent.Find(_site, new SkyTime(from), new SkyTime(to), _options, null, ct);
            var starts = LunarCrescent.MonthStarts(lunations, _criterion, _thirty);
            list = starts.Select(s => (LunationOf(s.Lunation.Conjunction.Ut), s)).Where(x => x.Item1 >= b * Block).ToList();
            _blocks[b] = list;
        }
        foreach (var (kk, s) in list) if (kk == k) return s;
        return null;
    }

    /// <summary>
    /// The Babylonian date of the instant <paramref name="t"/>: the day that began at the last sunset at the site
    /// before it. Null where the Sun or Moon does not set (polar sites) or no month start is found.
    /// </summary>
    public BabylonianDate? DateOf(SkyTime t, CancellationToken ct = default)
    {
        long k = (long)Math.Floor((t.Ut + DeltaT.Seconds(t.Ut) / 86400 - MeanNewMoonTt) / Synodic) + 1;
        // The month in progress is the latest whose day 1 began before t: lunation k, k − 1 or k − 2.
        MonthStart? start = null;
        long kk = k;
        for (; kk >= k - 3; kk--)
        {
            var s = MonthOf(kk, ct);
            if (s != null && s.Sighting.SunEvent.Ut <= t.Ut) { start = s; break; }
        }
        if (start == null) return null;
        var next = MonthOf(kk + 1, ct);
        int? length = next != null ? (int)Math.Round(next.Sighting.SunEvent.Ut - start.Sighting.SunEvent.Ut) : null;

        double? sunset = LastSunset(t.Ut);
        if (sunset == null) return null;
        int day = 1 + (int)Math.Round(sunset.Value - start.Sighting.SunEvent.Ut);
        var (year, month, intercalary) = Label(kk);
        return new BabylonianDate(year, month, intercalary, day, start.Sighting.SunEvent, new SkyTime(sunset.Value), length,
            start.Forced) { Lunation = kk };
    }

    private double? LastSunset(double ut)
    {
        // The last sunset at or before ut: the sunsets of the 1.1 days before it, the latest kept.
        var obs = _site.ToObserver();
        double? last = null;
        var s = AE.SearchRiseSet(Body.Sun, obs, Direction.Set, new AstroTime(ut - 1.1), 1.1);
        while (s != null && s.ut <= ut)
        {
            last = s.ut;
            if (ut - s.ut < 0.5) break;
            s = AE.SearchRiseSet(Body.Sun, obs, Direction.Set, s.AddDays(0.5), ut - s.ut - 0.5 + 1e-6);
        }
        return last;
    }

    // ---------------------------------------------------------------- names and kings

    private static readonly string[] Roman = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI", "XII" };

    public static string Numeral(int month, bool intercalary) => Roman[Math.Clamp(month, 1, 12) - 1] + (intercalary ? "₂" : "");

    public static string MonthText(int month, bool intercalary) => intercalary
        ? (month == 6 ? "VI₂ Ulūlu II" : "XII₂ Addaru II")
        : LunarCrescent.BabylonianMonthName(month);

    // Kings by the SE year of their first regnal year (accession years count to the king before), after P&D as
    // listed in van Gent's converter; Alexander III, Philip III and Alexander IV with van Gent's offsets
    // (Alexander's Babylonian years continue his Macedonian count: year 7 = 330/329 BCE).
    private static readonly (int Se, string Name, string Abbr, int Offset)[] Kings =
    {
        (-314, "Nabopolassar, accession year", "Npl acc.", -1),
        (-313, "Nabopolassar", "Npl", 0),
        (-292, "Nebuchadnezzar II", "Nbk II", 0),
        (-249, "Amēl-Marduk", "AM", 0),
        (-247, "Neriglissar", "Ngl", 0),
        (-243, "Nabonidus", "Nbn", 0),
        (-226, "Cyrus", "Cyr", 0),
        (-217, "Cambyses", "Camb", 0),
        (-209, "Darius I", "Dar I", 0),
        (-173, "Xerxes", "Xer", 0),
        (-152, "Artaxerxes I", "Art I", 0),
        (-111, "Darius II", "Dar II", 0),
        (-92, "Artaxerxes II", "Art II", 0),
        (-46, "Artaxerxes III", "Art III", 0),
        (-25, "Arses (Artaxerxes IV)", "Arses", 0),
        (-23, "Darius III", "Dar III", 0),
        (-18, "Alexander III", "Alex III", 6),
        (-10, "Philip III Arrhidaeus", "Phil III", 1),
        (-3, "Alexander IV", "Alex IV", 1),
        (1, "Seleucus I", "Sel I", 0),
        (31, "Antiochus I", "Ant I", 0),
        (51, "Antiochus II", "Ant II", 0),
        (66, "Seleucus II", "Sel II", 0),
        (87, "Seleucus III", "Sel III", 0),
        (90, "Antiochus III", "Ant III", 0),
        (125, "Seleucus IV", "Sel IV", 0),
        (137, "Antiochus IV", "Ant IV", 0),
        (148, "Antiochus V", "Ant V", 0),
        (150, "Demetrius I", "Dem I", 0),
    };

    /// <summary>Last SE year for which a king's year is given (van Gent's converter stops at SE 160).</summary>
    public const int LastReignYear = 160;

    private static (string Name, string Abbr, int Year)? King(int se)
    {
        if (se < FirstTableYear || se > LastReignYear) return null;
        for (int i = Kings.Length - 1; i >= 0; i--)
            if (Kings[i].Se <= se)
                return Kings[i].Offset < 0 ? (Kings[i].Name, Kings[i].Abbr, 0) : (Kings[i].Name, Kings[i].Abbr, se - Kings[i].Se + 1 + Kings[i].Offset);
        return null;
    }

    /// <summary>"Nebuchadnezzar II 37", "Nabopolassar, accession year"; null outside 626 BCE – SE 160.</summary>
    public static string? Reign(int se) => King(se) is { } k ? (k.Year == 0 ? k.Name : $"{k.Name} {k.Year}") : null;

    public static string YearShort(BabylonianYear y) => y.Basis switch
    {
        BabylonianYearBasis.Estimated => $"c. {AstroCalendar.YearText(y.NisannuYear)}?",
        BabylonianYearBasis.Cycle => $"SE {y.SeYear}*",
        _ when y.SeYear >= 1 => $"SE {y.SeYear}",
        _ => King(y.SeYear) is { } k ? (k.Year == 0 ? k.Abbr : $"{k.Abbr} {k.Year}") : $"SE {y.SeYear}",
    };

    public static string YearLong(BabylonianYear y)
    {
        string nis = $"Nisannu in {AstroCalendar.YearText(y.NisannuYear)}";
        return y.Basis switch
        {
            BabylonianYearBasis.Estimated => $"year with {nis} (before Parker–Dubberstein: months numbered from an estimated Nisannu, intercalation not known)",
            BabylonianYearBasis.Cycle => $"SE {y.SeYear} = Arsacid {y.ArsacidYear} ({nis}; after the last tablets: 19-year cycle carried on)",
            _ when y.SeYear >= 1 => $"SE {y.SeYear}{(y.ArsacidYear is { } ae ? $" = Arsacid {ae}" : "")}{(Reign(y.SeYear) is { } r ? $", {r}" : "")} ({nis})",
            _ => $"{Reign(y.SeYear) ?? "year"} (SE {y.SeYear}, {nis})",
        };
    }

    public static string BasisText(BabylonianYearBasis b) => b switch
    {
        BabylonianYearBasis.Table => "intercalation from Parker and Dubberstein's table",
        BabylonianYearBasis.Cycle => "after 76 CE: the 19-year cycle carried on, no tablets",
        _ => "before 626 BCE: Nisannu estimated from the equinox, intercalations not known",
    };
}
