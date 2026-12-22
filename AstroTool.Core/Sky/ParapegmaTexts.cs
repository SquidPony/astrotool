using System.Globalization;
using System.Text.RegularExpressions;

namespace AstroTool.Core.Sky;

/// <summary>
/// A dated star phase from an ancient parapegma, with a modern computation of it where one is published.
/// </summary>
/// <param name="Text">The date as the text gives it ("Cancer 27") or as the source reconstructs it.</param>
/// <param name="Authority">Whose entry it is in the compilation ("Euktemon").</param>
/// <param name="DaysFromSolstice">The text's date as days after the June solstice (negative before it).</param>
/// <param name="JulianMonth">The Julian-calendar equivalent the source gives (month, day).</param>
/// <param name="ModernMonth">A published modern computation of the visible phase (month, day), if any.</param>
/// <param name="ModernSunDepressionDeg">The Sun's depression that computation used.</param>
public sealed record ParapegmaTextEntry(string Text, string Authority, int Hip, string StarLabel, StarPhase Phase,
    int DaysFromSolstice, int JulianMonth, int JulianDay, int? ModernMonth, int? ModernDay,
    double? ModernSunDepressionDeg, string Source, string? Note = null)
{
    public string JulianText => Months[JulianMonth - 1] + " " + JulianDay.ToString(CultureInfo.InvariantCulture);
    public string? ModernText => ModernMonth is { } m ? Months[m - 1] + " " + ModernDay!.Value.ToString(CultureInfo.InvariantCulture) : null;
    internal static readonly string[] Months = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];
}

/// <summary>A text entry set against the computed parapegma.</summary>
/// <param name="Computed">The computed phase of the same star and kind nearest the text's date (within 60 days).</param>
/// <param name="ComputedDaysFromSolstice">Its days after the June solstice of the computed year.</param>
/// <param name="Difference">Computed minus text, in days counted from the June solstice; null if none was computed.</param>
/// <param name="JulianDifference">Computed Julian date minus the source's Julian equivalent, in days (meaningful near
/// the source's epoch only: phases drift against the Julian calendar).</param>
public sealed record ParapegmaComparison(ParapegmaTextEntry Entry, StarPhaseEvent? Computed, int? ComputedDaysFromSolstice,
    int? Difference, int? JulianDifference);

/// <summary>
/// Published parapegma dates to compare with, and a reader for dates the user pastes.
/// <para><b>Bundled.</b> Euktemon's entries in the parapegma of Geminus from the morning rising of the Pleiades to the
/// morning rising of the Dog, as Hannah 2018 gives them: the text's sign and day (Aujac 1975's text), its Julian
/// equivalent for Athens in Euktemon's time (with Cancer 1, the solstice, on 28 June and Kallippos's sign lengths:
/// Taurus 32, Gemini 32, Cancer 31, Leo 31 days), and his own computation of the visible phase for Athens, 430 BCE, on a
/// flat horizon by P. V. Neugebauer's method (1925). Source: R. Hannah, "Putting the astronomy back into Greek
/// calendrics: the parapegma of Euktemon", arXiv:1801.05851 (2018), written for a volume in honour of James Evans. Only
/// this stretch of the parapegma is bundled: values were entered only where a citable source was read. Translations of
/// the whole parapegma: Evans &amp; Berggren 2006, Lehoux 2007; Ptolemy's Phaseis is not bundled.</para>
/// </summary>
public static class ParapegmaTexts
{
    public const string HannahSource = "Hannah 2018, arXiv:1801.05851 (Geminus's parapegma, Aujac's text; Julian equivalents and computed dates for Athens, 430 BCE)";

