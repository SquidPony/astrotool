namespace AstroTool.Core.Sky;

/// <summary>How Roman dates are tied to the days.</summary>
public enum RomanReckoning
{
    /// <summary>The proleptic Julian calendar throughout: what the app's own dates are.</summary>
    ProlepticJulian,
    /// <summary>The Julian calendar as the Romans actually kept it 45 BCE – 4 CE, with the pontiffs' early leap-year error,
    /// in Chris Bennett's reconstruction (2003). No conversion before 1 Jan 45 BCE.</summary>
    Bennett,
}

/// <summary>A Roman date: a Julian-calendar date as the Romans counted it.</summary>
/// <param name="Year">Astronomical year (0 = 1 BCE).</param>
/// <param name="Month">1–12.</param>
/// <param name="Day">Day of the month in modern numbering (a leap year's February runs to 29).</param>
/// <param name="Leap">The Roman year had the extra day (bissextile).</param>
/// <param name="Latin">"a.d. XIII Kal. Aug.", "Id. Mart.", "prid. Non. Ian.", "a.d. bis VI Kal. Mart.".</param>
public sealed record RomanDate(int Year, int Month, int Day, bool Leap, string Latin)
{
    /// <summary>Year from the founding of Rome, Varro's era (1 AUC = 753 BCE); null before it.</summary>
    public int? Auc => RomanCalendar.Auc(Year);
}

/// <summary>
/// Roman day naming and the early Julian calendar.
/// <list type="bullet">
/// <item>Days are named by counting (inclusively) to the next Kalends (1st), Nones (7th in March, May, July and October,
///   else 5th) or Ides (15th in those four months, else 13th): "a.d. III Non. Ian." is 3 January, "prid. Id. Mart."
///   14 March. In a leap year the day a.d. VI Kal. Mart. was counted twice; here the first of the two (24 Feb, modern
///   numbering) is "a.d. bis VI Kal. Mart." and 25 Feb is "a.d. VI Kal. Mart.".</item>
/// <item>Quinctilis is renamed Iulius from 44 BCE, Sextilis Augustus from 8 BCE.</item>
/// <item>After Caesar's reform the pontiffs inserted the leap day every third year instead of every fourth until Augustus
///   stopped it. Bennett's reconstruction (C. Bennett, "The early Augustan calendars in Rome and Egypt", ZPE 142, 2003,
///   221–240; summarised in the table of reconstructions of the Wikipedia article "Julian calendar", read 2026-12-17):
///   Roman 1 Jan 45 BCE = 31 Dec 46 BCE (proleptic Julian); leap years 44, 41, … , 11, 8 BCE (every third year);
///   none after until 4 CE; the Roman date agrees with the proleptic Julian one from 25 Feb 1 BCE. Other reconstructions
///   (Scaliger, Ideler, Matzat, Soltau…) differ by a day or two in parts of this span.</item>
/// <item>AUC years follow Varro (1 AUC = 753 BCE) and change on 1 January, as modern tables do; the Romans named
///   years by consuls, and the Parilia (21 April) was the city's birthday.</item>
/// </list>
/// Before 45 BCE the Republic's 355-day calendar with irregular intercalary months cannot be converted by rule.
/// The Roman civil day ran from midnight to midnight.
/// </summary>
public static class RomanCalendar
{
    /// <summary>Bennett's triennial leap years, astronomical numbering (44 BCE … 8 BCE).</summary>
    public static readonly IReadOnlyList<int> BennettLeapYears =
        Enumerable.Range(0, 13).Select(i => -43 + 3 * i).ToArray();

    /// <summary>First year Bennett's reckoning covers: 45 BCE.</summary>
    public const int FirstReformYear = -44;

    /// <summary>JDN of Roman 1 Jan 45 BCE in Bennett's reconstruction: 31 Dec 46 BCE (proleptic Julian).</summary>
    public static readonly long BennettEpochJdn = DayCount.Jdn(-45, 12, 31, CalendarKind.Julian);

    /// <summary>From this JDN on (1 Mar 1 BCE, modern numbering) Bennett's dates equal the proleptic Julian ones.</summary>
    public static readonly long BennettAlignedJdn = DayCount.Jdn(0, 3, 1, CalendarKind.Julian);

    public static int? Auc(int astronomicalYear) => astronomicalYear >= -752 ? astronomicalYear + 753 : null;

    /// <summary>Was the Roman year a leap year in this reckoning?</summary>
    public static bool IsLeap(int year, RomanReckoning reckoning) =>
        reckoning == RomanReckoning.Bennett && year is >= FirstReformYear and <= 3
            ? BennettLeapYears.Contains(year)
            : DayCount.IsLeap(year, false);

