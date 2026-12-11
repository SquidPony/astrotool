using System.Globalization;
using System.Text.RegularExpressions;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>
/// One line of a text compared with the computation. <see cref="Delta"/> and <see cref="DayDelta"/> are text − computed.
/// <see cref="Note"/> carries why a line was not understood or found.
/// </summary>
public sealed record TextCompareRow(int Line, string Input, string Kind, string What, string? TextValue, string? Computed,
    double? Delta, string Unit, int? DayDelta, string? Note);

/// <summary>Per kind of value: count, mean and rms of text − computed, and how many have the same day.</summary>
/// <param name="SameDayCount">Values whose day agrees (or has no day), and <paramref name="SameDayRms"/> over them: a day off
/// usually means a value near 0 changed sides or the month began a day apart, which swamps the rms.</param>
public sealed record TextCompareStat(string Kind, string Unit, int Count, double Mean, double Rms, int SameDay, int DayCount,
    int SameDayCount, double SameDayRms);

/// <summary>
/// "Compare with a text": a text's own values typed one per line, each beside what the app computes for the same month or
/// day at the place (Babylon by default). The line format (case and accents optional; a line starting with #, or the rest of a line after " # " or "//", is a comment):
/// <code>
/// XII2 175 NAN 11            Lunar Six: month, SE year, name (NAN ŠÚ na ME GE₆ KUR), [day], value in UŠ
/// I 176 ŠÚ 14 4;10           sexagesimal 4;10 = 4⅙; 1,20 = 80; or a decimal 4.17
/// VII 175 ŠÚ+na 23           sums ŠÚ+na, ME+GE₆
/// VIII 123 12 Jupiter Γ      planet phenomenon on a day: Γ Φ Θ Ψ Ω Ξ Σ (or Gamma, Phi, Theta, Psi, Omega, Xi, Sigma)
/// IV 120 14 Venus below β Gem 2 fingers     passage by a Normal Star: above/below, the star, [distance: 1 cubit 4 fingers, 1c 4f]
/// XII2 175 15 lunar eclipse 8 fingers 64 before sunrise     eclipse: lunar/solar, [n fingers], [onset: n after/before sunset/sunrise]
/// </code>
/// Months: I–XII, with 2, ₂ or b for the second (intercalary) month; years SE (with or without "SE").
/// </summary>
public static partial class GoalYear
{
    private static readonly string[] RomanMonths = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI", "XII" };