    /// <summary>The bundled entries (see the class summary).</summary>
    public static readonly IReadOnlyList<ParapegmaTextEntry> Euktemon =
    [
        new("Taurus 13", "Euktemon", 17702, "Pleiades (η Tau)", StarPhase.MorningRising, -52, 5, 7, 5, 23, 16, HannahSource,
            "\"Pleiades rise; beginning of summer.\" Hannah: on 7 May the Sun is 9°29′ down when η Tau rises, 52 min before sunrise."),
        new("Taurus 31", "Euktemon", 97649, "Eagle (α Aql)", StarPhase.EveningRising, -34, 5, 25, 5, 25, 7, HannahSource,
            "Hannah: the Sun 7°10′ down; text and computation agree."),
        new("Taurus 32", "Euktemon", 69673, "Arcturus (α Boo)", StarPhase.MorningSetting, -33, 5, 26, 6, 5, 7, HannahSource,
            "Hannah computes ca. 4–5 June; on 26 May the Sun is only 2°08′ down: a true, not a visible, morning setting."),
        new("Taurus 32", "Euktemon", 21421, "Hyades (α Tau)", StarPhase.MorningRising, -33, 5, 26, 6, 4, 11, HannahSource,
            "Hannah: on 26 May the Sun is 6°38′ down, 38 min before sunrise."),
        new("Gemini 24", "Euktemon", 25336, "Orion's shoulder (γ Ori)", StarPhase.MorningRising, -9, 6, 19, 6, 30, 14, HannahSource,
            "Hannah takes the upper shoulder (γ Ori) as seen first; α Ori rises visibly the same day by his computation."),
        new("Cancer 13", "Euktemon", 27366, "All of Orion (κ Ori)", StarPhase.MorningRising, 12, 7, 10, 7, 20, 14, HannahSource,
            "Hannah takes \"all of Orion\" to need the feet, β and κ Ori."),
        new("Cancer 27", "Euktemon", 32349, "Dog (Sirius)", StarPhase.MorningRising, 26, 7, 24, 7, 31, 11, HannahSource,
            "Hannah: on 24 July the Sun is 6°26′ down. Evans & Berggren read the two Dog entries as a first glimpse and an easy sighting."),
        new("Cancer 28", "Euktemon", 97649, "Eagle (α Aql)", StarPhase.MorningSetting, 27, 7, 25, 7, 30, 7, HannahSource,
            "Hannah: on 25 July the Sun is 3°14′ down, 19 min before sunrise."),
        new("Leo 1", "Euktemon", 32349, "Dog (Sirius)", StarPhase.MorningRising, 31, 7, 29, 7, 31, 11, HannahSource,
            "\"The Dog is visible\". Hannah: on 29 July the Sun is 10°21′ down."),
        new("1 Dec (Rehm's reconstruction)", "Euktemon", 32349, "Dog (Sirius)", StarPhase.MorningSetting, 156, 12, 1, 11, 24, 7, HannahSource,
            "Hannah quotes 24 Nov with the Sun 7° down and 29 Nov with 12° (Athens, 430 BCE)."),
    ];

    /// <summary>Set the entries against a computed parapegma.</summary>
    public static IReadOnlyList<ParapegmaComparison> Compare(ParapegmaResult r, IEnumerable<ParapegmaTextEntry> entries)
    {
        var events = r.Events.ToList();
        var list = new List<ParapegmaComparison>();
        foreach (var e in entries)
        {
            StarPhaseEvent? best = null;
            int bestDays = 0;
            foreach (var c in events)
            {
                if (c.Star.Hip != e.Hip || c.Phase != e.Phase) continue;
                int d = r.DaysFromSolstice(c.Time);
                if (Math.Abs(d - e.DaysFromSolstice) > 60) continue;
                if (best == null || Math.Abs(d - e.DaysFromSolstice) < Math.Abs(bestDays - e.DaysFromSolstice)) { best = c; bestDays = d; }
            }
            int? julianDiff = null;
            if (best != null)
            {
                var jd = DayCount.Date(Parapegma.LocalJdn(best.Time, r.Where), CalendarKind.Julian);
                int doyC = DayOfYear(jd.Month, jd.Day), doyT = DayOfYear(e.JulianMonth, e.JulianDay);
                julianDiff = (int)Wrap(doyC - doyT, 365);
            }
            list.Add(new ParapegmaComparison(e, best, best != null ? bestDays : null, best != null ? bestDays - e.DaysFromSolstice : null, julianDiff));
        }
        return list;
    }

    private static int DayOfYear(int month, int day)
    {
        int[] cum = [0, 31, 59, 90, 120, 151, 181, 212, 243, 273, 304, 334];
        return cum[month - 1] + day;
    }

