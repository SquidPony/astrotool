using System.Globalization;

namespace AstroTool.Core.Sky;

/// <summary>One traced skyline point: true azimuth and apparent altitude (degrees, the mean of the readings in its bin),
/// the largest heading ± (degrees) in force while they were taken, and how many readings went into it.</summary>
public readonly record struct TracePoint(double Az, double Alt, double AzSigmaDeg, int Readings);

/// <summary>A stretch of traced skyline with no gap over <see cref="SkylineTrace.MaxGapDeg"/>, clockwise from its first
/// point to its last (it may pass north); <see cref="AllRound"/> when the trace closes on itself.</summary>
public sealed record TraceRun(IReadOnlyList<TracePoint> Points, bool AllRound)
{
    public double FromAz => Points[0].Az;
    public double ToAz => Points[^1].Az;
    public double Length => AllRound ? 360 : HorizonLayer.Mod(ToAz - FromAz);
}

/// <summary>What saving a trace would do (the review step): the profile, the sources it replaces inside the traced
/// ranges and by how much the altitude there changes, earlier sweeps it makes redundant, and whether a level base was
/// put under it (no profile before, and the trace does not go all round).</summary>
public sealed record TraceMerge(HorizonProfile Profile, IReadOnlyList<HorizonLayer> Traced, IReadOnlyList<string> Replaced,
    double? MaxChangeDeg, int PrunedSweeps, bool LevelBaseAdded);

/// <summary>
/// A skyline traced by sweeping the phone's camera crosshair along it (feature-gaps 2026-12: "Trace the horizon by
/// sweeping the phone"). Readings are binned every <see cref="BinDeg"/> of azimuth; within one pass through a bin they
/// are averaged, and a later pass through the same bin replaces the earlier one (she goes back over a stretch to put it
/// right). Stretches are never joined across a gap wider than <see cref="MaxGapDeg"/>: each becomes its own measured
/// source, so the profile below shows through the gap. DECISIONS.md 2026-12-18 "Sweep-traced skyline (W35)".
/// </summary>
public sealed class SkylineTrace
{
    public const double BinDeg = 0.5;
    private const int Bins = 720;

    /// <summary>Widest gap (degrees of azimuth) a traced stretch is interpolated across.</summary>
    public const double MaxGapDeg = 3;

    /// <summary>Altitude ± of a traced point from the tilt sensor and holding the crosshair on the edge (degrees): the
    /// same as a phone sightline's (<see cref="SightlineMethods.PhoneAltErrDeg"/>).</summary>
    public const double AltSigmaDeg = SightlineMethods.PhoneAltErrDeg;

    /// <summary>Largest per-point ± stated (degrees), as for typed points (<see cref="HorizonLayer.ParsePoints"/>).</summary>
    public const double MaxPointErrDeg = 10;

    /// <summary>Start of every traced source's label (a "measured" label: <see cref="HorizonLayer.KindOf"/>).</summary>
    public const string LabelPrefix = "measured by phone sweep";

    /// <summary>Label of the level base put under a trace when the place had no profile.</summary>
    public const string LevelBaseLabel = "level horizon (altitude 0°: nothing measured or computed there)";

    private sealed class Acc
    {
        public double SumAz, SumAlt, Sigma;
        public int N;
        public Acc(double az, double alt, double sigma) { SumAz = az; SumAlt = alt; Sigma = sigma; N = 1; }
        public TracePoint Point => new(SumAz / N, SumAlt / N, Sigma, N);
    }

    private readonly Acc?[] _bins = new Acc?[Bins];
    private readonly List<(int Bin, Acc? Was)> _history = new();
    private int _current = -1;

    /// <summary>Changes with every reading taken (for redrawing).</summary>
    public int Version { get; private set; }

    /// <summary>Bins holding a point.</summary>
    public int Count => _bins.Count(b => b != null);

