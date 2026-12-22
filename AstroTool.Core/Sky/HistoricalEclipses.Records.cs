using System.Globalization;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>What a record says about an eclipse (see <see cref="EclipseRecord"/>).</summary>
public enum RecordKind
{
    /// <summary>Solar: total at the place.</summary>
    Total,
    /// <summary>Solar: annular at the place ("a ring was left").</summary>
    Annular,
    /// <summary>Solar: total or annular at the place.</summary>
    Central,
    /// <summary>Solar: seen, but not total or annular ("not complete").</summary>
    NotCentral,
    /// <summary>Solar: the largest phase seen covered at least <see cref="EclipseRecord.Value"/> of the Sun's diameter.</summary>
    MagnitudeAtLeast,
    /// <summary>Solar: the largest phase seen covered at most <see cref="EclipseRecord.Value"/> of the Sun's diameter.</summary>
    MagnitudeAtMost,
    /// <summary>The Sun (Moon) rose eclipsed: it rose between first and last contact (of the umbral phase for the Moon).</summary>
    RoseEclipsed,
    /// <summary>The Sun (Moon) set eclipsed.</summary>
    SetEclipsed,
    /// <summary>A contact was timed: <see cref="EclipseRecord.Contact"/> at <see cref="EclipseRecord.Value"/> hours by <see cref="EclipseRecord.Reference"/>, ± <see cref="EclipseRecord.Tolerance"/> hours.</summary>
    Timed,
    /// <summary>
    /// The Sun (Moon) rose eclipsed with magnitude <see cref="EclipseRecord.Value"/> ± <see cref="EclipseRecord.Tolerance"/>
    /// (fraction of the diameter; umbral magnitude for the Moon) at the moment it rose (SMH 2016 table S14).
    /// </summary>
    MagnitudeAtRise,
    /// <summary>The Sun (Moon) set eclipsed with magnitude <see cref="EclipseRecord.Value"/> ± <see cref="EclipseRecord.Tolerance"/> as it set.</summary>
    MagnitudeAtSet,
}

/// <summary>
/// The contact a timed record refers to. Solar: first contact, start of totality/annularity, maximum, its end, last
/// contact. Lunar: start of the partial phase (U1; P1 for a penumbral eclipse), start of totality (U2), maximum, end of
/// totality (U3), end of the partial phase (U4; P4).
/// </summary>
public enum RecordContact { Begin, CentralBegin, Maximum, CentralEnd, End }

/// <summary>
/// How a timed record counts. The value and its allowance are in the unit of the reference:
/// <list type="bullet">
/// <item>equinoctial hours from a sunrise, sunset, moonrise or moonset (the one nearest to where the count puts it, so
/// a count may exceed half a day), or as local apparent solar time
/// (<see cref="Sundial"/>, 12 = the Sun on the meridian, 0 or 24 = midnight) or local mean time (<see cref="MeanTime"/>,
/// sundial minus the equation of time, e.g. a clepsydra set by the mean day);</item>
/// <item>seasonal (temporal, unequal) hours: daylight, sunrise to sunset, in 12 (<see cref="SeasonalDay"/>, counted from
/// sunrise) and the night, sunset to sunrise, in 12 (<see cref="SeasonalNight"/>, counted from sunset), at the place
/// and date, with the record's horizon;</item>
/// <item>Chinese night watches (<see cref="NightWatch"/>, gēng 更): the night from dusk to dawn in five equal watches,
/// counted from dusk; dusk and dawn <see cref="EclipseRecord.DuskKe"/> ke after sunset and before sunrise;</item>
/// <item>the altitude of the Sun or Moon's centre above the record's horizon in degrees, apparent (refracted), with
/// <see cref="EclipseRecord.Side"/> for rising or setting.</item>
/// </list>
/// </summary>
public enum TimeReference
{
    AfterSunrise, BeforeSunset, AfterSunset, BeforeSunrise, Sundial,
    MeanTime, AfterMoonrise, BeforeMoonset, SeasonalDay, SeasonalNight, NightWatch, SunAltitude, MoonAltitude,
}

/// <summary>Which part of the disc on the horizon marks rising or setting: the first or last glimpse (upper limb), the centre, or the whole disc clear (lower limb).</summary>
public enum Limb { Upper, Centre, Lower }

/// <summary>
/// One statement of a historical record about an eclipse, as seen from <see cref="Site"/>. <see cref="Value"/>: the
/// magnitude (fraction of the diameter) for the magnitude kinds; for <see cref="RecordKind.Timed"/> a time in the unit
/// of <see cref="Reference"/> (equinoctial hours, seasonal hours, watches or degrees of altitude), with
/// <see cref="Tolerance"/> the allowance either way in the same unit (at least one minute of time, or 0.1° of
/// altitude, is always allowed).
/// </summary>
public sealed record EclipseRecord(RecordKind Kind, GeoLocation Site, double Value = 0, double Tolerance = 0,
    RecordContact Contact = RecordContact.Begin, TimeReference Reference = TimeReference.AfterSunrise)
{
    /// <summary>
    /// Apparent altitude of the visible horizon where the body rises or sets, degrees: positive for walls or hills (a
    /// measured skyline), negative for the dip of a flat horizon seen from above it (<see cref="HistoricalEclipses.HorizonDipDeg"/>).
    /// Used for rising and setting, the hours counted from them, seasonal hours, watches, the largest phase seen, and
    /// as the zero of altitude-timed records. 0 with <see cref="Limb.Upper"/> is the flat horizon of the rest of the tool.
    /// </summary>
    public double HorizonAltDeg { get; init; }

    /// <summary>The part of the disc that marks rising and setting on that horizon.</summary>
    public Limb Limb { get; init; } = Limb.Upper;

    /// <summary>Altitude-timed records: +1 the body was rising (east of the meridian), −1 setting, 0 either.</summary>
    public int Side { get; init; }

    /// <summary>Night watches: dusk is this many ke after sunset and dawn as many before sunrise.</summary>
    public double DuskKe { get; init; } = ChineseTime.DuskKe;

    /// <summary>Night watches: ke in a day (100 for most dynasties, see <see cref="ChineseTime"/>).</summary>
    public double KePerDay { get; init; } = 100;

    /// <summary>The record's own words for the time, shown instead of the converted value ("shēn zhèng 2 ke").</summary>
    public string? Wording { get; init; }

    /// <summary>The flat horizon and upper limb used everywhere else in the tool (Astronomy Engine's rise and set).</summary>
    public bool FlatHorizon => HorizonAltDeg == 0 && Limb == Limb.Upper;
}

