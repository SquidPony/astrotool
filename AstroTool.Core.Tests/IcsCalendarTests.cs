using System.Text;
using AstroTool.Core.Services;
using Xunit;

namespace AstroTool.Core.Tests;

/// <summary>The iCalendar writer against RFC 5545: escaping (§3.3.11), folding at 75 octets (§3.1), CRLF, UTC times
/// (§3.3.5 form #2), the VCALENDAR properties and the alarm.</summary>
public class IcsCalendarTests
{
    private static readonly DateTime Stamp = new(2026, 12, 18, 9, 30, 0, DateTimeKind.Utc);

    [Fact]
    public void Text_is_escaped_as_RFC5545_says()
    {
        Assert.Equal(@"a\,b\;c\\d\ne\nf", IcsCalendar.EscapeText("a,b;c\\d\ne\r\nf"));
        Assert.Equal("az 49.8° — Callanish", IcsCalendar.EscapeText("az 49.8° — Callanish"));
        Assert.Equal("ab", IcsCalendar.EscapeText("a\u0007b")); // control characters are not allowed in TEXT
        Assert.Equal("Colon: kept", IcsCalendar.EscapeText("Colon: kept")); // a colon needs no escape in a value
    }

    [Fact]
    public void Long_lines_fold_at_75_octets_and_unfold_to_the_same_text()
    {
        string line = "DESCRIPTION:" + new string('x', 200);
        string folded = IcsCalendar.Fold(line);
        var parts = folded.Split("\r\n");
        Assert.True(parts.Length >= 3);
        Assert.All(parts, p => Assert.InRange(Encoding.UTF8.GetByteCount(p), 1, 75));
        Assert.Equal(75, Encoding.UTF8.GetByteCount(parts[0]));
        Assert.All(parts.Skip(1), p => Assert.StartsWith(" ", p));
        Assert.Equal(line, IcsCalendar.Unfold(folded));
        Assert.Equal("SUMMARY:short", IcsCalendar.Fold("SUMMARY:short"));
    }

    [Fact]
    public void Folding_never_splits_a_UTF8_character()
    {
        // ° is 2 octets, — is 3, the emoji is a surrogate pair of 4: put them where a naive 75-octet cut would land.
        string line = "SUMMARY:" + string.Concat(Enumerable.Repeat("ab°—🌕", 40));
        string folded = IcsCalendar.Fold(line);
        foreach (var p in folded.Split("\r\n"))
        {
            var bytes = Encoding.UTF8.GetBytes(p);
            Assert.True(bytes.Length <= 75);
            // Strict decoding of each physical line alone: a split character would throw.
            var strict = new UTF8Encoding(false, throwOnInvalidBytes: true);
            Assert.Equal(p, strict.GetString(bytes));
        }
        Assert.Equal(line, IcsCalendar.Unfold(folded));
    }

    [Fact]
    public void Times_are_UTC_with_Z_rounded_to_the_second()
    {
        Assert.Equal("20270621T032105Z", IcsCalendar.Utc(new DateTime(2027, 6, 21, 3, 21, 4, 600, DateTimeKind.Utc)));
        Assert.Equal("20271231T235959Z", IcsCalendar.Utc(new DateTime(2027, 12, 31, 23, 59, 59, 200, DateTimeKind.Utc)));
    }

    private static string Sample(int? alarm) => IcsCalendar.Write("AstroTool: Callanish; test", new IcsPlace("Callanish, Lewis", 58.1975, -6.7449),
        new[]
        {
            new IcsEvent("sun-rise-jun-solstice-20270621-n58p1975-w6p7449@astrotool", new DateTime(2027, 6, 21, 3, 21, 5, DateTimeKind.Utc), null,
                "June solstice sunrise, az 41.2° — Callanish", "Sunrise at Callanish\nAzimuth 41.23°, first gleam; skyline 0.85° ± 0.10°, from terrain model: Copernicus GLO-30 (DSM)"),
            new IcsEvent("lunar-eclipse-20281231-n58p1975-w6p7449@astrotool", new DateTime(2028, 12, 31, 14, 0, 0, DateTimeKind.Utc),
                new DateTime(2028, 12, 31, 19, 0, 0, DateTimeKind.Utc), "Total lunar eclipse — Callanish", "Contacts…"),
        }, Stamp, alarm);

