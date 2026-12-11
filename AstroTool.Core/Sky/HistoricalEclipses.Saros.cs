using System.Globalization;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>
/// Where row 1 of the 8-7-8-7-8 layout falls: the syzygy on Julian date <paramref name="Year"/>-<paramref name="Month"/>-
/// <paramref name="Day"/> (astronomical year, Babylon local date) is row <paramref name="Row"/> of column
/// <paramref name="Column"/>. <paramref name="Column"/> null: the source numbers no columns; cycles are then named by the
/// date of their row 1.
/// </summary>
public sealed record SarosSchemePhase(string Key, string Name, bool Solar, int Year, int Month, int Day, int Row, int? Column,
    string Source, string Note);

/// <summary>One line of the scheme: an eclipse possibility (or an eclipse the scheme does not list, <see cref="InScheme"/> false).</summary>
/// <param name="Lunation">Meeus lunation of the month: the new moon that begins it (solar), the new moon before the full moon (lunar).</param>
/// <param name="Column">Cycle number (the phase's own numbering), or the number of 223-month cycles after the phase's anchor cycle.</param>
/// <param name="FiveMonths">The possibility comes 5 months after the one before (the first of a group).</param>
/// <param name="Date">Babylonian date at the calendar's site: of the eclipse (onset, by the night it is seen for a lunar one), else of the syzygy.</param>
/// <param name="Eclipse">The eclipse at this syzygy, if there was one (anywhere on Earth for the Sun; any shadow for the Moon).</param>
public sealed record SarosPossibility(bool Solar, long Lunation, int Column, int? Row, bool FiveMonths, SkyTime Syzygy,
    double MoonLatDeg, BabylonianDate? Date, HistoricalEclipse? Eclipse, bool InScheme)
{
    /// <summary>An eclipse that could have been seen at the site: lunar umbral with some of it above the horizon, solar seen there.</summary>
    public bool SeenHere => Eclipse switch
    {
        HistoricalLunarEclipse l => l.Kind != EclipseKind.Penumbral && GoalYear.Seen(l),
        HistoricalSolarEclipse s => s.Nominal.Seen != SiteSolarType.None,
        _ => false,
    };

    /// <summary>A real eclipse in the Babylonian sense: umbral for the Moon (penumbral ones were not noticed), any for the Sun.</summary>
    public bool RealEclipse => Eclipse switch
    {
        HistoricalLunarEclipse l => l.Kind != EclipseKind.Penumbral,
        HistoricalSolarEclipse => true,
        _ => false,
    };
}

/// <summary>Counts for a run of the scheme.</summary>
public sealed record SarosSchemeSummary(bool Solar, int Possibilities, int WithEclipse, int SeenHere, int Missed, int MissedSeen);

/// <summary>
/// The Babylonian Saros scheme: eclipse possibilities (EPs) in cycles of 223 months, 38 per cycle, 33 at 6-month and 5
/// at 5-month intervals, in five groups of 8, 7, 8, 7, 8 possibilities, each group opening 5 months after the last
/// possibility before it (Steele 2000, "Eclipse prediction in Mesopotamia", AHES 54: 421–454, pp. 431–432; Brack-Bernsen
/// and Steele 2005, Centaurus 47: 181–206, § 1). Row r of a cycle lies <see cref="Offsets"/>[r − 1] months after row 1.
/// <para>Phases (which month is row 1), see <see cref="Phases"/> and DECISIONS.md "Saros scheme (Opus round 11)":
/// the Early scheme of the large eclipse compilation (LBAT *1414, 1415+1416+1417, *1419), reconstructed by Steele 2000
/// table 2 and printed in full by Brack-Bernsen and Steele 2005 table 1: row 1 of column 1 = full moon of −746 Feb 6;
/// in use, by the records, from −746 to at least −278. The Saros Canon scheme (LBAT 1428; Aaboe, Britton, Henderson,
/// Neugebauer and Sachs 1991), dates from Steele 2000 table 3: its groups open at −421 Feb 13, −418 Jun 8, −414 Mar 26,
/// −410 Jan 12, −407 May 7. Solar: Steele 2000 p. 443, from −250 the solar scheme has the same layout and starts 4
/// possibilities earlier than the lunar one.</para>
/// </summary>
public static class SarosScheme
{
    public const int Months = 223;
    public const int Rows = 38;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Rows that open a group (5 months after the row before): 1, 9, 16, 24, 31.</summary>
    public static readonly IReadOnlyList<int> GroupStarts = new[] { 1, 9, 16, 24, 31 };

    /// <summary>Months from row 1 to row r (index r − 1): groups of 8, 7, 8, 7, 8; 223 to the next row 1.</summary>
    public static readonly IReadOnlyList<int> Offsets = BuildOffsets();

