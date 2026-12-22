using System.Globalization;

namespace AstroTool.Core.Sky;

/// <summary>A profile's altitude at one azimuth with its ± (degrees; null = not stated) and the source in force there.</summary>
public readonly record struct HorizonReading(double Alt, double? Err, int Layer, string? Source);

/// <summary>
/// A measured horizon: apparent altitude (degrees) as a function of true azimuth (degrees), linearly interpolated and
/// wrapping at north. From a theodolite survey, HeyWhatsThat or similar; any text with azimuth and altitude columns.
/// It may hold several sources (<see cref="Layers"/>), each over its own azimuth range and with its own altitude ±.
/// </summary>
public sealed class HorizonProfile
{
    /// <summary>The profile as one list: with several sources, the merged skyline (each azimuth from the source in force
    /// there, blended at the joins), sampled finely enough that linear interpolation reproduces it.</summary>
    public IReadOnlyList<(double Az, double Alt)> Points { get; }

    private readonly IReadOnlyList<HorizonLayer>? _layers; // null: a profile of one unstated-± source (Points + Source)
    private readonly string? _source;
    private IReadOnlyList<HorizonLayer>? _derived;
    private string? _described;

    /// <summary>Where the profile came from ("terrain model: …", "typed or pasted profile"); null when not recorded.
    /// With several sources, all of them by azimuth range (<see cref="HorizonSources.Describe"/>). Kept beside the
    /// profile, not in <see cref="ToText"/>.</summary>
    public string? Source
    {
        get => _layers switch
        {
            { Count: > 1 } => _described ??= HorizonSources.Describe(this),
            { Count: 1 } l => l[0].Label ?? _source,
            _ => _source,
        };
        init => _source = value;
    }

    /// <summary>Width (degrees) of the blend outside each overriding source's arc.</summary>
    public double BlendDeg { get; } = HorizonSources.DefaultBlendDeg;

    /// <summary>The sources, base first; later ones override earlier ones inside their arcs. A profile read from plain
    /// "az,alt" text has one, with no ± stated.</summary>
    public IReadOnlyList<HorizonLayer> Layers => _layers ?? (_derived ??= new[]
    {
        HorizonLayer.Create(HorizonLayer.KindOf(_source), _source, Points.Select(p => new HorizonPoint(p.Az, p.Alt))),
    });

    /// <summary>True when the profile holds more than plain points and a source text (several sources, or a ±), so it
    /// must be stored with <see cref="ToStorageText"/> to keep them.</summary>
    public bool HasSourceDetail => _layers is { } l && (l.Count > 1 || l[0].HasUncertainty || !l[0].AllRound);

    /// <summary>The same points with another <see cref="Source"/>. With a single source its label changes (null keeps
    /// it); with several the description is worked out from them, so the profile is returned as it is.</summary>
    public HorizonProfile WithSource(string? source)
    {
        if (_layers == null) return new(Points) { Source = source };
        if (_layers.Count > 1 || source == null) return this;
        return FromLayers(new[] { _layers[0].WithLabel(source) }, BlendDeg);
    }

    /// <summary>Text of a profile computed from the terrain model (<see cref="TerrainHorizonResult"/>'s CSV header).</summary>
    public static bool LooksComputedFromTerrain(string text) =>
        text.Contains("Horizon computed from a digital elevation model", StringComparison.OrdinalIgnoreCase);

    public HorizonProfile(IEnumerable<(double Az, double Alt)> points)
    {
        Points = points.Select(p => (((p.Az % 360) + 360) % 360, p.Alt))
            .GroupBy(p => Math.Round(p.Item1, 4)).Select(g => (g.Key, g.Average(x => x.Alt)))
            .OrderBy(p => p.Item1).ToList();
        if (Points.Count < 2) throw new ArgumentException("A horizon profile needs at least two points.");
    }