    /// <summary>
    /// Take one reading of the crosshair (true azimuth, apparent altitude, heading ± in degrees). Returns true when it
    /// started a new pass through a bin (the trace grew or a stretch was redone), false when it was averaged into the
    /// current pass or refused (not finite, or not a plausible skyline altitude).
    /// </summary>
    public bool Add(double az, double alt, double azSigmaDeg)
    {
        if (!double.IsFinite(az) || !double.IsFinite(alt) || Math.Abs(alt) > 80) return false;
        double sigma = double.IsFinite(azSigmaDeg) && azSigmaDeg >= 0 ? azSigmaDeg : 0;
        az = HorizonLayer.Mod(az);
        int bin = (int)Math.Floor(az / BinDeg) % Bins;
        Version++;
        if (bin == _current && _bins[bin] is { } acc)
        {
            acc.SumAz += az; acc.SumAlt += alt; acc.Sigma = Math.Max(acc.Sigma, sigma); acc.N++;
            return false;
        }
        _history.Add((bin, _bins[bin]));
        _bins[bin] = new Acc(az, alt, sigma);
        _current = bin;
        return true;
    }

    /// <summary>End the current pass (paused): the next reading starts a new one, even in the same bin.</summary>
    public void Break() => _current = -1;

    /// <summary>
    /// Take back the most recent passes until <paramref name="deg"/> degrees of azimuth have been undone (each bin a
    /// later pass had replaced gets its earlier pass back). Returns the degrees undone.
    /// </summary>
    public double Undo(double deg = 5)
    {
        var undone = new HashSet<int>();
        int want = Math.Max(1, (int)Math.Round(deg / BinDeg));
        while (_history.Count > 0 && undone.Count < want)
        {
            var (bin, was) = _history[^1];
            _history.RemoveAt(_history.Count - 1);
            _bins[bin] = was;
            undone.Add(bin);
        }
        _current = -1;
        Version++;
        return undone.Count * BinDeg;
    }

    /// <summary>The traced points in order of azimuth.</summary>
    public IReadOnlyList<TracePoint> Points() => _bins.Where(b => b != null).Select(b => b!.Point).ToList();

    /// <summary>The traced stretches: split wherever two neighbouring points are more than <see cref="MaxGapDeg"/>
    /// apart (across north too); a stretch of a single point is left out. One all-round run when there is no such gap.</summary>
    public IReadOnlyList<TraceRun> Runs() => RunsOf(Points());

    /// <summary><see cref="Runs"/> for points sorted by azimuth (0..360).</summary>
    public static IReadOnlyList<TraceRun> RunsOf(IReadOnlyList<TracePoint> pts)
    {
        int n = pts.Count;
        var runs = new List<TraceRun>();
        if (n < 2) return runs;
        double Gap(int i)
        {
            double g = HorizonLayer.Mod(pts[(i + 1) % n].Az - pts[i].Az);
            return g == 0 ? 360 : g;
        }
        var breaks = Enumerable.Range(0, n).Where(i => Gap(i) > MaxGapDeg).ToList();
        if (breaks.Count == 0) return new[] { new TraceRun(pts, true) };
        for (int b = 0; b < breaks.Count; b++)
        {
            int start = (breaks[b] + 1) % n, end = breaks[(b + 1) % breaks.Count];
            var run = new List<TracePoint>();
            for (int i = start; ; i = (i + 1) % n) { run.Add(pts[i]); if (i == end) break; }
            if (run.Count >= 2) runs.Add(new TraceRun(run, false));
        }
        return runs.OrderBy(r => r.FromAz).ToList();
    }

    /// <summary>
    /// A run's points with their altitude ±: the tilt ± combined with what the heading ± does on a sloping skyline
    /// (slope × azimuth ±, the slope over about a degree either side), at most <see cref="MaxPointErrDeg"/>.
    /// </summary>
    public static IReadOnlyList<HorizonPoint> WithErrors(TraceRun run, double altSigmaDeg = AltSigmaDeg)
    {
        var p = run.Points;
        int n = p.Count;
        const int k = 2; // two bins either side: about 1° of azimuth
        var list = new List<HorizonPoint>(n);
        for (int i = 0; i < n; i++)
        {
            int a, b;
            if (run.AllRound) { a = ((i - k) % n + n) % n; b = (i + k) % n; }
            else { a = Math.Max(0, i - k); b = Math.Min(n - 1, i + k); }
            double dAz = HorizonLayer.Mod(p[b].Az - p[a].Az);
            double slope = dAz > 1e-6 && dAz < 180 ? (p[b].Alt - p[a].Alt) / dAz : 0;
            double err = Math.Sqrt(altSigmaDeg * altSigmaDeg + Math.Pow(slope * p[i].AzSigmaDeg, 2));
            list.Add(new HorizonPoint(p[i].Az, p[i].Alt, Math.Round(Math.Min(err, MaxPointErrDeg), 4)));
        }
        return list;
    }

