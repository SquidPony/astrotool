namespace AstroTool.Core.Sky;

/// <summary>A day of the Egyptian civil calendar.</summary>
/// <param name="Year">Nabonassar year (Era of Nabonassar, 1 Thoth of year 1 = 26 Feb 747 BCE, Julian); 0 and below are
/// counted back from it (proleptic).</param>
/// <param name="Month">1–12 (I Akhet = Thoth … IV Shemu = Mesore); 13 = the five epagomenal days.</param>
/// <param name="Day">1–30; 1–5 in month 13.</param>
public sealed record EgyptianCivilDate(long Year, int Month, int Day)
{
    /// <summary>Day of the civil year, 1–365.</summary>
    public int DayOfYear => (Month - 1) * 30 + Day;

    /// <summary>"III Akhet 14", "epagomenal day 3".</summary>
    public string Native => Month == 13 ? $"epagomenal day {Day}"
        : $"{EgyptianCivilCalendar.Roman[(Month - 1) % 4]} {EgyptianCivilCalendar.Seasons[(Month - 1) / 4]} {Day}";

    /// <summary>"Hathyr 14", "epagomenal day 3" (Greek month names, as in Ptolemy).</summary>
    public string Greek => Month == 13 ? $"epagomenal day {Day}" : $"{EgyptianCivilCalendar.GreekMonths[Month - 1]} {Day}";
}

/// <summary>
/// The Egyptian civil calendar: a 365-day year of three seasons (Akhet, Peret, Shemu) of four 30-day months, then five
/// epagomenal days, with no leap day, so it wanders through the seasons by a day every four Julian years. Years are
/// counted by the Era of Nabonassar, the fixed anchor Ptolemy uses (Almagest III.7 and the Canon of Kings): 1 Thoth of
/// Nabonassar 1 = 26 February 747 BCE (Julian, JDN 1448638). The anchor is checked by Censorinus (De die natali 21.10):
/// 1 Thoth fell on a.d. XIII Kal. Aug. (20 July) in 139 CE and on a.d. VII Kal. Iul. (25 June) in 238 CE.
/// Earlier dates are counted back on the assumption that the 365-day count ran without a break (the assumption behind all
/// Sothic dating; Parker 1950, <i>The Calendars of Ancient Egypt</i>). The Egyptian day began at dawn (Parker); a converted
/// date is the civil day whose daylight it shares.
/// </summary>
public static class EgyptianCivilCalendar
{
    /// <summary>JDN of 1 Thoth, Nabonassar year 1: 26 Feb 747 BCE (Julian).</summary>
    public const long NabonassarEpochJdn = 1448638;

    public static readonly string[] Seasons = ["Akhet", "Peret", "Shemu"];
    internal static readonly string[] Roman = ["I", "II", "III", "IV"];
    public static readonly string[] GreekMonths =
        ["Thoth", "Phaophi", "Hathyr", "Choiak", "Tybi", "Mecheir", "Phamenoth", "Pharmouthi", "Pachon", "Payni", "Epeiph", "Mesore"];

    public static EgyptianCivilDate FromJdn(long jdn)
    {
        long d = jdn - NabonassarEpochJdn;
        long year = DayCount.FloorDiv(d, 365) + 1;
        int doy = (int)DayCount.Mod(d, 365);
        return new EgyptianCivilDate(year, doy / 30 + 1, doy % 30 + 1);
    }

    public static long ToJdn(long year, int month, int day)
    {
        if (month is < 1 or > 13) throw new ArgumentOutOfRangeException(nameof(month));
        if (day < 1 || day > (month == 13 ? 5 : 30)) throw new ArgumentOutOfRangeException(nameof(day));
        return NabonassarEpochJdn + (year - 1) * 365 + (month - 1) * 30 + day - 1;
    }

    public static long ToJdn(EgyptianCivilDate d) => ToJdn(d.Year, d.Month, d.Day);

    /// <summary>
    /// The run of Julian years (astronomical numbering) nearest <paramref name="nearYear"/> in which 1 Thoth fell on the
    /// given Julian month and day. 1 Thoth keeps a Julian date for four years (a quadrennium) and then moves a day
    /// earlier, so the same date comes back after about 1460 years (the Sothic period when the date is that of Sirius's
    /// rising). Null only for impossible dates.
    /// </summary>
    public static (int FirstYear, int LastYear)? ThothOnJulianDate(int month, int day, int nearYear)
    {
        if (month is < 1 or > 12 || day < 1 || day > DayCount.DaysInMonth(1, month, false)) return null;
        (int, int)? best = null;
        int bestDistance = int.MaxValue;
        int? runStart = null;
        for (int y = nearYear - 800; y <= nearYear + 801; y++)
        {
            bool hit = DayCount.Mod(DayCount.Jdn(y, month, day, CalendarKind.Julian) - NabonassarEpochJdn, 365) == 0;
            if (hit && runStart == null) runStart = y;
            if (!hit && runStart is { } s)
            {
                int e = y - 1;
                int dist = nearYear < s ? s - nearYear : nearYear > e ? nearYear - e : 0;
                if (dist < bestDistance) { bestDistance = dist; best = (s, e); }
                runStart = null;
            }
        }
        return best;
    }
}