    private HorizonProfile(IEnumerable<(double Az, double Alt)> merged, IReadOnlyList<HorizonLayer> layers, double blendDeg) : this(merged)
    {
        _layers = layers;
        BlendDeg = blendDeg;
    }

    /// <summary>
    /// A profile from sources, base first. Inside each later source's arc its points replace what lies below; outside
    /// it, over <paramref name="blendDeg"/>, its edge altitude fades linearly into the source below (so a measured
    /// near-field span meets the terrain skyline without a step). Where nothing overrides, the base is used all round.
    /// </summary>
    public static HorizonProfile FromLayers(IEnumerable<HorizonLayer> layers, double blendDeg = HorizonSources.DefaultBlendDeg)
    {
        var list = layers.ToList();
        if (list.Count == 0) throw new ArgumentException("A horizon profile needs at least one source.");
        if (!double.IsFinite(blendDeg) || blendDeg < 0) throw new ArgumentException("The blend width must be zero or more.");
        // The base covers the whole circle, whatever arc it was made with.
        if (!list[0].AllRound)
            list[0] = HorizonLayer.Create(list[0].Kind, list[0].Label, list[0].Points, list[0].ErrDeg, demErrorM: list[0].DemErrorM);
        // Breakpoints: every point in force, the arcs' ends and the blend zones (a blend is not linear in azimuth:
        // sample it), so the merged list interpolates to the same skyline.
        var az = new SortedSet<double>();
        void Add(double a) => az.Add(Math.Round(HorizonLayer.Mod(a), 4) % 360);
        foreach (var p in list[0].Points) Add(p.Az);
        for (int i = 1; i < list.Count; i++)
        {
            var l = list[i];
            foreach (var p in l.Points) if (l.Covers(p.Az)) Add(p.Az);
            if (l.AllRound) continue;
            Add(l.FromAz!.Value); Add(l.ToAz!.Value);
            if (blendDeg > 0)
                for (int k = 1; k <= 8; k++) { Add(l.ToAz!.Value + blendDeg * k / 8); Add(l.FromAz!.Value - blendDeg * k / 8); }
            else { Add(l.ToAz!.Value + 1e-4); Add(l.FromAz!.Value - 1e-4); } // a step: the source below starts just outside
        }
        var merged = az.Select(a => (a, Evaluate(list, blendDeg, a).Alt)).ToList();
        return new HorizonProfile(merged, list, blendDeg);
    }

    private static (double Alt, double? Err, int Layer) Evaluate(IReadOnlyList<HorizonLayer> layers, double blend, double az)
    {
        var b = layers[0];
        double alt = b.AltAt(az);
        double? err = b.ErrAt(az);
        int layer = 0;
        for (int i = 1; i < layers.Count; i++)
        {
            var l = layers[i];
            if (l.Covers(az)) { alt = l.AltAt(az); err = l.ErrAt(az); layer = i; continue; }
            if (blend <= 0) continue;
            double after = HorizonLayer.Mod(az - l.ToAz!.Value), before = HorizonLayer.Mod(l.FromAz!.Value - az);
            double d = Math.Min(after, before);
            if (d >= blend) continue;
            double edge = after <= before ? l.ToAz!.Value : l.FromAz!.Value;
            double w = 1 - d / blend;
            alt = w * l.AltAt(edge) + (1 - w) * alt;
            err = HorizonLayer.Max(err, l.ErrAt(edge));
        }
        return (alt, err, layer);
    }

    /// <summary>Altitude ± (degrees) in force at an azimuth: that of the source in force there (in a blend zone the larger
    /// of the two); null when that source states none.</summary>
    public double? UncertaintyAt(double az) => _layers == null ? null : Evaluate(_layers, BlendDeg, az).Err;

    /// <summary>What the profile says at an azimuth: the altitude, its ± (null = not stated) and the source in force
    /// (for the Sightline panel, which takes both into a sightline's declination range).</summary>
    public HorizonReading At(double az)
    {
        double alt = AltitudeAt(az);
        if (_layers == null) return new HorizonReading(alt, null, 0, _source);
        var (_, err, layer) = Evaluate(_layers, BlendDeg, az);
        return new HorizonReading(alt, err, layer, _layers[layer].Label ?? HorizonLayer.KindName(_layers[layer].Kind));
    }

