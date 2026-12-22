using System.Globalization;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>What a solar eclipse is at one place.</summary>
public enum SiteSolarType { None, Partial, Annular, Total }

/// <summary>
/// One instant of an eclipse as seen from the site. <see cref="AltitudeDeg"/> and <see cref="AzimuthDeg"/> are the
/// Sun's centre (solar eclipse) or the Moon's centre (lunar eclipse), topocentric, altitude with standard refraction.
/// <see cref="Up"/>: upper limb on or above a flat horizon (airless altitude of the centre above −0.833°).
/// <see cref="ApparentSolarHours"/> is local apparent solar (sundial) time, 12 h = Sun on the meridian;
/// <see cref="MeanSolarHours"/> is local mean time, UT + longitude/15.
/// </summary>
public sealed record EclipseMoment(SkyTime Ut, double AltitudeDeg, double AzimuthDeg, bool Up,
    double ApparentSolarHours, double MeanSolarHours, double? SunAltitudeDeg = null);

/// <summary>
/// Local circumstances of a solar eclipse for one value of ΔT (nominal + <see cref="ShiftSeconds"/>).
/// <see cref="Type"/>, <see cref="Magnitude"/> and <see cref="Obscuration"/> are geometric (the horizon ignored), at the
/// moment the site is nearest the shadow axis; <see cref="Seen"/>, <see cref="SeenMagnitude"/> and
/// <see cref="SeenObscuration"/> are the largest phase with the Sun up. Magnitude: fraction of the Sun's diameter
/// covered (partial), or the Moon/Sun diameter ratio (annular, total). Obscuration: fraction of the disc's area.
/// <see cref="Horizon"/> is the sunrise or sunset that falls between first and last contact, if any.
/// </summary>
public sealed record SolarCircumstances(
    double ShiftSeconds, double DeltaTSeconds, double SiteShiftDeg,
    SiteSolarType Type, SiteSolarType Seen, double Magnitude, double Obscuration, double SeenMagnitude, double SeenObscuration,
    EclipseMoment? Max, EclipseMoment? Begin, EclipseMoment? End, EclipseMoment? CentralBegin, EclipseMoment? CentralEnd,
    EclipseMoment? Horizon, bool Rising)
{
    public double CentralSeconds => CentralBegin != null && CentralEnd != null ? (CentralEnd.Ut - CentralBegin.Ut) * 86400 : 0;
}

/// <summary>
/// A range of ΔT (absolute, seconds) for which the site lies inside the path of totality or annularity with the Sun up
/// at maximum. <see cref="OpenLow"/>/<see cref="OpenHigh"/>: the range runs past the end of the search.
/// <see cref="HorizonLow"/>/<see cref="HorizonHigh"/>: that end is set by the Sun reaching the horizon ("sunrise" or
/// "sunset"), not by the edge of the path. <see cref="Probability"/>: chance that ΔT falls in the range, taking ΔT as
/// normally distributed about the model value with the model's σ.
/// </summary>
public sealed record DeltaTWindow(double FromSeconds, double ToSeconds, SiteSolarType Type, bool OpenLow, bool OpenHigh,
    string? HorizonLow, string? HorizonHigh, double Probability);

public abstract record HistoricalEclipse(SkyTime Greatest, double DeltaTSeconds, double SigmaSeconds,
    double EspenakMeeusDeltaTSeconds, double SearchHalfRangeSeconds, string Summary)
{
    /// <summary>Something of the eclipse is above the horizon at the site for at least one of the five ΔT values.</summary>
    public abstract bool SeenInAnyVariant { get; }
    public abstract bool IsSolar { get; }
}

/// <summary>
/// A solar eclipse with circumstances at the site for ΔT − 2σ, − σ, nominal, + σ, + 2σ (<see cref="Variants"/>, in
/// that order). <see cref="Greatest"/> is the instant of greatest eclipse (shadow axis nearest the Earth's centre),
/// UT on the nominal ΔT; <see cref="CentralLatDeg"/>/<see cref="CentralLonDeg"/> where the axis meets the ground then.
/// </summary>
public sealed record HistoricalSolarEclipse(SkyTime Greatest, double DeltaTSeconds, double SigmaSeconds,
    double EspenakMeeusDeltaTSeconds, double SearchHalfRangeSeconds, string Summary,
    EclipseKind GlobalKind, double? CentralLatDeg, double? CentralLonDeg, double AxisDistanceKm,
    IReadOnlyList<SolarCircumstances> Variants, IReadOnlyList<DeltaTWindow> CentralWindows)
    : HistoricalEclipse(Greatest, DeltaTSeconds, SigmaSeconds, EspenakMeeusDeltaTSeconds, SearchHalfRangeSeconds, Summary)
{
    public SolarCircumstances Nominal => Variants[2];
    public override bool SeenInAnyVariant => Variants.Any(v => v.Seen != SiteSolarType.None) || CentralWindows.Count > 0;
    public override bool IsSolar => true;
}

/// <summary>A contact of a lunar eclipse: P1/P4 penumbral, U1/U4 partial, U2/U3 total, Max; minutes from maximum.</summary>
public sealed record LunarContact(string Code, string Name, double OffsetMinutes);

/// <summary>The contacts of a lunar eclipse at the site for one ΔT, in the order of <see cref="HistoricalLunarEclipse.Contacts"/>.</summary>
public sealed record LunarCircumstances(double ShiftSeconds, double DeltaTSeconds, double SiteShiftDeg, IReadOnlyList<EclipseMoment> Moments);

/// <summary>A range of ΔT (absolute, seconds) for which the Moon is above the horizon at maximum eclipse.</summary>
public sealed record MoonUpWindow(double FromSeconds, double ToSeconds, bool OpenLow, bool OpenHigh);

