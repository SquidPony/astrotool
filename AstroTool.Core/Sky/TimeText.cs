using System.Globalization;

namespace AstroTool.Core.Sky;

/// <summary>Formats instants on the observer's clock (their time zone, not the device's).</summary>
public static class TimeText
{
    public static DateTime Local(DateTime utc, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone);

    /// <summary>"Today 18:42", "Tomorrow 06:10", "Yesterday 21:03", else "Thu 4 Dec 06:10" (year added when not the reference year).</summary>
    public static string When(DateTime utc, DateTime referenceUtc, TimeZoneInfo zone)
    {
        var t = Local(utc, zone);
        var r = Local(referenceUtc, zone);
        string clock = t.ToString("HH:mm", CultureInfo.InvariantCulture);
        int days = (t.Date - r.Date).Days;
        return days switch
        {
            0 => "Today " + clock,
            1 => "Tomorrow " + clock,
            -1 => "Yesterday " + clock,
            _ => t.ToString(t.Year == r.Year ? "ddd d MMM " : "ddd d MMM yyyy ", CultureInfo.InvariantCulture) + clock,
        };
    }

    /// <summary>"in 3 h 10 min", "5 min ago", "now".</summary>
    public static string Relative(DateTime utc, DateTime referenceUtc)
    {
        var d = utc - referenceUtc;
        var a = d.Duration();
        if (a.TotalMinutes < 1) return "now";
        string span = a.TotalHours >= 48 ? $"{a.TotalDays:F0} days"
            : a.TotalHours >= 1 ? $"{(int)a.TotalHours} h {a.Minutes} min"
            : $"{a.Minutes} min";
        return d.Ticks > 0 ? "in " + span : span + " ago";
    }

    /// <summary>Short zone label for the observer's clock, e.g. "EST" style offsets as "UTC−5".</summary>
    public static string ZoneLabel(DateTime utc, TimeZoneInfo zone)
    {
        var off = zone.GetUtcOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc));
        if (off == TimeSpan.Zero) return "UTC";
        string sign = off < TimeSpan.Zero ? "−" : "+";
        var a = off.Duration();
        return a.Minutes == 0 ? $"UTC{sign}{a.Hours}" : $"UTC{sign}{a.Hours}:{a.Minutes:00}";
    }
}
