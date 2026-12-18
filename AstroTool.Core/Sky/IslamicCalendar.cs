namespace AstroTool.Core.Sky;

/// <summary>Which day the tabular Islamic calendar starts from.</summary>
public enum IslamicEpoch
{
    /// <summary>1 Muharram AH 1 = Friday 16 July 622 (Julian), JDN 1948440: the "civil" epoch most tables use.</summary>
    Civil,
    /// <summary>1 Muharram AH 1 = Thursday 15 July 622 (Julian), JDN 1948439: the "astronomical" epoch.</summary>
    Astronomical,
}

/// <summary>A day of the tabular Islamic calendar.</summary>
/// <param name="Month">1 = Muharram … 12 = Dhu al-Hijja.</param>
public sealed record IslamicDate(int Year, int Month, int Day)
{
    public string MonthName => IslamicCalendar.MonthNames[Month - 1];
    /// <summary>"1 Ramadan 1446".</summary>
    public override string ToString() => $"{Day} {MonthName} {Year}";
}

/// <summary>
/// The tabular (arithmetic) Islamic calendar, written for this app from its rules (Doggett, "Calendars", ch. 12 of the
/// <i>Explanatory Supplement to the Astronomical Almanac</i>, 1992): twelve months alternately of 30 and 29 days; in a
/// 30-year cycle 11 leap years (2, 5, 7, 10, 13, 16, 18, 21, 24, 26, 29) add a 30th day to Dhu al-Hijja.
/// This is a schedule, not the calendar as kept: the religious month begins when the new crescent is seen (or by
/// a national rule such as Umm al-Qura), which can fall a day or two either side of the tabular date; the Lunar
/// crescent card computes the crescent. The day begins at sunset; a date here is the day whose daylight it is.
/// </summary>
public static class IslamicCalendar
{
    public static readonly string[] MonthNames =
        ["Muharram", "Safar", "Rabi' I", "Rabi' II", "Jumada I", "Jumada II", "Rajab", "Sha'ban", "Ramadan", "Shawwal",
         "Dhu al-Qa'da", "Dhu al-Hijja"];

    public static long EpochJdn(IslamicEpoch epoch) => epoch == IslamicEpoch.Civil ? 1948440 : 1948439;

    public static bool IsLeap(int year) => DayCount.Mod(14 + 11L * year, 30) < 11;

    public static int DaysInMonth(int year, int month) => month % 2 == 1 || (month == 12 && IsLeap(year)) ? 30 : 29;

    public static long ToJdn(int year, int month, int day, IslamicEpoch epoch = IslamicEpoch.Civil)
    {
        if (month is < 1 or > 12) throw new ArgumentOutOfRangeException(nameof(month));
        if (day < 1 || day > DaysInMonth(year, month)) throw new ArgumentOutOfRangeException(nameof(day));
        // Days before the year: 354 a year plus one for each leap year in 1 … year − 1.
        long before = 354L * (year - 1) + DayCount.FloorDiv(3 + 11L * year, 30);
        long monthDays = 29L * (month - 1) + month / 2;
        return EpochJdn(epoch) + before + monthDays + day - 1;
    }

    /// <summary>The tabular Islamic date of a day; null before 1 Muharram AH 1.</summary>
    public static IslamicDate? FromJdn(long jdn, IslamicEpoch epoch = IslamicEpoch.Civil)
    {
        if (jdn < EpochJdn(epoch)) return null;
        int year = (int)((jdn - EpochJdn(epoch)) / 354.36667) + 1;
        while (ToJdn(year + 1, 1, 1, epoch) <= jdn) year++;
        while (ToJdn(year, 1, 1, epoch) > jdn) year--;
        int month = 1;
        while (month < 12 && ToJdn(year, month + 1, 1, epoch) <= jdn) month++;
        return new IslamicDate(year, month, (int)(jdn - ToJdn(year, month, 1, epoch)) + 1);
    }
}