    /// <summary>Compare every line of <paramref name="text"/>. CPU-bound: off the UI thread.</summary>
    public static List<TextCompareRow> CompareText(string text, GeoLocation where, BabylonianCalendar cal,
        PlanetPhenomenaOptions? phenomena = null, CubitMeasure? cubit = null, Action<double>? progress = null, CancellationToken ct = default)
    {
        phenomena ??= new PlanetPhenomenaOptions();
        cubit ??= CubitMeasure.Empirical;
        var lines = text.Replace("\r", "").Split('\n');
        var rows = new List<TextCompareRow>();
        var months = new Dictionary<long, GoalYearMonthSix?>();
        for (int i = 0; i < lines.Length; i++)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Invoke((double)i / Math.Max(1, lines.Length));
            // Comments: a line starting with #, or anything after " # " or "//" ("#12" names a Normal Star).
            string line = lines[i].Trim();
            if (line.StartsWith('#')) continue;
            foreach (var mark in new[] { " # ", "//" })
                if (line.IndexOf(mark, StringComparison.Ordinal) is int c and >= 0) line = line[..c].Trim();
            if (line.Length == 0) continue;
            try
            {
                rows.Add(CompareLine(i + 1, line, where, cal, phenomena, cubit, months, ct));
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                rows.Add(new TextCompareRow(i + 1, line, "?", "", null, null, null, "", null, "Could not compute: " + ex.Message));
            }
        }
        progress?.Invoke(1);
        return rows;
    }

    public static List<TextCompareStat> CompareStats(IEnumerable<TextCompareRow> rows) =>
        rows.Where(r => r.Note == null || r.Delta != null || r.DayDelta != null).GroupBy(r => (r.Kind, r.Unit))
            .Select(g =>
            {
                var d = g.Where(r => r.Delta != null).Select(r => r.Delta!.Value).ToList();
                var days = g.Where(r => r.DayDelta != null).ToList();
                var same = g.Where(r => r.Delta != null && (r.DayDelta ?? 0) == 0).Select(r => r.Delta!.Value).ToList();
                return new TextCompareStat(g.Key.Kind, g.Key.Unit, d.Count, d.Count > 0 ? d.Average() : 0,
                    d.Count > 0 ? Math.Sqrt(d.Average(x => x * x)) : 0, days.Count(r => r.DayDelta == 0), days.Count,
                    same.Count, same.Count > 0 ? Math.Sqrt(same.Average(x => x * x)) : 0);
            })
            .Where(s => s.Count > 0 || s.DayCount > 0).ToList();

    private static TextCompareRow CompareLine(int no, string line, GeoLocation where, BabylonianCalendar cal,
        PlanetPhenomenaOptions phenomena, CubitMeasure cubit, Dictionary<long, GoalYearMonthSix?> months, CancellationToken ct)
    {
        TextCompareRow Bad(string why) => new(no, line, "?", "", null, null, null, "", null, why);
        var tok = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries).ToList();
        if (tok.Count < 3) return Bad("Too short: month, year and what are needed.");
        if (ParseMonth(tok[0]) is not { } mo) return Bad($"\"{tok[0]}\" is not a month (I–XII, XII2 for the second Addaru).");
        int at = 1;
        if (tok[at].Equals("SE", StringComparison.OrdinalIgnoreCase)) at++;
        if (at >= tok.Count || !int.TryParse(tok[at].TrimStart('S', 'E', 's', 'e'), NumberStyles.AllowLeadingSign, Inv, out int se))
            return Bad("No SE year after the month.");
        at++;
        var rest = tok.Skip(at).ToList();
        if (rest.Count == 0) return Bad("Nothing after the year.");
        if (mo.Intercalary && BabylonianCalendar.YearInfo(se).IntercalaryAfter != mo.Month)
            return Bad($"SE {se} has no month {RomanMonths[mo.Month - 1]}₂ in the calendar used here.");
        long k = BabylonianCalendar.MonthLunation(se, mo.Month, mo.Intercalary);
        string monthLabel = MonthLabel(k);

        GoalYearMonthSix? Month(long kk)
        {
            if (!months.TryGetValue(kk, out var m)) months[kk] = m = ComputeMonth(kk, where, cal, null, ct);
            return m;
        }

        // ---- Lunar Six and sums: month year NAME [day] value
        if (SixName(rest[0]) is { } six)
        {
            if (rest.Count < 2) return Bad("No value after " + six + ".");
            int? day = null;
            string valueTok = rest[^1];
            if (rest.Count >= 3)
            {
                if (!int.TryParse(rest[1], NumberStyles.None, Inv, out int dd)) return Bad($"\"{rest[1]}\" is not a day.");
                day = dd;
            }
            if (ParseSexagesimal(valueTok) is not { } v) return Bad($"\"{valueTok}\" is not a value in UŠ (4;10, 1,20 or 4.17).");
            var m = Month(k);
            if (m == null) return Bad("The calendar has no such month here.");
            if (six is "ŠÚ+na" or "ME+GE₆")
            {
                double? c = six == "ŠÚ+na" ? m.SuNa : m.MeGe6;
                return new TextCompareRow(no, line, "Sums", $"{monthLabel} {six}", Sexa(v), c is { } cc ? Sexa(cc) : "—",
                    c is { } c2 ? v - c2 : null, "UŠ", null, c == null ? "Not computed for this month (Moon not seen)." : null);
            }
            var cv = m.Get(six);
            if (cv == null)
                return new TextCompareRow(no, line, "Lunar Six", $"{monthLabel} {six}", Cell(day, v), "—", null, "UŠ", null, "Not computed for this month (Moon not seen then).");
            return new TextCompareRow(no, line, "Lunar Six", $"{monthLabel} {six}", Cell(day, v), Cell(cv.Day, cv.Us), v - cv.Us, "UŠ",
                day is { } d1 && cv.Day is { } d2 ? d1 - d2 : null, null);
        }

        // ---- events on a day: month year day ...
        if (!int.TryParse(rest[0], NumberStyles.None, Inv, out int textDay) || textDay is < 1 or > 30)
            return Bad($"\"{rest[0]}\" is neither a Lunar Six name nor a day (1–30).");
        if (rest.Count < 2) return Bad("Nothing after the day.");
        var ms = cal.MonthOf(k, ct);
        if (ms == null) return Bad("The calendar has no such month here.");
        double textStart = ms.Sighting.SunEvent.Ut + (textDay - 1);   // the sunset that begins the text's day
        string textDate = $"{textDay} {monthLabel}";

        int? DayDiff(SkyTime t)
        {
            var d = cal.DateOf(t, ct);
            return d == null ? null : (int)Math.Round(textStart - d.DayStart.Ut);
        }
        string DateText(SkyTime t) => cal.DateOf(t, ct)?.Short ?? "—";

        // Eclipses.
        string w1 = Fold(rest[1]);
        if (w1 is "lunar" or "solar" or "moon" or "sun")
        {
            bool solar = w1 is "solar" or "sun";
            var words = rest.Skip(2).Where(t => Fold(t) != "eclipse").ToList();
            var found = HistoricalEclipses.Find(where, new SkyTime(textStart - 20), new SkyTime(textStart + 21), solar, !solar, null, ct)
                .OrderBy(e => e is HistoricalLunarEclipse { Kind: EclipseKind.Penumbral } ? 1 : 0)   // umbral first: the texts' eclipses
                .ThenBy(e => Math.Abs(e.Greatest.Ut - textStart)).FirstOrDefault();
            string what = (solar ? "Solar" : "Lunar") + " eclipse " + textDate;
            if (found == null) return new TextCompareRow(no, line, "Eclipse day", what, textDate, "no eclipse within 20 days", null, "d", null, "No eclipse found.");
            var date = DateOfEclipse(found, where, cal, ct);
            int? dd = date == null ? null : (int)Math.Round(textStart - date.DayStart.Ut);
            var parsed = ParseEclipseWords(words);
            if (parsed.Error != null) return Bad(parsed.Error);
            // One row: the day, then the fingers and the onset where the text gives them (as extra rows would hide the link).
            string comp = $"{date?.Short ?? "—"}, {EclipseText(found)}";
            double? dFingers = parsed.Fingers is { } f ? f - Fingers(found) : null;
            double? dOnset = null;
            string? onsetText = null;
            if (parsed.OnsetUs is { } us && parsed.Reference is { } rf)
            {
                double? cu = UsFrom(Onset(found), rf, where);
                if (cu is { } c) { dOnset = us - c; onsetText = $"onset {c.ToString("F0", Inv)} UŠ {RefText(rf)}"; }
            }
            string textVal = textDate + (parsed.Fingers is { } f2 ? $", {f2.ToString("0.#", Inv)} fingers" : "")
                + (parsed.OnsetUs is { } u2 && parsed.Reference is { } r2 ? $", {u2.ToString("0.#", Inv)} UŠ {RefText(r2)}" : "");
            string compVal = comp + (found is HistoricalSolarEclipse { Nominal.Seen: SiteSolarType.Total or SiteSolarType.Annular } ? $" ({Fingers(found).ToString("F1", Inv)} fingers)" : "")
                + (onsetText != null ? ", " + onsetText : "");
            // Δ: the onset in UŠ when given, else the fingers.
            if (dOnset != null)
                return new TextCompareRow(no, line, "Eclipse onset", what, textVal, compVal, dOnset, "UŠ", dd,
                    dFingers is { } df ? $"Fingers text − computed {df.ToString("+0.0;−0.0;0.0", Inv)}." : null);
            if (dFingers != null)
                return new TextCompareRow(no, line, "Eclipse fingers", what, textVal, compVal, dFingers, "fingers", dd, null);
            return new TextCompareRow(no, line, "Eclipse day", what, textVal, compVal, null, "d", dd, null);
        }

        // Planets.
        if (PlanetOf(rest[1]) is not { } planet) return Bad($"\"{rest[1]}\" is not a planet, \"lunar\" or \"solar\".");
        if (rest.Count < 3) return Bad("Nothing after the planet.");
        if (PhaseOf(planet, rest[2]) is { } phase)
        {
            var list = PlanetPhenomena.Find(planet, where, new SkyTime(textStart - 80), new SkyTime(textStart + 81), phenomena with { Conjunctions = false }, null, ct)
                .Where(p => p.Kind == phase && !p.Missing).OrderBy(p => Math.Abs(p.Time.Ut - textStart)).ToList();
            string what = $"{planet} {PlanetPhenomena.Letter(planet, phase)} {textDate}";
            if (list.Count == 0) return new TextCompareRow(no, line, "Phenomenon day", what, textDate, "none within 80 days", null, "d", null, "Not found near that date.");
            var p = list[0];
            return new TextCompareRow(no, line, "Phenomenon day", what, textDate, DateText(p.Time), null, "d", DayDiff(p.Time), null);
        }
        string dir = Fold(rest[2]);
        if (dir is "above" or "below")
        {
            var (starTokens, distDeg, distError) = SplitDistance(rest.Skip(3).ToList(), cubit);
            if (distError != null) return Bad(distError);
            if (starTokens.Count == 0) return Bad("No star after " + dir + ".");
            var star = FindNormalStar(string.Join(' ', starTokens));
            if (star == null) return Bad($"\"{string.Join(' ', starTokens)}\" is not a Normal Star (try β Gem, η Psc, or its number #12).");
            var target = ApproachTarget.For(star);
            if (target == null) return Bad("That star is missing from the catalogue.");
            var mover = CloseApproaches.Movers.First(m => m.Body == planet);
            var options = new ApproachOptions(ApproachMode.EclipticLongitude, false, 15, -6);
            var found = CloseApproaches.Find(mover, new[] { target }, where, new SkyTime(textStart - 40), new SkyTime(textStart + 41), options, null, ct)
                .OrderBy(e => Math.Abs(e.Time.Ut - textStart)).FirstOrDefault();
            string what = $"{planet} {dir} {star.Identification} {textDate}";
            if (found == null) return new TextCompareRow(no, line, "Passage day", what, textDate, "no passage within 40 days", null, "d", null, "Not found near that date.");
            double compFingers = found.DLatDeg / cubit.DegreesPerFinger;
            string compVal = $"{DateText(found.Time)}, {(found.DLatDeg >= 0 ? "above" : "below")} {cubit.Format(found.DLatDeg)} ({Math.Abs(compFingers).ToString("F1", Inv)} fingers)";
            if (distDeg is { } dist)
            {
                double textFingers = (dir == "above" ? 1 : -1) * dist / cubit.DegreesPerFinger;
                return new TextCompareRow(no, line, "Passage distance", what, $"{textDate}, {dir} {cubit.Format(dist)}", compVal,
                    textFingers - compFingers, "fingers", DayDiff(found.Time), $"+ = the text has the planet further north. Cubit {cubit.Name}.");
            }
            return new TextCompareRow(no, line, "Passage day", what, $"{textDate}, {dir}", compVal, null, "d", DayDiff(found.Time),
                (dir == "above") == (found.DLatDeg >= 0) ? null : "The text and the computation put the planet on opposite sides.");
        }
        return Bad($"\"{rest[2]}\" is neither a phenomenon (Γ Φ Θ Ψ Ω Ξ Σ) nor above/below.");
    }

    // ---------------------------------------------------------------- parsing helpers

    private static (int Month, bool Intercalary)? ParseMonth(string s)
    {
        s = s.Trim().TrimEnd('.');
        bool inter = false;
        if (s.EndsWith("₂") || s.EndsWith("2") || s.EndsWith("b") || s.EndsWith("B")) { inter = true; s = s[..^1]; }
        int i = Array.FindIndex(RomanMonths, r => r.Equals(s, StringComparison.OrdinalIgnoreCase));
        if (i < 0) return null;
        return (i + 1, inter);
    }

    // "NA" in capitals is the first-crescent interval (as the Lunar Six card and Sachs–Hunger label it); only lower or
    // mixed case "na" is the full-moon one. Everything else is case-blind.
    private static string? SixName(string s) => s.Trim() == "NA" ? "NAN" : Fold(s) switch
    {
        "nan" or "na1" => "NAN",
        "su" or "shu" => "ŠÚ",
        "na" => "na",
        "me" => "ME",
        "ge6" or "gi6" or "ge" => "GE₆",
        "kur" => "KUR",
        "su+na" or "shu+na" => "ŠÚ+na",
        "me+ge6" or "me+gi6" => "ME+GE₆",
        _ => null,
    };

    /// <summary>Lower case, accents and subscripts plain: "ŠÚ" → "su", "GE₆" → "ge6".</summary>
    private static string Fold(string s)
    {
        var b = new System.Text.StringBuilder();
        foreach (char ch in s.Normalize(System.Text.NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            b.Append(ch switch { >= '₀' and <= '₉' => (char)('0' + (ch - '₀')), _ => char.ToLowerInvariant(ch) });
        }
        return b.ToString().Replace("š", "s");
    }

    /// <summary>"4;10" → 4.1667, "1,20" → 80, "1,20;30" → 80.5, "4.17" → 4.17, "½" → 0.5. Null if not a number.</summary>
    public static double? ParseSexagesimal(string s)
    {
        s = s.Trim().Replace("½", ";30").Replace("⅓", ";20").Replace("⅔", ";40");
        if (s.StartsWith(";")) s = "0" + s;
        bool neg = s.StartsWith("-") || s.StartsWith("−");
        if (neg) s = s[1..];
        if (Regex.IsMatch(s, @"^\d+(\.\d+)?$")) return (neg ? -1 : 1) * double.Parse(s, Inv);
        var m = Regex.Match(s, @"^(\d+(?:,\d+)*)(?:;(\d+(?:,\d+)*))?$");
        if (!m.Success) return null;
        double v = 0;
        foreach (var p in m.Groups[1].Value.Split(',')) v = v * 60 + int.Parse(p, Inv);
        if (m.Groups[2].Success)
        {
            double f = 1.0 / 60;
            foreach (var p in m.Groups[2].Value.Split(',')) { v += int.Parse(p, Inv) * f; f /= 60; }
        }
        return (neg ? -1 : 1) * v;
    }

    private static string Sexa(double us)
    {
        double a = Math.Abs(us);
        int whole = (int)Math.Floor(a), sixt = (int)Math.Round((a - whole) * 60);
        if (sixt == 60) { whole++; sixt = 0; }
        return (us < 0 ? "−" : "") + whole.ToString(Inv) + (sixt == 0 ? "" : ";" + sixt.ToString("00", Inv)) + $" ({us.ToString("F2", Inv)})";
    }

    private static string Cell(int? day, double us) => (day is { } d ? d.ToString(Inv) + ": " : "") + Sexa(us);

    private static Body? PlanetOf(string s) => Fold(s) switch
    {
        "jupiter" => Body.Jupiter,
        "venus" => Body.Venus,
        "mercury" => Body.Mercury,
        "saturn" => Body.Saturn,
        "mars" => Body.Mars,
        _ => null,
    };

    private static PlanetPhase? PhaseOf(Body planet, string s)
    {
        bool inner = PlanetPhenomena.IsInner(planet);
        return s switch
        {
            "Γ" or "γ" => PlanetPhase.FirstMorning,
            "Φ" or "φ" => PlanetPhase.FirstStation,
            "Θ" or "θ" => inner ? null : PlanetPhase.AcronychalRising,
            "Ψ" or "ψ" => PlanetPhase.SecondStation,
            "Ω" or "ω" => PlanetPhase.LastEvening,
            "Ξ" or "ξ" => inner ? PlanetPhase.FirstEvening : null,
            "Σ" or "σ" => inner ? PlanetPhase.LastMorning : null,
            _ => Fold(s) switch
            {
                "gamma" => PlanetPhase.FirstMorning,
                "phi" => PlanetPhase.FirstStation,
                "theta" => inner ? null : PlanetPhase.AcronychalRising,
                "psi" => PlanetPhase.SecondStation,
                "omega" => PlanetPhase.LastEvening,
                "xi" => inner ? PlanetPhase.FirstEvening : null,
                "sigma" => inner ? PlanetPhase.LastMorning : null,
                _ => null,
            },
        };
    }

    private enum OnsetRef { AfterSunset, BeforeSunrise, AfterSunrise, BeforeSunset }

    private static string RefText(OnsetRef r) => r switch
    {
        OnsetRef.AfterSunset => "after sunset",
        OnsetRef.BeforeSunrise => "before sunrise",
        OnsetRef.AfterSunrise => "after sunrise",
        _ => "before sunset",
    };

    private static (double? Fingers, double? OnsetUs, OnsetRef? Reference, string? Error) ParseEclipseWords(List<string> words)
    {
        double? fingers = null, onset = null;
        OnsetRef? rf = null;
        for (int i = 0; i < words.Count; i++)
        {
            string w = Fold(words[i]);
            if (w is "total" or "complete") { fingers ??= 12; continue; }
            if (ParseSexagesimal(words[i]) is not { } v)
            {
                if (w is "f" or "fingers" or "finger" or "us" or "after" or "before" or "sunset" or "sunrise") continue;
                return (null, null, null, $"\"{words[i]}\" is not understood in an eclipse line (n fingers, n after sunset).");
            }
            string next = i + 1 < words.Count ? Fold(words[i + 1]) : "";
            if (next is "f" or "finger" or "fingers") { fingers = v; i++; continue; }
            int j = i + 1;
            if (next == "us") j++;
            string a = j < words.Count ? Fold(words[j]) : "", b = j + 1 < words.Count ? Fold(words[j + 1]) : "";
            OnsetRef? r = (a, b) switch
            {
                ("after", "sunset") => OnsetRef.AfterSunset,
                ("before", "sunrise") => OnsetRef.BeforeSunrise,
                ("after", "sunrise") => OnsetRef.AfterSunrise,
                ("before", "sunset") => OnsetRef.BeforeSunset,
                _ => null,
            };
            if (r == null) return (null, null, null, $"After \"{words[i]}\" write \"fingers\" or \"after sunset\", \"before sunrise\", \"after sunrise\", \"before sunset\".");
            (onset, rf) = (v, r);
            i = j + 1;
        }
        return (fingers, onset, rf, null);
    }

    /// <summary>UŠ (4 minutes) from <paramref name="t"/> to the reference event: after the last sunset/sunrise, before the next.</summary>
    private static double? UsFrom(SkyTime t, OnsetRef r, GeoLocation where)
    {
        var obs = where.ToObserver();
        bool after = r is OnsetRef.AfterSunset or OnsetRef.AfterSunrise;
        var dir = r is OnsetRef.AfterSunset or OnsetRef.BeforeSunset ? Direction.Set : Direction.Rise;
        if (!after)
        {
            var n = AE.SearchRiseSet(Body.Sun, obs, dir, new AstroTime(t.Ut), 1.1);
            return n == null ? null : (n.ut - t.Ut) * 360;
        }
        double? last = null;
        var s = AE.SearchRiseSet(Body.Sun, obs, dir, new AstroTime(t.Ut - 1.1), 1.1);
        while (s != null && s.ut <= t.Ut) { last = s.ut; s = AE.SearchRiseSet(Body.Sun, obs, dir, s.AddDays(0.5), 1.1); }
        return last == null ? null : (t.Ut - last.Value) * 360;
    }

    /// <summary>Splits "β Gem 1 cubit 4 fingers" into the star's words and the distance (degrees, by <paramref name="cubit"/>).</summary>
    private static (List<string> Star, double? Degrees, string? Error) SplitDistance(List<string> t, CubitMeasure cubit)
    {
        var star = new List<string>();
        double? fingers = null;
        int i = 0;
        for (; i < t.Count; i++)
        {
            var m = Regex.Match(t[i], @"^([0-9½;,.]+)(c|f)?$", RegexOptions.IgnoreCase);
            if (m.Success && ParseSexagesimal(m.Groups[1].Value) is { } v && (m.Groups[2].Success || i + 1 < t.Count))
            {
                string unit = m.Groups[2].Success ? m.Groups[2].Value.ToLowerInvariant() : Fold(t[++i]);
                double f = unit switch
                {
                    "c" or "cubit" or "cubits" => v * cubit.FingersPerCubit,
                    "f" or "finger" or "fingers" => v,
                    _ => double.NaN,
                };
                if (double.IsNaN(f)) return (star, null, $"\"{t[i]}\" is not a unit (cubit, finger, c, f).");
                fingers = (fingers ?? 0) + f;
                continue;
            }
            if (fingers != null) return (star, null, $"\"{t[i]}\" after the distance is not understood.");
            star.Add(t[i]);
        }
        return (star, fingers * cubit.DegreesPerFinger, null);
    }

    private static readonly Dictionary<string, string> GenitiveAbbr = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Piscium"] = "psc", ["Arietis"] = "ari", ["Tauri"] = "tau", ["Aurigae"] = "aur", ["Geminorum"] = "gem", ["Cancri"] = "cnc",
        ["Leonis"] = "leo", ["Virginis"] = "vir", ["Librae"] = "lib", ["Scorpii"] = "sco", ["Ophiuchi"] = "oph",
        ["Sagittarii"] = "sgr", ["Capricorni"] = "cap", ["Aquarii"] = "aqr", ["Orionis"] = "ori", ["Hydrae"] = "hya",
    };

    private static readonly Dictionary<string, string> GreekNames = new()
    {
        ["alpha"] = "α", ["beta"] = "β", ["gamma"] = "γ", ["delta"] = "δ", ["epsilon"] = "ε", ["zeta"] = "ζ", ["eta"] = "η",
        ["theta"] = "θ", ["iota"] = "ι", ["kappa"] = "κ", ["lambda"] = "λ", ["mu"] = "μ", ["nu"] = "ν", ["xi"] = "ξ",
        ["omicron"] = "ο", ["pi"] = "π", ["rho"] = "ρ", ["sigma"] = "σ", ["tau"] = "τ", ["upsilon"] = "υ", ["phi"] = "φ",
        ["chi"] = "χ", ["psi"] = "ψ", ["omega"] = "ω",
    };

    /// <summary>A Normal Star by "β Gem", "beta Geminorum", "#12", or a part of its Babylonian name or translation.</summary>
    public static NormalStar? FindNormalStar(string s)
    {
        s = s.Trim();
        if (s.StartsWith('#') && int.TryParse(s[1..], NumberStyles.None, Inv, out int num))
            return NormalStars.All.FirstOrDefault(n => n.Number == num);
        var parts = s.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 2)
        {
            string letter = GreekNames.TryGetValue(parts[0].ToLowerInvariant(), out var g) ? g : parts[0];
            string con = parts[1].ToLowerInvariant();
            foreach (var n in NormalStars.All)
            {
                var ip = n.Identification.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (ip.Length < 2 || ip[0] != letter) continue;
                string abbr = GenitiveAbbr.TryGetValue(ip[1], out var a) ? a : ip[1][..Math.Min(3, ip[1].Length)].ToLowerInvariant();
                if (con == abbr || con.Equals(ip[1], StringComparison.OrdinalIgnoreCase)) return n;
            }
        }
        string f = Fold(s);
        return NormalStars.All.FirstOrDefault(n => Fold(n.Identification) == f)
            ?? NormalStars.All.FirstOrDefault(n => Fold(n.Written) == f)
            ?? NormalStars.All.FirstOrDefault(n => f.Length >= 4 && (Fold(n.Written).Contains(f) || Fold(n.Translation).Contains(f)));
    }
}
