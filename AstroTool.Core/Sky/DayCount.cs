namespace AstroTool.Core.Sky;

/// <summary>
/// Whole-day arithmetic for the calendar converters (<see cref="MayaCalendar"/>, <see cref="EgyptianCivilCalendar"/>,
/// <see cref="RomanCalendar"/>, <see cref="HebrewCalendar"/>, <see cref="IslamicCalendar"/>). Days are counted by the
/// Julian Day Number (JDN): the Julian day at noon of a civil day, so 1 Jan 2000 (Gregorian) is 2451545. Every
/// converter maps a JDN to its own day that overlaps the daylight hours of that civil day; where a calendar's day
/// begins at sunset or dawn, the converter says so.
/// </summary>
public static class DayCount
{
    /// <summary>The JDN of a civil date in the Julian or Gregorian calendar (Auto: Julian before 15 Oct 1582).</summary>
    public static long Jdn(int year, int month, int day, CalendarKind calendar = CalendarKind.Auto) =>
        (long)Math.Round(AstroCalendar.JulianDay(new CalendarDate(year, month, day, 12, 0, 0, calendar)));

    /// <summary>The JDN of the civil day containing a calendar date (its time of day is ignored).</summary>
    public static long Jdn(CalendarDate d) => Jdn(d.Year, d.Month, d.Day, d.Calendar);

    /// <summary>The civil date of a JDN in the Julian or Gregorian calendar (Auto: Julian before 15 Oct 1582).</summary>
    public static CalendarDate Date(long jdn, CalendarKind calendar = CalendarKind.Auto)
    {
        var d = AstroCalendar.FromJulianDay(jdn, calendar);
        return new CalendarDate(d.Year, d.Month, d.Day, 0, 0, 0, d.Calendar);
    }

    /// <summary>Day of the week, 0 = Sunday … 6 = Saturday.</summary>
    public static int Weekday(long jdn) => (int)Mod(jdn + 1, 7);

    /// <summary>Remainder with the sign of the divisor (0 ≤ result &lt; m for m &gt; 0).</summary>
    public static long Mod(long a, long m) => ((a % m) + m) % m;

    /// <summary>Division rounded toward minus infinity.</summary>
    public static long FloorDiv(long a, long b)
    {
        long q = a / b;
        return a % b != 0 && (a < 0) != (b < 0) ? q - 1 : q;
    }

    /// <summary>Is the year a leap year in the Julian (every 4th) or Gregorian rule? Astronomical years (0 = 1 BCE).</summary>
    public static bool IsLeap(int year, bool gregorian) =>
        gregorian ? Mod(year, 4) == 0 && (Mod(year, 100) != 0 || Mod(year, 400) == 0) : Mod(year, 4) == 0;

    /// <summary>Days in a month of the Julian or Gregorian calendar.</summary>
    public static int DaysInMonth(int year, int month, bool gregorian) => month switch
    {
        2 => IsLeap(year, gregorian) ? 29 : 28,
        4 or 6 or 9 or 11 => 30,
        _ => 31,
    };
}
