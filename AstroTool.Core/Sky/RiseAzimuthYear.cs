using System.Globalization;
using System.Text;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>
/// One local calendar day of <see cref="RiseAzimuthYear"/>: the Sun's declination at that day's sunrise (sunset) and the
/// azimuth where the chosen limb meets the site's skyline (or a level horizon) with that declination. Null azimuth: the
/// Sun does not rise (set) that day there (polar day or night, or a skyline it never clears).
/// </summary>
/// <param name="Index">Days since 1 January of the year (0-based; the x position on the graph).</param>
/// <param name="Midnight">Local midnight starting the day, on the observer's clock.</param>
/// <param name="RiseTime">The level-horizon sunrise of the day (almanac convention) whose declination is used; null when
/// there is none that day, and the declination is then the one at local noon.</param>
public sealed record AzimuthDay(int Index, CalendarDate Date, SkyTime Midnight,
    SkyTime? RiseTime, double RiseDecDeg, double? RiseAzDeg,
    SkyTime? SetTime, double SetDecDeg, double? SetAzDeg);

/// <summary>A solstice, equinox or cross-quarter (the Sun's apparent longitude a multiple of 45°) within the year.</summary>
public sealed record SolarMarker(double LongitudeDeg, string Name, string Short, SkyTime Time, CalendarDate Local, double Index);

/// <summary>
/// A lunar standstill limit as an azimuth band: the Moon's centre at the mean limit δ = ±(ε ± i), swung by
/// ±<see cref="Archaeo.LunarInclinationWobble"/>°, meeting the skyline (parallax and refraction as
/// <see cref="Archaeo.RiseAzimuth"/>). Null ends: it does not rise (set) there.
/// </summary>
public sealed record MoonBand(string Id, string Name, double DeclinationDeg, double? RiseLoDeg, double? RiseHiDeg,
    double? SetLoDeg, double? SetHiDeg);

/// <summary>A horizontal line on the graph: a My line or saved sightline at this site, as an azimuth.</summary>
/// <param name="Rising">True: on the rising (east) side of the meridian; false: setting (west).</param>
public sealed record AzimuthMark(string Label, double AzDeg, bool Rising, string Source, string Color);

/// <summary>A date on which the Sun's rising (setting) azimuth passes a mark's.</summary>
public sealed record AzimuthCrossing(double Index, CalendarDate Local, bool Increasing);

/// <summary>Everything the "azimuth through the year" figure shows.</summary>
public sealed record RiseAzimuthYearResult(
    int Year, CalendarKind Calendar, GeoLocation Where, bool HasSkyline, string? SkylineSource, LimbChoice Limb,
    IReadOnlyList<AzimuthDay> Days, IReadOnlyList<SolarMarker> Markers, IReadOnlyList<MoonBand> MoonBands,
    double ObliquityDeg, DeltaTModel DeltaTModel, double DeltaTSeconds, double DeltaTSigmaSeconds)
{
    /// <summary>The day with the least and greatest rising (setting) azimuth, over the days that have one.</summary>
    public (AzimuthDay? Min, AzimuthDay? Max) Extremes(bool rising)
    {
        var have = Days.Where(d => (rising ? d.RiseAzDeg : d.SetAzDeg) != null).ToList();
        if (have.Count == 0) return (null, null);
        return (have.MinBy(d => Az(d, rising)), have.MaxBy(d => Az(d, rising)));
    }

    internal static double Az(AzimuthDay d, bool rising) => (rising ? d.RiseAzDeg : d.SetAzDeg) ?? double.NaN;
}