    [Fact]
    public void Calendar_has_the_required_properties_CRLF_lines_and_UTC_starts()
    {
        string ics = Sample(null);
        Assert.StartsWith("BEGIN:VCALENDAR\r\nPRODID:" + IcsCalendar.ProductId + "\r\nVERSION:2.0\r\nCALSCALE:GREGORIAN\r\n", ics);
        Assert.EndsWith("END:VCALENDAR\r\n", ics);
        Assert.DoesNotContain("\r\r", ics);
        Assert.Equal(ics.Count(c => c == '\n'), ics.Split("\r\n").Length - 1); // every LF is part of a CRLF
        Assert.All(ics.Split("\r\n"), l => Assert.True(Encoding.UTF8.GetByteCount(l) <= 75, l));
        var lines = IcsCalendar.Unfold(ics).Split("\r\n");
        Assert.Equal(2, lines.Count(l => l == "BEGIN:VEVENT"));
        Assert.Equal(2, lines.Count(l => l == "DTSTAMP:20261218T093000Z"));
        Assert.Contains("DTSTART:20270621T032105Z", lines);
        Assert.Contains("DTEND:20281231T190000Z", lines);
        Assert.Single(lines, l => l.StartsWith("DTEND:", StringComparison.Ordinal)); // an instant has none
        Assert.All(lines.Where(l => l.StartsWith("DTSTART", StringComparison.Ordinal)), l => Assert.Matches(@"^DTSTART:\d{8}T\d{6}Z$", l));
        Assert.Contains("UID:sun-rise-jun-solstice-20270621-n58p1975-w6p7449@astrotool", lines);
        Assert.Contains("GEO:58.197500;-6.744900", lines);
        Assert.Contains(@"LOCATION:Callanish\, Lewis (58.1975° N\, 6.7449° W)", lines);
        Assert.Contains(@"X-WR-CALNAME:AstroTool: Callanish\; test", lines);
        Assert.Contains(lines, l => l.StartsWith(@"DESCRIPTION:Sunrise at Callanish\nAzimuth 41.23°\, first gleam\; skyline", StringComparison.Ordinal));
        // SEQUENCE: whole minutes since 2026-01-01 UTC, so a later export outranks an earlier one.
        Assert.Contains("SEQUENCE:" + (long)(Stamp - new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMinutes, lines);
        Assert.DoesNotContain("BEGIN:VALARM", lines);
    }

    [Fact]
    public void An_alarm_is_added_to_each_event_when_asked()
    {
        var lines = IcsCalendar.Unfold(Sample(60)).Split("\r\n").ToList();
        Assert.Equal(2, lines.Count(l => l == "BEGIN:VALARM"));
        Assert.Equal(2, lines.Count(l => l == "TRIGGER:-PT60M"));
        Assert.Equal(2, lines.Count(l => l == "ACTION:DISPLAY"));
        int a = lines.IndexOf("BEGIN:VALARM");
        Assert.StartsWith("DESCRIPTION:", lines[a + 2]); // DISPLAY alarms need a DESCRIPTION
        Assert.Equal("END:VALARM", lines[a + 4]);
        Assert.Equal("END:VEVENT", lines[a + 5]);
    }

    [Fact]
    public void Bad_uids_and_alarms_are_refused()
    {
        var place = new IcsPlace("x", 0, 0);
        var t = new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.Throws<ArgumentException>(() => IcsCalendar.Write("c", place, new[] { new IcsEvent("no-at-sign", t, null, "s", "d") }, Stamp));
        Assert.Throws<ArgumentException>(() => IcsCalendar.Write("c", place, new[] { new IcsEvent("a b@c", t, null, "s", "d") }, Stamp));
        Assert.Throws<ArgumentOutOfRangeException>(() => IcsCalendar.Write("c", place, Array.Empty<IcsEvent>(), Stamp, -5));
    }

    [Fact]
    public void Ics_is_an_export_kind_with_the_calendar_MIME_type()
    {
        Assert.Equal("text/calendar", ExportFiles.Kinds["ics"]);
        Assert.Equal("astrotool-export-site-events.ics", ExportFiles.FileName("site-events", "ics"));
    }
}