public sealed record HistoricalLunarEclipse(SkyTime Greatest, double DeltaTSeconds, double SigmaSeconds,
    double EspenakMeeusDeltaTSeconds, double SearchHalfRangeSeconds, string Summary,
    EclipseKind Kind, double UmbralMagnitude, double PenumbralMagnitude,
    IReadOnlyList<LunarContact> Contacts, IReadOnlyList<LunarCircumstances> Variants, IReadOnlyList<MoonUpWindow> MaxUpWindows)
    : HistoricalEclipse(Greatest, DeltaTSeconds, SigmaSeconds, EspenakMeeusDeltaTSeconds, SearchHalfRangeSeconds, Summary)
{
    public LunarCircumstances Nominal => Variants[2];
    public override bool SeenInAnyVariant => Variants.Any(v => MainUp(v).Any(u => u));
    public override bool IsSolar => false;

    /// <summary>Indexes into <see cref="Contacts"/> of the phase that matters: umbral contacts and maximum, or the maximum alone for a penumbral eclipse.</summary>
    public IEnumerable<int> MainIndexes => Enumerable.Range(0, Contacts.Count)
        .Where(i => Kind == EclipseKind.Penumbral ? Contacts[i].Code == "Max" : Contacts[i].Code[0] != 'P');

    public IEnumerable<bool> MainUp(LunarCircumstances v) => MainIndexes.Select(i => v.Moments[i].Up);
}

/// <summary>
/// Eclipses of the past at a place, and how they depend on ΔT (Stephenson's method read backwards: a record of a total
/// eclipse at a known place limits ΔT; here the limits are worked out for every eclipse).
/// <para>
/// ΔT and geography. The Sun, Moon and shadow are functions of TT; ΔT only sets how far the Earth has turned at a
/// given TT. A larger ΔT means an earlier UT at the same TT, so the Earth has turned less: the site stands
/// 360.9856°/day × δ (15.041°/h, 0.0041781°/s) further WEST in space than with the nominal ΔT, and the eclipse falls
/// that much further EAST on the map. So "ΔT + δ at the site" is computed as "nominal ΔT at a site moved west by
/// 0.0041781° × δ", exactly: in this engine precession and nutation depend on TT and only the Earth rotation angle on
/// UT, so the two are the same geometry (checked against <see cref="DeltaT.ShiftOnThisThread(double)"/>: contact times
/// agree to 0.2 s, which is the size of the Sun/Moon interpolation used here, see DECISIONS.md). What the equivalence
/// leaves out is physical, not numerical: polar motion and the variation of ΔT within the hours of one eclipse, both
/// far below a second. Local times do change: every event is δ earlier on the site's clock.
/// </para>
/// <para>
/// Geometry is Astronomy Engine's (corrected to DE441, see Vendor/AstronomyEngine/README.md): the Moon's shadow cone
/// from its mean radius 1737.4 km and the Sun's 695,700 km, the site on the WGS-84-like ellipsoid with its height; the
/// Earth's shadow for lunar eclipses enlarged by an 88 km atmosphere. The lunar limb profile is not modelled, so a
/// path edge is good to a few km (a second or two of ΔT) at best. Horizon: flat, standard refraction.
/// </para>
/// </summary>
public static partial class HistoricalEclipses
{
    /// <summary>Earth rotation, degrees per second of UT (360° × 1.00273781191135448 / 86400).</summary>
    public const double RotationDegPerSecond = 360.0 * 1.00273781191135448 / 86400.0;

    /// <summary>Airless altitude of a disc's centre when its upper limb is on a flat horizon (34′ refraction + 16′).</summary>
    public const double HorizonAltDeg = -0.8333;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly int[] SigmaSteps = { -2, -1, 0, 1, 2 };

    /// <summary>The half-width of the ΔT search around the nominal value: 5σ, but at least 2 h and at most 6 h.</summary>
    public static double SearchHalfRange(double sigmaSeconds) => Math.Clamp(5 * sigmaSeconds, 7200, 21600);

    /// <summary>
    /// All solar and/or lunar eclipses with greatest eclipse in [from, to], oldest first, with circumstances at the
    /// site. Synchronous and CPU-bound: call it off the UI thread. <paramref name="progress"/> gets 0…1.
    /// </summary>
    public static List<HistoricalEclipse> Find(GeoLocation site, SkyTime from, SkyTime to, bool solar, bool lunar,
        Action<double>? progress = null, CancellationToken cancel = default)
    {
        var list = new List<HistoricalEclipse>();
        double span = Math.Max(1e-9, to - from), parts = (solar ? 1 : 0) + (lunar ? 1 : 0), done = 0;
        // Start a little early: the search starts at the next new or full moon, and greatest eclipse can precede it.
        var start = from.AddDays(-1).Astro;
        if (solar)
        {
            var g = AE.SearchGlobalSolarEclipse(start);
            while (g.peak.ut <= to.Ut)
            {
                cancel.ThrowIfCancellationRequested();
                if (g.peak.ut >= from.Ut) list.Add(Solar(g, site));
                progress?.Invoke((done + Math.Clamp((g.peak.ut - from.Ut) / span, 0, 1)) / parts);
                g = AE.NextGlobalSolarEclipse(g.peak);
            }
            done++;
        }
        if (lunar)
        {
            var e = AE.SearchLunarEclipse(start);
            while (e.peak.ut <= to.Ut)
            {
                cancel.ThrowIfCancellationRequested();
                if (e.peak.ut >= from.Ut) list.Add(Lunar(e, site));
                progress?.Invoke((done + Math.Clamp((e.peak.ut - from.Ut) / span, 0, 1)) / parts);
                e = AE.NextLunarEclipse(e.peak);
            }
        }
        list.Sort((a, b) => a.Greatest.CompareTo(b.Greatest));
        progress?.Invoke(1);
        return list;
    }

    /// <summary>Local circumstances of the solar eclipse whose greatest eclipse is nearest <paramref name="near"/> (within 20 days), for ΔT + shift.</summary>
    public static SolarCircumstances? SolarAt(GeoLocation site, SkyTime near, double shiftSeconds)
    {
        var g = AE.SearchGlobalSolarEclipse(near.AddDays(-20).Astro);
        if (Math.Abs(g.peak.ut - near.Ut) > 20) return null;
        return new SolarGeometry(g.peak, site).Circumstances(shiftSeconds);
    }

    // ------------------------------------------------------------------------------------------------------------
    // Solar
    // ------------------------------------------------------------------------------------------------------------