    private static int[] BuildOffsets()
    {
        var o = new int[Rows];
        int pos = 0;
        for (int r = 1; r <= Rows; r++)
        {
            if (r > 1) pos += GroupStarts.Contains(r) ? 5 : 6;
            o[r - 1] = pos;
        }
        return o; // o[37] = 218; + 5 = 223
    }

    public static readonly IReadOnlyList<SarosSchemePhase> Phases = new SarosSchemePhase[]
    {
        new("early", "Early scheme (large compilation)", false, -746, 2, 6, 1, 1,
            "Steele 2000, table 2, cols 1–27; Brack-Bernsen & Steele 2005, table 1 (cols 1–24, −746 to −314)",
            "Row 1 of column 1 = full moon of −746 Feb 6. By the records in use from −746 to at least −278; revised between −278 Nov 13 and −248 Apr 19 (Steele 2000)."),
        new("canon", "Saros Canon (LBAT 1428)", false, -414, 3, 26, 1, null,
            "Aaboe, Britton, Henderson, Neugebauer & Sachs 1991; dates as Steele 2000, table 3",
            "Groups open −421 Feb 13, −418 Jun 8, −414 Mar 26, −410 Jan 12, −407 May 7. The Canon covers about −526 to −256; Steele finds the Diaries' predictions did not follow it. Cycles are named by their row 1, not by the tablet's columns."),
        new("revised250", "After the c. −250 revision (inferred)", false, -248, 4, 19, 31, null,
            "Inferred here from Steele 2000, p. 442: −248 Apr 19 at a 5-month interval, −245 Sep 11 a possibility",
            "Not a published layout. Of the phases that open a group on −248 Apr 19 and list −245 Sep 11, two miss no eclipse seen at Babylon −278 to −195; this one moves each 5-month gap of the Early scheme by one or two possibilities only and fits Steele's solar rule better (DECISIONS.md). Row 1 = −262 Jan 26. Steele's later revisions (c. −200, c. −110) are not modelled."),
    };

    /// <summary>The solar scheme Steele finds after −250: the lunar layout, starting 4 possibilities earlier (row 1 at the
    /// new moon <see cref="SolarNewMoonOffset"/> lunations from the full moon of the lunar row 35).</summary>
    public static SarosSchemePhase SolarFrom(SarosSchemePhase lunar)
    {
        long k = AnchorLunation(lunar) + Offsets[34] - Offsets[lunar.Row - 1] - Months + SolarNewMoonOffset;
        // The local date of the true new moon at Babylon (UT days count from noon, so no half day is added: as JulianDateText).
        double nm = Syzygy(k, true)?.Ut ?? MeanNewMoonUt(k);
        var d = AstroCalendar.FromUtDays(nm + BabylonianCalendar.Babylon.LongitudeDeg / 360, CalendarKind.Julian);
        int? col = lunar.Column; // solar cycle c opens 4 possibilities before lunar cycle c
        return new SarosSchemePhase(lunar.Key + "-solar", "Solar, 4 possibilities before " + lunar.Name, true, d.Year, d.Month, d.Day, 1, col,
            "Steele 2000, p. 443 (for −250 to −70) applied to this lunar phase",
            "Row 1 = the new moon " + (SolarNewMoonOffset == 0 ? "before" : "after") + " the full moon of lunar row 35. Before −250 the solar layout rests on Text S and the theoretical \"Solar Saros\" and is uncertain (Steele 2000).");
    }

    /// <summary>0: the new moon before the lunar row-35 full moon; 1: the one after. Chosen by the harness check (DECISIONS.md).</summary>
    public const int SolarNewMoonOffset = 0;

    /// <summary>Lunation (Meeus k) of the anchor syzygy: the month's new moon (solar) or the new moon before the full moon (lunar).</summary>
    public static long AnchorLunation(SarosSchemePhase p)
    {
        double ut = AstroCalendar.UtDays(new CalendarDate(p.Year, p.Month, p.Day, 12, 0, 0, CalendarKind.Julian))
            - BabylonianCalendar.Babylon.LongitudeDeg / 360;
        return BabylonianCalendar.LunationOf(p.Solar ? ut : ut - 14.765);
    }

    /// <summary>Column and row of lunation <paramref name="k"/> under <paramref name="p"/>; row null when k is no possibility.</summary>
    public static (int Column, int? Row) Locate(SarosSchemePhase p, long k)
    {
        long m = k - AnchorLunation(p) + Offsets[p.Row - 1];
        long cyc = FloorDiv(m, Months);
        int pos = (int)(m - cyc * Months);
        int idx = -1;
        for (int i = 0; i < Rows; i++) if (Offsets[i] == pos) { idx = i; break; }
        return ((p.Column ?? 0) + (int)cyc, idx < 0 ? null : idx + 1);
    }

