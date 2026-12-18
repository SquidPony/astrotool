using System.Globalization;
using System.Text;

namespace AstroTool.Core.Sky;

/// <summary>Where an object is against the skyline at one row.</summary>
public enum SkylineStatus { Above, Below, Uncertain }

/// <summary>The site an ephemeris is for: its name, place, clock and skyline (null = a level horizon at 0°).</summary>
public sealed record EphemerisSite(string Name, GeoLocation Where, ObserverClock Clock, HorizonProfile? Skyline);

/// <summary>One row of the ephemeris.</summary>
/// <param name="LimbApparentDeg">Apparent altitude of the chosen limb (the centre for point objects).</param>
/// <param name="SkylineDeg">Skyline altitude at the object's azimuth (0 for a level horizon).</param>
/// <param name="SkylineErrDeg">The skyline's stated ± there; null when not stated or level.</param>
/// <param name="SunGeometricDeg">The Sun's geometric centre altitude.</param>
public sealed record EphemerisRow(EphemerisPoint Point, double LimbApparentDeg, double SkylineDeg, double? SkylineErrDeg,
    double SunGeometricDeg)
{
    public double ClearanceDeg => LimbApparentDeg - SkylineDeg;

    /// <summary>Above or below the skyline, or uncertain when the clearance is within the skyline's stated ±.</summary>
    public SkylineStatus Status => SkylineErrDeg is { } e && Math.Abs(ClearanceDeg) <= e ? SkylineStatus.Uncertain
        : ClearanceDeg >= 0 ? SkylineStatus.Above : SkylineStatus.Below;
}

/// <summary>
/// An ephemeris of one object at one site: rows at a fixed step with UT and local time, apparent and geometric altitude,
/// azimuth, RA/Dec of date, distance and phase where they apply, the skyline at that azimuth and whether the object is
/// above it; and a CSV with a header block that states every convention (<see cref="HeaderLines"/>).
/// </summary>
public sealed class EphemerisTable
{
    /// <summary>Most rows in one table (a 1-minute step covers about 3.5 days).</summary>
    public const int MaxRows = 5000;

    /// <summary>The steps offered (minutes): 1 min to 1 day.</summary>
    public static readonly IReadOnlyList<double> Steps = new double[] { 1, 2, 5, 10, 15, 20, 30, 60, 120, 180, 360, 720, 1440 };

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public EphemerisTarget Target { get; }
    public EphemerisSite Site { get; }
    public SkyTime From { get; }
    public SkyTime To { get; }
    public double StepMinutes { get; }
    public LimbChoice Limb { get; }
    public IReadOnlyList<EphemerisRow> Rows { get; }
    /// <summary>True when the window needed more than <see cref="MaxRows"/> rows: the table stops there.</summary>
    public bool Truncated { get; }
    public DeltaTModel DeltaTModel { get; }

    private EphemerisTable(EphemerisTarget target, EphemerisSite site, SkyTime from, SkyTime to, double step, LimbChoice limb,
        IReadOnlyList<EphemerisRow> rows, bool truncated, DeltaTModel model)
    {
        Target = target; Site = site; From = from; To = to; StepMinutes = step; Limb = limb; Rows = rows; Truncated = truncated;
        DeltaTModel = model;
    }

    /// <summary>Rows from <paramref name="from"/> every <paramref name="stepMinutes"/> (1 to 1440) up to and including
    /// <paramref name="to"/>, at most <see cref="MaxRows"/>.</summary>
    public static EphemerisTable Build(EphemerisTarget target, EphemerisSite site, SkyTime from, SkyTime to, double stepMinutes,
        LimbChoice limb = LimbChoice.UpperLimb, CancellationToken cancel = default)
    {
        if (to < from) (from, to) = (to, from);
        stepMinutes = Math.Clamp(stepMinutes, 1, 1440);
        limb = target.HasDisc ? limb : LimbChoice.Centre;
        var sun = EphemerisTarget.Resolve("sun")!;
        bool isSun = target.Kind == SkyObjectKind.Sun;
        var rows = new List<EphemerisRow>();
        bool truncated = false;
        for (long i = 0; ; i++)
        {
            var t = from.AddMinutes(i * stepMinutes);
            if (t.Ut > to.Ut + 0.5 / 86400) break;
            if (rows.Count >= MaxRows) { truncated = true; break; }
            cancel.ThrowIfCancellationRequested();
            var p = target.At(t, site.Where);
            var (sk, err) = AltitudeGraph.Skyline(site.Skyline, p.AzimuthDeg);
            double sunGeo = isSun ? p.GeometricAltitudeDeg : sun.At(t, site.Where).GeometricAltitudeDeg;
            rows.Add(new EphemerisRow(p, p.ApparentAltitude(limb), sk, err, sunGeo));
        }
        return new EphemerisTable(target, site, from, to, stepMinutes, limb, rows, truncated, DeltaT.Current);
    }

