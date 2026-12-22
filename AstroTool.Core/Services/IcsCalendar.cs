using System.Globalization;
using System.Text;

namespace AstroTool.Core.Services;

/// <summary>One event for an iCalendar file: a stable UID, a start in UTC (an optional end), and plain-text fields.</summary>
/// <param name="Uid">Stable across exports (site + event + date), so importing again updates rather than duplicates.</param>
/// <param name="StartUtc">The instant (UTC, rounded to the second when written).</param>
/// <param name="EndUtc">The end of a span (an eclipse); null for an instant.</param>
/// <param name="Summary">The calendar's title line.</param>
/// <param name="Description">The numbers, one item a line ("\n" line breaks; escaped when written).</param>
public sealed record IcsEvent(string Uid, DateTime StartUtc, DateTime? EndUtc, string Summary, string Description);

/// <summary>Where the events happen: the LOCATION text and the GEO latitude/longitude.</summary>
public sealed record IcsPlace(string Name, double LatitudeDeg, double LongitudeDeg);

/// <summary>
/// Writes an iCalendar (RFC 5545) file: VCALENDAR with PRODID, VERSION 2.0, CALSCALE GREGORIAN and METHOD PUBLISH; one
/// VEVENT per event with UID, DTSTAMP, SEQUENCE, DTSTART (and DTEND) in UTC ("Z" form, §3.3.5 form #2), SUMMARY,
/// DESCRIPTION, LOCATION, GEO, TRANSP TRANSPARENT (sky events do not block the day) and an optional display VALARM.
/// Text is escaped as §3.3.11 says (backslash, semicolon, comma, line break), lines end in CRLF and are folded at 75
/// octets (§3.1) without splitting a UTF-8 character.
/// </summary>
public static class IcsCalendar
{
    public const string ProductId = "-//AstroTool//Site events 1.0//EN";

    /// <summary>The whole calendar. <paramref name="stampUtc"/> is the export time (DTSTAMP, and SEQUENCE: whole minutes
    /// since 2026-01-01 UTC, so a later export of the same event outranks an earlier one in calendars that check).
    /// <paramref name="alarmMinutesBefore"/> adds a display alarm that many minutes before each start (null: none).</summary>
    public static string Write(string calendarName, IcsPlace place, IEnumerable<IcsEvent> events, DateTime stampUtc,
        int? alarmMinutesBefore = null)
    {
        if (alarmMinutesBefore is < 0 or > 10080) throw new ArgumentOutOfRangeException(nameof(alarmMinutesBefore));
        var sb = new StringBuilder();
        void Line(string s) => sb.Append(Fold(s)).Append("\r\n");

        string stamp = Utc(stampUtc);
        long sequence = Math.Max(0, (long)Math.Floor((Utc0(stampUtc) - new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMinutes));
        string geo = string.Create(CultureInfo.InvariantCulture, $"GEO:{place.LatitudeDeg:0.000000};{place.LongitudeDeg:0.000000}");
        string location = place.Name + " (" + LatLonText(place.LatitudeDeg, place.LongitudeDeg) + ")";

        Line("BEGIN:VCALENDAR");
        Line("PRODID:" + ProductId);
        Line("VERSION:2.0");
        Line("CALSCALE:GREGORIAN");
        Line("METHOD:PUBLISH");
        Line("X-WR-CALNAME:" + EscapeText(calendarName));
        foreach (var e in events)
        {
            CheckUid(e.Uid);
            Line("BEGIN:VEVENT");
            Line("UID:" + e.Uid);
            Line("DTSTAMP:" + stamp);
            Line("SEQUENCE:" + sequence.ToString(CultureInfo.InvariantCulture));
            Line("DTSTART:" + Utc(e.StartUtc));
            if (e.EndUtc is { } end && Utc0(end) > Utc0(e.StartUtc)) Line("DTEND:" + Utc(end));
            Line("SUMMARY:" + EscapeText(e.Summary));
            Line("DESCRIPTION:" + EscapeText(e.Description));
            Line("LOCATION:" + EscapeText(location));
            Line(geo);
            Line("TRANSP:TRANSPARENT");
            if (alarmMinutesBefore is { } m)
            {
                Line("BEGIN:VALARM");
                Line("ACTION:DISPLAY");
                Line("DESCRIPTION:" + EscapeText(e.Summary));
                Line("TRIGGER:" + (m == 0 ? "PT0M" : "-PT" + m.ToString(CultureInfo.InvariantCulture) + "M"));
                Line("END:VALARM");
            }
            Line("END:VEVENT");
        }
        Line("END:VCALENDAR");
        return sb.ToString();
    }

    /// <summary>A date-time in UTC form, "20270621T032105Z" (rounded to the second).</summary>
    public static string Utc(DateTime t) => Utc0(t).ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

    private static DateTime Utc0(DateTime t)
    {
        if (t.Kind == DateTimeKind.Local) t = t.ToUniversalTime();
        var ticks = (long)Math.Round(t.Ticks / (double)TimeSpan.TicksPerSecond) * TimeSpan.TicksPerSecond;
        return new DateTime(ticks, DateTimeKind.Utc);
    }

    /// <summary>A TEXT value escaped per RFC 5545 §3.3.11: "\" → "\\", ";" → "\;", "," → "\,", a line break → "\n".
    /// Other control characters (not allowed in TEXT) are dropped.</summary>
    public static string EscapeText(string text)
    {
        var sb = new StringBuilder(text.Length + 8);
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            switch (c)
            {
                case '\\': sb.Append("\\\\"); break;
                case ';': sb.Append("\\;"); break;
                case ',': sb.Append("\\,"); break;
                case '\r':
                    if (i + 1 < text.Length && text[i + 1] == '\n') i++;
                    sb.Append("\\n");
                    break;
                case '\n': sb.Append("\\n"); break;
                case '\t': sb.Append(' '); break;
                default:
                    if (!char.IsControl(c)) sb.Append(c);
                    break;
            }
        }
        return sb.ToString();
    }

