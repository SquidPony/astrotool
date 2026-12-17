using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>
/// The Sun's day around an instant at a place, on the apparent (sundial) day: noon is the Sun's upper meridian transit
/// and the day runs from the apparent midnight before it to the one after. Rise and set are the upper limb on a flat
/// horizon with standard refraction (Astronomy Engine); null where the Sun does not rise or set (polar day or night).
/// </summary>
public sealed record SunDay(
    SkyTime Noon, SkyTime Highest, double HighestAltitudeDeg,
    SkyTime? PrevRise, SkyTime? PrevSet, SkyTime? Rise, SkyTime? Set, SkyTime? NextRise)
{
    public SkyTime Start => Noon.AddDays(-0.5);
    public SkyTime End => Noon.AddDays(0.5);
    public bool Covers(SkyTime t) => t >= Start && t < End;

    /// <summary>Most recent sunrise and sunset at or before <paramref name="t"/>.</summary>
    public SkyTime? LastRise(SkyTime t) => Rise is { } r && t >= r ? r : PrevRise;
    public SkyTime? LastSet(SkyTime t) => Set is { } s && t >= s ? s : PrevSet;

    /// <summary>The daylight or night period containing <paramref name="t"/>, or null in polar day or night.</summary>
    public (bool Day, SkyTime From, SkyTime To)? Period(SkyTime t)
    {
        if (Rise is { } r && Set is { } s && t >= r && t < s) return (true, r, s);
        if (Rise is { } r2 && t < r2 && PrevSet is { } ps) return (false, ps, r2);
        if (Set is { } s2 && t >= s2 && NextRise is { } nr) return (false, s2, nr);
        return null;
    }
}

/// <summary>
/// Hours of the day in several time systems: solar (apparent and mean), sidereal, dynamical, and the
/// historical systems built on sunrise, sunset and the apparent day.
/// </summary>
public static class TimeSystems
{
    /// <summary>Hours in [0, 24).</summary>
    public static double Wrap24(double h) => ((h % 24) + 24) % 24;

    /// <summary>
    /// Local apparent solar time (sundial time), hours: 12 + the hour angle of the apparent Sun of date, so 12:00 is the
    /// Sun on the meridian. Uses UT = UT1 (ΔT model) and the apparent sidereal time.
    /// </summary>
    public static double ApparentSolarHours(SkyTime t, GeoLocation where) =>
        Wrap24(AE.HourAngle(Body.Sun, t.Astro, where.ToObserver()) + 12);

    /// <summary>Local mean time, hours: UT + longitude/15.</summary>
    public static double MeanSolarHours(SkyTime t, double longitudeDeg) => Wrap24(Frac(t.Ut + 0.5) * 24 + longitudeDeg / 15);

    /// <summary>Equation of time (minutes): apparent − mean solar time; positive when a sundial is ahead of mean time.</summary>
    public static double EquationOfTimeMinutes(SkyTime t, GeoLocation where)
    {
        double d = ApparentSolarHours(t, where) - MeanSolarHours(t, where.LongitudeDeg);
        if (d > 12) d -= 24; else if (d < -12) d += 24;
        return d * 60;
    }

    /// <summary>Greenwich apparent sidereal time (hours): Earth rotation angle, long-term precession (Vondrák 2011), nutation (IAU 2000B).</summary>
    public static double GastHours(SkyTime t) => AE.SiderealTime(t.Astro);

    /// <summary>
    /// Greenwich mean sidereal time (hours): Earth rotation angle (IERS 2010) plus the precession in right ascension
    /// accumulated since J2000 (<see cref="Precession.SiderealAdvanceArcsec"/>; equal to the IAU 2006 polynomial of
    /// Capitaine et al. 2003 near the present), the same expression the apparent time uses without the equation of
    /// the equinoxes.
    /// </summary>
    public static double GmstHours(SkyTime t)
    {
        double du = t.Ut;
        double eraDeg = 360 * Frac(0.7790572732640 + 0.00273781191135448 * du + Frac(du));
        double T = (du + AstroCalendar.DeltaTSeconds(du) / 86400) / 36525;
        return Wrap24((eraDeg + Precession.SiderealAdvanceArcsec(T) / 3600) / 15);
    }