    private static HistoricalSolarEclipse Solar(GlobalSolarEclipseInfo g, GeoLocation site)
    {
        double ut = g.peak.ut, dt = DeltaT.Seconds(ut), sigma = DeltaT.CautiousSigmaSeconds(ut), range = SearchHalfRange(sigma);
        var geo = new SolarGeometry(g.peak, site);
        var variants = SigmaSteps.Select(n => geo.Circumstances(n * sigma)).ToList();
        var windows = g.kind == EclipseKind.Partial ? new List<DeltaTWindow>() : geo.CentralWindows(dt, sigma, range);
        bool central = g.kind != EclipseKind.Partial;
        return new HistoricalSolarEclipse(SkyTime.FromAstro(g.peak), dt, sigma, DeltaT.Seconds(DeltaTModel.EspenakMeeus, ut), range,
            SolarSummary(variants, windows, dt, sigma, range, central), g.kind,
            central && !double.IsNaN(g.latitude) ? g.latitude : null, central && !double.IsNaN(g.longitude) ? g.longitude : null,
            g.distance, variants, windows);
    }

    private static string SolarSummary(List<SolarCircumstances> variants, List<DeltaTWindow> windows, double dt, double sigma,
        double range, bool central)
    {
        var nom = variants[2];
        string nominal = Describe(nom);
        string dtText = $"nominal ΔT {Secs(dt)} s ± {DateReliability.Span(sigma)}";
        if (windows.Count > 0)
        {
            var w = windows.MinBy(x => dt < x.FromSeconds ? x.FromSeconds - dt : dt > x.ToSeconds ? dt - x.ToSeconds : 0)!;
            string kind = w.Type == SiteSolarType.Total ? "Total" : "Annular";
            string interval = w.OpenLow && w.OpenHigh ? $"any ΔT within {DateReliability.Span(range)} of nominal"
                : w.OpenLow ? $"ΔT below {Secs(w.ToSeconds)} s"
                : w.OpenHigh ? $"ΔT above {Secs(w.FromSeconds)} s"
                : $"ΔT {Secs(w.FromSeconds)}–{Secs(w.ToSeconds)} s";
            double p = windows.Where(x => x.Type == w.Type).Sum(x => x.Probability);
            string word = kind.ToLowerInvariant();
            string verdict = p >= 0.95 ? $"almost certainly {word}" : p >= 0.68 ? $"likely {word}" : p >= 0.32 ? $"may have been {word}"
                : p >= 0.05 ? $"probably not {word}" : $"not {word} unless ΔT is {SigmaAway(w, dt, sigma)} from nominal";
            string also = windows.Count > 1 ? $" ({windows.Count} ranges; nearest shown)" : "";
            string atNom = nom.Seen is SiteSolarType.Total or SiteSolarType.Annular ? "" : $"; at nominal ΔT: {nominal}";
            return $"{kind} here for {interval}{also}; {dtText} → {verdict} ({Percent(p)}){atNom}";
        }
        if (variants.All(v => v.Seen == SiteSolarType.None))
            return variants.Any(v => v.Type != SiteSolarType.None)
                ? $"Not seen here: Sun below the horizon ({dtText})"
                : $"Not seen here ({dtText})";
        var seen = variants.Where(v => v.Seen != SiteSolarType.None).ToList();
        double lo = seen.Min(v => v.SeenMagnitude), hi = seen.Max(v => v.SeenMagnitude);
        string spread = sigma < 1 ? "" : seen.Count < variants.Count
            ? $"; over ±2σ: from not seen to magnitude {hi.ToString("F2", Inv)}"
            : $"; over ±2σ: magnitude {lo.ToString("F2", Inv)}–{hi.ToString("F2", Inv)}";
        string path = central ? $" Never central here for ΔT within {DateReliability.Span(range)} of nominal." : "";
        return $"At nominal ΔT: {nominal}{spread} ({dtText}).{path}";
    }

    /// <summary>"total, Sun 42° up", "partial, magnitude 0.83 at sunrise", "not seen (Sun below the horizon)".</summary>
    public static string Describe(SolarCircumstances c)
    {
        if (c.Type == SiteSolarType.None) return "no eclipse here";
        if (c.Seen == SiteSolarType.None) return "not seen (Sun below the horizon)";
        string mag = c.SeenMagnitude.ToString("F2", Inv);
        if (c.Max is { Up: true } m)
        {
            string horizon = c.Horizon == null ? "" : c.Rising ? ", Sun rises eclipsed" : ", Sun sets eclipsed";
            // Whole degrees; a Sun just up can have a refracted centre a few tenths below 0, which must not print as "-0".
            double r = Math.Round(m.AltitudeDeg);
            string alt = (r == 0 ? 0 : r).ToString("F0", Inv);
            return c.Seen switch
            {
                SiteSolarType.Total => $"total, Sun {alt}° up{horizon}",
                SiteSolarType.Annular => $"annular, Sun {alt}° up{horizon}",
                _ => $"partial, magnitude {mag}, Sun {alt}° up{horizon}",
            };
        }
        string when = c.Rising ? "at sunrise" : "at sunset";
        return c.Seen switch
        {
            SiteSolarType.Total => $"total {when}",
            SiteSolarType.Annular => $"annular {when}",
            _ => $"partial, magnitude {mag} {when} (maximum below the horizon)",
        };
    }

    private static string SigmaAway(DeltaTWindow w, double dt, double sigma)
    {
        double d = dt < w.FromSeconds ? w.FromSeconds - dt : dt - w.ToSeconds;
        return $"{(d / sigma).ToString("F1", Inv)}σ ({DateReliability.Span(d)})";
    }

    /// <summary>
    /// Sun, Moon and site around one solar eclipse, as functions of TT: Sun and Moon tabulated every 6 minutes for
    /// ± 4 h and interpolated with a cubic through four points (Catmull-Rom; error below a metre), the site turned
    /// about the pole of date. Evaluating the shadow at the site for any time and any ΔT shift then costs a few
    /// dozen nanoseconds, which is what makes the ΔT searches cheap.
    /// </summary>
    private sealed partial class SolarGeometry
    {
        private const int Half = 40;
        private const double Step = 6.0 / 1440.0;
        private const double Edge = Half * Step;
        private const double RadPerDay = 2 * Math.PI * 1.00273781191135448;
        private const double Au = AE.KM_PER_AU, SunR = AE.SUN_RADIUS_KM, MoonR = AE.MOON_MEAN_RADIUS_KM;