/// <summary>A range of ΔT (absolute, seconds). Open ends run past the range that was searched.</summary>
public sealed record DeltaTRange(double FromSeconds, double ToSeconds, bool OpenLow, bool OpenHigh);

/// <summary>
/// A point of a central eclipse's path at nominal ΔT: where the shadow axis meets the ground
/// <see cref="MinutesFromGreatest"/> after greatest eclipse, and the limits of totality/annularity to the left and
/// right of the direction of travel (null where none was found within 1,500 km). Longitudes are continuous around the
/// centre longitude asked for, east positive. For ΔT + δ every longitude grows by
/// <see cref="HistoricalEclipses.RotationDegPerSecond"/> × δ.
/// </summary>
public sealed record PathPoint(double MinutesFromGreatest, double LatDeg, double LonDeg,
    double? LeftLatDeg, double? LeftLonDeg, double? RightLatDeg, double? RightLonDeg);

public static partial class HistoricalEclipses
{
    /// <summary>ΔT step of the record sweeps, seconds (0.125° of rotation, 8 s of local time resolved further by bisection).</summary>
    private const double RecordStep = 30;

    /// <summary>
    /// The ranges of ΔT, within the eclipse's search range about its nominal value, for which <paramref name="record"/>
    /// holds at the record's site (Stephenson's method for one record). Total, annular and "not complete" come from the
    /// edges of the central path (<see cref="DeltaTWindow"/>); magnitudes, rising or setting eclipsed and timed contacts
    /// from a sweep in steps of 30 s of ΔT with the ends bisected to half a second. Horizon: the record's own
    /// (<see cref="EclipseRecord.HorizonAltDeg"/>, <see cref="EclipseRecord.Limb"/>); by default flat, upper limb,
    /// standard refraction, sunrise and sunset by Astronomy Engine. A kind that does not apply (a total lunar "path") gives no
    /// range. Synchronous and CPU-bound: call it off the UI thread, inside the <see cref="DeltaT.Use"/> scope of the
    /// model the eclipse was found with.
    /// </summary>
    public static List<DeltaTRange> Constrain(HistoricalEclipse eclipse, EclipseRecord record,
        Action<double>? progress = null, CancellationToken cancel = default)
    {
        double dt = eclipse.DeltaTSeconds, range = eclipse.SearchHalfRangeSeconds;
        var rule = HorizonRule.For(record, eclipse.Greatest.Ut);
        List<DeltaTRange> result;
        if (eclipse is HistoricalSolarEclipse s)
        {
            var geo = new SolarGeometry(s.Greatest.Astro, record.Site, rule.SunDeg);
            if (record.Kind is RecordKind.Total or RecordKind.Annular or RecordKind.Central or RecordKind.NotCentral)
            {
                var windows = s.GlobalKind == EclipseKind.Partial ? new List<DeltaTWindow>() : geo.CentralWindows(dt, s.SigmaSeconds, range);
                var central = windows
                    .Where(w => record.Kind switch
                    {
                        RecordKind.Total => w.Type == SiteSolarType.Total,
                        RecordKind.Annular => w.Type == SiteSolarType.Annular,
                        _ => true,
                    })
                    .Select(w => new DeltaTRange(w.FromSeconds, w.ToSeconds, w.OpenLow, w.OpenHigh)).ToList();
                result = record.Kind != RecordKind.NotCentral ? central
                    : Subtract(Sweep(shift => geo.Circumstances(shift).Seen != SiteSolarType.None, dt, range, progress, cancel), central);
            }
            else result = Sweep(shift => geo.Satisfies(record, shift, rule), dt, range, progress, cancel);
        }
        else if (eclipse is HistoricalLunarEclipse l)
        {
            result = record.Kind is RecordKind.RoseEclipsed or RecordKind.SetEclipsed or RecordKind.Timed
                    or RecordKind.MagnitudeAtRise or RecordKind.MagnitudeAtSet
                ? Sweep(shift => LunarSatisfies(l, record, shift, rule), dt, range, progress, cancel)
                : new List<DeltaTRange>();
        }
        else result = new List<DeltaTRange>();
        progress?.Invoke(1);
        return result;
    }