    /// <summary>The Roman date of a day; null under Bennett's reckoning before 1 Jan 45 BCE.</summary>
    public static RomanDate? FromJdn(long jdn, RomanReckoning reckoning = RomanReckoning.ProlepticJulian)
    {
        if (reckoning == RomanReckoning.ProlepticJulian || jdn >= BennettAlignedJdn)
        {
            var d = DayCount.Date(jdn, CalendarKind.Julian);
            return Make(d.Year, d.Month, d.Day, DayCount.IsLeap(d.Year, false));
        }
        if (jdn < BennettEpochJdn) return null;
        int year = FirstReformYear;
        long start = BennettEpochJdn;
        while (true)
        {
            int len = IsLeap(year, reckoning) ? 366 : 365;
            if (jdn < start + len) break;
            start += len;
            year++;
        }
        bool leap = IsLeap(year, reckoning);
        int doy = (int)(jdn - start), month = 1;
        while (doy >= MonthLength(month, leap)) { doy -= MonthLength(month, leap); month++; }
        return Make(year, month, doy + 1, leap);
    }

    /// <summary>The day of a Roman date (modern day numbering); null under Bennett before 45 BCE or for a day the month lacks.</summary>
    public static long? ToJdn(int year, int month, int day, RomanReckoning reckoning = RomanReckoning.ProlepticJulian)
    {
        bool leap = IsLeap(year, reckoning);
        if (month is < 1 or > 12 || day < 1 || day > MonthLength(month, leap)) return null;
        bool bennett = reckoning == RomanReckoning.Bennett && year <= 3;
        if (!bennett || year > 0 || (year == 0 && month >= 3)) return DayCount.Jdn(year, month, day, CalendarKind.Julian);
        if (year < FirstReformYear) return null;
        long jdn = BennettEpochJdn;
        for (int y = FirstReformYear; y < year; y++) jdn += IsLeap(y, reckoning) ? 366 : 365;
        for (int m = 1; m < month; m++) jdn += MonthLength(m, leap);
        return jdn + day - 1;
    }

    private static int MonthLength(int month, bool leap) => month == 2 ? (leap ? 29 : 28) : DayCount.DaysInMonth(1, month, false);

    private static RomanDate Make(int year, int month, int day, bool leap) => new(year, month, day, leap, Latin(year, month, day, leap));

    /// <summary>"a.d. XIII Kal. Aug." for a Julian date (modern day numbering).</summary>
    public static string Latin(int year, int month, int day, bool leap)
    {
        int nones = month is 3 or 5 or 7 or 10 ? 7 : 5, ides = nones + 8;
        if (day == 1) return "Kal. " + MonthAbbrev(month, year);
        if (day < nones) return Count(nones - day + 1, "Non.", month, year);
        if (day == nones) return "Non. " + MonthAbbrev(month, year);
        if (day < ides) return Count(ides - day + 1, "Id.", month, year);
        if (day == ides) return "Id. " + MonthAbbrev(month, year);
        int next = month == 12 ? 1 : month + 1;
        int nextYear = month == 12 ? year + 1 : year;
        int length = MonthLength(month, leap);
        if (month == 2 && leap)
        {
            if (day == 24) return "a.d. bis VI Kal. " + MonthAbbrev(3, year);
            if (day > 24) return Count(length - day + 2, "Kal.", next, nextYear);
            return Count(length - 1 - day + 2, "Kal.", next, nextYear);
        }
        return Count(length - day + 2, "Kal.", next, nextYear);
    }

    private static string Count(int n, string mark, int month, int year) =>
        n == 2 ? $"prid. {mark} {MonthAbbrev(month, year)}" : $"a.d. {Numeral(n)} {mark} {MonthAbbrev(month, year)}";

    /// <summary>Latin month adjective, abbreviated as in modern editions; Quinctilis before 44 BCE, Sextilis before 8 BCE.</summary>
    public static string MonthAbbrev(int month, int year) => month switch
    {
        1 => "Ian.", 2 => "Feb.", 3 => "Mart.", 4 => "Apr.", 5 => "Mai.", 6 => "Iun.",
        7 => year < -43 ? "Quinct." : "Iul.",
        8 => year < -7 ? "Sext." : "Aug.",
        9 => "Sept.", 10 => "Oct.", 11 => "Nov.", _ => "Dec.",
    };

    /// <summary>Roman numeral, 1–3999.</summary>
    public static string Numeral(int n)
    {
        ReadOnlySpan<int> values = [1000, 900, 500, 400, 100, 90, 50, 40, 10, 9, 5, 4, 1];
        string[] marks = ["M", "CM", "D", "CD", "C", "XC", "L", "XL", "X", "IX", "V", "IV", "I"];
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < values.Length; i++)
            while (n >= values[i]) { sb.Append(marks[i]); n -= values[i]; }
        return sb.ToString();
    }
}