    /// <summary>The source in force at an azimuth (index into <see cref="Layers"/>).</summary>
    public int LayerAt(double az) => _layers == null ? 0 : Evaluate(_layers, BlendDeg, az).Layer;

    /// <summary>Contiguous azimuth runs and the source in force on each, clockwise from the first boundary (one run of
    /// 0°–360° for a single source). Blend zones count with the source below.</summary>
    public IReadOnlyList<HorizonSpan> Spans()
    {
        var layers = Layers;
        if (layers.Count == 1) return new[] { new HorizonSpan(0, 360, 0) };
        var edges = new SortedSet<double>();
        foreach (var l in layers.Skip(1).Where(l => !l.AllRound)) { edges.Add(l.FromAz!.Value); edges.Add(l.ToAz!.Value); }
        if (edges.Count == 0) edges.Add(0);
        var e = edges.ToList();
        var runs = new List<HorizonSpan>();
        for (int k = 0; k < e.Count; k++)
        {
            double from = e[k], to = k + 1 < e.Count ? e[k + 1] : e[0] + 360;
            double mid = HorizonLayer.Mod((from + to) / 2);
            int top = 0;
            for (int i = layers.Count - 1; i >= 1; i--) if (layers[i].Covers(mid)) { top = i; break; }
            var run = new HorizonSpan(from, HorizonLayer.Mod(to), top);
            if (runs.Count > 0 && runs[^1].Layer == top) runs[^1] = runs[^1] with { ToAz = run.ToAz };
            else runs.Add(run);
        }
        if (runs.Count > 1 && runs[0].Layer == runs[^1].Layer)
        {
            runs[0] = runs[0] with { FromAz = runs[^1].FromAz };
            runs.RemoveAt(runs.Count - 1);
        }
        if (runs.Count == 1) runs[0] = new HorizonSpan(0, 360, runs[0].Layer);
        return runs;
    }

    /// <summary>The profile with another source on top (it overrides everything below inside its arc).</summary>
    public HorizonProfile WithLayer(HorizonLayer layer) => FromLayers(Layers.Append(layer), BlendDeg);

    /// <summary>The profile without one source; null when it was the only one (a level horizon then). Removing the base
    /// makes the next source the base, interpolated all round.</summary>
    public HorizonProfile? WithoutLayer(int index)
    {
        var l = Layers;
        if (index < 0 || index >= l.Count) throw new ArgumentOutOfRangeException(nameof(index));
        if (l.Count == 1) return null;
        return FromLayers(l.Where((_, i) => i != index), BlendDeg);
    }

    /// <summary>
    /// <paramref name="newBase"/> (a new terrain skyline, an imported file) with this profile's measured sources kept on
    /// top: recomputing the terrain does not throw away a survey. <paramref name="kept"/> is how many were kept.
    /// </summary>
    public HorizonProfile WithBase(HorizonProfile newBase, out int kept)
    {
        var p = WithBase(newBase, out IReadOnlyList<HorizonLayer> layers);
        kept = layers.Count;
        return p;
    }

    /// <summary>
    /// As <see cref="WithBase(HorizonProfile, out int)"/>, returning the measured sources kept (in their new places, on
    /// top of the new base) for the save message (<see cref="HorizonSources.KeptText"/>). Every measured source is kept,
    /// the base included: a survey that was the profile's first source (points added to a site with no horizon yet) goes
    /// on top over the arc its points span (<see cref="HorizonLayer.SpanOf"/>), or all round when they go all round.
    /// </summary>
    public HorizonProfile WithBase(HorizonProfile newBase, out IReadOnlyList<HorizonLayer> kept)
    {
        var measured = Layers.Select((l, i) => (l, i)).Where(x => x.l.Kind == HorizonSourceKind.Measured)
            .Select(x => x.i == 0 && x.l.AllRound
                // The base was widened to the whole circle when it was made the base: give it back the arc its points span.
                ? HorizonLayer.Create(x.l.Kind, x.l.Label, x.l.Points, x.l.ErrDeg, autoRange: true, demErrorM: x.l.DemErrorM)
                : x.l)
            .ToList();
        kept = measured;
        return measured.Count == 0 ? newBase : FromLayers(newBase.Layers.Concat(measured), BlendDeg);
    }