    /// <summary>The ΔT ranges common to all the sets: what several records of one eclipse allow together.</summary>
    public static List<DeltaTRange> Intersect(IEnumerable<IReadOnlyList<DeltaTRange>> sets)
    {
        List<DeltaTRange>? all = null;
        foreach (var set in sets)
        {
            if (all == null) { all = set.OrderBy(r => r.FromSeconds).ToList(); continue; }
            var next = new List<DeltaTRange>();
            foreach (var a in all)
                foreach (var b in set)
                {
                    double from = Math.Max(a.FromSeconds, b.FromSeconds), to = Math.Min(a.ToSeconds, b.ToSeconds);
                    if (to <= from) continue;
                    next.Add(new DeltaTRange(from, to,
                        (a.FromSeconds >= b.FromSeconds ? a.OpenLow : b.OpenLow) && (a.FromSeconds != b.FromSeconds || (a.OpenLow && b.OpenLow)),
                        (a.ToSeconds <= b.ToSeconds ? a.OpenHigh : b.OpenHigh) && (a.ToSeconds != b.ToSeconds || (a.OpenHigh && b.OpenHigh))));
                }
            all = next.OrderBy(r => r.FromSeconds).ToList();
        }
        return all ?? new List<DeltaTRange>();
    }

    /// <summary>The parts of <paramref name="ranges"/> outside every one of <paramref name="holes"/>.</summary>
    private static List<DeltaTRange> Subtract(List<DeltaTRange> ranges, List<DeltaTRange> holes)
    {
        var result = new List<DeltaTRange>();
        foreach (var r in ranges)
        {
            double from = r.FromSeconds;
            bool openLow = r.OpenLow;
            foreach (var h in holes.OrderBy(h => h.FromSeconds))
            {
                if (h.ToSeconds <= from || h.FromSeconds >= r.ToSeconds) continue;
                if (h.FromSeconds > from) result.Add(new DeltaTRange(from, h.FromSeconds, openLow, false));
                from = h.ToSeconds;
                openLow = false;
            }
            if (from < r.ToSeconds) result.Add(new DeltaTRange(from, r.ToSeconds, openLow, r.OpenHigh));
        }
        return result;
    }

    /// <summary>The ranges of shift in ± range where <paramref name="holds"/> is true, as absolute ΔT.</summary>
    private static List<DeltaTRange> Sweep(Func<double, bool> holds, double dt, double range, Action<double>? progress, CancellationToken cancel)
    {
        int n = (int)Math.Ceiling(range / RecordStep);
        var result = new List<DeltaTRange>();
        bool inside = false, openLow = false;
        double from = 0;
        for (int i = -n; i <= n; i++)
        {
            cancel.ThrowIfCancellationRequested();
            double shift = i * RecordStep;
            bool ok = holds(shift);
            if (ok && !inside)
            {
                openLow = i == -n;
                from = openLow ? shift : Edge(holds, shift, shift - RecordStep);
            }
            else if (!ok && inside)
                result.Add(new DeltaTRange(dt + from, dt + Edge(holds, shift - RecordStep, shift), openLow, false));
            inside = ok;
            if ((i & 15) == 0) progress?.Invoke((i + n) / (2.0 * n + 1));
        }
        if (inside) result.Add(new DeltaTRange(dt + from, dt + n * RecordStep, openLow, true));
        return result;

        static double Edge(Func<double, bool> f, double inside, double outside)
        {
            while (Math.Abs(outside - inside) > 0.5)
            {
                double m = (inside + outside) / 2;
                if (f(m)) inside = m; else outside = m;
            }
            return (inside + outside) / 2;
        }
    }

    /// <summary>
    /// When the Sun or Moon counts as risen or set for one record: Astronomy Engine's rise and set (upper limb, flat
    /// horizon, 34′ refraction) for the default, otherwise the airless altitude of the disc's centre at which the
    /// chosen limb stands on the record's horizon (apparent altitude, refraction from Astronomy Engine's formula at
    /// that altitude, semidiameters at greatest eclipse).
    /// </summary>
    private readonly record struct HorizonRule(bool Engine, double SunDeg, double MoonDeg)
    {
        public static HorizonRule For(EclipseRecord r, double ut0)
        {
            if (r.FlatHorizon) return new HorizonRule(true, HorizonAltDeg, HorizonAltDeg);
            var t = new AstroTime(ut0);
            double sunSd = Math.Asin(AE.SUN_RADIUS_KM / (AE.GeoVector(Body.Sun, t, Aberration.Corrected).Length() * AE.KM_PER_AU)) * 180 / Math.PI;
            double moonSd = Math.Asin(AE.MOON_MEAN_RADIUS_KM / (AE.GeoMoon(t).Length() * AE.KM_PER_AU)) * 180 / Math.PI;
            return new HorizonRule(false, Airless(r.HorizonAltDeg, r.Limb, sunSd), Airless(r.HorizonAltDeg, r.Limb, moonSd));
        }

        private static double Airless(double horizonDeg, Limb limb, double sdDeg)
        {
            double apparent = horizonDeg - limb switch { Limb.Upper => sdDeg, Limb.Lower => -sdDeg, _ => 0 };
            return apparent + AE.InverseRefractionAngle(Refraction.Normal, apparent);
        }

        public double Of(Body body) => body == Body.Sun ? SunDeg : MoonDeg;
    }