    /// <summary>The CSV column names, in order.</summary>
    public static readonly IReadOnlyList<string> Columns = new[]
    {
        "jd_ut", "ut_date", "ut_time", "local_date", "local_time", "calendar",
        "alt_apparent_deg", "alt_geometric_deg", "az_deg", "ra_hours", "dec_deg",
        "distance_au", "distance_km", "illuminated_fraction", "phase_angle_deg", "sun_alt_deg",
        "skyline_alt_deg", "skyline_err_deg", "limb_alt_deg", "clearance_deg", "above_skyline",
    };

    /// <summary>"1 min", "2 h", "1 day".</summary>
    public static string StepText(double minutes) =>
        minutes >= 1440 && minutes % 1440 == 0 ? (minutes == 1440 ? "1 day" : $"{(minutes / 1440).ToString("0", Inv)} days")
        : minutes >= 60 && minutes % 60 == 0 ? $"{(minutes / 60).ToString("0", Inv)} h"
        : $"{minutes.ToString("0.##", Inv)} min";

    /// <summary>"Upper limb", "centre", "lower limb".</summary>
    public static string LimbText(LimbChoice l) => l switch
    {
        LimbChoice.UpperLimb => "upper limb",
        LimbChoice.LowerLimb => "lower limb",
        _ => "centre",
    };

    /// <summary>The instant rounded to the whole second, as a date and time on a calendar: ("2026-12-18", "18:42:07", "G").
    /// Years are astronomical ("-1999" = 2000 BCE).</summary>
    public static (string Date, string Time, string Calendar) DateTimeText(SkyTime t, double offsetHours, CalendarKind calendar)
    {
        double jd = Math.Round((t.JulianDay + offsetHours / 24) * 86400) / 86400;
        var d = AstroCalendar.FromJulianDay(jd, calendar);
        int sec = Math.Min(59, (int)Math.Round(d.Second));
        return (string.Create(Inv, $"{YearText(d.Year)}-{d.Month:00}-{d.Day:00}"), string.Create(Inv, $"{d.Hour:00}:{d.Minute:00}:{sec:00}"),
            d.Calendar == CalendarKind.Julian ? "J" : "G");
    }

    private static string YearText(int y) => y < 0 ? "-" + (-y).ToString("0000", Inv) : y.ToString("0000", Inv);

