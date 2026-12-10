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
}

/// <summary>
/// The contact a timed record refers to. Solar: first contact, start of totality/annularity, maximum, its end, last
/// contact. Lunar: start of the partial phase (U1; P1 for a penumbral eclipse), start of totality (U2), maximum, end of
/// totality (U3), end of the partial phase (U4; P4).
/// </summary>
public enum RecordContact { Begin, CentralBegin, Maximum, CentralEnd, End }

/// <summary>How a timed record counts its hours: from the nearest sunrise or sunset, or as sundial time (local apparent solar time, 12 = noon).</summary>
public enum TimeReference { AfterSunrise, BeforeSunset, AfterSunset, BeforeSunrise, Sundial }

/// <summary>
/// One statement of a historical record about an eclipse, as seen from <see cref="Site"/>. <see cref="Value"/>: the
/// magnitude (fraction of the Sun's diameter) for the magnitude kinds; equinoctial hours for <see cref="RecordKind.Timed"/>,
/// with <see cref="Tolerance"/> the allowance either way in hours (at least one minute is always allowed).
/// </summary>
public sealed record EclipseRecord(RecordKind Kind, GeoLocation Site, double Value = 0, double Tolerance = 0,
    RecordContact Contact = RecordContact.Begin, TimeReference Reference = TimeReference.AfterSunrise);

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
    /// from a sweep in steps of 30 s of ΔT with the ends bisected to half a second. Flat horizon, standard refraction,
    /// upper limb; sunrise and sunset by Astronomy Engine. A kind that does not apply (a total lunar "path") gives no
    /// range. Synchronous and CPU-bound: call it off the UI thread, inside the <see cref="DeltaT.Use"/> scope of the
    /// model the eclipse was found with.
    /// </summary>
    public static List<DeltaTRange> Constrain(HistoricalEclipse eclipse, EclipseRecord record,
        Action<double>? progress = null, CancellationToken cancel = default)
    {
        double dt = eclipse.DeltaTSeconds, range = eclipse.SearchHalfRangeSeconds;
        List<DeltaTRange> result;
        if (eclipse is HistoricalSolarEclipse s)
        {
            var geo = new SolarGeometry(s.Greatest.Astro, record.Site);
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
            else result = Sweep(shift => geo.Satisfies(record, shift), dt, range, progress, cancel);
        }
        else if (eclipse is HistoricalLunarEclipse l)
        {
            result = record.Kind is RecordKind.RoseEclipsed or RecordKind.SetEclipsed or RecordKind.Timed
                ? Sweep(shift => LunarSatisfies(l, record, shift), dt, range, progress, cancel)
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

    /// <summary>Days from <paramref name="ut0"/> to the rise or set of <paramref name="body"/> nearest to ut0 + x (within half a day and a bit), or null.</summary>
    private static double? NearestRiseSet(Body body, Observer obs, Direction direction, double ut0, double x)
    {
        var t = AE.SearchRiseSet(body, obs, direction, new AstroTime(ut0 + x - 0.52), 1.04);
        return t == null ? null : t.ut - ut0;
    }

    /// <summary>Does a clock reading of <paramref name="value"/> hours ± tolerance agree with the contact at ut0 + x (shifted-site frame)?</summary>
    private static bool TimeAgrees(EclipseRecord r, Observer obs, double ut0, double x)
    {
        double tol = Math.Max(r.Tolerance, 1.0 / 60);
        double? hours;
        switch (r.Reference)
        {
            case TimeReference.AfterSunrise: hours = (x - NearestRiseSet(Body.Sun, obs, Direction.Rise, ut0, x)) * 24; break;
            case TimeReference.BeforeSunrise: hours = (NearestRiseSet(Body.Sun, obs, Direction.Rise, ut0, x) - x) * 24; break;
            case TimeReference.AfterSunset: hours = (x - NearestRiseSet(Body.Sun, obs, Direction.Set, ut0, x)) * 24; break;
            case TimeReference.BeforeSunset: hours = (NearestRiseSet(Body.Sun, obs, Direction.Set, ut0, x) - x) * 24; break;
            default:
                var time = new AstroTime(ut0 + x);
                var sun = AE.Equator(Body.Sun, time, obs, EquatorEpoch.OfDate, Aberration.Corrected);
                double sundial = TimeSystems.Wrap24(obs.longitude / 15 + AE.SiderealTime(time) - sun.ra + 12);
                return Math.Abs(TimeSystems.Wrap24(sundial - r.Value + 12) - 12) <= tol;
        }
        return hours is { } h && Math.Abs(h - r.Value) <= tol;
    }

    private static bool LunarSatisfies(HistoricalLunarEclipse l, EclipseRecord r, double shift)
    {
        double ut0 = l.Greatest.Ut;
        var obs = Shifted(r.Site, shift);
        double? X(string code) => l.Contacts.FirstOrDefault(c => c.Code == code) is { } c ? c.OffsetMinutes / 1440 : null;
        bool umbral = l.Kind != EclipseKind.Penumbral;
        double first = X(umbral ? "U1" : "P1") ?? 0, last = X(umbral ? "U4" : "P4") ?? 0;
        switch (r.Kind)
        {
            case RecordKind.RoseEclipsed:
                return NearestRiseSet(Body.Moon, obs, Direction.Rise, ut0, 0) is { } rise && rise > first && rise < last;
            case RecordKind.SetEclipsed:
                return NearestRiseSet(Body.Moon, obs, Direction.Set, ut0, 0) is { } set && set > first && set < last;
            case RecordKind.Timed:
                double? x = r.Contact switch
                {
                    RecordContact.Begin => first,
                    RecordContact.CentralBegin => X("U2"),
                    RecordContact.CentralEnd => X("U3"),
                    RecordContact.End => last,
                    _ => 0,
                };
                return x is { } at && TimeAgrees(r, obs, ut0, at);
            default:
                return false;
        }
    }

    /// <summary>"total", "magnitude at least 0.90", "Sun rose eclipsed", "first contact 1.60 h after sunrise ± 0.25 h".</summary>
    public static string Describe(EclipseRecord r, bool solar)
    {
        string body = solar ? "Sun" : "Moon";
        return r.Kind switch
        {
            RecordKind.Total => "total",
            RecordKind.Annular => "annular",
            RecordKind.Central => "total or annular",
            RecordKind.NotCentral => "seen, not total or annular",
            RecordKind.MagnitudeAtLeast => $"magnitude at least {r.Value.ToString("0.###", Inv)}",
            RecordKind.MagnitudeAtMost => $"magnitude at most {r.Value.ToString("0.###", Inv)}",
            RecordKind.RoseEclipsed => $"{body} rose eclipsed",
            RecordKind.SetEclipsed => $"{body} set eclipsed",
            _ => $"{ContactName(r.Contact, solar)} {(r.Reference == TimeReference.Sundial ? "at" : "")} {HoursText(r.Value)} {ReferenceName(r.Reference)} ± {HoursText(Math.Max(r.Tolerance, 1.0 / 60))}"
                .Replace("  ", " "),
        };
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

        /// <summary>Does the record hold at this site for ΔT + shift? (Magnitudes, rising or setting eclipsed, timed contacts.)</summary>
        public bool Satisfies(EclipseRecord r, double shift)
        {
            var c = Circumstances(shift);
            if (c.Type == SiteSolarType.None) return false;
            switch (r.Kind)
            {
                case RecordKind.MagnitudeAtLeast: return c.Seen != SiteSolarType.None && c.SeenMagnitude >= r.Value;
                case RecordKind.MagnitudeAtMost: return c.Seen != SiteSolarType.None && c.SeenMagnitude <= r.Value;
                case RecordKind.RoseEclipsed: return c.Seen != SiteSolarType.None && c.Horizon != null && c.Rising;
                case RecordKind.SetEclipsed: return c.Seen != SiteSolarType.None && c.Horizon != null && !c.Rising;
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
                    return m != null && TimeAgrees(r, Shifted(shift), _ut0, m.Ut.Ut - _ut0 + shift / 86400.0);
                default: return false;
            }
        }
    }
}