    /// <summary>The apparent solar day containing <paramref name="t"/> (see <see cref="SunDay"/>).</summary>
    public static SunDay Day(SkyTime t, GeoLocation where)
    {
        var obs = where.ToObserver();
        double lat = ApparentSolarHours(t, where);
        var midnight = t.AddHours(-lat);
        var noon = SkyTime.FromAstro(AE.SearchHourAngle(Body.Sun, obs, 0, midnight.AddHours(-0.25).Astro, +1).time);
        var start = noon.AddDays(-0.5);
        var end = noon.AddDays(0.5);
        SkyTime? Find(Direction dir, SkyTime from, double days) =>
            AE.SearchRiseSet(Body.Sun, obs, dir, from.Astro, days) is { } x ? SkyTime.FromAstro(x) : null;
        var (highest, alt) = Highest(noon, obs);
        return new SunDay(noon, highest, alt,
            PrevRise: Find(Direction.Rise, start, -1),
            PrevSet: Find(Direction.Set, start, -1),
            Rise: Find(Direction.Rise, start, 0.5),
            Set: Find(Direction.Set, noon, 0.5),
            NextRise: Find(Direction.Rise, end, 1));
    }

    /// <summary>
    /// When the Sun's centre is highest (airless altitude), by golden-section search within 40 minutes of the transit.
    /// It differs from the transit by seconds to a minute, because the Sun's declination changes through the day.
    /// </summary>
    private static (SkyTime At, double AltDeg) Highest(SkyTime noon, Observer obs)
    {
        double Alt(double ut)
        {
            var time = new AstroTime(ut);
            var eq = AE.Equator(Body.Sun, time, obs, EquatorEpoch.OfDate, Aberration.Corrected);
            return AE.Horizon(time, obs, eq.ra, eq.dec, Refraction.None).altitude;
        }
        const double G = 0.6180339887498949;
        double a = noon.Ut - 40 / 1440.0, b = noon.Ut + 40 / 1440.0;
        double c = b - G * (b - a), d = a + G * (b - a), fc = Alt(c), fd = Alt(d);
        while (b - a > 0.05 / 86400)
        {
            if (fc > fd) { b = d; d = c; fd = fc; c = b - G * (b - a); fc = Alt(c); }
            else { a = c; c = d; fc = fd; d = a + G * (b - a); fd = Alt(d); }
        }
        double m = (a + b) / 2;
        return (new SkyTime(m), Alt(m));
    }

    /// <summary>
    /// Seasonal (unequal, temporal) hours: daylight and night each divided into 12. Hour is 1-12 (the hour in
    /// progress), Elapsed the hours of that kind already passed (0-12), Length the length of one such hour in minutes.
    /// Null in polar day or night.
    /// </summary>
    public static (bool Day, int Hour, double Elapsed, double LengthMinutes)? SeasonalHour(SkyTime t, SunDay day)
    {
        if (day.Period(t) is not { } p) return null;
        double span = p.To - p.From;
        double elapsed = 12 * (t - p.From) / span;
        return (p.Day, Math.Min(12, (int)Math.Floor(elapsed) + 1), elapsed, span * 1440 / 12);
    }

    /// <summary>Chinese double-hours (shíchen), each two hours of apparent solar time, Zǐ centred on midnight.</summary>
    public static readonly (string Han, string Pinyin)[] Shichen =
    [
        ("子", "Zǐ"), ("丑", "Chǒu"), ("寅", "Yín"), ("卯", "Mǎo"), ("辰", "Chén"), ("巳", "Sì"),
        ("午", "Wǔ"), ("未", "Wèi"), ("申", "Shēn"), ("酉", "Yǒu"), ("戌", "Xū"), ("亥", "Hài"),
    ];

    /// <summary>Double-hour index (0 = Zǐ, 23:00-01:00) and whether it is the second half (正 zhèng) rather than the first (初 chū).</summary>
    public static (int Index, bool SecondHalf) ShichenAt(double hours)
    {
        double h = Wrap24(hours + 1);
        return ((int)(h / 2) % 12, h % 2 >= 1);
    }

    private static double Frac(double x) => x - Math.Floor(x);
}
