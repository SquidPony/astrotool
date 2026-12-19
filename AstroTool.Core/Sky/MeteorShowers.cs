using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>
/// One annual meteor shower. Angles in degrees, J2000.0: the radiant at the peak, its daily drift, and the Sun's
/// ecliptic longitude at the peak (λ☉, equinox J2000.0, as the IMO gives it).
/// </summary>
/// <param name="ActiveDaysBefore">Days from the start of activity to the peak (the IMO's dates for 2026).</param>
/// <param name="Zhr">Zenithal hourly rate at the peak in recent returns: the rate an ideal observer would see with the
/// radiant overhead under a sky of limiting magnitude 6.5.</param>
/// <param name="Parent">Parent body; "(proposed)" where the link is not settled; null when none is named.</param>
public sealed record MeteorShower(string Code, string Name, double PeakSolarLongitude,
    int ActiveDaysBefore, int ActiveDaysAfter,
    double RadiantRaDeg, double RadiantDecDeg, double DriftRaDegPerDay, double DriftDecDegPerDay,
    int Zhr, int SpeedKmS, double PopulationIndex, string? Parent);

/// <summary>How dark it gets on the morning chosen for a shower: what the radiant and Moon figures refer to.</summary>
public enum ShowerDarkness { AstronomicalDawn, NoFullDarkness, SunUpAllNight, DarkAllDay }

/// <summary>A shower's peak in one year, with the radiant and the Moon at the site before the nearest dawn.</summary>
/// <param name="SeeAt">The moment the figures are for: the start of astronomical dawn (Sun 18° down) nearest the peak, or
/// the Sun's lowest point that night where it does not get that dark, or the peak itself where the Sun stays more than 18°
/// down all day (polar night).</param>
public sealed record ShowerPeak(MeteorShower Shower, SkyTime Peak, SkyTime SeeAt, ShowerDarkness Darkness, double SunAltitudeDeg,
    double RadiantAltitudeDeg, double RadiantAzimuthDeg, double MoonLitFraction, double MoonAltitudeDeg);

/// <summary>
/// The major annual meteor showers, with peaks found from the Sun's longitude for the year shown (never from fixed
/// calendar dates) and, for a site, the radiant's altitude and the Moon before dawn: the two things that decide what is
/// seen.
/// <para>Source of every number in <see cref="All"/>: International Meteor Organization, <i>2026 Meteor Shower
/// Calendar</i>, ed. J. Rendtel (IMO INFO(3-25), www.imo.net), Table 5 (Working List of Visual Meteor Showers: activity
/// period, maximum λ☉, radiant, V∞, r, ZHR) and Table 6 (radiant positions every five days, from which the daily drift is
/// the difference of the two entries either side of the peak, divided by the days between them). The Calendar states no
/// licence; only its numbers are used, as facts, and none of its text. Activity periods are the Calendar's 2026 dates
/// expressed as days from that year's maximum. Parent bodies as the Calendar names them (Lyrids, Perseids, Draconids,
/// Taurids, Leonids) and otherwise after P. Jenniskens 2006, <i>Meteor Showers and their Parent Comets</i> (Cambridge
/// University Press); links still argued are marked "(proposed)".</para>
/// <para>Deep time: streams evolve (the nodes move, filaments come and go, and some showers did not exist a few thousand
/// years ago), so the table is used only for <see cref="FirstYear"/>–<see cref="LastYear"/> CE and nothing is
/// extrapolated outside it (DECISIONS.md 2026-12-18 "Meteor showers").</para>
/// </summary>
public static class MeteorShowers
{
    public const int FirstYear = 1800, LastYear = 2200;

    public static readonly IReadOnlyList<MeteorShower> All = new MeteorShower[]
    {
        //       code   name                         λ☉ peak  before after  RA    Dec   dRA   dDec  ZHR  V   r    parent
        new("QUA", "Quadrantids",                    283.15,  6,  9,  230, +49,  0.6, -0.2,  80, 41, 2.1, "2003 EH1"),
        new("LYR", "Lyrids",                          32.32,  8,  8,  271, +34,  1.0,  0.0,  18, 49, 2.1, "C/1861 G1 (Thatcher)"),
        new("ETA", "Eta Aquariids",                   45.5,  17, 22,  338,  -1,  0.8, +0.4,  50, 66, 2.4, "1P/Halley"),
        new("SDA", "Southern Delta Aquariids",       128.0,  19, 23,  340, -16,  0.8, +0.3,  25, 41, 2.5, "96P/Machholz complex (proposed)"),
        new("CAP", "Alpha Capricornids",             128.0,  28, 15,  307, -10,  1.0, +0.3,   5, 23, 2.5, "169P/NEAT (proposed)"),
        new("PER", "Perseids",                       140.0,  27, 11,   48, +58,  1.2, +0.2, 100, 59, 2.2, "109P/Swift-Tuttle"),
        new("DRA", "Draconids",                      195.4,   3,  1,  262, +54,  0.0,  0.0,   5, 20, 2.6, "21P/Giacobini-Zinner"),
        new("ORI", "Orionids",                       208.0,  19, 17,   95, +16,  0.8,  0.0,  20, 66, 2.5, "1P/Halley"),
        new("STA", "Southern Taurids",               223.0,  46, 15,   52, +15,  0.8, +0.1,   7, 27, 2.3, "2P/Encke complex"),
        new("NTA", "Northern Taurids",               230.0,  23, 28,   58, +22,  1.0, +0.2,   5, 29, 2.3, "2P/Encke complex"),
        new("LEO", "Leonids",                        235.27, 11, 13,  152, +22,  0.6, -0.4,  15, 71, 2.5, "55P/Tempel-Tuttle"),
        new("GEM", "Geminids",                       262.2,  10,  6,  112, +33,  1.0,  0.0, 150, 35, 2.6, "(3200) Phaethon"),
        new("URS", "Ursids",                         270.7,   5,  4,  217, +76,  0.0, -0.4,  10, 33, 2.8, "8P/Tuttle"),
    };

