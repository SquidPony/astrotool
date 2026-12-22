using System.Globalization;

namespace AstroTool.Core.Sky;

/// <summary>What a shared sky view was drawn with: everything a figure legend needs to make it again.</summary>
public sealed record ViewCaptionInput
{
    public required string PlaceName { get; init; }
    public required double Lat { get; init; }
    public required double Lon { get; init; }
    public double HeightM { get; init; }
    public required SkyTime Time { get; init; }
    /// <summary>The observer's clock (zone or local mean time, and the calendar shown).</summary>
    public required ObserverClock Clock { get; init; }
    public required double Az { get; init; }
    public required double Alt { get; init; }
    public required double Fov { get; init; }
    public DeltaTModel DeltaT { get; init; } = DeltaTModel.StephensonMorrisonHohenkerk;
    public bool Refraction { get; init; } = true;
    /// <summary>Where the skyline came from (<see cref="HorizonProfile.Source"/>); null with a profile: unstated.</summary>
    public string? HorizonSource { get; init; }
    /// <summary>False: no measured skyline, a level horizon.</summary>
    public bool HasHorizon { get; init; }
    public string? AppVersion { get; init; }
    /// <summary>The view link (<see cref="ViewLink.Build"/>).</summary>
    public string? Link { get; init; }
}