    /// <summary>
    /// Fold one content line (no line break in it) so no line is longer than 75 octets of UTF-8, as RFC 5545 §3.1 says:
    /// a CRLF and a single space are inserted, and the space counts toward the next line's 75. A UTF-8 character (and a
    /// surrogate pair) is never split. The result uses CRLF between the folded parts.
    /// </summary>
    public static string Fold(string line)
    {
        const int Max = 75;
        if (Encoding.UTF8.GetByteCount(line) <= Max) return line;
        var sb = new StringBuilder(line.Length + line.Length / 70 * 3);
        int octets = 0;
        for (int i = 0; i < line.Length; i++)
        {
            int len = char.IsHighSurrogate(line[i]) && i + 1 < line.Length && char.IsLowSurrogate(line[i + 1]) ? 2 : 1;
            int bytes = Encoding.UTF8.GetByteCount(line.AsSpan(i, len));
            if (octets + bytes > Max)
            {
                sb.Append("\r\n ");
                octets = 1;
            }
            sb.Append(line, i, len);
            octets += bytes;
            i += len - 1;
        }
        return sb.ToString();
    }

    /// <summary>Undo <see cref="Fold"/>: join continuation lines (for tests and for reading a file back).</summary>
    public static string Unfold(string text) => text.Replace("\r\n ", "").Replace("\r\n\t", "");

    /// <summary>"58.1975° N, 6.7449° W".</summary>
    public static string LatLonText(double lat, double lon) => string.Create(CultureInfo.InvariantCulture,
        $"{Math.Abs(lat):0.0000}° {(lat < 0 ? "S" : "N")}, {Math.Abs(lon):0.0000}° {(lon < 0 ? "W" : "E")}");

    /// <summary>UIDs written here are ASCII letters, digits, "-", "." and one "@" (no escaping or folding issues).</summary>
    private static void CheckUid(string uid)
    {
        if (string.IsNullOrEmpty(uid) || uid.Length > 200 || uid.Count(c => c == '@') != 1
            || !uid.All(c => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '-' or '.' or '@'))
            throw new ArgumentException("Not a UID for this writer: " + uid, nameof(uid));
    }
}
