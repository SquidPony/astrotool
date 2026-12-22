namespace AstroTool.Core.Sky;

/// <summary>A day of the fixed (arithmetic) Hebrew calendar.</summary>
/// <param name="Year">Anno Mundi year (1 Tishri AM 1 = 7 Oct 3761 BCE, Julian).</param>
/// <param name="Month">1 = Nisan … 6 = Elul, 7 = Tishri … 12 = Adar (Adar I in a leap year), 13 = Adar II.</param>
/// <param name="Day">1–30.</param>
public sealed record HebrewDate(int Year, int Month, int Day)
{
    public string MonthName => HebrewCalendar.MonthName(Year, Month);
    /// <summary>"15 Nisan 5785".</summary>
    public override string ToString() => $"{Day} {MonthName} {Year}";
}

/// <summary>
/// The fixed Hebrew calendar (traditionally ascribed to Hillel II, 359 CE; its rules complete by the 10th century; set out
/// by Maimonides, <i>Sanctification of the New Moon</i>, ch. 6–8), written for this app from those rules:
/// <list type="bullet">
/// <item>19-year cycle with 13-month years 3, 6, 8, 11, 14, 17 and 19.</item>
/// <item>Mean lunation 29 d 12 h 793 parts (1080 parts to the hour). The molad (mean conjunction) of Tishri of AM 1,
///   "BaHaRaD", is Monday, 5 h 204 p (hours counted from 6 p.m. on Sunday).</item>
/// <item>1 Tishri is the day of the molad unless postponed (dehiyyot): (1) molad at or after noon (18 h): the next day;
///   (2) GaTaRaD: a common year whose molad falls on Tuesday at or after 9 h 204 p: Thursday; (3) BeTUTaKPaT: the year
///   after a leap year, molad on Monday at or after 15 h 589 p: Tuesday; then (4) never Sunday, Wednesday or Friday
///   (lo ADU rosh): the next day.</item>
/// <item>Year lengths 353–355 or 383–385 days: Heshvan has 30 days in a "complete" year, Kislev 29 in a "deficient" one.</item>
/// </list>
/// The day begins at sunset: a date here is the day whose daylight it is, and began the evening before. Before the
/// fixed calendar (until about the 9th century) months began from the sighted crescent and years were intercalated by
/// decision, so earlier dates are proleptic and may differ from the historical ones by a day or a month.
/// </summary>
public static class HebrewCalendar
{
    /// <summary>JDN of 1 Tishri AM 1: Monday 7 Oct 3761 BCE (Julian).</summary>
    public const long EpochJdn = 347998;

    private const long PartsPerDay = 24 * 1080, PartsPerMonth = 29 * PartsPerDay + 12 * 1080 + 793;
    private const long Baharad = 5 * 1080 + 204;

    public static bool IsLeap(int year) => DayCount.Mod(7L * year + 1, 19) < 7;

    /// <summary>Months from the molad of Tishri AM 1 to the molad of Tishri of <paramref name="year"/>.</summary>
    public static long MonthsBefore(int year) => DayCount.FloorDiv(235L * year - 234, 19);

    /// <summary>The molad of Tishri: the JDN of the Hebrew day it falls in and the parts since that day began (6 p.m.).</summary>
    public static (long Jdn, long Parts) Molad(int year)
    {
        long t = Baharad + MonthsBefore(year) * PartsPerMonth;
        return (EpochJdn + DayCount.FloorDiv(t, PartsPerDay), DayCount.Mod(t, PartsPerDay));
    }

    /// <summary>JDN of 1 Tishri (Rosh Hashanah) of a year.</summary>
    public static long NewYear(int year)
    {
        var (day, parts) = Molad(year);
        int weekday = DayCount.Weekday(day); // 0 = Sunday
        if (parts >= 18 * 1080) day++;
        else if (weekday == 2 && parts >= 9 * 1080 + 204 && !IsLeap(year)) day += 2;
        else if (weekday == 1 && parts >= 15 * 1080 + 589 && IsLeap(year - 1)) day++;
        if (DayCount.Weekday(day) is 0 or 3 or 5) day++;
        return day;
    }

    public static int DaysInYear(int year) => (int)(NewYear(year + 1) - NewYear(year));

    public static int DaysInMonth(int year, int month)
    {
        int len = DaysInYear(year);
        return month switch
        {
            8 => len % 10 == 5 ? 30 : 29,          // Heshvan: 30 in a complete year
            9 => len % 10 == 3 ? 29 : 30,          // Kislev: 29 in a deficient year
            12 => IsLeap(year) ? 30 : 29,          // Adar I (leap) or Adar
            1 or 3 or 5 or 7 or 11 => 30,          // Nisan, Sivan, Av, Tishri, Shevat
            _ => 29,                                // Iyyar, Tammuz, Elul, Tevet, Adar II
        };
    }

    /// <summary>Months of the year in order from Tishri.</summary>
    public static IEnumerable<int> MonthsInOrder(int year)
    {
        int last = IsLeap(year) ? 13 : 12;
        for (int m = 7; m <= last; m++) yield return m;
        for (int m = 1; m <= 6; m++) yield return m;
    }

    public static long ToJdn(int year, int month, int day)
    {
        if (year < 1) throw new ArgumentOutOfRangeException(nameof(year), "Years before AM 1 are not counted.");
        if (month < 1 || month > (IsLeap(year) ? 13 : 12)) throw new ArgumentOutOfRangeException(nameof(month));
        if (day < 1 || day > DaysInMonth(year, month)) throw new ArgumentOutOfRangeException(nameof(day));
        long jdn = NewYear(year);
        foreach (int m in MonthsInOrder(year))
        {
            if (m == month) break;
            jdn += DaysInMonth(year, m);
        }
        return jdn + day - 1;
    }

    /// <summary>The Hebrew date of a day; null before 1 Tishri AM 1.</summary>
    public static HebrewDate? FromJdn(long jdn)
    {
        if (jdn < EpochJdn) return null;
        int year = (int)((jdn - EpochJdn) / 365.2468) + 1;
        while (NewYear(year + 1) <= jdn) year++;
        while (NewYear(year) > jdn) year--;
        long rest = jdn - NewYear(year);
        foreach (int m in MonthsInOrder(year))
        {
            int len = DaysInMonth(year, m);
            if (rest < len) return new HebrewDate(year, m, (int)rest + 1);
            rest -= len;
        }
        throw new InvalidOperationException("Hebrew month walk ran past the year.");
    }

    private static readonly string[] Names =
        ["Nisan", "Iyyar", "Sivan", "Tammuz", "Av", "Elul", "Tishri", "Heshvan", "Kislev", "Tevet", "Shevat", "Adar", "Adar II"];

    public static string MonthName(int year, int month) => month == 12 && IsLeap(year) ? "Adar I" : Names[month - 1];
}
