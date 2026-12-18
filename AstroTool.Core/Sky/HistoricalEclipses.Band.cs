using System.Globalization;
using CosineKitty;

namespace AstroTool.Core.Sky;

/// <summary>
/// Where a central eclipse's path crosses one parallel at nominal ΔT: between <see cref="WestLonDeg"/> and
/// <see cref="EastLonDeg"/> (the limits of totality or annularity on that parallel), with the shadow axis at
/// <see cref="CentreLonDeg"/> (null when only the edge of the path reaches the parallel). Longitudes east positive,
/// continuous about the longitude the search was centred on.
/// </summary>
public sealed record PathCrossing(double WestLonDeg, double EastLonDeg, double? CentreLonDeg);

/// <summary>How much of ΔT − σ … + σ puts a place inside the path.</summary>
public enum BandCoverage { None, Some, All }

/// <summary>
/// The path of a central eclipse on one parallel and how ΔT ± σ moves it. ΔT larger by δ seconds moves every point of
/// the path east by <see cref="HistoricalEclipses.RotationDegPerSecond"/> × δ (the Earth has turned less by then), so
/// over ΔT ± σ each crossing sweeps <see cref="ShiftDeg"/> either way.
/// </summary>
public sealed record PathLatitudeBand(double LatitudeDeg, double SigmaSeconds, IReadOnlyList<PathCrossing> Crossings)
{
    /// <summary>How far ΔT + σ moves the path east (and ΔT − σ west), degrees of longitude.</summary>
    public double ShiftDeg => HistoricalEclipses.RotationDegPerSecond * SigmaSeconds;

    /// <summary>A longitude of the nominal path as it lies for ΔT + <paramref name="shiftSeconds"/>.</summary>
    public static double Shifted(double lonDeg, double shiftSeconds) => lonDeg + HistoricalEclipses.RotationDegPerSecond * shiftSeconds;
}

/// <summary>
/// A place against a <see cref="PathLatitudeBand"/> on its own parallel. <see cref="FromShiftSeconds"/> …
/// <see cref="ToShiftSeconds"/>: the shifts of ΔT from nominal for which it is inside the path (the range nearest the
/// nominal ΔT; null when no crossing was found). <see cref="FractionOfRange"/>: the part of − σ … + σ inside;
/// <see cref="Probability"/>: the chance of being inside, ΔT taken as normal about nominal with that σ.
/// </summary>
public sealed record SiteBandVerdict(BandCoverage Coverage, double? FromShiftSeconds, double? ToShiftSeconds, double FractionOfRange,
    double Probability);

public static partial class HistoricalEclipses
{
    /// <summary>
    /// Where the central path crosses the parallel <paramref name="latDeg"/> within <paramref name="lonHalfWidthDeg"/>
    /// of <paramref name="centerLonDeg"/>, at nominal ΔT, by the same geometry as <see cref="CentralPath"/>: the
    /// shadow axis's crossings of the parallel, and a scan along it every 0.1°, each widened east and west until the
    /// place is no longer in the umbra or antumbra at any moment (bisected to 0.2 km). Sea level, smooth Moon. Empty
    /// for a partial eclipse. CPU-bound (tens of milliseconds); run it in the eclipse's ΔT model scope.
    /// </summary>
    public static PathLatitudeBand PathAtLatitude(HistoricalSolarEclipse eclipse, double latDeg, double centerLonDeg, double lonHalfWidthDeg,
        CancellationToken cancel = default)
    {
        if (eclipse.GlobalKind == EclipseKind.Partial || !double.IsFinite(latDeg) || Math.Abs(latDeg) > 90)
            return new PathLatitudeBand(latDeg, eclipse.SigmaSeconds, Array.Empty<PathCrossing>());
        var geo = new SolarGeometry(eclipse.Greatest.Astro, new GeoLocation(0, centerLonDeg));
        return new PathLatitudeBand(latDeg, eclipse.SigmaSeconds, geo.CrossingsAt(latDeg, centerLonDeg, lonHalfWidthDeg, cancel));
    }