    private static readonly RotationMatrix EqjToEcl = AE.Rotation_EQJ_ECL();
    private const double SunDegPerDay = 360.0 / 365.2422;

    /// <summary>True when <paramref name="t"/> is inside the years the shower table is used for.</summary>
    public static bool Modelled(SkyTime t) => t.Year >= FirstYear && t.Year < LastYear + 1;

    /// <summary>A plain note when any part of <paramref name="from"/>–<paramref name="to"/> is outside the modelled years; else null.</summary>
    public static string? NotModelledNote(SkyTime from, SkyTime to) =>
        Modelled(from) && Modelled(to) ? null
        : $"Meteor showers are listed only for {FirstYear}–{LastYear} CE. Streams change over centuries, so they are not modelled for this date.";

    /// <summary>The Sun's geocentric ecliptic longitude on the mean ecliptic and equinox of J2000.0, in degrees (λ☉ as meteor
    /// work uses it), from the app's ephemeris (Astronomy Engine, light time and aberration included).</summary>
    public static double SolarLongitudeJ2000(SkyTime t)
    {
        var v = AE.RotateVector(EqjToEcl, AE.GeoVector(Body.Sun, t.Astro, Aberration.Corrected));
        double lon = Math.Atan2(v.y, v.x) * 180.0 / Math.PI;
        return lon < 0 ? lon + 360.0 : lon;
    }

    /// <summary>The instant the Sun reaches the shower's peak λ☉ in calendar year <paramref name="year"/> (UT), or null
    /// outside the modelled years or when none falls in that year (a shower within a day of New Year can miss one: the
    /// Quadrantids peaked on 31 December 1799 and 1 January 1801).</summary>
    public static SkyTime? PeakTime(MeteorShower s, int year)
    {
        if (year < FirstYear || year > LastYear) return null;
        var jan1 = SkyTime.FromCalendar(new CalendarDate(year, 1, 1));
        var t = Converge(s, jan1);
        // A peak within a day or so of 1 January can converge to the instant just before it: then this year's is the next.
        if (t < jan1) t = Converge(s, t.AddDays(300));
        return t < SkyTime.FromCalendar(new CalendarDate(year + 1, 1, 1)) ? t : null;
    }

    /// <summary>The first instant at or after about <paramref name="guess"/> when λ☉ is the shower's peak value.</summary>
    private static SkyTime Converge(MeteorShower s, SkyTime guess)
    {
        var t = guess.AddDays(Wrap360(s.PeakSolarLongitude - SolarLongitudeJ2000(guess)) / SunDegPerDay);
        for (int i = 0; i < 8; i++)
        {
            double d = Wrap180(s.PeakSolarLongitude - SolarLongitudeJ2000(t));
            t = t.AddDays(d / SunDegPerDay);
            if (Math.Abs(d) < 1e-7) break;
        }
        return t;
    }

    /// <summary>Every shower peak between <paramref name="from"/> and <paramref name="to"/> inside the modelled years, with
    /// the circumstances at <paramref name="where"/>.</summary>
    public static List<ShowerPeak> Peaks(SkyTime from, SkyTime to, GeoLocation where)
    {
        var list = new List<ShowerPeak>();
        int y0 = Math.Max(FirstYear, (int)Math.Floor(from.Year) - 1), y1 = Math.Min(LastYear, (int)Math.Floor(to.Year) + 1);
        if (y0 > y1) return list;
        var obs = where.ToObserver();
        for (int year = y0; year <= y1; year++)
            foreach (var s in All)
                if (PeakTime(s, year) is { } p && p >= from && p <= to && Modelled(p))
                    list.Add(At(s, p, obs));
        list.Sort((a, b) => a.Peak.CompareTo(b.Peak));
        return list;
    }

