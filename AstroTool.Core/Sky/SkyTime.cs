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
        // Round to the whole second before splitting into fields: rounding only the seconds printed 59.6 s as "60"
        // (e.g. "12:16:60Z"; found 2026-12-18). Whole seconds are what the text shows.
        var d = AstroCalendar.FromUtDays(Math.Round(Ut * 86400.0) / 86400.0);
        string s = string.Create(CultureInfo.InvariantCulture, $"{d.Year:0000}-{d.Month:00}-{d.Day:00}T{d.Hour:00}:{d.Minute:00}:{Math.Round(d.Second) % 60:00}Z");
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
/// time (UT + longitude/15 h), the natural clock for historical dates. A place with no zone of its own (a typed
/// latitude and longitude) can instead keep local mean time or local apparent (sundial) time at every date, or a
/// fixed offset from UT typed by the user (<see cref="LocalTimeZones"/>).
/// </summary>
public sealed class ObserverClock
{
    public TimeZoneInfo? Zone { get; }
    public double LongitudeDeg { get; }
    public CalendarKind Calendar { get; }
    public LocalClock Kind { get; }

    public ObserverClock(TimeZoneInfo? zone, double longitudeDeg, CalendarKind calendar = CalendarKind.Auto,
        LocalClock kind = LocalClock.Zone)
    {
        Zone = zone; LongitudeDeg = longitudeDeg; Calendar = calendar; Kind = kind;
    }

    /// <summary>Offset from UT in hours at this instant, and its label ("UTC−5", "LMT", "LAT").</summary>
    public (double Hours, string Label) Offset(SkyTime t)
    {
        switch (Kind)
        {
            case LocalClock.MeanSolar:
                return (LongitudeDeg / 15.0, "LMT");
            case LocalClock.ApparentSolar:
                return (LongitudeDeg / 15.0 + TimeSystems.EquationOfTimeMinutes(t, new GeoLocation(0, LongitudeDeg)) / 60.0, "LAT");
            case LocalClock.FixedOffset when Zone != null:
                return (Zone.BaseUtcOffset.TotalHours, TimeText.OffsetLabel(Zone.BaseUtcOffset));
        }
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
        // Iterate once: the offset may depend on the instant (DST, or the equation of time for sundial time).
        var guess = new SkyTime(AstroCalendar.UtDays(local));
        var first = guess.AddHours(-Offset(guess).Hours);
        return guess.AddHours(-Offset(first).Hours);
    }
}

/// <summary>What an <see cref="ObserverClock"/> shows.</summary>
public enum LocalClock
{
    /// <summary>The zone's civil time from 1900 to 2200, local mean time outside it (the default).</summary>
    Zone,
    /// <summary>Local mean time (UT + longitude/15) at every date.</summary>
    MeanSolar,
    /// <summary>Local apparent solar (sundial) time at every date: mean time + the equation of time.</summary>
    ApparentSolar,
    /// <summary>A fixed offset from UT (the zone's base offset, no daylight saving) at every date.</summary>
    FixedOffset,
}

/// <summary>
/// Time zone ids for places without a zone of their own, kept in <c>ObserverLocation.TimeZoneId</c>: "LMT" (local
/// mean time), "LAT" (local apparent time) or "UTC+03:00" (a fixed offset). No zone database is involved.
/// </summary>
public static class LocalTimeZones
{
    public const string MeanId = "LMT", ApparentId = "LAT";

    /// <summary>"UTC+03:00", "UTC-05:30": the id of a fixed offset of <paramref name="hours"/> (rounded to the minute, within ± 14 h).</summary>
    public static string FixedId(double hours)
    {
        int minutes = (int)Math.Round(Math.Clamp(hours, -14, 14) * 60);
        int a = Math.Abs(minutes);
        return string.Create(CultureInfo.InvariantCulture, $"UTC{(minutes < 0 ? "-" : "+")}{a / 60:00}:{a % 60:00}");
    }

    /// <summary>The offset in hours of an id made by <see cref="FixedId"/>, or null.</summary>
    public static double? ParseFixed(string? id)
    {
        if (id == null || id.Length != 9 || !id.StartsWith("UTC", StringComparison.Ordinal) || id[3] is not ('+' or '-') || id[6] != ':') return null;
        if (!int.TryParse(id.AsSpan(4, 2), NumberStyles.None, CultureInfo.InvariantCulture, out int h)
            || !int.TryParse(id.AsSpan(7, 2), NumberStyles.None, CultureInfo.InvariantCulture, out int m) || h > 14 || m > 59) return null;
        return (id[3] == '-' ? -1 : 1) * (h + m / 60.0);
    }

    /// <summary>The clock kind an id asks for: <see cref="LocalClock.Zone"/> for an ordinary zone id or none.</summary>
    public static LocalClock KindOf(string? id) => id switch
    {
        MeanId => LocalClock.MeanSolar,
        ApparentId => LocalClock.ApparentSolar,
        _ => ParseFixed(id) != null ? LocalClock.FixedOffset : LocalClock.Zone,
    };

    /// <summary>A stand-in <see cref="TimeZoneInfo"/> for one of these ids (so lists of zones can show it), or null for any other id.</summary>
    public static TimeZoneInfo? Create(string? id)
    {
        switch (KindOf(id))
        {
            case LocalClock.MeanSolar:
                return TimeZoneInfo.CreateCustomTimeZone(MeanId, TimeSpan.Zero, "Local mean time (UT + longitude/15)", "LMT");
            case LocalClock.ApparentSolar:
                return TimeZoneInfo.CreateCustomTimeZone(ApparentId, TimeSpan.Zero, "Local apparent (sundial) time", "LAT");
            case LocalClock.FixedOffset:
                var off = TimeSpan.FromMinutes(Math.Round(ParseFixed(id)!.Value * 60));
                return TimeZoneInfo.CreateCustomTimeZone(id!, off, $"Fixed offset {TimeText.OffsetLabel(off)} (typed, no daylight saving)", TimeText.OffsetLabel(off));
            default:
                return null;
        }
    }
}