        private readonly double _ut0;
        private readonly GeoLocation _site;
        private readonly double[] _mx, _my, _mz, _sx, _sy, _sz;   // geocentric Moon and Sun, EQJ, AU
        private readonly double[,] _rot;                           // equator of date -> EQJ
        private double _ox, _oy, _oz;                              // site at ut0, equator of date, AU
        private readonly double _upAirless;                        // airless altitude of the Sun's centre above which it counts as up

        /// <param name="upAirlessDeg">The Sun counts as up when its centre's airless altitude exceeds this: the flat
        /// horizon and upper limb by default, a record's own horizon for <see cref="Satisfies"/>.</param>
        public SolarGeometry(AstroTime greatest, GeoLocation site, double upAirlessDeg = HorizonAltDeg)
        {
            _ut0 = greatest.ut;
            _site = site;
            _upAirless = upAirlessDeg;
            int n = 2 * Half + 3;   // one extra point at each end for the cubic
            _mx = new double[n]; _my = new double[n]; _mz = new double[n];
            _sx = new double[n]; _sy = new double[n]; _sz = new double[n];
            for (int i = 0; i < n; i++)
            {
                var t = new AstroTime(_ut0 + (i - 1 - Half) * Step);
                var m = AE.GeoMoon(t);
                var s = AE.GeoVector(Body.Sun, t, Aberration.Corrected);
                _mx[i] = m.x; _my[i] = m.y; _mz[i] = m.z;
                _sx[i] = s.x; _sy[i] = s.y; _sz[i] = s.z;
            }
            _rot = AE.Rotation_EQD_EQJ(greatest).rot;
            var o = AE.ObserverVector(greatest, site.ToObserver(), EquatorEpoch.OfDate);
            _ox = o.x; _oy = o.y; _oz = o.z;
        }

        private struct Shadow
        {
            public double R, K, P;                 // km: site to axis, umbra radius (negative: antumbra), penumbra radius
            public double SunRad, MoonRad, Sep;    // radians, as seen from the site
        }

        /// <summary>The Moon's shadow at the site, x days from greatest eclipse, with ΔT = nominal + shift.</summary>
        private Shadow At(double x, double shift, bool discs = false)
        {
            double f = Math.Clamp(x / Step + Half, 0, 2 * Half);
            int i = Math.Min((int)f, 2 * Half - 1);
            return At(i, f - i, shift, discs);
        }

        /// <summary>The same at tabulated point <paramref name="i"/> (0 … 2·Half) plus the fraction <paramref name="w"/> of a step.</summary>
        private Shadow At(int i, double w, double shift, bool discs = false)
        {
            double x = (i + w - Half) * Step;
            double mx, my, mz, sx, sy, sz;
            if (w == 0)
            {
                mx = _mx[i + 1]; my = _my[i + 1]; mz = _mz[i + 1];
                sx = _sx[i + 1]; sy = _sy[i + 1]; sz = _sz[i + 1];
            }
            else
            {
                // Catmull-Rom weights for the points i-1 … i+2 (stored at i … i+3).
                double w2 = w * w, w3 = w2 * w;
                double c0 = (-w3 + 2 * w2 - w) / 2, c1 = (3 * w3 - 5 * w2 + 2) / 2, c2 = (-3 * w3 + 4 * w2 + w) / 2, c3 = (w3 - w2) / 2;
                mx = c0 * _mx[i] + c1 * _mx[i + 1] + c2 * _mx[i + 2] + c3 * _mx[i + 3];
                my = c0 * _my[i] + c1 * _my[i + 1] + c2 * _my[i + 2] + c3 * _my[i + 3];
                mz = c0 * _mz[i] + c1 * _mz[i + 1] + c2 * _mz[i + 2] + c3 * _mz[i + 3];
                sx = c0 * _sx[i] + c1 * _sx[i + 1] + c2 * _sx[i + 2] + c3 * _sx[i + 3];
                sy = c0 * _sy[i] + c1 * _sy[i + 1] + c2 * _sy[i + 2] + c3 * _sy[i + 3];
                sz = c0 * _sz[i] + c1 * _sz[i + 1] + c2 * _sz[i + 2] + c3 * _sz[i + 3];
            }

            // The site: turned with the Earth for x days, and back by the extra ΔT (see the class remarks).
            double a = RadPerDay * (x - shift / 86400.0), c = Math.Cos(a), s = Math.Sin(a);
            double ex = c * _ox - s * _oy, ey = s * _ox + c * _oy, ez = _oz;
            double ox = _rot[0, 0] * ex + _rot[1, 0] * ey + _rot[2, 0] * ez;
            double oy = _rot[0, 1] * ex + _rot[1, 1] * ey + _rot[2, 1] * ez;
            double oz = _rot[0, 2] * ex + _rot[1, 2] * ey + _rot[2, 2] * ez;

            // As Astronomy.LocalMoonShadow / CalcShadow: target = site from the Moon, dir = Moon from the Sun.
            double tx = ox - mx, ty = oy - my, tz = oz - mz;
            double dx = mx - sx, dy = my - sy, dz = mz - sz;
            double u = (dx * tx + dy * ty + dz * tz) / (dx * dx + dy * dy + dz * dz);
            double px = u * dx - tx, py = u * dy - ty, pz = u * dz - tz;
            var sh = new Shadow
            {
                R = Au * Math.Sqrt(px * px + py * py + pz * pz),
                K = SunR - (1 + u) * (SunR - MoonR),
                P = -SunR + (1 + u) * (SunR + MoonR),
            };
            if (discs)
            {
                double hx = dx + tx, hy = dy + ty, hz = dz + tz;   // site from the Sun
                double lo = Math.Sqrt(tx * tx + ty * ty + tz * tz), ho = Math.Sqrt(hx * hx + hy * hy + hz * hz);
                sh.SunRad = Math.Asin(SunR / Au / ho);
                sh.MoonRad = Math.Asin(MoonR / Au / lo);
                sh.Sep = Math.Acos(Math.Clamp((tx * hx + ty * hy + tz * hz) / (lo * ho), -1, 1));
            }
            return sh;
        }

        private static SiteSolarType TypeOf(in Shadow s) =>
            s.R < Math.Abs(s.K) ? (s.K > 0.014 ? SiteSolarType.Total : SiteSolarType.Annular)   // 14 m: the engine's own bias
            : s.R < s.P ? SiteSolarType.Partial : SiteSolarType.None;