    /// <summary>
    /// Days from <paramref name="ut0"/> to the first rise or set of <paramref name="body"/> after ut0 + from (or the last
    /// before it, for a negative <paramref name="limitDays"/>) under the record's horizon rule, or null.
    /// </summary>
    private static double? RiseSet(Body body, Observer obs, Direction direction, double ut0, double from, double limitDays, in HorizonRule rule)
    {
        var start = new AstroTime(ut0 + from);
        var t = rule.Engine ? AE.SearchRiseSet(body, obs, direction, start, limitDays)
            : AE.SearchAltitude(body, obs, direction, start, limitDays, rule.Of(body));
        return t == null ? null : t.ut - ut0;
    }

    /// <summary>
    /// Days from <paramref name="ut0"/> to the rise or set of <paramref name="body"/> nearest to ut0 + x, or null when
    /// there is none within 0.52 d of it.
    /// </summary>
    private static double? NearestRiseSet(Body body, Observer obs, Direction direction, double ut0, double x, in HorizonRule rule)
    {
        if (RiseSet(body, obs, direction, ut0, x - 0.52, 1.04, rule) is not { } first) return null;
        if (first >= x) return first;
        // The first is before x: one after x is nearer only if it comes within x − first.
        return RiseSet(body, obs, direction, ut0, x, x - first, rule) is { } next && next - x < x - first ? next : first;
    }

    /// <summary>
    /// Hours from the rise or set that a count "<paramref name="value"/> hours after" (<paramref name="after"/>) or
    /// "before" it refers to, to the contact at ut0 + x (negative before it, for "after"): the event nearest to where
    /// the count puts it, so that a count of more than half a day is measured from the right sunrise or sunset.
    /// </summary>
    private static double? HoursFrom(Body body, Observer obs, Direction direction, double ut0, double x, double value, bool after, in HorizonRule rule)
    {
        double expected = after ? x - value / 24 : x + value / 24;
        return NearestRiseSet(body, obs, direction, ut0, expected, rule) is { } at ? (after ? x - at : at - x) * 24 : null;
    }