    /// <summary>The shower's circumstances at the morning nearest its peak.</summary>
    internal static ShowerPeak At(MeteorShower s, SkyTime peak, Observer obs)
    {
        // The start of astronomical dawn nearest the peak: the end of the dark night most observers would use.
        SkyTime? best = null;
        var from = peak.AddDays(-1.0).Astro;
        for (int guard = 0; guard < 4; guard++)
        {
            var hit = AE.SearchAltitude(Body.Sun, obs, Direction.Rise, from, peak.AddDays(1.0).Ut - from.ut, -18.0);
            if (hit is null) break;
            var h = SkyTime.FromAstro(hit);
            if (best is not { } b || Math.Abs(h - peak) < Math.Abs(b - peak)) best = h;
            from = hit.AddDays(0.01);
        }

        SkyTime at;
        ShowerDarkness dark;
        if (best is { } dawn) { at = dawn; dark = ShowerDarkness.AstronomicalDawn; }
        else
        {
            // No astronomical darkness (high latitude near midsummer): the Sun's lowest point that night instead.
            var lower = AE.SearchHourAngle(Body.Sun, obs, 12.0, peak.AddDays(-0.5).Astro, +1);
            at = SkyTime.FromAstro(lower.time);
            double low = SunAltitude(at, obs);
            dark = low > -0.833 ? ShowerDarkness.SunUpAllNight : low > -18.0 ? ShowerDarkness.NoFullDarkness : ShowerDarkness.DarkAllDay;
            if (dark == ShowerDarkness.DarkAllDay) at = peak; // polar night: no dawn to wait for
        }

        double days = at - peak;
        var radiant = new Spherical(s.RadiantDecDeg + s.DriftDecDegPerDay * days, s.RadiantRaDeg + s.DriftRaDegPerDay * days, 1.0);
        var hor = AE.HorizonFromVector(AE.RotateVector(AE.Rotation_EQJ_HOR(at.Astro, obs), AE.VectorFromSphere(radiant, at.Astro)),
            Refraction.Normal);
        return new ShowerPeak(s, peak, at, dark, SunAltitude(at, obs), hor.lat, hor.lon,
            AE.Illumination(Body.Moon, at.Astro).phase_fraction, MoonAltitude(at, obs));
    }

    /// <summary>The events list's line for one peak.</summary>
    public static SkyEvent ToEvent(ShowerPeak p)
    {
        var s = p.Shower;
        string active = $"active about {DayMonth(p.Peak.AddDays(-s.ActiveDaysBefore))}–{DayMonth(p.Peak.AddDays(s.ActiveDaysAfter))}";
        string when = p.Darkness switch
        {
            ShowerDarkness.AstronomicalDawn => "Before the nearest dawn",
            ShowerDarkness.NoFullDarkness => $"No full darkness; at the darkest (Sun {-p.SunAltitudeDeg:F0}° down)",
            ShowerDarkness.SunUpAllNight => "Sun up all night; at its lowest",
            _ => "Dark all day; at the peak",
        };
        string radiant = p.RadiantAltitudeDeg >= 0 ? $"radiant {p.RadiantAltitudeDeg:F0}° up" : $"radiant below the horizon ({p.RadiantAltitudeDeg:F0}°)";
        string moon = $"Moon {p.MoonLitFraction * 100:F0}% lit, {(p.MoonAltitudeDeg > 0 ? "up" : "down")}";
        string parent = s.Parent is null ? "" : $" · {s.Parent}";
        string detail = $"ZHR {s.Zhr} · {s.SpeedKmS} km/s{parent} · λ☉ {s.PeakSolarLongitude:0.0#}° · {active}. {when}: {radiant}, {moon}.";
        return new SkyEvent(p.Peak, SkyEventKind.MeteorShowerPeak, SkyEventCategory.Meteors, "", $"{s.Name} peak", detail, p.SeeAt);
    }

    private static string DayMonth(SkyTime t)
    {
        var d = AstroCalendar.FromUtDays(t.Ut);
        return $"{d.Day} {TimeText.MonthName(d.Month)}";
    }

    /// <summary>The Sun's centre, geometric, as twilight is defined (and as the dawn search uses it).</summary>
    private static double SunAltitude(SkyTime t, Observer obs) => Altitude(Body.Sun, t, obs, Refraction.None);

    /// <summary>The Moon's centre with standard refraction: "up" as it would be seen.</summary>
    private static double MoonAltitude(SkyTime t, Observer obs) => Altitude(Body.Moon, t, obs, Refraction.Normal);

    private static double Altitude(Body body, SkyTime t, Observer obs, Refraction refraction)
    {
        var eq = AE.Equator(body, t.Astro, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        return AE.Horizon(t.Astro, obs, eq.ra, eq.dec, refraction).altitude;
    }

    private static double Wrap360(double a) => ((a % 360.0) + 360.0) % 360.0;
    private static double Wrap180(double a) => Wrap360(a + 180.0) - 180.0;
}