        private (SiteSolarType Type, double Magnitude, double Obscuration) Phase(double x, double shift)
        {
            var s = At(x, shift, discs: true);
            var type = TypeOf(s);
            double ratio = s.MoonRad / s.SunRad;
            return type switch
            {
                SiteSolarType.Total => (type, ratio, 1),
                SiteSolarType.Annular => (type, ratio, ratio * ratio),
                SiteSolarType.Partial => (type, Math.Max(0, (s.SunRad + s.MoonRad - s.Sep) / (2 * s.SunRad)), DiscOverlap(s.SunRad, s.MoonRad, s.Sep)),
                _ => (type, 0, 0),
            };
        }

        /// <summary>Area of the first disc (radius a) covered by the second (radius b), centres c apart, as a fraction.</summary>
        private static double DiscOverlap(double a, double b, double c)
        {
            if (c >= a + b) return 0;
            if (c <= Math.Abs(a - b)) return a <= b ? 1 : b * b / (a * a);
            double x = (a * a - b * b + c * c) / (2 * c), y2 = a * a - x * x;
            if (y2 <= 0) return a <= b ? 1 : b * b / (a * a);
            double y = Math.Sqrt(y2);
            return (a * a * Math.Acos(x / a) - x * y + b * b * Math.Acos((c - x) / b) - (c - x) * y) / (Math.PI * a * a);
        }

        /// <summary>
        /// The time (days from greatest eclipse) when the site is nearest the axis (<paramref name="central"/> false:
        /// least R) or deepest in the umbra (true: least R − |K|), and that least value in km. False when the minimum
        /// lies at the edge of the tabulated ± 4 h, i.e. the eclipse does not reach the site.
        /// </summary>
        private bool Peak(double shift, bool central, out double x, out double value)
        {
            double F(double t) { var s = At(t, shift); return central ? s.R - Math.Abs(s.K) : s.R; }
            int best = 0;
            double bestV = double.MaxValue;
            for (int i = 0; i <= 2 * Half; i++)
            {
                var s = At(i, 0, shift);
                double v = central ? s.R - Math.Abs(s.K) : s.R;
                if (v < bestV) { bestV = v; best = i; }
            }
            x = (best - Half) * Step;
            value = bestV;
            if (best == 0 || best == 2 * Half) return false;
            const double g = 0.6180339887498949;
            double a = x - Step, b = x + Step, c = b - g * (b - a), d = a + g * (b - a), fc = F(c), fd = F(d);
            while (b - a > 0.2 / 86400)
            {
                if (fc < fd) { b = d; d = c; fd = fc; c = b - g * (b - a); fc = F(c); }
                else { a = c; c = d; fc = fd; d = a + g * (b - a); fd = F(d); }
            }
            x = (a + b) / 2;
            value = F(x);
            return true;
        }

        /// <summary>Root of f between a point where it is positive (inside) and one where it is negative, to 0.05 s.</summary>
        private static double Bisect(Func<double, double> f, double inside, double outside)
        {
            for (int i = 0; i < 40 && Math.Abs(outside - inside) > 0.05 / 86400; i++)
            {
                double m = (inside + outside) / 2;
                if (f(m) > 0) inside = m; else outside = m;
            }
            return (inside + outside) / 2;
        }

        /// <summary>The contact where f turns negative, stepping from the peak in the given direction; NaN if it never does inside the table.</summary>
        private static double Contact(Func<double, double> f, double peak, double step)
        {
            double a = peak;
            for (int i = 0; i < 400; i++)
            {
                double b = a + step;
                if (Math.Abs(b) > Edge) return double.NaN;
                if (f(b) <= 0) return Bisect(f, a, b);
                a = b;
            }
            return double.NaN;
        }

        private Observer Shifted(double shift)
        {
            double lon = _site.LongitudeDeg - RotationDegPerSecond * shift;
            lon -= 360 * Math.Floor((lon + 180) / 360);
            return new Observer(_site.LatitudeDeg, lon, _site.HeightM);
        }

        private double SunAltitude(double x, double shift)
        {
            var time = new AstroTime(_ut0 + x);
            var obs = Shifted(shift);
            var eq = AE.Equator(Body.Sun, time, obs, EquatorEpoch.OfDate, Aberration.Corrected);
            return AE.Horizon(time, obs, eq.ra, eq.dec, Refraction.None).altitude;
        }

        private EclipseMoment Moment(double x, double shift)
        {
            var time = new AstroTime(_ut0 + x);
            var obs = Shifted(shift);
            var eq = AE.Equator(Body.Sun, time, obs, EquatorEpoch.OfDate, Aberration.Corrected);
            var hor = AE.Horizon(time, obs, eq.ra, eq.dec, Refraction.None);
            double ut = _ut0 + x - shift / 86400.0;
            return new EclipseMoment(new SkyTime(ut), hor.altitude + AE.RefractionAngle(Refraction.Normal, hor.altitude), hor.azimuth,
                hor.altitude > _upAirless,
                TimeSystems.Wrap24(obs.longitude / 15 + AE.SiderealTime(time) - eq.ra + 12),
                TimeSystems.MeanSolarHours(new SkyTime(ut), _site.LongitudeDeg));
        }

