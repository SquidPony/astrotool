using System.Globalization;
using CosineKitty;

namespace AstroTool.Core.Sky;

/// <summary>
/// An instant on the UT scale at any epoch: days since 2000-01-01 12:00 UT (Astronomy Engine's <c>AstroTime.ut</c>).
/// Replaces <see cref="DateTime"/>, which cannot represent BCE dates. Converts implicitly from a UTC DateTime.
/// </summary>
public readonly record struct SkyTime(double Ut) : IComparable<SkyTime>
{
    private const double UnixEpochUt = -10957.5; // 1970-01-01 00:00 UT

    public static SkyTime FromUtc(DateTime utc) => new(AstroCalendar.UtDays(utc));
    public static SkyTime FromJulianDay(double jdUt) => new(jdUt - AstroCalendar.J2000);
    public static SkyTime FromCalendar(CalendarDate utDate) => new(AstroCalendar.UtDays(utDate));
    public static SkyTime Now => FromUtc(DateTime.UtcNow);

    public static implicit operator SkyTime(DateTime utc) => FromUtc(utc);

    public AstroTime Astro => new(Ut);
    public double JulianDay => Ut + AstroCalendar.J2000;
    public double YearsSinceJ2000 => Ut / 365.25;
    public double Year => 2000.0 + (Ut + 0.5) / 365.2425;

    /// <summary>The UTC DateTime if this instant is within years 1–9999.</summary>
    public DateTime? Utc => AstroCalendar.ToDateTime(Ut);

    public long UnixMilliseconds => (long)Math.Round((Ut - UnixEpochUt) * 86_400_000.0);

    public SkyTime AddDays(double days) => new(Ut + days);
    public SkyTime AddHours(double hours) => new(Ut + hours / 24.0);
    public SkyTime AddMinutes(double minutes) => new(Ut + minutes / 1440.0);
    public SkyTime AddSeconds(double seconds) => new(Ut + seconds / 86400.0);

    /// <summary>Difference in days.</summary>
    public static double operator -(SkyTime a, SkyTime b) => a.Ut - b.Ut;
    public static bool operator <(SkyTime a, SkyTime b) => a.Ut < b.Ut;
    public static bool operator >(SkyTime a, SkyTime b) => a.Ut > b.Ut;
    public static bool operator <=(SkyTime a, SkyTime b) => a.Ut <= b.Ut;
    public static bool operator >=(SkyTime a, SkyTime b) => a.Ut >= b.Ut;
    public int CompareTo(SkyTime other) => Ut.CompareTo(other.Ut);

    public static SkyTime FromAstro(AstroTime t) => new(t.ut);

    /// <summary>ISO-like UT text that also works for BCE: "2026-12-03T06:43:12Z", "-1999-06-21T18:00:00Z (Julian)".</summary>
    public override string ToString()
    {
        var d = AstroCalendar.FromUtDays(Ut);
        string s = string.Create(CultureInfo.InvariantCulture, $"{d.Year:0000}-{d.Month:00}-{d.Day:00}T{d.Hour:00}:{d.Minute:00}:{d.Second:00}Z");
        return d.Calendar == CalendarKind.Julian ? s + " (Julian)" : s;
    }

    /// <summary>Parse "2026-12-03T06:43:12Z" style text, an astronomical year may be negative; or "JD 991095.25".</summary>
    public static SkyTime Parse(string s)
    {
        s = s.Trim();
        if (s.StartsWith("JD", StringComparison.OrdinalIgnoreCase))
            return FromJulianDay(double.Parse(s[2..].Trim(), CultureInfo.InvariantCulture));
        var cal = s.Contains("Julian", StringComparison.OrdinalIgnoreCase) ? CalendarKind.Julian
            : s.Contains("Gregorian", StringComparison.OrdinalIgnoreCase) ? CalendarKind.Gregorian : CalendarKind.Auto;
        int paren = s.IndexOf('(');
        if (paren > 0) s = s[..paren].Trim();
        s = s.TrimEnd('Z', 'z');
        bool negative = s.StartsWith('-');
        if (negative) s = s[1..];
        var parts = s.Split('T', ' ');
        var ymd = parts[0].Split('-');
        int year = int.Parse(ymd[0], CultureInfo.InvariantCulture) * (negative ? -1 : 1);
        int month = ymd.Length > 1 ? int.Parse(ymd[1], CultureInfo.InvariantCulture) : 1;
        int day = ymd.Length > 2 ? int.Parse(ymd[2], CultureInfo.InvariantCulture) : 1;
        int h = 0, mi = 0; double sec = 0;
        if (parts.Length > 1)
        {
            var hms = parts[1].Split(':');
            h = int.Parse(hms[0], CultureInfo.InvariantCulture);
            if (hms.Length > 1) mi = int.Parse(hms[1], CultureInfo.InvariantCulture);
            if (hms.Length > 2) sec = double.Parse(hms[2], CultureInfo.InvariantCulture);
        }
        return FromCalendar(new CalendarDate(year, month, day, h, mi, sec, cal));
    }
}

/// <summary>
/// The observer's wall clock: the place's time zone where zone rules exist (1900–2200), otherwise local mean
/// time (UT + longitude/15 h), the natural clock for historical dates.
/// </summary>
public sealed class ObserverClock
{
    public TimeZoneInfo? Zone { get; }
    public double LongitudeDeg { get; }
    public CalendarKind Calendar { get; }

    public ObserverClock(TimeZoneInfo? zone, double longitudeDeg, CalendarKind calendar = CalendarKind.Auto)
    {
        Zone = zone; LongitudeDeg = longitudeDeg; Calendar = calendar;
    }

    /// <summary>Offset from UT in hours at this instant, and its label ("UTC−5", "LMT").</summary>
    public (double Hours, string Label) Offset(SkyTime t)
    {
        if (Zone != null && t.Year is >= 1900 and <= 2200 && t.Utc is { } utc)
        {
            var off = Zone.GetUtcOffset(utc);
            return (off.TotalHours, TimeText.OffsetLabel(off));
        }
        return (LongitudeDeg / 15.0, "LMT");
    }

    public CalendarDate Local(SkyTime t) => AstroCalendar.FromUtDays(t.Ut + Offset(t).Hours / 24.0, Calendar);

    /// <summary>Instant for a wall-clock date on this clock.</summary>
    public SkyTime FromLocal(CalendarDate local)
    {
        // Iterate once: the offset may depend on the instant (DST).
        var guess = new SkyTime(AstroCalendar.UtDays(local));
        var first = guess.AddHours(-Offset(guess).Hours);
        return guess.AddHours(-Offset(first).Hours);
    }
}
