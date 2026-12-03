using System.Globalization;

namespace AstroTool.Core.Sky;

/// <summary>Formats instants on the observer's clock (their time zone, or local mean time for historical dates).</summary>
public static class TimeText
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>"Today 18:42", "Tomorrow 06:10", "Yesterday 21:03", else "Thu 4 Dec 06:10" (year added when not the reference year).</summary>
    public static string When(SkyTime t, SkyTime reference, ObserverClock clock)
    {
        var d = clock.Local(t);
        var r = clock.Local(reference);
        string hhmm = Clock(d);
        double dayDiff = Math.Floor(AstroCalendar.JulianDay(d with { Hour = 0, Minute = 0, Second = 0 }) + 0.5)
                       - Math.Floor(AstroCalendar.JulianDay(r with { Hour = 0, Minute = 0, Second = 0 }) + 0.5);
        return dayDiff switch
        {
            0 => "Today " + hhmm,
            1 => "Tomorrow " + hhmm,
            -1 => "Yesterday " + hhmm,
            _ => $"{Weekday(d)} {d.Day} {MonthName(d.Month)}{(d.Year == r.Year ? "" : " " + AstroCalendar.YearText(d.Year))} {hhmm}",
        };
    }

    public static string Clock(CalendarDate d) => $"{d.Hour:00}:{d.Minute:00}";

    public static string ClockSeconds(CalendarDate d) => $"{d.Hour:00}:{d.Minute:00}:{(int)d.Second:00}";

    public static string MonthName(int month) => Inv.DateTimeFormat.AbbreviatedMonthNames[month - 1];

    public static string Weekday(CalendarDate d) => AstroCalendar.WeekdayText(AstroCalendar.JulianDay(d with { Hour = 12, Minute = 0, Second = 0 }));

    /// <summary>"Thu 3 Dec 2026", "Sat 21 Jun 2000 BCE".</summary>
    public static string DateLine(CalendarDate d) => $"{Weekday(d)} {d.Day} {MonthName(d.Month)} {AstroCalendar.YearText(d.Year)}";

    /// <summary>"in 3 h 10 min", "5 min ago", "now".</summary>
    public static string Relative(SkyTime t, SkyTime reference)
    {
        double days = t - reference;
        var a = TimeSpan.FromDays(Math.Min(Math.Abs(days), 1e6));
        if (a.TotalMinutes < 1) return "now";
        string span = a.TotalHours >= 48 ? $"{a.TotalDays:F0} days"
            : a.TotalHours >= 1 ? $"{(int)a.TotalHours} h {a.Minutes} min"
            : $"{a.Minutes} min";
        return days > 0 ? "in " + span : span + " ago";
    }

    public static string OffsetLabel(TimeSpan off)
    {
        if (off == TimeSpan.Zero) return "UTC";
        string sign = off < TimeSpan.Zero ? "−" : "+";
        var a = off.Duration();
        return a.Minutes == 0 ? $"UTC{sign}{a.Hours}" : $"UTC{sign}{a.Hours}:{a.Minutes:00}";
    }

    /// <summary>"1×", "10 min/s", "1 h/s", "−1 d/s", "Paused" for a clock rate in simulated seconds per real second.</summary>
    public static string DescribeRate(double r)
    {
        if (r == 0) return "Paused";
        string dir = r < 0 ? "−" : "";
        double a = Math.Abs(r);
        string s = a switch
        {
            < 1.5 => "1×",
            < 90 => $"{a / 60:0.#} min/s",
            < 3000 => $"{a / 60:0} min/s",
            < 80000 => $"{a / 3600:0.#} h/s",
            < 500000 => $"{a / 86400:0.#} d/s",
            < 2e6 => $"{a / 604800:0.#} wk/s",
            < 2e7 => $"{a / 2629800:0.#} mo/s",
            _ => $"{a / 31557600:0.#} yr/s",
        };
        return dir + s;
    }
}