        public SolarCircumstances Circumstances(double shift)
        {
            double dt = DeltaT.Seconds(_ut0) + shift, siteShift = -RotationDegPerSecond * shift;
            var none = new SolarCircumstances(shift, dt, siteShift, SiteSolarType.None, SiteSolarType.None, 0, 0, 0, 0,
                null, null, null, null, null, null, false);
            if (!Peak(shift, false, out double xm, out _)) return none;
            var (type, mag, obsc) = Phase(xm, shift);
            if (type == SiteSolarType.None) return none;

            double Partial(double t) { var s = At(t, shift); return s.P - s.R; }
            double Central(double t) { var s = At(t, shift); return Math.Abs(s.K) - s.R; }
            double xb = Contact(Partial, xm, -Step), xe = Contact(Partial, xm, +Step);
            if (double.IsNaN(xb)) xb = -Edge;
            if (double.IsNaN(xe)) xe = Edge;
            EclipseMoment max = Moment(xm, shift), begin = Moment(xb, shift), end = Moment(xe, shift);
            EclipseMoment? cBegin = null, cEnd = null;
            if (type != SiteSolarType.Partial)
            {
                double xcb = Contact(Central, xm, -1.0 / 1440), xce = Contact(Central, xm, +1.0 / 1440);
                if (!double.IsNaN(xcb)) cBegin = Moment(xcb, shift);
                if (!double.IsNaN(xce)) cEnd = Moment(xce, shift);
            }

            // Sunrise or sunset during the eclipse, and the largest phase with the Sun up.
            var seen = type;
            double seenMag = mag, seenObsc = obsc;
            EclipseMoment? horizon = null;
            bool rising = false;
            double Up(double t) => SunAltitude(t, shift) - _upAirless;
            if (max.Up)
            {
                if (!begin.Up) { horizon = Moment(Bisect(Up, xm, xb), shift); rising = true; }
                else if (!end.Up) horizon = Moment(Bisect(Up, xm, xe), shift);
            }
            else if (begin.Up || end.Up)
            {
                rising = !begin.Up;
                double xh = rising ? Bisect(Up, xe, xm) : Bisect(Up, xb, xm);
                horizon = Moment(xh, shift);
                (seen, seenMag, seenObsc) = Phase(xh, shift);
                if (seen == SiteSolarType.None) seen = SiteSolarType.Partial;
            }
            else
            {
                seen = SiteSolarType.None;
                seenMag = seenObsc = 0;
            }
            return new SolarCircumstances(shift, dt, siteShift, type, seen, mag, obsc, seenMag, seenObsc,
                max, begin, end, cBegin, cEnd, horizon, rising);
        }

        /// <summary>
        /// The ranges of ΔT within ± range of nominal for which the site is inside the umbra or antumbra at some moment
        /// with the Sun up at mid-eclipse. G(δ) = least (R − |K|) over time is scanned every 20 s of ΔT (0.08° of
        /// longitude, under 10 km) and its minima refined, so that even a path a few km wide is not stepped over.
        /// </summary>
        public List<DeltaTWindow> CentralWindows(double dt, double sigma, double range)
        {
            const double step = 20;
            int n = (int)Math.Ceiling(range / step);
            double G(double shift) { Peak(shift, true, out _, out double v); return v; }
            var g = new double[2 * n + 1];
            for (int i = 0; i <= 2 * n; i++) g[i] = G((i - n) * step);

            var raw = new List<(double From, double To, bool OpenLow, bool OpenHigh)>();
            for (int i = 0; i <= 2 * n; i++)
            {
                if (g[i] < 0)
                {
                    int j = i;
                    while (j < 2 * n && g[j + 1] < 0) j++;
                    double from = i == 0 ? -n * step : BisectSeconds(s => -G(s), (i - n) * step, (i - 1 - n) * step);
                    double to = j == 2 * n ? n * step : BisectSeconds(s => -G(s), (j - n) * step, (j + 1 - n) * step);
                    raw.Add((from, to, i == 0, j == 2 * n));
                    i = j;
                }
                else if (i > 0 && i < 2 * n && g[i] <= g[i - 1] && g[i] <= g[i + 1] && g[i] < 60 && g[i - 1] >= 0 && g[i + 1] >= 0)
                {
                    // A minimum between grid points may dip below zero: a path narrower than the step.
                    const double gr = 0.6180339887498949;
                    double a = (i - 1 - n) * step, b = (i + 1 - n) * step, c = b - gr * (b - a), d = a + gr * (b - a), fc = G(c), fd = G(d);
                    while (b - a > 0.05)
                    {
                        if (fc < fd) { b = d; d = c; fd = fc; c = b - gr * (b - a); fc = G(c); }
                        else { a = c; c = d; fc = fd; d = a + gr * (b - a); fd = G(d); }
                    }
                    double m = (a + b) / 2;
                    if (G(m) < 0)
                        raw.Add((BisectSeconds(s => -G(s), m, (i - 1 - n) * step), BisectSeconds(s => -G(s), m, (i + 1 - n) * step), false, false));
                }
            }

            // The Sun must be up at mid-eclipse (larger ΔT = earlier on the local clock). Its altitude there is sampled
            // across each window every UpStep of ΔT, ends included, and a near miss between samples is refined, so a
            // Sun-up stretch is found wherever it lies in the window (not only when it holds an end or the midpoint);
            // a window may give two stretches, or none.
            double UpAt(double shift) { Peak(shift, true, out double x, out _); return SunAltitude(x, shift) - _upAirless; }
            string? Which(double shift) { Peak(shift, true, out double x, out _); return Moment(x, shift).AzimuthDeg < 180 ? "sunrise" : "sunset"; }
            var windows = new List<DeltaTWindow>();
            foreach (var (from0, to0, openLow, openHigh) in raw)
            {
                var pts = UpSamples(UpAt, from0 + 0.01, Math.Max(from0 + 0.01, to0 - 0.01));
                for (int k = 0; k < pts.Count; k++)
                {
                    if (pts[k].Up <= 0) continue;
                    int e = k;
                    while (e + 1 < pts.Count && pts[e + 1].Up > 0) e++;
                    double from = from0, to = to0;
                    string? horizonLow = null, horizonHigh = null;
                    if (k > 0) { from = BisectSeconds(UpAt, pts[k].Shift, pts[k - 1].Shift); horizonLow = Which(from); }
                    if (e < pts.Count - 1) { to = BisectSeconds(UpAt, pts[e].Shift, pts[e + 1].Shift); horizonHigh = Which(to); }

                    var type = Phase(PeakX((from + to) / 2), (from + to) / 2).Type;
                    if (type is not (SiteSolarType.Total or SiteSolarType.Annular)) type = Phase(PeakX(pts[k].Shift), pts[k].Shift).Type;
                    bool lowOpen = openLow && horizonLow == null, highOpen = openHigh && horizonHigh == null;
                    double p = sigma <= 0 ? (from <= 0 && to >= 0 ? 1 : 0)
                        : (highOpen ? 1 : NormalCdf(to / sigma)) - (lowOpen ? 0 : NormalCdf(from / sigma));
                    windows.Add(new DeltaTWindow(dt + from, dt + to, type, lowOpen, highOpen, horizonLow, horizonHigh, p));
                    k = e;
                }
            }
            return windows;

            double PeakX(double shift) { Peak(shift, true, out double x, out _); return x; }
        }