    private static double Wrap(double d, double period)
    {
        d %= period;
        if (d > period / 2) d -= period;
        if (d <= -period / 2) d += period;
        return d;
    }

    // ------------------------------------------------------------------ pasted values

    /// <summary>
    /// Read pasted entries, one per line: star; phase; date. Star: a name from <see cref="Parapegma.Stars"/> (Pleiades,
    /// Dog, Sirius, Arcturus…) or "hip:N" of one of them. Phase: MR, ER, MS, ES (or "morning rising", "evening
    /// setting"…). Date: a sign and day ("Cancer 27": days after the Sun's ingress, Cancer 1 = the solstice), days from
    /// the June solstice ("+26", "-52"), or a Julian date ("24 Jul", "Jul 24"), which is turned into days from the
    /// solstice with Cancer 1 on <paramref name="solsticeJulianMonth"/>/<paramref name="solsticeJulianDay"/>. Sign days
    /// use 30-day signs from the solstice unless the computed parapegma is given, whose own ingresses are then used.
    /// Lines starting with # are skipped. Returns the entries and a message for each line not understood.
    /// </summary>
    public static (List<ParapegmaTextEntry> Entries, List<string> Errors) Parse(string text, ParapegmaResult? computed = null,
        int solsticeJulianMonth = 6, int solsticeJulianDay = 28)
    {
        var entries = new List<ParapegmaTextEntry>();
        var errors = new List<string>();
        int n = 0;
        foreach (var raw in text.Split('\n'))
        {
            n++;
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var parts = line.Split([';', '\t', '|'], StringSplitOptions.TrimEntries);
            if (parts.Length < 3) { errors.Add($"Line {n}: expected star; phase; date"); continue; }
            var star = FindStar(parts[0]);
            if (star == null) { errors.Add($"Line {n}: star \"{parts[0]}\" is not one of the parapegma stars"); continue; }
            var phase = ParsePhase(parts[1]);
            if (phase == null) { errors.Add($"Line {n}: phase \"{parts[1]}\" not understood (MR, ER, MS, ES)"); continue; }
            var date = parts[2];
            int? days = null;
            int jm = 0, jdd = 0;
            if (ParseSignDay(date) is { } sd)
            {
                days = SignDayToSolsticeDays(sd.Sign, sd.Day, computed);
            }
            else if (Regex.Match(date, @"^([+\-−]?\d{1,3})$") is { Success: true } m)
            {
                days = int.Parse(m.Groups[1].Value.Replace('−', '-'), CultureInfo.InvariantCulture);
            }
            else if (ParseJulian(date) is { } jdate)
            {
                (jm, jdd) = jdate;
                days = (int)Wrap(DayOfYear(jm, jdd) - DayOfYear(solsticeJulianMonth, solsticeJulianDay), 365);
            }
            if (days == null) { errors.Add($"Line {n}: date \"{date}\" not understood (Cancer 27, +26 or 24 Jul)"); continue; }
            if (jm == 0)
            {
                // Julian equivalent with the stated solstice date, for display only.
                int doy = (int)(((DayOfYear(solsticeJulianMonth, solsticeJulianDay) - 1 + days.Value) % 365 + 365) % 365) + 1;
                (jm, jdd) = FromDayOfYear(doy);
            }
            entries.Add(new ParapegmaTextEntry(date, "pasted", star.Hip, star.Name, phase.Value, days.Value, jm, jdd,
                null, null, null, "pasted by the user", parts.Length > 3 ? string.Join("; ", parts.Skip(3)) : null));
        }
        return (entries, errors);
    }

    private static (int, int) FromDayOfYear(int doy)
    {
        int[] len = [31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31];
        int m = 0;
        while (m < 11 && doy > len[m]) { doy -= len[m]; m++; }
        return (m + 1, doy);
    }