    /// <summary>The lunation of row 1 of the cycle <paramref name="column"/> (same numbering as <see cref="Locate"/>).</summary>
    public static long RowOneLunation(SarosSchemePhase p, int column) =>
        AnchorLunation(p) - Offsets[p.Row - 1] + (long)(column - (p.Column ?? 0)) * Months;

    private static long FloorDiv(long a, long b) => a >= 0 ? a / b : -((-a + b - 1) / b);

    private static double MeanNewMoonUt(long k)
    {
        double tt = 2451550.09766 - 2451545.0 + 29.530588861 * k;
        return tt - DeltaT.Seconds(tt) / 86400;
    }

    /// <summary>The syzygy of lunation k: its new moon (solar) or the full moon after it (lunar).</summary>
    public static SkyTime? Syzygy(long k, bool solar)
    {
        double guess = MeanNewMoonUt(k) + (solar ? 0 : 14.765);
        var t = AE.SearchMoonPhase(solar ? 0 : 180, new AstroTime(guess - 3), 6);
        return t == null ? null : SkyTime.FromAstro(t);
    }

    /// <summary>
    /// The possibilities of the scheme from Julian year <paramref name="fromYear"/> to <paramref name="toYear"/>
    /// (inclusive, astronomical years) with the eclipses that happened, plus the eclipses that fell on no possibility
    /// (<see cref="SarosPossibility.InScheme"/> false; penumbral lunar ones left out). Eclipses are worked out at
    /// <paramref name="where"/>, dates in <paramref name="cal"/> (Babylon). CPU-bound: off the UI thread.
    /// </summary>
    public static List<SarosPossibility> Run(SarosSchemePhase phase, GeoLocation where, BabylonianCalendar cal,
        int fromYear, int toYear, Action<double>? progress = null, CancellationToken ct = default)
    {
        bool solar = phase.Solar;
        double from = AstroCalendar.UtDays(new CalendarDate(fromYear, 1, 1, 0, 0, 0, CalendarKind.Julian));
        double to = AstroCalendar.UtDays(new CalendarDate(toYear + 1, 1, 1, 0, 0, 0, CalendarKind.Julian));
        var eclipses = HistoricalEclipses.Find(where, new SkyTime(from), new SkyTime(to), solar, !solar,
            f => progress?.Invoke(0.6 * f), ct);
        var byLunation = new Dictionary<long, HistoricalEclipse>();
        foreach (var e in eclipses)
            byLunation[BabylonianCalendar.LunationOf(solar ? e.Greatest.Ut : e.Greatest.Ut - 14.765)] = e;

        long k0 = BabylonianCalendar.LunationOf(from - (solar ? 0 : 14.765)) - 1;
        long k1 = BabylonianCalendar.LunationOf(to - (solar ? 0 : 14.765)) + 1;
        var list = new List<SarosPossibility>();
        for (long k = k0; k <= k1; k++)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Invoke(0.6 + 0.4 * (k - k0) / Math.Max(1.0, k1 - k0));
            var (col, row) = Locate(phase, k);
            byLunation.TryGetValue(k, out var ecl);
            if (row == null && (ecl == null || ecl is HistoricalLunarEclipse { Kind: EclipseKind.Penumbral })) continue;
            var syz = ecl?.Greatest ?? Syzygy(k, solar);
            if (syz is not { } st || st.Ut < from || st.Ut >= to) continue;
            double lat = AE.EclipticGeoMoon(st.Astro).lat;
            var date = ecl != null ? GoalYear.DateOfEclipse(ecl, where, cal, ct) : cal.DateOf(st, ct);
            list.Add(new SarosPossibility(solar, k, col, row, row is { } r && GroupStarts.Contains(r), st, lat, date, ecl, row != null));
        }
        progress?.Invoke(1);
        return list;
    }

    public static SarosSchemeSummary Summarise(IReadOnlyList<SarosPossibility> rows, bool solar)
    {
        var mine = rows.Where(r => r.Solar == solar).ToList();
        var inScheme = mine.Where(r => r.InScheme).ToList();
        var missed = mine.Where(r => !r.InScheme && r.RealEclipse).ToList();
        return new SarosSchemeSummary(solar, inScheme.Count, inScheme.Count(r => r.RealEclipse), inScheme.Count(r => r.SeenHere),
            missed.Count, missed.Count(r => r.SeenHere));
    }

    /// <summary>"−746 Feb 6": Julian date of <paramref name="t"/> at Babylon local mean time (the date Goldstine's tables give).</summary>
    public static string JulianDateText(SkyTime t)
    {
        var d = AstroCalendar.FromUtDays(t.Ut + BabylonianCalendar.Babylon.LongitudeDeg / 360, CalendarKind.Julian);
        return $"{d.Year.ToString(Inv).Replace("-", "−")} {Inv.DateTimeFormat.AbbreviatedMonthNames[d.Month - 1]} {d.Day}";
    }
}