        /// <summary>ΔT step (s) of the Sun-up samples: 1.25° of rotation, so the Sun's altitude moves at most ~1.25° between two.</summary>
        private const double UpStep = 300;

        /// <summary>
        /// f (the Sun's altitude above the limit) at <paramref name="lo"/>, <paramref name="hi"/> and every
        /// <see cref="UpStep"/> or less between, in order. Where the samples peak at or a little under zero (within
        /// 1.5°, more than f can rise between two samples), the peak is found to ~1 s and added, so that a short Sun-up
        /// stretch between two Sun-down samples is not stepped over.
        /// </summary>
        private static List<(double Shift, double Up)> UpSamples(Func<double, double> f, double lo, double hi)
        {
            int m = Math.Max(1, (int)Math.Ceiling((hi - lo) / UpStep));
            var pts = new List<(double Shift, double Up)>(m + 2);
            for (int k = 0; k <= m; k++) { double s = k == m ? hi : lo + (hi - lo) * k / m; pts.Add((s, f(s))); }
            if (pts.Any(p => p.Up > 0)) return pts;   // the common case: the stretch is already bracketed

            var extra = new List<(double Shift, double Up)>();
            for (int k = 0; k <= m; k++)
            {
                double u = pts[k].Up;
                if (u <= -1.5 || (k > 0 && pts[k - 1].Up >= u) || (k < m && pts[k + 1].Up > u)) continue;
                double a = pts[Math.Max(0, k - 1)].Shift, b = pts[Math.Min(m, k + 1)].Shift;
                if (b - a < 2) continue;
                const double g = 0.6180339887498949;
                double c = b - g * (b - a), d = a + g * (b - a), fc = f(c), fd = f(d);
                while (b - a > 1)
                {
                    if (fc > fd) { b = d; d = c; fd = fc; c = b - g * (b - a); fc = f(c); }
                    else { a = c; c = d; fc = fd; d = a + g * (b - a); fd = f(d); }
                }
                double s = (a + b) / 2, v = f(s);
                if (v > 0) extra.Add((s, v));
            }
            if (extra.Count == 0) return pts;
            pts.AddRange(extra);
            pts.Sort((x, y) => x.Shift.CompareTo(y.Shift));
            return pts;
        }

        /// <summary>Root in seconds of ΔT between a shift where f is positive and one where it is not, to 0.05 s.</summary>
        private static double BisectSeconds(Func<double, double> f, double inside, double outside)
        {
            for (int i = 0; i < 40 && Math.Abs(outside - inside) > 0.05; i++)
            {
                double m = (inside + outside) / 2;
                if (f(m) > 0) inside = m; else outside = m;
            }
            return (inside + outside) / 2;
        }
    }

    // ------------------------------------------------------------------------------------------------------------
    // Lunar
    // ------------------------------------------------------------------------------------------------------------

    private static HistoricalLunarEclipse Lunar(LunarEclipseInfo e, GeoLocation site)
    {
        double ut = e.peak.ut, dt = DeltaT.Seconds(ut), sigma = DeltaT.CautiousSigmaSeconds(ut), range = SearchHalfRange(sigma);
        var shadow = AE.EarthShadow(e.peak);
        const double moonR = AE.MOON_MEAN_RADIUS_KM;
        double umbral = (shadow.k + moonR - shadow.r) / (2 * moonR), penumbral = (shadow.p + moonR - shadow.r) / (2 * moonR);

        var contacts = new List<LunarContact> { new("P1", "Penumbral eclipse begins", -e.sd_penum) };
        if (e.sd_partial > 0) contacts.Add(new("U1", "Partial eclipse begins", -e.sd_partial));
        if (e.sd_total > 0) contacts.Add(new("U2", "Total eclipse begins", -e.sd_total));
        contacts.Add(new("Max", "Greatest eclipse", 0));
        if (e.sd_total > 0) contacts.Add(new("U3", "Total eclipse ends", e.sd_total));
        if (e.sd_partial > 0) contacts.Add(new("U4", "Partial eclipse ends", e.sd_partial));
        contacts.Add(new("P4", "Penumbral eclipse ends", e.sd_penum));

        var variants = SigmaSteps.Select(n =>
        {
            double shift = n * sigma;
            return new LunarCircumstances(shift, dt + shift, -RotationDegPerSecond * shift,
                contacts.Select(c => MoonMoment(site, ut + c.OffsetMinutes / 1440, shift)).ToList());
        }).ToList();

        // ΔT for which the Moon is up at maximum: its altitude there every 5 minutes of ΔT (1.25° of rotation).
        const double step = 300;
        int n = (int)Math.Ceiling(range / step);
        double Up(double shift) => MoonAltitude(site, ut, shift) - HorizonAltDeg;
        var up = new double[2 * n + 1];
        for (int i = 0; i <= 2 * n; i++) up[i] = Up((i - n) * step);
        var windows = new List<MoonUpWindow>();
        for (int i = 0; i <= 2 * n; i++)
        {
            if (up[i] <= 0) continue;
            int j = i;
            while (j < 2 * n && up[j + 1] > 0) j++;
            double from = i == 0 ? -n * step : Root(Up, (i - n) * step, (i - 1 - n) * step);
            double to = j == 2 * n ? n * step : Root(Up, (j - n) * step, (j + 1 - n) * step);
            windows.Add(new MoonUpWindow(dt + from, dt + to, i == 0, j == 2 * n));
            i = j;
        }

        var result = new HistoricalLunarEclipse(SkyTime.FromAstro(e.peak), dt, sigma, DeltaT.Seconds(DeltaTModel.EspenakMeeus, ut), range, "",
            e.kind, umbral, penumbral, contacts, variants, windows);
        return result with { Summary = LunarSummary(result) };

        static double Root(Func<double, double> f, double inside, double outside)
        {
            for (int i = 0; i < 40 && Math.Abs(outside - inside) > 0.5; i++)
            {
                double m = (inside + outside) / 2;
                if (f(m) > 0) inside = m; else outside = m;
            }
            return (inside + outside) / 2;
        }
    }