    /// <summary>For storage: <see cref="ToText"/>, preceded by the sources in comment lines when there is more to keep
    /// (<see cref="HasSourceDetail"/>). <see cref="Parse"/> reads either back; older readers see the plain points.</summary>
    public string ToStorageText() => HasSourceDetail ? HorizonSources.Write(this) : ToText();

    /// <summary>Altitude ± per whole degree of azimuth (0..360, 361 values; −1 where none is stated) for the renderer,
    /// or null when no ± is stated anywhere.</summary>
    public double[]? SampledUncertainty()
    {
        if (_layers == null || !_layers.Any(l => l.HasUncertainty)) return null;
        var e = new double[361];
        for (int a = 0; a <= 360; a++) e[a] = UncertaintyAt(a) is { } u ? Math.Round(u, 4) : -1;
        return e;
    }

    /// <summary>Apparent horizon altitude at an azimuth (degrees).</summary>
    public double AltitudeAt(double az)
    {
        az = ((az % 360) + 360) % 360;
        var p = Points;
        // Points are sorted by azimuth: find the last point at or before az (binary search; profiles from a DEM have
        // over a thousand points and the heliacal and alignment searches call this often), wrapping at north.
        int lo = 0, hi = p.Count - 1, i = -1;
        while (lo <= hi)
        {
            int mid = (lo + hi) >> 1;
            if (p[mid].Az <= az) { i = mid; lo = mid + 1; } else hi = mid - 1;
        }
        if (i < 0) i = p.Count - 1;
        var a = p[i];
        var b = p[(i + 1) % p.Count];
        double span = ((b.Az - a.Az) % 360 + 360) % 360;
        double off = ((az - a.Az) % 360 + 360) % 360;
        return span > 0 ? a.Alt + (b.Alt - a.Alt) * off / span : a.Alt;
    }

    /// <summary>
    /// Parse lines containing at least two numbers: the first is azimuth, the second altitude (degrees). Header and
    /// comment lines are skipped; separators may be commas, semicolons, tabs or spaces. Text written by
    /// <see cref="ToStorageText"/> comes back with its sources.
    /// </summary>
    public static HorizonProfile Parse(string text)
    {
        // Saved with several sources (ToStorageText): read them back; if they do not parse, the plain points below
        // still give the merged skyline.
        if (HorizonSources.LooksLayered(text))
            try { return HorizonSources.Read(text); } catch (FormatException) { }
        var pts = new List<(double, double)>();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            var nums = line.Split(new[] { ',', ';', '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(t => double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : (double?)null)
                .Where(v => v.HasValue).Select(v => v!.Value).ToList();
            if (nums.Count >= 2 && nums[0] >= -360 && nums[0] <= 720 && Math.Abs(nums[1]) <= 90) pts.Add((nums[0], nums[1]));
        }
        return new HorizonProfile(pts);
    }

    public string ToText() => string.Join("\n", Points.Select(p => string.Create(CultureInfo.InvariantCulture, $"{p.Az:0.###},{p.Alt:0.###}")));

    /// <summary>Flattened (az, alt) pairs sampled every <paramref name="step"/> degrees, for the renderer.</summary>
    public double[] Sampled(double step = 1)
    {
        var list = new List<double>();
        for (double az = 0; az <= 360; az += step) { list.Add(az); list.Add(Math.Round(AltitudeAt(az), 3)); }
        return list.ToArray();
    }
}
