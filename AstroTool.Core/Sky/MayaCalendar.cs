using System.Globalization;

namespace AstroTool.Core.Sky;

/// <summary>A correlation constant: the JDN of the Long Count base date 13.0.0.0.0 4 Ajaw 8 Kumk'u.</summary>
/// <param name="Jdn">JDN of 13.0.0.0.0.</param>
/// <param name="Name">Short name.</param>
/// <param name="Source">Who proposed or argued for it.</param>
public sealed record MayaCorrelation(long Jdn, string Name, string Source);

/// <summary>A day in the Maya calendars.</summary>
/// <param name="Days">Days since the base date 13.0.0.0.0 (negative before it).</param>
/// <param name="Baktun">Long Count places (floor division of <paramref name="Days"/>; Baktun is negative before the base).</param>
/// <param name="TzolkinNumber">1–13.</param>
/// <param name="TzolkinName">1 = Imix … 20 = Ajaw.</param>
/// <param name="HaabDay">0–19 (0 is the month's "seating"); 0–4 in Wayeb.</param>
/// <param name="HaabMonth">1 = Pop … 18 = Kumk'u, 19 = Wayeb.</param>
/// <param name="Lord">Lord of the Night, 1–9 (G1–G9).</param>
public sealed record MayaDate(long Days, long Baktun, int Katun, int Tun, int Winal, int Kin,
    int TzolkinNumber, int TzolkinName, int HaabDay, int HaabMonth, int Lord)
{
    /// <summary>"9.12.11.5.18". The base date and up to 13 bak'tuns before it are written as the Maya wrote the previous
    /// era, counting up to 13.0.0.0.0 (the base itself; "12.19.19.17.19" is the day before). Null further back.</summary>
    public string? LongCount
    {
        get
        {
            if (Days > 0) return $"{Baktun}.{Katun}.{Tun}.{Winal}.{Kin}";
            if (Days >= -MayaCalendar.EraDays) return $"{Baktun + 13}.{Katun}.{Tun}.{Winal}.{Kin}";
            return null;
        }
    }

    /// <summary>The Long Count is written in the previous era (the base date or before it).</summary>
    public bool PreviousEra => Days <= 0;

    /// <summary>"6 Etz'nab".</summary>
    public string Tzolkin => $"{TzolkinNumber} {MayaCalendar.TzolkinNames[TzolkinName - 1]}";
    /// <summary>"11 Yax".</summary>
    public string Haab => $"{HaabDay} {MayaCalendar.HaabNames[HaabMonth - 1]}";
    /// <summary>"G9".</summary>
    public string LordText => "G" + Lord.ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// The Maya Long Count, the 260-day Tzolk'in, the 365-day Haab' and the nine Lords of the Night, from the arithmetic of the
/// cycles (written for this app from the definitions; Thompson 1950, <i>Maya Hieroglyphic Writing</i>, and any modern
/// handbook give the same counts):
/// <list type="bullet">
/// <item>Long Count: 1 k'in = 1 day, 1 winal = 20 k'in, 1 tun = 18 winal = 360 days, 1 k'atun = 20 tun, 1 bak'tun = 20 k'atun = 144,000 days.</item>
/// <item>The base date 13.0.0.0.0 is 4 Ajaw 8 Kumk'u, ruled by G9; each count then steps by one a day.</item>
/// <item>The day the base fell on in our calendars is the correlation constant (its JDN). It is not settled:
///   584283 (GMT) is the most used, 584285 is the other common choice; dates move by those days.</item>
/// </list>
/// The Maya day's starting moment (sunrise, sunset, midnight) is not known; a converted date is the civil day it most overlaps.
/// </summary>
public static class MayaCalendar
{
    public const long BaktunDays = 144_000, KatunDays = 7_200, TunDays = 360, WinalDays = 20;
    /// <summary>An era of 13 bak'tuns (1,872,000 days), the span from the base date to 13.0.0.0.0 on 21 Dec 2012 (GMT).</summary>
    public const long EraDays = 13 * BaktunDays;

    /// <summary>Goodman–Martínez–Thompson: 13.0.0.0.0 = 11 Aug 3114 BCE (Gregorian) = 6 Sep 3114 BCE (Julian).</summary>
    public const long Gmt = 584283;

    /// <summary>The correlations offered. Kennett et al. 2013 (Scientific Reports 3: 1597) found radiocarbon dates of a
    /// dated Tikal lintel consistent with the GMT family (584283–584286) and not with others.</summary>
    public static readonly IReadOnlyList<MayaCorrelation> Correlations =
    [
        new(584283, "GMT", "Goodman–Martínez–Thompson (Thompson 1950); the most used"),
        new(584285, "GMT+2 (Lounsbury)", "Lounsbury 1982, from the Dresden Codex Venus table"),
        new(584286, "Martin–Skidmore", "Martin & Skidmore 2012, PARI Journal 13(2)"),
    ];

    public static readonly string[] TzolkinNames =
        ["Imix", "Ik'", "Ak'bal", "K'an", "Chikchan", "Kimi", "Manik'", "Lamat", "Muluk", "Ok",
         "Chuwen", "Eb", "Ben", "Ix", "Men", "Kib", "Kaban", "Etz'nab", "Kawak", "Ajaw"];

    public static readonly string[] HaabNames =
        ["Pop", "Wo", "Sip", "Sotz'", "Sek", "Xul", "Yaxk'in", "Mol", "Ch'en", "Yax",
         "Sak'", "Keh", "Mak", "K'ank'in", "Muwan", "Pax", "K'ayab", "Kumk'u", "Wayeb"];

    // Positions of the base date in each cycle: 4 Ajaw (number 4, name 20), 8 Kumk'u (day 348 of the Haab'), G9.
    private const int BaseTzolkinNumber = 4, BaseTzolkinName = 20, BaseHaab = 17 * 20 + 8, BaseLord = 9;

    /// <summary>The Calendar Round repeats every 18,980 days (52 Haab' years, 73 Tzolk'in cycles).</summary>
    public const int CalendarRoundDays = 18_980;

    public static MayaDate FromJdn(long jdn, long correlation = Gmt) => FromDays(jdn - correlation);

    public static long ToJdn(long baktun, int katun, int tun, int winal, int kin, long correlation = Gmt, bool previousEra = false) =>
        Days(baktun, katun, tun, winal, kin, previousEra) + correlation;

    /// <summary>Days after the base for Long Count places. In the previous era (<paramref name="previousEra"/>) the count
    /// runs up to the base, so 13.0.0.0.0 there is the base itself (day 0) and 12.19.19.17.19 the day before it; in the
    /// current era 13.0.0.0.0 is 21 Dec 2012 (GMT).</summary>
    public static long Days(long baktun, int katun, int tun, int winal, int kin, bool previousEra = false) =>
        baktun * BaktunDays + katun * KatunDays + tun * TunDays + winal * WinalDays + kin - (previousEra ? EraDays : 0);

    public static MayaDate FromDays(long days)
    {
        long baktun = DayCount.FloorDiv(days, BaktunDays);
        long r = days - baktun * BaktunDays;
        int katun = (int)(r / KatunDays); r %= KatunDays;
        int tun = (int)(r / TunDays); r %= TunDays;
        int winal = (int)(r / WinalDays);
        int kin = (int)(r % WinalDays);
        int tzNumber = (int)DayCount.Mod(days + BaseTzolkinNumber - 1, 13) + 1;
        int tzName = (int)DayCount.Mod(days + BaseTzolkinName - 1, 20) + 1;
        int haab = (int)DayCount.Mod(days + BaseHaab, 365);
        int lord = (int)DayCount.Mod(days + BaseLord - 1, 9) + 1;
        return new MayaDate(days, baktun, katun, tun, winal, kin, tzNumber, tzName, haab % 20, haab / 20 + 1, lord);
    }

    /// <summary>
    /// The day count, nearest to <paramref name="nearDays"/>, of a Calendar Round (Tzolk'in number 1–13 and name 1–20,
    /// Haab' day and month 1–19). Null when the combination never occurs (only a quarter of them do: the Tzolk'in name
    /// fixes the Haab' day modulo 5).
    /// </summary>
    public static long? CalendarRound(int tzolkinNumber, int tzolkinName, int haabDay, int haabMonth, long nearDays)
    {
        if (tzolkinNumber is < 1 or > 13 || tzolkinName is < 1 or > 20 || haabMonth is < 1 or > 19
            || haabDay < 0 || haabDay > (haabMonth == 19 ? 4 : 19)) return null;
        // Position in the 260-day count: d ≡ number − 4 (mod 13) and d ≡ name − 20 (mod 20).
        int tz = -1;
        for (int d = 0; d < 260; d++)
            if (DayCount.Mod(d + BaseTzolkinNumber - 1, 13) + 1 == tzolkinNumber && DayCount.Mod(d + BaseTzolkinName - 1, 20) + 1 == tzolkinName) { tz = d; break; }
        int haabPos = (haabMonth - 1) * 20 + haabDay;
        for (int k = 0; k < 73; k++)
        {
            long d = tz + 260L * k;
            if (DayCount.Mod(d + BaseHaab, 365) != haabPos) continue;
            // d is the round's position; pick the occurrence nearest the given day.
            long n = DayCount.FloorDiv(nearDays - d, CalendarRoundDays);
            long below = d + n * CalendarRoundDays, above = below + CalendarRoundDays;
            return nearDays - below <= above - nearDays ? below : above;
        }
        return null;
    }

    /// <summary>The correlation by its constant, or a free one ("custom").</summary>
    public static MayaCorrelation Correlation(long jdn) =>
        Correlations.FirstOrDefault(c => c.Jdn == jdn) ?? new MayaCorrelation(jdn, "custom", "a value entered by hand");
}