    /// <summary>The label of a traced source: how it was measured and the ± stated for it.</summary>
    public static string Label(double azSigmaDeg, double altSigmaDeg, string? heading, DateTime utc)
    {
        var inv = CultureInfo.InvariantCulture;
        return $"{LabelPrefix} (camera crosshair{(string.IsNullOrWhiteSpace(heading) ? "" : "; heading: " + heading.Trim())}; " +
               $"azimuth ±{azSigmaDeg.ToString("0.0", inv)}° from the heading trust estimate, altitude ±{altSigmaDeg.ToString("0.0#", inv)}° " +
               $"plus the slope × azimuth ±), traced {utc.ToString("yyyy-MM-dd HH:mm", inv)} UT";
    }

    /// <summary>One measured source per run, each over the arc its points span (all round when the run closes).</summary>
    public static IReadOnlyList<HorizonLayer> Layers(IReadOnlyList<TraceRun> runs, string label, double altSigmaDeg = AltSigmaDeg) =>
        runs.Select(r => r.AllRound
            ? HorizonLayer.Create(HorizonSourceKind.Measured, label, WithErrors(r, altSigmaDeg), altSigmaDeg)
            : HorizonLayer.Create(HorizonSourceKind.Measured, label, WithErrors(r, altSigmaDeg), altSigmaDeg, r.FromAz, r.ToAz)).ToList();

    /// <summary>
    /// The profile with the traced sources on top (W10's mixed-source rules: inside each traced arc it replaces what lies
    /// below, outside it everything is kept, with the usual blend at the edges). Earlier phone sweeps lying wholly inside
    /// a new traced arc are dropped (they would be nowhere in force); every other source is kept. With no profile before,
    /// a level base goes under a trace that does not go all round, so the untraced azimuths are not interpolated across.
    /// </summary>
    public static TraceMerge Merge(HorizonProfile? existing, IReadOnlyList<HorizonLayer> traced)
    {
        if (traced.Count == 0) throw new ArgumentException("Nothing was traced.");
        bool covers(HorizonLayer outer, HorizonLayer inner) => outer.AllRound ||
            (!inner.AllRound && inner.ArcDeg <= outer.ArcDeg + 1e-9 && outer.Covers(inner.FromAz!.Value) &&
             HorizonLayer.Mod(inner.FromAz!.Value - outer.FromAz!.Value) + inner.ArcDeg <= outer.ArcDeg + 1e-9);
        if (existing == null)
        {
            bool level = !traced.Any(t => t.AllRound);
            var layers = level
                ? new[] { HorizonLayer.Create(HorizonSourceKind.Unknown, LevelBaseLabel, new[] { new HorizonPoint(0, 0), new HorizonPoint(120, 0), new HorizonPoint(240, 0) }) }.Concat(traced)
                : traced;
            return new TraceMerge(HorizonProfile.FromLayers(layers), traced, Array.Empty<string>(), null, 0, level);
        }
        var kept = new List<HorizonLayer>();
        int pruned = 0;
        for (int i = 0; i < existing.Layers.Count; i++)
        {
            var l = existing.Layers[i];
            bool sweep = l.Label?.StartsWith(LabelPrefix, StringComparison.OrdinalIgnoreCase) == true;
            if (i > 0 && sweep && traced.Any(t => covers(t, l))) { pruned++; continue; }
            kept.Add(l);
        }
        // What it replaces: the sources in force inside each traced arc now, and the largest altitude change there.
        var replaced = new List<string>();
        double change = 0;
        foreach (var t in traced)
            foreach (var q in t.Points)
            {
                var r = existing.At(q.Az);
                string name = r.Source ?? "source not recorded";
                if (!replaced.Contains(name)) replaced.Add(name);
                change = Math.Max(change, Math.Abs(q.Alt - r.Alt));
            }
        var profile = HorizonProfile.FromLayers(kept.Concat(traced), existing.BlendDeg);
        return new TraceMerge(profile, traced, replaced, change, pruned, false);
    }
}