    /// <summary>
    /// Is a place at <paramref name="siteLonDeg"/> (on the band's parallel) inside the path for all, some or none of
    /// ΔT − σ … + σ? For each crossing it is inside while W + r·δ ≤ λ ≤ E + r·δ, i.e. for ΔT shifts δ from (λ − E)/r to
    /// (λ − W)/r (r = <see cref="RotationDegPerSecond"/>). Geometric: the Sun-up condition of
    /// <see cref="HistoricalSolarEclipse.CentralWindows"/> is not applied (where the shadow touches the ground the Sun
    /// is up, but at the very ends of a path it is on the horizon).
    /// </summary>
    public static SiteBandVerdict SiteInBand(PathLatitudeBand band, double siteLonDeg)
    {
        double sigma = Math.Max(0, band.SigmaSeconds), r = RotationDegPerSecond;
        var ranges = new List<(double From, double To)>();
        foreach (var c in band.Crossings)
        {
            double mid = (c.WestLonDeg + c.EastLonDeg) / 2;
            double lon = mid + Wrap180(siteLonDeg - mid);
            ranges.Add(((lon - c.EastLonDeg) / r, (lon - c.WestLonDeg) / r));
        }
        if (ranges.Count == 0) return new SiteBandVerdict(BandCoverage.None, null, null, 0, 0);
        double covered = 0, p = 0;
        bool all = false;
        foreach (var (from, to) in ranges)
        {
            if (sigma > 0)
            {
                covered += Math.Max(0, Math.Min(to, sigma) - Math.Max(from, -sigma));
                p += NormalCdf(to / sigma) - NormalCdf(from / sigma);
            }
            else if (from <= 0 && to >= 0) { covered = 1; p = 1; }
            if (from <= -sigma && to >= sigma) all = true;
        }
        double fraction = sigma > 0 ? Math.Min(1, covered / (2 * sigma)) : covered;
        var nearest = ranges.MinBy(x => x.From > 0 ? x.From : x.To < 0 ? -x.To : 0);
        var coverage = all ? BandCoverage.All : fraction > 0 ? BandCoverage.Some : BandCoverage.None;
        return new SiteBandVerdict(coverage, nearest.From, nearest.To, fraction, Math.Clamp(p, 0, 1));
    }

    private static double Wrap180(double deg) => deg - 360 * Math.Floor((deg + 180) / 360);

    /// <summary>The half-width of longitude <see cref="PathAtLatitude"/> is asked to search: the ΔT search range's turn plus 5°, 10° to 180°.</summary>
    public static double BandHalfWidthDeg(HistoricalSolarEclipse e) =>
        Math.Clamp(RotationDegPerSecond * e.SearchHalfRangeSeconds + 5, 10, 180);

    /// <summary>"37.50° N".</summary>
    public static string LatText(double lat) => Math.Abs(lat).ToString("0.00", Inv) + (lat >= 0 ? "° N" : "° S");

    /// <summary>"22.20° E", "3.10° W" (wrapped to −180 … 180).</summary>
    public static string LonText(double lon)
    {
        double w = Wrap180(lon);
        return Math.Abs(w).ToString("0.00", Inv) + (w >= 0 ? "° E" : "° W");
    }

    /// <summary>
    /// "At 32.55° N, nominal ΔT: the path lies between 43.68° E and 47.53° E (centre line 45.63° E). With ΔT ± σ
    /// (± 3 min) it moves 0.8° west or east: the centre line lies between …, the path covers … to …."
    /// </summary>
    public static string BandText(PathLatitudeBand band)
    {
        string lat = LatText(band.LatitudeDeg);
        if (band.Crossings.Count == 0) return $"At {lat} the path does not cross this parallel within the longitudes searched (nominal ΔT).";
        double d = band.ShiftDeg;
        string dText = d.ToString(d < 10 ? "0.00" : "0.0", Inv) + "°";
        var parts = band.Crossings.Select(c =>
        {
            string centre = c.CentreLonDeg is { } m ? $" (centre line {LonText(m)})" : " (only its edge reaches this parallel)";
            string swept = c.CentreLonDeg is { } m2 ? $"the centre line lies between {LonText(m2 - d)} and {LonText(m2 + d)} and " : "";
            return $"between {LonText(c.WestLonDeg)} and {LonText(c.EastLonDeg)}{centre}; over ΔT ± σ " +
                $"{swept}the path covers {LonText(c.WestLonDeg - d)} to {LonText(c.EastLonDeg + d)}";
        });
        return $"At {lat}, nominal ΔT, the path lies {string.Join("; it crosses again ", parts)}. " +
            $"ΔT − σ moves it {dText} west, ΔT + σ as far east (σ = {DateReliability.Span(band.SigmaSeconds)}; the Earth turns 15.04° an hour).";
    }