    private static int SignDayToSolsticeDays(int sign, int day, ParapegmaResult? computed)
    {
        int k = ((sign - 3) % 12 + 12) % 12; // signs after Cancer
        if (computed != null)
        {
            var ing = k == 0 ? computed.Start : TimeJumps.SunAtLongitude(sign * 30, computed.Start, true);
            int d = (int)(Parapegma.LocalJdn(ing, computed.Where) - Parapegma.LocalJdn(computed.Start, computed.Where)) + day - 1;
            if (d > 182) d -= (int)Math.Round(computed.End - computed.Start);
            return d;
        }
        int days = k * 30 + day - 1;
        return days > 182 ? days - 365 : days;
    }

    internal static ParapegmaStar? FindStar(string s)
    {
        s = s.Trim();
        if (s.StartsWith("hip:", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(s[4..], NumberStyles.Integer, CultureInfo.InvariantCulture, out int hip))
            return Parapegma.StarByHip(hip);
        foreach (var p in Parapegma.Stars)
            if (p.Name.Equals(s, StringComparison.OrdinalIgnoreCase) || p.Greek.Equals(s, StringComparison.OrdinalIgnoreCase))
                return p;
        // A proper name or alias inside the description: "Sirius", "Aldebaran", "Vega", "Dog".
        foreach (var p in Parapegma.Stars)
            if (Regex.IsMatch(p.Name + " " + p.Stars, $@"\b{Regex.Escape(s)}\b", RegexOptions.IgnoreCase))
                return p;
        return null;
    }

    internal static StarPhase? ParsePhase(string s)
    {
        s = Regex.Replace(s.Trim().ToLowerInvariant(), @"\s+", " ");
        return s switch
        {
            "mr" or "morning rising" or "heliacal rising" or "rises in the morning" => StarPhase.MorningRising,
            "er" or "evening rising" or "acronychal rising" or "rises in the evening" => StarPhase.EveningRising,
            "ms" or "morning setting" or "cosmical setting" or "sets in the morning" or "sets at dawn" => StarPhase.MorningSetting,
            "es" or "el" or "evening setting" or "heliacal setting" or "sets in the evening" => StarPhase.EveningSetting,
            _ => null,
        };
    }

    private static (int Sign, int Day)? ParseSignDay(string s)
    {
        var m = Regex.Match(s.Trim(), @"^([A-Za-z]+)\s+(\d{1,2})$");
        if (!m.Success) return null;
        string w = m.Groups[1].Value;
        for (int i = 0; i < 12; i++)
            if (Parapegma.Signs[i].StartsWith(w, StringComparison.OrdinalIgnoreCase) && w.Length >= 3
                || (i == 7 && w.Equals("Scorpio", StringComparison.OrdinalIgnoreCase))
                || (i == 9 && w.Equals("Capricorn", StringComparison.OrdinalIgnoreCase)))
            {
                int day = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                return day is >= 1 and <= 32 ? (i, day) : null;
            }
        return null;
    }

    private static (int Month, int Day)? ParseJulian(string s)
    {
        s = s.Trim();
        var a = Regex.Match(s, @"^(\d{1,2})\s+([A-Za-z]{3,})\.?$");
        var b = Regex.Match(s, @"^([A-Za-z]{3,})\.?\s+(\d{1,2})$");
        var c = Regex.Match(s, @"^(\d{1,2})-(\d{1,2})$");
        int month, day;
        if (a.Success) { month = MonthOf(a.Groups[2].Value); day = int.Parse(a.Groups[1].Value, CultureInfo.InvariantCulture); }
        else if (b.Success) { month = MonthOf(b.Groups[1].Value); day = int.Parse(b.Groups[2].Value, CultureInfo.InvariantCulture); }
        else if (c.Success) { month = int.Parse(c.Groups[1].Value, CultureInfo.InvariantCulture); day = int.Parse(c.Groups[2].Value, CultureInfo.InvariantCulture); }
        else return null;
        if (month is < 1 or > 12) return null;
        int[] len = [31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31];
        return day >= 1 && day <= len[month - 1] ? (month, day) : null;
    }

    private static int MonthOf(string w)
    {
        for (int i = 0; i < 12; i++)
            if (w.StartsWith(ParapegmaTextEntry.Months[i], StringComparison.OrdinalIgnoreCase)) return i + 1;
        return 0;
    }
}