    /// <summary>
    /// The header block: one line per item, without the leading "# ". States the object, the site, the window, the clock,
    /// the calendar, ΔT with its uncertainty, the ephemeris, the coordinates, refraction, the skyline and the columns.
    /// </summary>
    /// <param name="moments">Moments from the altitude graph over the same window, listed after the conventions (optional).</param>
    /// <param name="appVersion">The app version, when known.</param>
    public List<string> HeaderLines(IEnumerable<GraphEvent>? moments = null, string? appVersion = null)
    {
        var l = new List<string>();
        var w = Site.Where;
        double mid = From.Ut + (To - From) / 2;
        double dt = DeltaT.Seconds(DeltaTModel, mid), sigma = DeltaT.CautiousSigmaSeconds(DeltaTModel, mid);
        var (offH, offLabel) = Site.Clock.Offset(From);
        string kind = Target.Kind switch
        {
            SkyObjectKind.Sun => "the Sun", SkyObjectKind.Moon => "the Moon", SkyObjectKind.Planet => "planet",
            SkyObjectKind.DwarfPlanet => "dwarf planet", SkyObjectKind.PlanetMoon => "moon of Jupiter",
            SkyObjectKind.DeepSky => "deep-sky object", _ => "star",
        };
        l.Add($"AstroTool ephemeris{(appVersion is { Length: > 0 } v ? " (AstroTool " + v + ")" : "")}: {Target.Name} ({Target.Id}, {kind})");
        l.Add(string.Create(Inv, $"Site: {OneLine(Site.Name)}: latitude {w.LatitudeDeg:F5}° (north +), longitude {w.LongitudeDeg:F5}° (east +), height {w.HeightM:F0} m above sea level"));
        var (fd, ft, fc) = DateTimeText(From, 0, Site.Clock.Calendar);
        var (td, tt, tc) = DateTimeText(To, 0, Site.Clock.Calendar);
        l.Add($"Window: {fd} {ft} UT ({fc}) to {td} {tt} UT ({tc}), every {StepText(StepMinutes)}: {Rows.Count} rows" +
              (Truncated ? $" (stopped at the {MaxRows}-row limit; take a longer step for the rest)" : ""));
        l.Add($"Local time: {ClockText(Site.Clock, offLabel)}; offset from UT {Signed(offH, "0.####")} h at the start of the window");
        l.Add(Site.Clock.Calendar switch
        {
            CalendarKind.Gregorian => "Calendar: proleptic Gregorian at all dates",
            CalendarKind.Julian => "Calendar: proleptic Julian at all dates",
            _ => "Calendar: Julian before 15 October 1582, Gregorian from then on (proleptic before their adoption)",
        } + "; the calendar column says which (J or G). Astronomical year numbering: year 0 = 1 BCE, -1 = 2 BCE, -1999 = 2000 BCE.");
        l.Add(string.Create(Inv, $"Time scale: UT (UT1). ΔT = TT − UT from {DeltaT.Name(DeltaTModel)}: {dt:F0} s ± {sigma:F0} s (1σ: the larger of the model's own and Huber's extrapolation error) at the middle of the window. ") +
              "At a fixed UT a ΔT error leaves the stars where they are and moves the solar-system bodies along their paths: about 0.04° per hour of error for the Sun and 0.55° for the Moon.");
        l.Add("Ephemeris: Astronomy Engine (D. Cross) with this app's long-term corrections fitted to JPL DE441; precession of Vondrák, Capitaine and Wallace (2011); nutation and annual aberration. " + SourceText());
        l.Add("Coordinates: topocentric apparent place (light time for solar-system bodies; stars and deep-sky objects geocentric, the parallax being under 1 arcsecond). " +
              "ra_hours and dec_deg: true equator and equinox of date. az_deg: from true north through east.");
        l.Add("Refraction: alt_apparent_deg and limb_alt_deg use Sæmundsson's formula (Meeus, Astronomical Algorithms 16.4) for a standard atmosphere of 1010 hPa and 10 °C, not the site's weather or height; " +
              "below -1° true altitude the inverse of Bennett's formula (as the sky view). alt_geometric_deg has none. Horizon refraction varies by about ±0.15° from night to night (Schaefer and Liller 1990).");
        double level = AltitudeGraph.LevelRiseGeometricDeg(w);
        l.Add(string.Create(Inv, $"Rise and set over a level horizon (moments below): the {(Target.HasDisc ? "upper limb" : "centre")} at geometric altitude {level * 60:F1} arcmin (-34 arcmin x the air density at the site height), as the app's event list. Transit: hour angle 0."));
        if (Site.Skyline is { } sky)
            l.Add($"Skyline: {OneLine(sky.Source ?? "source not recorded")}. skyline_alt_deg is the stored (apparent) altitude at the object's azimuth, skyline_err_deg its stated ± (blank: not stated). " +
                  $"limb_alt_deg is the {LimbText(Limb)}{(Target.HasDisc ? " (geometric limb, refracted at its own altitude)" : "")}; clearance_deg = limb_alt_deg - skyline_alt_deg; above_skyline is \"uncertain\" when |clearance_deg| <= skyline_err_deg.");
        else
            l.Add($"Skyline: none saved for this site; a level horizon at 0° (apparent) is used, so skyline_alt_deg is 0. limb_alt_deg is the {LimbText(Limb)}; clearance_deg = limb_alt_deg - skyline_alt_deg.");
        l.Add("Columns: jd_ut = Julian day (UT); sun_alt_deg = the Sun's geometric centre altitude (twilight: -6°, -12°, -18°); distance only for solar-system objects; illuminated_fraction and phase_angle_deg for the Moon, planets and Jupiter's moons.");
        var rel = DateReliability.Describe(new SkyTime(mid), DeltaTModel);
        if (rel.Level != DateReliabilityLevel.Ok) l.Add("Reliability: " + rel.Message);
        if (moments != null)
            foreach (var m in moments)
            {
                var (md, mt, mc) = DateTimeText(m.Time, 0, Site.Clock.Calendar);
                var (ld, lt, _) = DateTimeText(m.Time, Site.Clock.Offset(m.Time).Hours, Site.Clock.Calendar);
                string s = string.Create(Inv, $"Moment: {MomentName(m.Kind)} {md} {mt} UT ({mc}), local {ld} {lt}; altitude {m.Point.AltitudeDeg:F2}°, azimuth {m.Point.AzimuthDeg:F2}°");
                if (m.SkylineDeg is { } sk) s += string.Create(Inv, $", skyline {sk:F2}°");
                if (m.SkylineSpreadMinutes is { } sp) s += double.IsFinite(sp) ? string.Create(Inv, $", ± {sp:F1} min from the skyline ±") : ", grazing the skyline";
                if (Math.Abs(m.DeltaTShiftSeconds) >= 1) s += string.Create(Inv, $", {Signed(m.DeltaTShiftSeconds, "0")} s with ΔT + 1σ");
                l.Add(s);
            }
        return l;
    }

    /// <summary>The whole CSV: "# " header lines, the column row, then one row per sample (invariant culture, "." decimals).</summary>
    public string ToCsv(IEnumerable<GraphEvent>? moments = null, string? appVersion = null)
    {
        var sb = new StringBuilder();
        foreach (var h in HeaderLines(moments, appVersion)) sb.Append("# ").Append(h).Append('\n');
        sb.Append(string.Join(",", Columns)).Append('\n');
        var clock = Site.Clock;
        foreach (var r in Rows)
        {
            var p = r.Point;
            var (ud, ut, cal) = DateTimeText(p.Time, 0, clock.Calendar);
            var (ld, lt, _) = DateTimeText(p.Time, clock.Offset(p.Time).Hours, clock.Calendar);
            sb.Append(string.Join(",",
                F(p.Time.JulianDay, "F5"), ud, ut, ld, lt, cal,
                F(p.AltitudeDeg, "F3"), F(p.GeometricAltitudeDeg, "F3"), F(p.AzimuthDeg, "F3"),
                F(p.RaHours, "F5"), F(p.DecDeg, "F3"),
                p.DistanceAu is { } au ? F(au, "F6") : "", p.DistanceAu is { } au2 ? F(au2 * 149_597_870.7, "F0") : "",
                p.IlluminatedFraction is { } fr ? F(fr, "F4") : "", p.PhaseAngleDeg is { } pa ? F(pa, "F2") : "",
                F(r.SunGeometricDeg, "F3"),
                F(r.SkylineDeg, "F3"), r.SkylineErrDeg is { } e ? F(e, "F3") : "",
                F(r.LimbApparentDeg, "F3"), F(r.ClearanceDeg, "F3"),
                r.Status switch { SkylineStatus.Above => "yes", SkylineStatus.Below => "no", _ => "uncertain" }));
            sb.Append('\n');
        }
        return sb.ToString();
    }

    /// <summary>"rise (level)", "clears skyline" …</summary>
    public static string MomentName(GraphEventKind k) => k switch
    {
        GraphEventKind.Rise => "rise (level)",
        GraphEventKind.Set => "set (level)",
        GraphEventKind.Transit => "transit",
        GraphEventKind.LowerTransit => "lower transit",
        GraphEventKind.ClearsSkyline => "clears skyline",
        _ => "behind skyline",
    };

    private string SourceText() => Target.Kind switch
    {
        SkyObjectKind.Star => "Star: catalogue position (Hipparcos, or Tycho-2 for faint stars) with its proper motion, parallax and radial velocity, as straight-line space motion.",
        SkyObjectKind.DeepSky => "Deep-sky object: fixed J2000 position (OpenNGC, CC BY-SA 4.0, or the picture's published centre), no proper motion.",
        SkyObjectKind.PlanetMoon => "Jupiter's moons: Astronomy Engine's L1.2 theory, light time from Jupiter.",
        _ => "",
    };

    private static string ClockText(ObserverClock c, string label) => c.Kind switch
    {
        LocalClock.MeanSolar => "local mean time (UT + longitude/15)",
        LocalClock.ApparentSolar => "local apparent (sundial) time (mean time + the equation of time)",
        LocalClock.FixedOffset => $"a fixed offset {label} (no daylight saving)",
        _ => label == "LMT"
            ? "local mean time (UT + longitude/15): the zone's rules are used only from 1900 to 2200"
            : $"the time zone {c.Zone?.Id ?? "of the device"} ({label}), with its daylight saving",
    };

    private static string OneLine(string s) => s.Replace('\r', ' ').Replace('\n', ' ');
    private static string F(double v, string f) => v.ToString(f, Inv);
    private static string Signed(double v, string f) => (v >= 0 ? "+" : "-") + Math.Abs(v).ToString(f, Inv);
}