    /// <summary>"Inside the path for all of ΔT ± σ …", "… for part of …", "… for none of …".</summary>
    public static string VerdictText(SiteBandVerdict v, double sigmaSeconds)
    {
        if (v.FromShiftSeconds is not { } from || v.ToShiftSeconds is not { } to)
            return "Not inside the path on this parallel for any ΔT in the range searched.";
        string range = $"ΔT {DeltaTSpread.ShiftText(from)} to {DeltaTSpread.ShiftText(to)} from nominal";
        string p = Percent(v.Probability);
        return v.Coverage switch
        {
            BandCoverage.All => $"Inside the path for all of ΔT ± σ (inside for {range}; chance {p}).",
            BandCoverage.Some => $"Inside the path for part of ΔT ± σ: for {range}, {(v.FractionOfRange * 100).ToString("F0", Inv)} % of the range; chance {p}.",
            _ => $"Inside the path for none of ΔT ± σ: only for {range}" +
                (sigmaSeconds >= 1 ? $", {(Math.Min(Math.Abs(from), Math.Abs(to)) / sigmaSeconds).ToString("F1", Inv)}σ away" : "") + $"; chance {p}.",
        };
    }

    private sealed partial class SolarGeometry
    {
        public List<PathCrossing> CrossingsAt(double latDeg, double centerLonDeg, double lonHalfWidthDeg, CancellationToken cancel)
        {
            var probe = new SolarGeometry(this);
            var seeds = new List<(double Lon, double? Centre)>();

            // Where the shadow axis crosses the parallel (bisected in time to a fraction of a second).
            const double stepDays = 0.5 / 1440;
            double px = double.NaN, pLat = double.NaN;
            for (int k = (int)Math.Round(-Edge / stepDays); k * stepDays <= Edge; k++)
            {
                double x = k * stepDays;
                if (!probe.AxisPoint(x, out double lat, out _)) { px = double.NaN; continue; }
                if (!double.IsNaN(px) && (pLat - latDeg) * (lat - latDeg) <= 0 && pLat != lat)
                {
                    double a = px, b = x;
                    bool aBelow = pLat < latDeg;
                    for (int i = 0; i < 30; i++)
                    {
                        double m = (a + b) / 2;
                        if (!probe.AxisPoint(m, out double ml, out _)) break;
                        if ((ml < latDeg) == aBelow) a = m; else b = m;
                    }
                    if (probe.AxisPoint((a + b) / 2, out _, out double clon))
                    {
                        double c = centerLonDeg + Wrap180(clon - centerLonDeg);
                        if (Math.Abs(c - centerLonDeg) <= lonHalfWidthDeg) seeds.Add((c, c));
                    }
                }
                px = x; pLat = lat;
            }

            // A scan along the parallel, for a path whose edge reaches it but whose axis does not.
            for (double lon = centerLonDeg - lonHalfWidthDeg; lon <= centerLonDeg + lonHalfWidthDeg; lon += 0.1)
            {
                cancel.ThrowIfCancellationRequested();
                if (probe.Depth(latDeg, lon) < 0) seeds.Add((lon, null));
            }

            var found = new List<PathCrossing>();
            foreach (var (lon, centre) in seeds)
            {
                cancel.ThrowIfCancellationRequested();
                int i = found.FindIndex(c => lon >= c.WestLonDeg - 1e-6 && lon <= c.EastLonDeg + 1e-6);
                if (i >= 0)
                {
                    if (centre != null && found[i].CentreLonDeg == null) found[i] = found[i] with { CentreLonDeg = centre };
                    continue;
                }
                if (!(probe.Depth(latDeg, lon) < 0)) continue;
                double w = probe.EdgeAlong(latDeg, lon, -1), e = probe.EdgeAlong(latDeg, lon, +1);
                if (double.IsNaN(w) || double.IsNaN(e)) continue;
                found.Add(new PathCrossing(w, e, centre));
            }
            found.Sort((a, b) => a.WestLonDeg.CompareTo(b.WestLonDeg));
            return found;
        }

        /// <summary>The longitude, east (+1) or west (−1) along the parallel from a place inside the path, where it leaves the path.</summary>
        private double EdgeAlong(double latDeg, double lonDeg, int dir)
        {
            double g0 = Depth(latDeg, lonDeg);
            double kmPerDeg = 111.32 * Math.Max(0.005, Math.Cos(latDeg * Math.PI / 180));
            double step = Math.Clamp(-g0 / 3, 2, 40) / kmPerDeg, inside = lonDeg, outside = lonDeg + dir * step;
            while (Depth(latDeg, outside) < 0)
            {
                inside = outside;
                outside += dir * step;
                if (Math.Abs(outside - lonDeg) > 180) return double.NaN;
            }
            while (Math.Abs(outside - inside) * kmPerDeg > 0.2)
            {
                double m = (inside + outside) / 2;
                if (Depth(latDeg, m) < 0) inside = m; else outside = m;
            }
            return (inside + outside) / 2;
        }
    }
}