/// <summary>
/// The standard archaeoastronomy figure: the azimuth of sunrise and sunset against the date through one calendar year at
/// a site, at the site's skyline when one is saved (else a level horizon), with the solstices, equinoxes and
/// cross-quarters marked, the lunar standstill limits as bands and the user's lines as horizontal marks.
/// </summary>
/// <remarks>
/// Conventions (also in the CSV header, <see cref="HeaderLines"/>):
/// <list type="bullet">
/// <item>Days: local calendar days of the year on the observer's clock and calendar (Julian before 15 October 1582 under
/// the app's automatic calendar), from local midnight.</item>
/// <item>Declination: the Sun's apparent geocentric declination (<see cref="WhichDays.SunDeclination"/>) at that day's
/// sunrise (sunset) over a level horizon (Astronomy Engine, the app's event convention); at local noon when the Sun does
/// not rise (set) over a level horizon that day.</item>
/// <item>Azimuth: <see cref="Archaeo.RiseAzimuth"/> for that declination at the site's latitude: where the chosen limb
/// (semi-diameter <see cref="Archaeo.SunSemiDiameter"/>) reaches the skyline's stored apparent altitude, the true altitude
/// refracted by Bennett's formula inverted for 1010 hPa and 10 °C; the Sun's 8.8″ parallax neglected. The declination
/// changes during the day, so this is the declination's azimuth at the moment of the level rise, not the azimuth of a
/// rise over a raised skyline some minutes later (under 0.01° of declination, a few hundredths of a degree of azimuth).</item>
/// </list>
/// </remarks>
public static class RiseAzimuthYear
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>The CSV column names, in order.</summary>
    public static readonly IReadOnlyList<string> Columns = new[]
    {
        "day_of_year", "local_date", "calendar",
        "sunrise_jd_ut", "sunrise_local_time", "rise_dec_deg", "rise_dec_at", "rise_az_deg",
        "sunset_jd_ut", "sunset_local_time", "set_dec_deg", "set_dec_at", "set_az_deg",
    };

    /// <summary>Limb offset for <see cref="Archaeo.RiseAzimuth"/>: + semi-diameter for the upper limb.</summary>
    public static double LimbDeg(LimbChoice limb) => limb switch
    {
        LimbChoice.UpperLimb => Archaeo.SunSemiDiameter,
        LimbChoice.LowerLimb => -Archaeo.SunSemiDiameter,
        _ => 0,
    };

    /// <summary>Compute the year's series at a site.</summary>
    /// <param name="year">Astronomical year number on <paramref name="clock"/>'s calendar.</param>
    /// <param name="skyline">The site's skyline, or null for a level (0° apparent) horizon.</param>
    public static RiseAzimuthYearResult Compute(int year, ObserverClock clock, GeoLocation where, HorizonProfile? skyline,
        LimbChoice limb = LimbChoice.UpperLimb, CancellationToken cancel = default)
    {
        var cal = clock.Calendar;
        double jd0 = AstroCalendar.JulianDay(new CalendarDate(year, 1, 1, 0, 0, 0, cal));
        double jd1 = AstroCalendar.JulianDay(new CalendarDate(year + 1, 1, 1, 0, 0, 0, cal));
        int count = (int)Math.Round(jd1 - jd0);
        var obs = where.ToObserver();
        double lat = where.LatitudeDeg, limbDeg = LimbDeg(limb);
        var days = new List<AzimuthDay>(count);
        var start = clock.FromLocal(new CalendarDate(year, 1, 1, 0, 0, 0, cal));
        for (int k = 0; k < count; k++)
        {
            cancel.ThrowIfCancellationRequested();
            var date = AstroCalendar.FromJulianDay(jd0 + k, cal) with { Hour = 0, Minute = 0, Second = 0, Calendar = cal };
            var midnight = clock.FromLocal(date);
            var next = clock.FromLocal(AstroCalendar.FromJulianDay(jd0 + k + 1, cal) with { Hour = 0, Minute = 0, Second = 0, Calendar = cal });
            var noon = clock.FromLocal(date with { Hour = 12 });
            var rise = Event(obs, Direction.Rise, midnight, next);
            var set = Event(obs, Direction.Set, midnight, next);
            double rd = WhichDays.SunDeclination(rise ?? noon), sd = WhichDays.SunDeclination(set ?? noon);
            days.Add(new AzimuthDay(k, date, midnight,
                rise, rd, Archaeo.RiseAzimuth(rd, lat, skyline, true, false, limbDeg),
                set, sd, Archaeo.RiseAzimuth(sd, lat, skyline, false, false, limbDeg)));
        }
        var end = clock.FromLocal(new CalendarDate(year + 1, 1, 1, 0, 0, 0, cal));
        var markers = Markers(start, end, clock, days);
        var mid = new SkyTime(start.Ut + (end - start) / 2);
        double e = Archaeo.MeanObliquity(mid);
        var model = DeltaT.Current;
        return new RiseAzimuthYearResult(year, cal, where, skyline != null, skyline?.Source, limb, days, markers,
            MoonBands(mid, lat, skyline), e, model, DeltaT.Seconds(model, mid.Ut), DeltaT.CautiousSigmaSeconds(model, mid.Ut));
    }

    private static SkyTime? Event(Observer obs, Direction dir, SkyTime from, SkyTime to)
    {
        var r = AE.SearchRiseSet(Body.Sun, obs, dir, from.Astro, to - from);
        if (r is null) return null;
        var t = SkyTime.FromAstro(r);
        return t < to ? t : null;
    }

    private static readonly (double Lon, string Name, string Short)[] MarkerDefs =
    {
        (0, "March equinox", "Eq"), (45, "Cross-quarter (λ 45°, early May)", "XQ"),
        (90, "June solstice", "Sol"), (135, "Cross-quarter (λ 135°, early August)", "XQ"),
        (180, "September equinox", "Eq"), (225, "Cross-quarter (λ 225°, early November)", "XQ"),
        (270, "December solstice", "Sol"), (315, "Cross-quarter (λ 315°, early February)", "XQ"),
    };

    /// <summary>Instants in [from, to) at which the Sun's apparent geocentric longitude is a multiple of 45°.</summary>
    private static List<SolarMarker> Markers(SkyTime from, SkyTime to, ObserverClock clock, IReadOnlyList<AzimuthDay> days)
    {
        var list = new List<SolarMarker>();
        foreach (var (lon, name, shortName) in MarkerDefs)
        {
            var t = from;
            while (t < to)
            {
                var r = AE.SearchSunLongitude(lon, t.Astro, to - t);
                if (r is null) break;
                var at = SkyTime.FromAstro(r);
                if (at >= to) break;
                list.Add(new SolarMarker(lon, name, shortName, at, clock.Local(at), IndexOf(at, days)));
                t = at.AddDays(300);
            }
        }
        list.Sort((a, b) => a.Time.CompareTo(b.Time));
        return list;
    }

    /// <summary>The fractional day index of an instant (0 = local midnight starting 1 January).</summary>
    public static double IndexOf(SkyTime t, IReadOnlyList<AzimuthDay> days)
    {
        if (days.Count == 0) return 0;
        for (int k = days.Count - 1; k >= 0; k--)
            if (t >= days[k].Midnight)
            {
                double len = k + 1 < days.Count ? days[k + 1].Midnight - days[k].Midnight : 1;
                return k + Math.Min(1, (t - days[k].Midnight) / len);
            }
        return 0;
    }

    /// <summary>The four mean standstill limits at the epoch as azimuth bands (Moon's centre).</summary>
    public static List<MoonBand> MoonBands(SkyTime epoch, double latDeg, HorizonProfile? skyline)
    {
        double w = Archaeo.LunarInclinationWobble;
        var list = new List<MoonBand>();
        foreach (var t in Archaeo.Targets(epoch).Where(x => x.Group == "moon"))
        {
            double? A(double dec, bool rising) => Archaeo.RiseAzimuth(dec, latDeg, skyline, rising, true);
            static (double?, double?) Order(double? a, double? b) =>
                a is { } x && b is { } y ? (Math.Min(x, y), Math.Max(x, y)) : (a ?? b, a ?? b);
            var (rl, rh) = Order(A(t.DeclinationDeg - w, true), A(t.DeclinationDeg + w, true));
            var (sl, sh) = Order(A(t.DeclinationDeg - w, false), A(t.DeclinationDeg + w, false));
            list.Add(new MoonBand(t.Id, t.Name, t.DeclinationDeg, rl, rh, sl, sh));
        }
        return list;
    }

    /// <summary>
    /// A user line as horizontal marks: an azimuth line or bearing at its azimuth, a qibla at its convention's azimuth for
    /// the epoch, a declination circle where it rises and sets over the skyline (two marks); altitude circles give none.
    /// Hidden lines are left out.
    /// </summary>
    public static List<AzimuthMark> MarksOf(SkyLine line, GeoLocation where, HorizonProfile? skyline, SkyTime epoch)
    {
        var list = new List<AzimuthMark>();
        if (!line.Shown || !double.IsFinite(line.ValueDeg)) return list;
        string name = line.Label.Trim();
        void Add(double az, string what)
        {
            az = (az % 360 + 360) % 360;
            list.Add(new AzimuthMark(name.Length > 0 ? name : what, az, az < 180, "My line", line.Color));
        }
        switch (line.Kind)
        {
            case SkyLine.Azimuth: Add(line.ValueDeg, line.Summary()); break;
            case SkyLine.Bearing:
                if (SkyLines.BearingOf(line, where) is { } g) Add(g.InitialBearingDeg, "bearing " + line.Summary());
                break;
            case SkyLine.QiblaLine:
                if (Qibla.Compute(line.Convention, where, skyline, epoch) is { AzimuthDeg: { } q }) Add(q, line.Summary());
                break;
            case SkyLine.Declination:
                foreach (bool rising in new[] { true, false })
                    if (Archaeo.RiseAzimuth(Math.Clamp(line.ValueDeg, -90, 90), where.LatitudeDeg, skyline, rising, false) is { } a)
                        Add(a, line.Summary());
                break;
        }
        return list;
    }

    /// <summary>A saved sightline as a mark.</summary>
    public static AzimuthMark MarkOf(Measurement m, string color)
    {
        double az = (m.AzimuthDeg % 360 + 360) % 360;
        string label = m.Note is { Length: > 0 } n ? n.Trim() : string.Create(Inv, $"sightline {az:F1}°");
        if (label.Length > 40) label = label[..39] + "…";
        return new AzimuthMark(label, az, az < 180, "Saved sightline", color);
    }

    /// <summary>The dates on which the rising (setting) azimuth passes <paramref name="azDeg"/>, interpolated between
    /// days; gaps (no rise) are not crossed.</summary>
    public static List<AzimuthCrossing> Crossings(RiseAzimuthYearResult y, double azDeg, bool rising)
    {
        var list = new List<AzimuthCrossing>();
        var d = y.Days;
        for (int k = 1; k < d.Count; k++)
        {
            double a = RiseAzimuthYearResult.Az(d[k - 1], rising) - azDeg, b = RiseAzimuthYearResult.Az(d[k], rising) - azDeg;
            if (!double.IsFinite(a) || !double.IsFinite(b) || (a < 0) == (b < 0)) continue;
            double f = a == b ? 0 : a / (a - b);
            int nearest = f < 0.5 ? k - 1 : k;
            list.Add(new AzimuthCrossing(k - 1 + f, d[nearest].Date, b > a));
        }
        return list;
    }

    /// <summary>The CSV header block, one line per item without the leading "# ".</summary>
    public static List<string> HeaderLines(RiseAzimuthYearResult y, string siteName, ObserverClock clock,
        IEnumerable<AzimuthMark>? marks = null, string? appVersion = null)
    {
        var l = new List<string>();
        var w = y.Where;
        l.Add($"AstroTool sunrise and sunset azimuth through the year{(appVersion is { Length: > 0 } v ? " (AstroTool " + v + ")" : "")}: year {AstroCalendar.YearText(y.Year)}, {y.Days.Count} days");
        l.Add(string.Create(Inv, $"Site: {OneLine(siteName)}: latitude {w.LatitudeDeg:F5}° (north +), longitude {w.LongitudeDeg:F5}° (east +), height {w.HeightM:F0} m above sea level"));
        l.Add(y.Calendar switch
        {
            CalendarKind.Gregorian => "Calendar: proleptic Gregorian at all dates",
            CalendarKind.Julian => "Calendar: proleptic Julian at all dates",
            _ => "Calendar: Julian before 15 October 1582, Gregorian from then on (proleptic before their adoption)",
        } + "; the calendar column says which (J or G). Astronomical year numbering: year 0 = 1 BCE, -1999 = 2000 BCE. Days run from local midnight on the observer's clock: " + clock.Offset(y.Days.Count > 0 ? y.Days[0].Midnight : new SkyTime(0)).Label + ".");
        l.Add(string.Create(Inv, $"Time scale: UT. ΔT from {DeltaT.Name(y.DeltaTModel)}: {y.DeltaTSeconds:F0} s ± {y.DeltaTSigmaSeconds:F0} s (1σ) at mid-year; it moves the sunrise times, and the declination at them by under 0.02° per hour of error."));
        l.Add("Declination (rise_dec_deg, set_dec_deg): the Sun's apparent geocentric declination, true equator of date, at that day's sunrise (sunset) over a level horizon by the app's event convention (upper limb at -34 arcmin x air density); " +
              "rise_dec_at = \"noon\" when the Sun does not rise (set) over a level horizon that day and the declination at local noon is used instead.");
        l.Add($"Azimuth (rise_az_deg, set_az_deg): from true north through east, where the Sun's {EphemerisTable.LimbText(y.Limb)} (mean semi-diameter {Archaeo.SunSemiDiameter * 60:F1} arcmin) with that declination meets " +
              (y.HasSkyline ? $"the site's skyline (stored apparent altitudes; source: {OneLine(y.SkylineSource ?? "not recorded")})" : "a level horizon at 0° apparent altitude (no skyline saved for this site)") +
              ". Refraction: Bennett's formula inverted, 1010 hPa and 10 °C (day-to-day scatter about 0.15° at the horizon, Schaefer and Liller 1990). Solar parallax (8.8 arcsec) neglected. Blank: the Sun does not rise (set) there that day.");
        l.Add(string.Create(Inv, $"Mean obliquity at mid-year: {y.ObliquityDeg:F4}° (Vondrák, Capitaine and Wallace 2011)."));
        foreach (var m in y.Markers)
        {
            var (md, mt, mc) = EphemerisTable.DateTimeText(m.Time, 0, y.Calendar);
            var (ld, lt, _) = EphemerisTable.DateTimeText(m.Time, clock.Offset(m.Time).Hours, y.Calendar);
            l.Add(string.Create(Inv, $"Marker: {m.Name} (Sun's apparent longitude {m.LongitudeDeg:F0}°) {md} {mt} UT ({mc}), local {ld} {lt}"));
        }
        foreach (var b in y.MoonBands)
            l.Add(string.Create(Inv, $"Moon: {b.Name}, δ {b.DeclinationDeg:+0.000;-0.000}° ± {Archaeo.LunarInclinationWobble:F2}° (Moon's centre, mean parallax): rising {Range(b.RiseLoDeg, b.RiseHiDeg)}, setting {Range(b.SetLoDeg, b.SetHiDeg)}"));
        if (marks != null)
            foreach (var m in marks)
            {
                var cs = Crossings(y, m.AzDeg, m.Rising);
                string dates = cs.Count == 0 ? "never this year" : string.Join(", ", cs.Select(c => DateText(c.Local)));
                l.Add(string.Create(Inv, $"Line: {OneLine(m.Label)} ({m.Source}), azimuth {m.AzDeg:F2}°, {(m.Rising ? "sunrise" : "sunset")} there on {dates}"));
            }
        var rel = DateReliability.Describe(y.Year, y.DeltaTModel);
        if (rel.Level != DateReliabilityLevel.Ok) l.Add("Reliability: " + rel.Message);
        return l;
    }

    /// <summary>The whole CSV: "# " header lines, the column row, one row per day (invariant culture).</summary>
    public static string ToCsv(RiseAzimuthYearResult y, string siteName, ObserverClock clock,
        IEnumerable<AzimuthMark>? marks = null, string? appVersion = null)
    {
        var sb = new StringBuilder();
        foreach (var h in HeaderLines(y, siteName, clock, marks, appVersion)) sb.Append("# ").Append(h).Append('\n');
        sb.Append(string.Join(",", Columns)).Append('\n');
        foreach (var d in y.Days)
        {
            var (ld, _, cal) = EphemerisTable.DateTimeText(d.Midnight, clock.Offset(d.Midnight).Hours, y.Calendar);
            sb.Append(string.Join(",",
                (d.Index + 1).ToString(Inv), ld, cal,
                d.RiseTime is { } r ? r.JulianDay.ToString("F5", Inv) : "", d.RiseTime is { } r2 ? LocalTime(r2, clock, y.Calendar) : "",
                d.RiseDecDeg.ToString("F4", Inv), d.RiseTime != null ? "sunrise" : "noon", d.RiseAzDeg is { } ra ? ra.ToString("F3", Inv) : "",
                d.SetTime is { } s ? s.JulianDay.ToString("F5", Inv) : "", d.SetTime is { } s2 ? LocalTime(s2, clock, y.Calendar) : "",
                d.SetDecDeg.ToString("F4", Inv), d.SetTime != null ? "sunset" : "noon", d.SetAzDeg is { } sa ? sa.ToString("F3", Inv) : ""));
            sb.Append('\n');
        }
        return sb.ToString();
    }

    private static string LocalTime(SkyTime t, ObserverClock clock, CalendarKind cal) =>
        EphemerisTable.DateTimeText(t, clock.Offset(t).Hours, cal).Time;

    /// <summary>"21 Jun".</summary>
    public static string DateText(CalendarDate d) => $"{d.Day} {TimeText.MonthName(d.Month)}";

    private static string Range(double? a, double? b) =>
        a is { } x && b is { } y ? string.Create(Inv, $"{x:F2}° to {y:F2}°") : "does not reach the horizon";

    private static string OneLine(string s) => s.Replace('\n', ' ').Replace('\r', ' ').Replace(',', ';');
}
