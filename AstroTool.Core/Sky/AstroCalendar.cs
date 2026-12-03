using System.Globalization;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>Which calendar a date is written in. Auto = Julian before 15 October 1582, Gregorian from then on.</summary>
public enum CalendarKind { Auto, Gregorian, Julian }

/// <summary>
/// A calendar date and time of day with an astronomical year number (1 BCE = year 0, 2 BCE = −1).
/// Works for any epoch, unlike <see cref="DateTime"/> (years 1–9999 only).
/// </summary>
public readonly record struct CalendarDate(int Year, int Month, int Day, int Hour = 0, int Minute = 0, double Second = 0,
    CalendarKind Calendar = CalendarKind.Auto);

/// <summary>
/// Julian-day arithmetic (Meeus, Astronomical Algorithms, ch. 7) extended to negative Julian days by whole calendar
/// cycles, plus ΔT. "UT days" here are Astronomy Engine's <c>AstroTime.ut</c>: days since 2000-01-01 12:00 UT.
/// </summary>
public static class AstroCalendar
{
    public const double J2000 = 2451545.0;
    /// <summary>JD of 1582-10-15 00:00, the first Gregorian day.</summary>
    public const double GregorianStartJd = 2299160.5;
    private static readonly string[] MonthNames = CultureInfo.InvariantCulture.DateTimeFormat.AbbreviatedMonthNames;

    public static double JulianDay(CalendarDate d)
    {
        bool gregorian = d.Calendar switch
        {
            CalendarKind.Gregorian => true,
            CalendarKind.Julian => false,
            _ => (d.Year, d.Month, d.Day).CompareTo((1582, 10, 15)) >= 0,
        };
        int y = d.Year, m = d.Month;
        if (m <= 2) { y -= 1; m += 12; }
        double b = 0;
        if (gregorian)
        {
            double a = Math.Floor(y / 100.0);
            b = 2 - a + Math.Floor(a / 4);
        }
        double dayFrac = d.Day + (d.Hour + (d.Minute + d.Second / 60.0) / 60.0) / 24.0;
        return Math.Floor(365.25 * (y + 4716)) + Math.Floor(30.6001 * (m + 1)) + dayFrac + b - 1524.5;
    }

    public static double UtDays(CalendarDate d) => JulianDay(d) - J2000;

    public static CalendarDate FromJulianDay(double jd, CalendarKind calendar = CalendarKind.Auto)
    {
        bool gregorian = calendar switch
        {
            CalendarKind.Gregorian => true,
            CalendarKind.Julian => false,
            _ => jd >= GregorianStartJd,
        };
        // Meeus' inverse needs JD >= 0: shift by whole calendar cycles (400 Gregorian years / 4 Julian years).
        int yearShift = 0;
        if (jd < 0)
        {
            double cycleDays = gregorian ? 146097 : 1461;
            int cycleYears = gregorian ? 400 : 4;
            int n = (int)Math.Ceiling(-jd / cycleDays) + 1;
            jd += n * cycleDays;
            yearShift = n * cycleYears;
        }
        double z = Math.Floor(jd + 0.5);
        double f = jd + 0.5 - z;
        double aa = z;
        if (gregorian)
        {
            double alpha = Math.Floor((z - 1867216.25) / 36524.25);
            aa = z + 1 + alpha - Math.Floor(alpha / 4);
        }
        double bb = aa + 1524;
        double c = Math.Floor((bb - 122.1) / 365.25);
        double dd = Math.Floor(365.25 * c);
        double e = Math.Floor((bb - dd) / 30.6001);
        int day = (int)(bb - dd - Math.Floor(30.6001 * e));
        int month = (int)(e < 14 ? e - 1 : e - 13);
        int year = (int)(month > 2 ? c - 4716 : c - 4715) - yearShift;

        // Time of day, rounded to the millisecond to avoid 59.9999 s.
        double ms = Math.Round(f * 86_400_000.0);
        if (ms >= 86_400_000) ms = 86_400_000 - 1;
        int hour = (int)(ms / 3_600_000); ms -= hour * 3_600_000.0;
        int minute = (int)(ms / 60_000); ms -= minute * 60_000.0;
        return new CalendarDate(year, month, day, hour, minute, ms / 1000.0, gregorian ? CalendarKind.Gregorian : CalendarKind.Julian);
    }

    public static CalendarDate FromUtDays(double ut, CalendarKind calendar = CalendarKind.Auto) => FromJulianDay(ut + J2000, calendar);

    /// <summary>UT days for a DateTime (taken as UTC).</summary>
    public static double UtDays(DateTime utc) => new CosineKitty.AstroTime(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ut;

    /// <summary>The DateTime for UT days, when it is representable (years 1–9999).</summary>
    public static DateTime? ToDateTime(double ut)
    {
        var d = FromUtDays(ut, CalendarKind.Gregorian);
        if (d.Year < 1 || d.Year > 9999) return null;
        return new DateTime(d.Year, d.Month, d.Day, d.Hour, d.Minute, 0, DateTimeKind.Utc).AddSeconds(d.Second);
    }

    /// <summary>Historical year label: 2026 -> "2026", 0 -> "1 BCE", −499 -> "500 BCE".</summary>
    public static string YearText(int astronomicalYear) =>
        astronomicalYear >= 1 ? astronomicalYear.ToString(CultureInfo.InvariantCulture)
                              : $"{1 - astronomicalYear} BCE";

    /// <summary>"3 Dec 2026", "21 Jun 2500 BCE (Julian)".</summary>
    public static string DateText(CalendarDate d, bool showCalendar)
    {
        string s = $"{d.Day} {MonthNames[d.Month - 1]} {YearText(d.Year)}";
        if (showCalendar) s += d.Calendar == CalendarKind.Julian ? " (Julian)" : " (Gregorian)";
        return s;
    }

    public static string WeekdayText(double jdLocal) =>
        CultureInfo.InvariantCulture.DateTimeFormat.AbbreviatedDayNames[(int)(((Math.Floor(jdLocal + 1.5) % 7) + 7) % 7)];

    /// <summary>ΔT = TT − UT in seconds, as used by Astronomy Engine (Espenak &amp; Meeus 2006 polynomials).</summary>
    public static double DeltaTSeconds(double ut) => AE.DeltaT_EspenakMeeus(ut);

    /// <summary>
    /// Approximate 1-sigma uncertainty of ΔT in seconds: Morrison &amp; Stephenson's 0.8·t² (t in centuries from
    /// 1820) for ancient dates, about a second in the telescopic era, growing again into the unknown future.
    /// </summary>
    public static double DeltaTSigmaSeconds(double ut)
    {
        double year = 2000 + ut / 365.25;
        if (year >= 1955 && year <= 2030) return 0.1;
        if (year > 2030) { double tf = (year - 2030) / 100; return Math.Max(1, 30 * tf * tf + 10 * tf); }
        if (year >= 1600) return Math.Max(0.5, (1955 - year) / 30);
        double t = (year - 1820) / 100;
        return Math.Max(20, 0.8 * t * t);
    }
}