    /// <summary>Local apparent solar (sundial) hours at ut0 + x for the (turned) site.</summary>
    private static double SundialHours(Observer obs, double ut)
    {
        var time = new AstroTime(ut);
        var sun = AE.Equator(Body.Sun, time, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        return TimeSystems.Wrap24(obs.longitude / 15 + AE.SiderealTime(time) - sun.ra + 12);
    }

    /// <summary>
    /// Elapsed parts of the period from a <paramref name="startDir"/> event to the next <paramref name="endDir"/> event
    /// that best matches the record's value: periods beginning at the last such event before x and at the first after
    /// it are both tried, so that a value just before the period's start (negative) or near its end both work. Each
    /// end is moved inward by <paramref name="insetDays"/> (dusk and dawn). True if one period agrees within the
    /// allowance, which is at least a minute of time.
    /// </summary>
    private static bool PeriodAgrees(EclipseRecord r, Observer obs, double ut0, double x, Direction startDir, Direction endDir,
        int parts, double insetDays, in HorizonRule rule)
    {
        foreach (var limit in new[] { -1.04, 1.04 })
        {
            if (RiseSet(Body.Sun, obs, startDir, ut0, x, limit, rule) is not { } start) continue;
            if (RiseSet(Body.Sun, obs, endDir, ut0, start, 1.04, rule) is not { } end) continue;
            double from = start + insetDays, to = end - insetDays;
            if (to <= from) continue;
            double elapsed = parts * (x - from) / (to - from);
            double tol = Math.Max(r.Tolerance, parts / ((to - from) * 1440));
            if (Math.Abs(elapsed - r.Value) <= tol) return true;
        }
        return false;
    }

    /// <summary>Does the record's clock reading agree with the contact at ut0 + x (shifted-site frame)?</summary>
    private static bool TimeAgrees(EclipseRecord r, Observer obs, double ut0, double x, in HorizonRule rule)
    {
        double tol = Math.Max(r.Tolerance, 1.0 / 60);
        double? hours;
        switch (r.Reference)
        {
            case TimeReference.AfterSunrise: hours = HoursFrom(Body.Sun, obs, Direction.Rise, ut0, x, r.Value, true, rule); break;
            case TimeReference.BeforeSunrise: hours = HoursFrom(Body.Sun, obs, Direction.Rise, ut0, x, r.Value, false, rule); break;
            case TimeReference.AfterSunset: hours = HoursFrom(Body.Sun, obs, Direction.Set, ut0, x, r.Value, true, rule); break;
            case TimeReference.BeforeSunset: hours = HoursFrom(Body.Sun, obs, Direction.Set, ut0, x, r.Value, false, rule); break;
            case TimeReference.AfterMoonrise: hours = HoursFrom(Body.Moon, obs, Direction.Rise, ut0, x, r.Value, true, rule); break;
            case TimeReference.BeforeMoonset: hours = HoursFrom(Body.Moon, obs, Direction.Set, ut0, x, r.Value, false, rule); break;
            case TimeReference.Sundial:
            case TimeReference.MeanTime:
                double clock = SundialHours(obs, ut0 + x);
                // Mean time = sundial − equation of time. The equation of time depends on TT only, so this stays exact
                // for the turned site (UT + longitude/15 would not, by 0.27 % of the shift).
                if (r.Reference == TimeReference.MeanTime)
                    clock -= TimeSystems.EquationOfTimeMinutes(new SkyTime(ut0 + x), new GeoLocation(0, 0)) / 60;
                return Math.Abs(TimeSystems.Wrap24(clock - r.Value + 12) - 12) <= tol;
            case TimeReference.SeasonalDay:
                return PeriodAgrees(r, obs, ut0, x, Direction.Rise, Direction.Set, 12, 0, rule);
            case TimeReference.SeasonalNight:
                return PeriodAgrees(r, obs, ut0, x, Direction.Set, Direction.Rise, 12, 0, rule);
            case TimeReference.NightWatch:
                return PeriodAgrees(r, obs, ut0, x, Direction.Set, Direction.Rise, 5, r.DuskKe / Math.Max(1, r.KePerDay), rule);
            case TimeReference.SunAltitude:
            case TimeReference.MoonAltitude:
                var body = r.Reference == TimeReference.SunAltitude ? Body.Sun : Body.Moon;
                var time = new AstroTime(ut0 + x);
                var eq = AE.Equator(body, time, obs, EquatorEpoch.OfDate, body == Body.Sun ? Aberration.Corrected : Aberration.None);
                var hor = AE.Horizon(time, obs, eq.ra, eq.dec, Refraction.Normal);
                double hourAngle = TimeSystems.Wrap24(AE.SiderealTime(time) + obs.longitude / 15 - eq.ra);
                if (r.Side > 0 && hourAngle < 12 || r.Side < 0 && hourAngle >= 12) return false;
                return Math.Abs(hor.altitude - r.HorizonAltDeg - r.Value) <= Math.Max(r.Tolerance, 0.1);
            default:
                return false;
        }
        return hours is { } h && Math.Abs(h - r.Value) <= tol;
    }

    /// <summary>Umbral magnitude of a lunar eclipse at ut (nominal frame): (umbra radius + Moon radius − distance) / Moon diameter, as for greatest eclipse.</summary>
    private static double UmbralMagnitudeAt(double ut)
    {
        var s = AE.EarthShadow(new AstroTime(ut));
        return (s.k + AE.MOON_MEAN_RADIUS_KM - s.r) / (2 * AE.MOON_MEAN_RADIUS_KM);
    }

    private static bool LunarSatisfies(HistoricalLunarEclipse l, EclipseRecord r, double shift, in HorizonRule rule)
    {
        double ut0 = l.Greatest.Ut;
        var obs = Shifted(r.Site, shift);
        double? X(string code) => l.Contacts.FirstOrDefault(c => c.Code == code) is { } c ? c.OffsetMinutes / 1440 : null;
        bool umbral = l.Kind != EclipseKind.Penumbral;
        double first = X(umbral ? "U1" : "P1") ?? 0, last = X(umbral ? "U4" : "P4") ?? 0;
        switch (r.Kind)
        {
            case RecordKind.RoseEclipsed:
                return NearestRiseSet(Body.Moon, obs, Direction.Rise, ut0, 0, rule) is { } rise && rise > first && rise < last;
            case RecordKind.SetEclipsed:
                return NearestRiseSet(Body.Moon, obs, Direction.Set, ut0, 0, rule) is { } set && set > first && set < last;
            case RecordKind.MagnitudeAtRise:
            case RecordKind.MagnitudeAtSet:
                var dir = r.Kind == RecordKind.MagnitudeAtRise ? Direction.Rise : Direction.Set;
                return NearestRiseSet(Body.Moon, obs, dir, ut0, 0, rule) is { } at
                    && Math.Abs(UmbralMagnitudeAt(ut0 + at) - r.Value) <= Math.Max(r.Tolerance, 0.005);
            case RecordKind.Timed:
                double? x = r.Contact switch
                {
                    RecordContact.Begin => first,
                    RecordContact.CentralBegin => X("U2"),
                    RecordContact.CentralEnd => X("U3"),
                    RecordContact.End => last,
                    _ => 0,
                };
                return x is { } t && TimeAgrees(r, obs, ut0, t, rule);
            default:
                return false;
        }
    }

    /// <summary>"total", "magnitude at least 0.90", "Sun rose eclipsed", "first contact 1.60 h after sunrise ± 0.25 h".</summary>
    public static string Describe(EclipseRecord r, bool solar)
    {
        string body = solar ? "Sun" : "Moon";
        string text = r.Kind switch
        {
            RecordKind.Total => "total",
            RecordKind.Annular => "annular",
            RecordKind.Central => "total or annular",
            RecordKind.NotCentral => "seen, not total or annular",
            RecordKind.MagnitudeAtLeast => $"magnitude at least {r.Value.ToString("0.###", Inv)}",
            RecordKind.MagnitudeAtMost => $"magnitude at most {r.Value.ToString("0.###", Inv)}",
            RecordKind.RoseEclipsed => $"{body} rose eclipsed",
            RecordKind.SetEclipsed => $"{body} set eclipsed",
            RecordKind.MagnitudeAtRise or RecordKind.MagnitudeAtSet =>
                $"{body} {(r.Kind == RecordKind.MagnitudeAtRise ? "rose" : "set")} with magnitude {r.Value.ToString("0.###", Inv)} ± {Math.Max(r.Tolerance, 0.005).ToString("0.###", Inv)}"
                + (r.Wording != null ? $" ({r.Wording})" : ""),
            _ => $"{ContactName(r.Contact, solar)} {ClockText(r)}",
        };
        bool usesHorizon = r.Kind is RecordKind.RoseEclipsed or RecordKind.SetEclipsed or RecordKind.MagnitudeAtRise or RecordKind.MagnitudeAtSet
            or RecordKind.MagnitudeAtLeast or RecordKind.MagnitudeAtMost or RecordKind.NotCentral
            || r.Kind == RecordKind.Timed && r.Reference is not (TimeReference.Sundial or TimeReference.MeanTime);
        if (usesHorizon && !r.FlatHorizon)
            text += $"; horizon {r.HorizonAltDeg.ToString("+0.00;−0.00;0", Inv)}°, {r.Limb.ToString().ToLowerInvariant()} limb";
        return text;
    }

    /// <summary>The time part of a timed statement: "1.6 h after sunrise ± 15 min", "in seasonal hour 11.5 of the night ± 0.5".</summary>
    private static string ClockText(EclipseRecord r)
    {
        string Num(double v) => v.ToString("0.##", Inv);
        string tolHours = HoursText(Math.Max(r.Tolerance, 1.0 / 60));
        string text = r.Reference switch
        {
            TimeReference.Sundial => $"at {HoursText(r.Value)} sundial time ± {tolHours}",
            TimeReference.MeanTime => $"at {HoursText(r.Value)} local mean time ± {tolHours}",
            TimeReference.SeasonalDay => $"{Num(r.Value)} seasonal hours after sunrise ± {Num(r.Tolerance)}",
            TimeReference.SeasonalNight => $"{Num(r.Value)} seasonal hours after sunset ± {Num(r.Tolerance)}",
            TimeReference.NightWatch => $"{Num(r.Value)} night watches after dusk ± {Num(r.Tolerance)} (dusk {Num(r.DuskKe)} ke of {Num(r.KePerDay)} after sunset)",
            TimeReference.SunAltitude or TimeReference.MoonAltitude =>
                $"with the {(r.Reference == TimeReference.SunAltitude ? "Sun" : "Moon")} {Num(r.Value)}° high ± {Num(Math.Max(r.Tolerance, 0.1))}°"
                + (r.Side > 0 ? ", rising" : r.Side < 0 ? ", setting" : ""),
            _ => $"{HoursText(r.Value)} {ReferenceName(r.Reference)} ± {tolHours}",
        };
        return r.Wording != null ? $"{r.Wording} ({text})" : text;
    }

    public static string ContactName(RecordContact c, bool solar) => c switch
    {
        RecordContact.Begin => solar ? "first contact" : "partial phase began",
        RecordContact.CentralBegin => solar ? "totality/annularity began" : "totality began",
        RecordContact.Maximum => "maximum",
        RecordContact.CentralEnd => solar ? "totality/annularity ended" : "totality ended",
        _ => solar ? "last contact" : "partial phase ended",
    };

    public static string ReferenceName(TimeReference r) => r switch
    {
        TimeReference.AfterSunrise => "after sunrise",
        TimeReference.BeforeSunset => "before sunset",
        TimeReference.AfterSunset => "after sunset",
        TimeReference.BeforeSunrise => "before sunrise",
        TimeReference.AfterMoonrise => "after moonrise",
        TimeReference.BeforeMoonset => "before moonset",
        TimeReference.MeanTime => "local mean time",
        TimeReference.SeasonalDay => "seasonal hours of the day",
        TimeReference.SeasonalNight => "seasonal hours of the night",
        TimeReference.NightWatch => "night watches (gēng)",
        TimeReference.SunAltitude => "Sun's altitude",
        TimeReference.MoonAltitude => "Moon's altitude",
        _ => "sundial time",
    };

    private static string HoursText(double hours) => Math.Abs(hours) < 1
        ? (hours * 60).ToString("0.#", Inv) + " min"
        : hours.ToString("0.##", Inv) + " h";

    /// <summary>
    /// The central path of a total or annular eclipse at nominal ΔT, every half minute of its course, for the points
    /// whose axis falls within <paramref name="lonHalfWidthDeg"/> of <paramref name="centerLonDeg"/> and between the two
    /// latitudes (each widened by 3°). Limits: from the axis point outward at right angles to the direction of travel
    /// until the place is no longer inside the umbra or antumbra at any moment (bisected to 0.2 km). The same smooth
    /// Moon as the rest of the class. Empty for a partial eclipse. CPU-bound (tens of milliseconds).
    /// </summary>
    public static List<PathPoint> CentralPath(HistoricalSolarEclipse eclipse, double centerLonDeg, double lonHalfWidthDeg,
        double latMinDeg, double latMaxDeg, CancellationToken cancel = default)
    {
        if (eclipse.GlobalKind == EclipseKind.Partial) return new List<PathPoint>();
        return new SolarGeometry(eclipse.Greatest.Astro, new GeoLocation(0, centerLonDeg)).Path(centerLonDeg, lonHalfWidthDeg, latMinDeg, latMaxDeg, cancel);
    }

    private sealed partial class SolarGeometry
    {
        private const double Flattening = 0.996647180302104, EarthRadiusAu = 6378.1366 / Au;   // as the engine
        private double _st0 = double.NaN;   // sidereal angle of longitude 0 at ut0, radians

        /// <summary>A copy that shares the Sun and Moon tables; its site can be moved with <see cref="SetSite"/>.</summary>
        private SolarGeometry(SolarGeometry source)
        {
            _ut0 = source._ut0; _site = source._site; _rot = source._rot;
            _mx = source._mx; _my = source._my; _mz = source._mz;
            _sx = source._sx; _sy = source._sy; _sz = source._sz;
            _ox = source._ox; _oy = source._oy; _oz = source._oz;
            _upAirless = source._upAirless;
        }

        private double St0
        {
            get
            {
                if (double.IsNaN(_st0))
                {
                    var o = AE.ObserverVector(new AstroTime(_ut0), new Observer(0, 0, 0), EquatorEpoch.OfDate);
                    _st0 = Math.Atan2(o.y, o.x);
                }
                return _st0;
            }
        }

        /// <summary>Move the site to sea level at a latitude and longitude (the engine's ellipsoid, no engine call).</summary>
        private void SetSite(double latDeg, double lonDeg)
        {
            double phi = latDeg * Math.PI / 180, cp = Math.Cos(phi), sp = Math.Sin(phi);
            double c = 1 / Math.Sqrt(cp * cp + Flattening * Flattening * sp * sp), s = Flattening * Flattening * c;
            double st = St0 + lonDeg * Math.PI / 180;
            _ox = EarthRadiusAu * c * cp * Math.Cos(st);
            _oy = EarthRadiusAu * c * cp * Math.Sin(st);
            _oz = EarthRadiusAu * s * sp;
        }

        /// <summary>Least (distance from the axis − |umbra radius|) over the eclipse at a place, km: negative inside the path.</summary>
        private double Depth(double latDeg, double lonDeg)
        {
            SetSite(latDeg, lonDeg);
            Peak(0, true, out _, out double v);
            return v;
        }

        /// <summary>Where the shadow axis meets the ellipsoid x days from greatest eclipse (nominal ΔT); false if it misses the Earth.</summary>
        private bool AxisPoint(double x, out double latDeg, out double lonDeg)
        {
            latDeg = lonDeg = double.NaN;
            double f = Math.Clamp(x / Step + Half, 0, 2 * Half);
            int i = Math.Min((int)f, 2 * Half - 1);
            double w = f - i, w2 = w * w, w3 = w2 * w;
            double c0 = (-w3 + 2 * w2 - w) / 2, c1 = (3 * w3 - 5 * w2 + 2) / 2, c2 = (-3 * w3 + 4 * w2 + w) / 2, c3 = (w3 - w2) / 2;
            double mx = c0 * _mx[i] + c1 * _mx[i + 1] + c2 * _mx[i + 2] + c3 * _mx[i + 3];
            double my = c0 * _my[i] + c1 * _my[i + 1] + c2 * _my[i + 2] + c3 * _my[i + 3];
            double mz = c0 * _mz[i] + c1 * _mz[i + 1] + c2 * _mz[i + 2] + c3 * _mz[i + 3];
            double sx = c0 * _sx[i] + c1 * _sx[i + 1] + c2 * _sx[i + 2] + c3 * _sx[i + 3];
            double sy = c0 * _sy[i] + c1 * _sy[i + 1] + c2 * _sy[i + 2] + c3 * _sy[i + 3];
            double sz = c0 * _sz[i] + c1 * _sz[i + 1] + c2 * _sz[i + 2] + c3 * _sz[i + 3];

            // EQJ -> equator of date (the transpose of _rot), then back by the Earth's turn since ut0: the frame in
            // which a place keeps the vector SetSite gives it.
            double a = RadPerDay * x, ca = Math.Cos(a), sa = Math.Sin(a);
            void Fixed(double vx, double vy, double vz, out double px, out double py, out double pz)
            {
                double ex = _rot[0, 0] * vx + _rot[0, 1] * vy + _rot[0, 2] * vz;
                double ey = _rot[1, 0] * vx + _rot[1, 1] * vy + _rot[1, 2] * vz;
                pz = _rot[2, 0] * vx + _rot[2, 1] * vy + _rot[2, 2] * vz;
                px = ca * ex + sa * ey;
                py = -sa * ex + ca * ey;
            }
            Fixed(mx, my, mz, out double qx, out double qy, out double qz);
            Fixed(mx - sx, my - sy, mz - sz, out double dx, out double dy, out double dz);

            // The line q + u·d against x² + y² + (z/F)² = R².
            double zf = 1 / (Flattening * Flattening);
            double A = dx * dx + dy * dy + dz * dz * zf;
            double B = 2 * (qx * dx + qy * dy + qz * dz * zf);
            double C = qx * qx + qy * qy + qz * qz * zf - EarthRadiusAu * EarthRadiusAu;
            double disc = B * B - 4 * A * C;
            if (disc < 0) return false;
            double u = (-B - Math.Sqrt(disc)) / (2 * A);
            double px = qx + u * dx, py = qy + u * dy, pz = qz + u * dz;
            latDeg = Math.Atan2(pz, Flattening * Flattening * Math.Sqrt(px * px + py * py)) * 180 / Math.PI;
            lonDeg = Wrap180((Math.Atan2(py, px) - St0) * 180 / Math.PI);
            return true;
        }

        private static double Wrap180(double deg) => deg - 360 * Math.Floor((deg + 180) / 360);

        /// <summary>The point <paramref name="km"/> along a great circle from a place, on a sphere of 6,371 km.</summary>
        private static (double Lat, double Lon) Destination(double latDeg, double lonDeg, double bearingDeg, double km)
        {
            const double d2r = Math.PI / 180;
            double p = latDeg * d2r, b = bearingDeg * d2r, d = km / 6371.0;
            double lat = Math.Asin(Math.Clamp(Math.Sin(p) * Math.Cos(d) + Math.Cos(p) * Math.Sin(d) * Math.Cos(b), -1, 1));
            double lon = lonDeg * d2r + Math.Atan2(Math.Sin(b) * Math.Sin(d) * Math.Cos(p), Math.Cos(d) - Math.Sin(p) * Math.Sin(lat));
            return (lat / d2r, lon / d2r);
        }

        private static double Bearing(double lat1, double lon1, double lat2, double lon2)
        {
            const double d2r = Math.PI / 180;
            double p1 = lat1 * d2r, p2 = lat2 * d2r, dl = (lon2 - lon1) * d2r;
            return Math.Atan2(Math.Sin(dl) * Math.Cos(p2), Math.Cos(p1) * Math.Sin(p2) - Math.Sin(p1) * Math.Cos(p2) * Math.Cos(dl)) / d2r;
        }

        /// <summary>The edge of the path from an axis point along a bearing, or null if none within 1,500 km.</summary>
        private (double Lat, double Lon)? Limit(double latDeg, double lonDeg, double bearingDeg)
        {
            double g0 = Depth(latDeg, lonDeg);
            if (!(g0 < 0)) return null;
            double step = Math.Clamp(-g0 / 3, 2, 40), inside = 0, outside = step;
            for (; outside <= 1500; outside += step)
            {
                var p = Destination(latDeg, lonDeg, bearingDeg, outside);
                if (Depth(p.Lat, p.Lon) >= 0) break;
                inside = outside;
            }
            if (outside > 1500) return null;
            while (outside - inside > 0.2)
            {
                double m = (inside + outside) / 2;
                var p = Destination(latDeg, lonDeg, bearingDeg, m);
                if (Depth(p.Lat, p.Lon) < 0) inside = m; else outside = m;
            }
            return Destination(latDeg, lonDeg, bearingDeg, (inside + outside) / 2);
        }

        public List<PathPoint> Path(double centerLonDeg, double lonHalfWidthDeg, double latMinDeg, double latMaxDeg, CancellationToken cancel)
        {
            const double stepDays = 0.5 / 1440, margin = 3;
            var probe = new SolarGeometry(this);
            var axis = new List<(double X, double Lat, double Lon)>();
            for (int k = (int)Math.Round(-Edge / stepDays); k * stepDays <= Edge; k++)
                if (probe.AxisPoint(k * stepDays, out double lat, out double lon))
                    axis.Add((k * stepDays, lat, centerLonDeg + Wrap180(lon - centerLonDeg)));

            var result = new List<PathPoint>();
            for (int i = 0; i < axis.Count; i++)
            {
                cancel.ThrowIfCancellationRequested();
                var p = axis[i];
                if (Math.Abs(p.Lon - centerLonDeg) > lonHalfWidthDeg + margin || p.Lat < latMinDeg - margin || p.Lat > latMaxDeg + margin) continue;
                var a = axis[Math.Max(i - 1, 0)];
                var b = axis[Math.Min(i + 1, axis.Count - 1)];
                if (b.X - a.X > 2.5 * stepDays || b.X <= a.X) { result.Add(new PathPoint(p.X * 1440, p.Lat, p.Lon, null, null, null, null)); continue; }
                double bearing = Bearing(a.Lat, a.Lon, b.Lat, b.Lon);
                var left = probe.Limit(p.Lat, p.Lon, bearing - 90);
                var right = probe.Limit(p.Lat, p.Lon, bearing + 90);
                result.Add(new PathPoint(p.X * 1440, p.Lat, p.Lon,
                    left?.Lat, left is { } l ? p.Lon + Wrap180(l.Lon - p.Lon) : null,
                    right?.Lat, right is { } r ? p.Lon + Wrap180(r.Lon - p.Lon) : null));
            }
            return result;
        }

        /// <summary>
        /// Does the record hold at this site for ΔT + shift? (Magnitudes, rising or setting eclipsed, timed contacts.)
        /// The geometry's own horizon (<see cref="_upAirless"/>) must be the record's (<paramref name="rule"/>.SunDeg).
        /// </summary>
        public bool Satisfies(EclipseRecord r, double shift, in HorizonRule rule)
        {
            var c = Circumstances(shift);
            if (c.Type == SiteSolarType.None) return false;
            switch (r.Kind)
            {
                case RecordKind.MagnitudeAtLeast: return c.Seen != SiteSolarType.None && c.SeenMagnitude >= r.Value;
                case RecordKind.MagnitudeAtMost: return c.Seen != SiteSolarType.None && c.SeenMagnitude <= r.Value;
                case RecordKind.RoseEclipsed: return c.Seen != SiteSolarType.None && c.Horizon != null && c.Rising;
                case RecordKind.SetEclipsed: return c.Seen != SiteSolarType.None && c.Horizon != null && !c.Rising;
                case RecordKind.MagnitudeAtRise:
                case RecordKind.MagnitudeAtSet:
                    if (c.Horizon == null || c.Rising != (r.Kind == RecordKind.MagnitudeAtRise)) return false;
                    double mag = Phase(c.Horizon.Ut.Ut - _ut0 + shift / 86400.0, shift).Magnitude;
                    return Math.Abs(mag - r.Value) <= Math.Max(r.Tolerance, 0.005);
                case RecordKind.Timed:
                    var m = r.Contact switch
                    {
                        RecordContact.Begin => c.Begin,
                        RecordContact.CentralBegin => c.CentralBegin,
                        RecordContact.CentralEnd => c.CentralEnd,
                        RecordContact.End => c.End,
                        _ => c.Max,
                    };
                    // A moment's UT is on the shifted ΔT; x is its time in the frame of the turned site.
                    return m != null && TimeAgrees(r, Shifted(shift), _ut0, m.Ut.Ut - _ut0 + shift / 86400.0, rule);
                default: return false;
            }
        }
    }
}