/// <summary>
/// The caption of a shared sky view, in three forms from the same facts: a few short lines burned into the picture,
/// the text for a figure legend (the lines and the link), and key/value pairs for the PNG's text chunks (machine
/// readable: numbers in invariant form, the time as ISO UT and JD).
/// </summary>
public static class ViewCaption
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public const string RefractionOn = "Saemundsson (1986), standard atmosphere 10 °C, 1010 hPa; below −1° the inverse of Bennett (1982)";
    public const string RefractionOff = "none (geometric altitudes)";

    /// <summary>"51.17888° N, 1.82620° W".</summary>
    public static string Coordinates(double lat, double lon) =>
        string.Create(Inv, $"{Math.Abs(lat):0.00000}° {(lat >= 0 ? "N" : "S")}, {Math.Abs(lon):0.00000}° {(lon >= 0 ? "E" : "W")}");

    /// <summary>"21 Jun 2500 BCE (astronomical year −2499), Julian calendar" or "18 Dec 2026, Gregorian calendar".</summary>
    public static string DateText(CalendarDate d)
    {
        string s = $"{d.Day} {TimeText.MonthName(d.Month)} {AstroCalendar.YearText(d.Year)}";
        if (d.Year <= 0) s += $" (astronomical year {Signed(d.Year)})";
        return s + (d.Calendar == CalendarKind.Julian ? ", Julian calendar" : ", Gregorian calendar");
    }

    private static string Signed(int y) => y < 0 ? "−" + (-y).ToString(Inv) : y.ToString(Inv);

    /// <summary>"Julian before 15 Oct 1582, Gregorian after" for Auto, else the calendar named.</summary>
    public static string CalendarConvention(CalendarKind k) => k switch
    {
        CalendarKind.Julian => "proleptic Julian at all dates",
        CalendarKind.Gregorian => "proleptic Gregorian at all dates",
        _ => "Julian before 15 Oct 1582, Gregorian from then",
    };

    private static string Seconds(double s) =>
        Math.Abs(s) >= 100 ? Math.Round(s).ToString("#,0", Inv) + " s" : s.ToString("0.0", Inv) + " s";

    private static string Deg(double v, int decimals) => v.ToString("0." + new string('0', decimals), Inv) + "°";

    private static string FovText(double fov) => fov >= 1 ? Deg(fov, fov >= 10 ? 0 : 1) : (fov * 60).ToString("0", Inv) + "′";

    private static string HorizonText(ViewCaptionInput c) =>
        !c.HasHorizon ? "level (no skyline)" : string.IsNullOrWhiteSpace(c.HorizonSource) ? "skyline profile, source not stated" : c.HorizonSource!;

    /// <summary>The caption lines, without the link (for the picture's strip and the start of the legend).</summary>
    public static IReadOnlyList<string> Lines(ViewCaptionInput c)
    {
        var local = c.Clock.Local(c.Time);
        string zone = c.Clock.Offset(c.Time).Label;
        var ut = AstroCalendar.FromUtDays(c.Time.Ut, c.Clock.Calendar);
        double dt = DeltaT.Seconds(c.DeltaT, c.Time.Ut), sigma = DeltaT.CautiousSigmaSeconds(c.DeltaT, c.Time.Ut);
        return new[]
        {
            $"{c.PlaceName} · {Coordinates(c.Lat, c.Lon)} · {c.HeightM.ToString("0", Inv)} m",
            $"{DateText(local)}, {TimeText.ClockSeconds(local)} {zone} = {TimeText.ClockSeconds(ut)} UT{(ut.Day != local.Day ? " on " + ut.Day + " " + TimeText.MonthName(ut.Month) : "")} · JD {c.Time.JulianDay.ToString("0.00000", Inv)} · calendar: {CalendarConvention(c.Clock.Calendar)}",
            $"Looking az {Deg(c.Az, 1)}, alt {Deg(c.Alt, 1)}, field {FovText(c.Fov)} wide · ΔT {Seconds(dt)} ± {Seconds(sigma)} ({DeltaT.ShortName(c.DeltaT)})",
            $"Refraction: {(c.Refraction ? RefractionOn : RefractionOff)} · horizon: {HorizonText(c)}",
            $"AstroTool {c.AppVersion ?? "(version unknown)"}",
        };
    }

    /// <summary>The figure-legend text: the caption lines, then the view link.</summary>
    public static string Text(ViewCaptionInput c)
    {
        var lines = Lines(c).ToList();
        if (!string.IsNullOrEmpty(c.Link)) lines.Add("View link: " + c.Link);
        return string.Join("\n", lines) + "\n";
    }

    /// <summary>The PNG text pairs: "Title", "Description" (the legend) and "Software" (standard keywords),
    /// then "AstroTool.*" fields with plain values.</summary>
    public static IReadOnlyList<KeyValuePair<string, string>> Pairs(ViewCaptionInput c)
    {
        var ut = ViewLink.IsoTime(c.Time);
        var local = c.Clock.Local(c.Time);
        string N(double v, string f) => v.ToString(f, Inv);
        var list = new List<KeyValuePair<string, string>>
        {
            new("Title", $"Sky from {c.PlaceName}, {DateText(local)}"),
            new("Description", Text(c).TrimEnd('\n')),
            new("Software", "AstroTool " + (c.AppVersion ?? "")),
            new("AstroTool.place", c.PlaceName),
            new("AstroTool.lat_deg", N(c.Lat, "0.000000")),
            new("AstroTool.lon_deg", N(c.Lon, "0.000000")),
            new("AstroTool.height_m", N(c.HeightM, "0.0")),
            new("AstroTool.ut", ut.Iso),
            new("AstroTool.ut_calendar", ut.Calendar),
            new("AstroTool.jd_ut", N(c.Time.JulianDay, "0.000000")),
            new("AstroTool.local", $"{local.Year}-{local.Month:00}-{local.Day:00}T{TimeText.ClockSeconds(local)}"),
            new("AstroTool.local_zone", c.Clock.Offset(c.Time).Label),
            new("AstroTool.local_calendar", local.Calendar == CalendarKind.Julian ? "julian" : "gregorian"),
            new("AstroTool.calendar_convention", CalendarConvention(c.Clock.Calendar)),
            new("AstroTool.az_deg", N(c.Az, "0.000")),
            new("AstroTool.alt_deg", N(c.Alt, "0.000")),
            new("AstroTool.fov_deg", N(c.Fov, "0.000")),
            new("AstroTool.delta_t_model", DeltaT.Name(c.DeltaT)),
            new("AstroTool.delta_t_s", N(DeltaT.Seconds(c.DeltaT, c.Time.Ut), "0.0")),
            new("AstroTool.delta_t_sigma_s", N(DeltaT.CautiousSigmaSeconds(c.DeltaT, c.Time.Ut), "0.0")),
            new("AstroTool.refraction", c.Refraction ? RefractionOn : RefractionOff),
            new("AstroTool.horizon", HorizonText(c)),
        };
        if (!string.IsNullOrEmpty(c.Link)) list.Add(new("AstroTool.link", c.Link));
        return list;
    }
}