    private static Observer Shifted(GeoLocation site, double shift)
    {
        double lon = site.LongitudeDeg - RotationDegPerSecond * shift;
        lon -= 360 * Math.Floor((lon + 180) / 360);
        return new Observer(site.LatitudeDeg, lon, site.HeightM);
    }

    private static double MoonAltitude(GeoLocation site, double ut, double shift)
    {
        var time = new AstroTime(ut);
        var obs = Shifted(site, shift);
        var eq = AE.Equator(Body.Moon, time, obs, EquatorEpoch.OfDate, Aberration.None);
        return AE.Horizon(time, obs, eq.ra, eq.dec, Refraction.None).altitude;
    }

    /// <summary>The Moon at the site at nominal UT <paramref name="ut"/> of a contact, for ΔT + shift (the contact is then shift earlier in UT).</summary>
    private static EclipseMoment MoonMoment(GeoLocation site, double ut, double shift)
    {
        var time = new AstroTime(ut);
        var obs = Shifted(site, shift);
        var moon = AE.Equator(Body.Moon, time, obs, EquatorEpoch.OfDate, Aberration.None);
        var hor = AE.Horizon(time, obs, moon.ra, moon.dec, Refraction.None);
        var sun = AE.Equator(Body.Sun, time, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        var sunHor = AE.Horizon(time, obs, sun.ra, sun.dec, Refraction.None);
        double actualUt = ut - shift / 86400.0;
        return new EclipseMoment(new SkyTime(actualUt), hor.altitude + AE.RefractionAngle(Refraction.Normal, hor.altitude), hor.azimuth,
            hor.altitude > HorizonAltDeg,
            TimeSystems.Wrap24(obs.longitude / 15 + AE.SiderealTime(time) - sun.ra + 12),
            TimeSystems.MeanSolarHours(new SkyTime(actualUt), site.LongitudeDeg),
            sunHor.altitude + AE.RefractionAngle(Refraction.Normal, sunHor.altitude));
    }

    private static string LunarSummary(HistoricalLunarEclipse e)
    {
        string kind = e.Kind switch { EclipseKind.Total => "Total", EclipseKind.Partial => "Partial", _ => "Penumbral" };
        string mag = e.Kind == EclipseKind.Penumbral
            ? $"penumbral magnitude {e.PenumbralMagnitude.ToString("F2", Inv)}"
            : $"umbral magnitude {e.UmbralMagnitude.ToString("F2", Inv)}";
        string nominal = DescribeLunar(e, e.Nominal);
        string dtText = $"nominal ΔT {Secs(e.DeltaTSeconds)} s ± {DateReliability.Span(e.SigmaSeconds)}";
        var patterns = e.Variants.Select(v => string.Concat(e.MainUp(v).Select(u => u ? '1' : '0'))).Distinct().Count();
        string sens;
        if (e.SigmaSeconds < 1 || patterns == 1) sens = e.SigmaSeconds < 1 ? "" : "; the same over ±2σ";
        else
        {
            var w = e.MaxUpWindows.MinBy(x => e.DeltaTSeconds < x.FromSeconds ? x.FromSeconds - e.DeltaTSeconds
                : e.DeltaTSeconds > x.ToSeconds ? e.DeltaTSeconds - x.ToSeconds : 0);
            sens = w == null ? $"; maximum below the horizon for any ΔT within {DateReliability.Span(e.SearchHalfRangeSeconds)}"
                : w.OpenLow && w.OpenHigh ? "; maximum above the horizon at any ΔT, the first or last contacts depend on ΔT"
                : w.OpenLow ? $"; maximum above the horizon for ΔT below {Secs(w.ToSeconds)} s"
                : w.OpenHigh ? $"; maximum above the horizon for ΔT above {Secs(w.FromSeconds)} s"
                : $"; maximum above the horizon for ΔT {Secs(w.FromSeconds)}–{Secs(w.ToSeconds)} s";
        }
        return $"{kind}, {mag}. At nominal ΔT: {nominal}{sens} ({dtText}).";
    }

    /// <summary>"whole umbral phase above the horizon", "Moon rises eclipsed, between U1 and Max", "below the horizon throughout".</summary>
    public static string DescribeLunar(HistoricalLunarEclipse e, LunarCircumstances v)
    {
        var idx = e.MainIndexes.ToList();
        var up = idx.Select(i => v.Moments[i].Up).ToList();
        string phase = e.Kind == EclipseKind.Penumbral ? "maximum" : "whole umbral phase";
        if (up.All(u => u)) return $"{phase} above the horizon";
        if (up.All(u => !u)) return e.Kind == EclipseKind.Penumbral ? "maximum below the horizon" : "umbral phase below the horizon throughout";
        int firstUp = up.IndexOf(true), lastUp = up.LastIndexOf(true);
        if (firstUp > 0 && lastUp == up.Count - 1)
            return $"Moon rises eclipsed, between {e.Contacts[idx[firstUp - 1]].Code} and {e.Contacts[idx[firstUp]].Code}";
        if (firstUp == 0 && lastUp < up.Count - 1)
            return $"Moon sets eclipsed, between {e.Contacts[idx[lastUp]].Code} and {e.Contacts[idx[lastUp + 1]].Code}";
        return "partly above the horizon";
    }

    // ------------------------------------------------------------------------------------------------------------

    /// <summary>"31,200", "−12", "68.4".</summary>
    public static string Secs(double seconds)
    {
        string s = Math.Abs(seconds) < 100 ? Math.Abs(seconds).ToString("0.#", Inv) : Math.Abs(seconds).ToString("N0", Inv);
        return (seconds < 0 && s != "0" ? "−" : "") + s;
    }

    private static string Percent(double p) => p >= 0.995 ? "> 99 %" : p < 0.005 ? "< 1 %" : (p * 100).ToString("F0", Inv) + " %";

    /// <summary>Standard normal cumulative distribution (Abramowitz &amp; Stegun 7.1.26, error below 1.5e-7).</summary>
    private static double NormalCdf(double z)
    {
        double x = Math.Abs(z) / Math.Sqrt(2), t = 1 / (1 + 0.3275911 * x);
        double erf = 1 - ((((1.061405429 * t - 1.453152027) * t + 1.421413741) * t - 0.284496736) * t + 0.254829592) * t * Math.Exp(-x * x);
        return z >= 0 ? 0.5 * (1 + erf) : 0.5 * (1 - erf);
    }
}
