using System.Globalization;
using System.Text;

namespace AstroTool.Core.Sky;

/// <summary>What kind of source a part of a horizon profile came from. Measured sources override the others inside
/// their azimuth span (feature-gaps 2026-12 item 12).</summary>
public enum HorizonSourceKind { Unknown, Terrain, Imported, Typed, Measured }

/// <summary>One horizon point: true azimuth and apparent altitude (degrees), with its own altitude ± (degrees) when known.</summary>
public readonly record struct HorizonPoint(double Az, double Alt, double? Err = null);

/// <summary>A run of azimuths, clockwise from <see cref="FromAz"/> to <see cref="ToAz"/> (it may pass north), where one
/// source is in force. <see cref="Layer"/> indexes <see cref="HorizonProfile.Layers"/>.</summary>
public readonly record struct HorizonSpan(double FromAz, double ToAz, int Layer)
{
    public double Length => FromAz == ToAz ? 360 : ((ToAz - FromAz) % 360 + 360) % 360;
}

/// <summary>
/// One source of a horizon profile: its points, the azimuth arc it covers and its altitude ±. The first layer of a
/// profile is its base and covers the whole circle (interpolated across north, as a single profile always was); each later
/// layer overrides those before it inside its arc. Immutable.
/// </summary>
public sealed class HorizonLayer
{
    public HorizonSourceKind Kind { get; }

    /// <summary>The source as it is stated in the methods ("terrain model: …", "measured with theodolite …"); null when
    /// not recorded.</summary>
    public string? Label { get; }

    /// <summary>The points, azimuth in 0..360, sorted, one per azimuth.</summary>
    public IReadOnlyList<HorizonPoint> Points { get; }

    /// <summary>The covered arc, clockwise from <see cref="FromAz"/> to <see cref="ToAz"/>; both null = the whole circle.</summary>
    public double? FromAz { get; }
    public double? ToAz { get; }

    /// <summary>Altitude ± (degrees) for points without their own; null = not stated.</summary>
    public double? ErrDeg { get; }

    /// <summary>For a terrain layer: the DEM vertical error (m) its per-point ± came from (± = atan(error ÷ distance)).</summary>
    public double? DemErrorM { get; }

    public bool AllRound => FromAz == null || ToAz == null;

    /// <summary>Length of the covered arc (degrees).</summary>
    public double ArcDeg => AllRound ? 360 : Mod(ToAz!.Value - FromAz!.Value);

    private readonly double[] _off, _alt; // in-arc points: offset from FromAz (or azimuth when all round), altitude
    private readonly double?[] _err;

    private HorizonLayer(HorizonSourceKind kind, string? label, List<HorizonPoint> pts, double? from, double? to, double? errDeg, double? demErrorM)
    {
        Kind = kind; Label = string.IsNullOrWhiteSpace(label) ? null : Clean(label); Points = pts;
        FromAz = from; ToAz = to; ErrDeg = errDeg; DemErrorM = demErrorM;
        // A ranged layer interpolates along its arc, measured from FromAz; points outside the arc (a range given narrower
        // than the points) still count, on whichever side of the arc they are nearer.
        var byOff = AllRound ? pts.Select(p => (Off: p.Az, P: p)).ToList()
            : pts.Select(p => (Off: ArcOffset(p.Az), P: p)).OrderBy(x => x.Off).ToList();
        _off = byOff.Select(x => x.Off).ToArray();
        _alt = byOff.Select(x => x.P.Alt).ToArray();
        _err = byOff.Select(x => x.P.Err).ToArray();
    }

    // Offset of an azimuth along the arc from FromAz: 0..ArcDeg inside it, negative or beyond ArcDeg outside.
    private double ArcOffset(double az)
    {
        double len = ArcDeg, off = Mod(az - FromAz!.Value);
        return off > len + (360 - len) / 2 ? off - 360 : off;
    }

    /// <summary>
    /// A layer from points. <paramref name="fromAz"/>/<paramref name="toAz"/> give its arc; with neither, a base-style
    /// layer covers the whole circle unless <paramref name="autoRange"/> asks for the arc the points span (see
    /// <see cref="SpanOf"/>). Azimuths are wrapped into 0..360; points at the same azimuth are averaged.
    /// </summary>
    public static HorizonLayer Create(HorizonSourceKind kind, string? label, IEnumerable<HorizonPoint> points,
        double? errDeg = null, double? fromAz = null, double? toAz = null, bool autoRange = false, double? demErrorM = null)
    {
        var pts = Normalise(points);
        if (pts.Count < 2) throw new ArgumentException("A horizon source needs at least two points.");
        if (errDeg is { } e && (!double.IsFinite(e) || e < 0)) throw new ArgumentException("The ± must be zero or more.");
        if ((fromAz == null) != (toAz == null)) throw new ArgumentException("Give both ends of the azimuth range, or neither.");
        if (fromAz is { } f && toAz is { } t)
        {
            fromAz = Mod(f); toAz = Mod(t);
            if (Math.Abs(fromAz.Value - toAz.Value) < 1e-9) { fromAz = null; toAz = null; }
        }
        else if (autoRange) (fromAz, toAz) = SpanOf(pts.Select(p => p.Az).ToList());
        return new HorizonLayer(kind, label, pts, fromAz, toAz, errDeg, demErrorM);
    }

    /// <summary>The same layer with another label (and its kind worked out again when it was unknown).</summary>
    public HorizonLayer WithLabel(string? label) =>
        new(Kind == HorizonSourceKind.Unknown ? KindOf(label) : Kind, label, (List<HorizonPoint>)Points, FromAz, ToAz, ErrDeg, DemErrorM);

    /// <summary>
    /// The arc a set of azimuths spans: the circle minus its largest gap. When the largest gap is no more than three
    /// times the next largest (an evenly spaced panorama, a terrain skyline), the points go all round: (null, null).
    /// </summary>
    public static (double? From, double? To) SpanOf(IReadOnlyList<double> sortedAz)
    {
        int n = sortedAz.Count;
        if (n < 2) throw new ArgumentException("A horizon source needs at least two points.");
        int gi = 0; double g1 = -1, g2 = -1;
        for (int i = 0; i < n; i++)
        {
            double gap = Mod(sortedAz[(i + 1) % n] - sortedAz[i]);
            if (gap == 0) gap = 360;
            if (gap > g1) { g2 = g1; g1 = gap; gi = i; }
            else if (gap > g2) g2 = gap;
        }
        if (n >= 3 && g1 <= 3 * g2) return (null, null);
        return (sortedAz[(gi + 1) % n], sortedAz[gi]);
    }

    public bool Covers(double az) => AllRound || Mod(az - FromAz!.Value) <= ArcDeg + 1e-9;

    /// <summary>Altitude at an azimuth inside the arc (clamped to the end points outside the points' own span).</summary>
    public double AltAt(double az) => Interp(az).Alt;

    /// <summary>Altitude ± at an azimuth: the larger of the two neighbouring points' ± (a point without its own takes
    /// <see cref="ErrDeg"/>); null when neither is stated.</summary>
    public double? ErrAt(double az) => Interp(az).Err;

    private (double Alt, double? Err) Interp(double az)
    {
        int n = _off.Length;
        double? E(int i) => _err[i] ?? ErrDeg;
        if (n == 1) return (_alt[0], E(0));
        if (AllRound)
        {
            double x = Mod(az);
            int i = Last(x);
            if (i < 0) i = n - 1;
            int j = (i + 1) % n;
            double span = Mod(_off[j] - _off[i]), off = Mod(x - _off[i]);
            double t = span > 0 ? off / span : 0;
            return (_alt[i] + (_alt[j] - _alt[i]) * t, Max(E(i), E(j)));
        }
        double o = ArcOffset(az);
        if (o <= _off[0]) return (_alt[0], E(0));
        if (o >= _off[n - 1]) return (_alt[n - 1], E(n - 1));
        int k = Last(o);
        double s = _off[k + 1] - _off[k];
        double tt = s > 0 ? (o - _off[k]) / s : 0;
        return (_alt[k] + (_alt[k + 1] - _alt[k]) * tt, Max(E(k), E(k + 1)));
    }

    // Index of the last offset at or before x, or −1.
    private int Last(double x)
    {
        int lo = 0, hi = _off.Length - 1, i = -1;
        while (lo <= hi)
        {
            int mid = (lo + hi) >> 1;
            if (_off[mid] <= x) { i = mid; lo = mid + 1; } else hi = mid - 1;
        }
        return i;
    }

    /// <summary>Whether any point or the layer states a ±.</summary>
    public bool HasUncertainty => ErrDeg != null || Points.Any(p => p.Err != null);

    /// <summary>The smallest and largest ± among the points (each point's own, else <see cref="ErrDeg"/>); null when none.</summary>
    public (double Min, double Max)? ErrRange()
    {
        var e = Points.Select(p => p.Err ?? ErrDeg).Where(x => x != null).Select(x => x!.Value).ToList();
        return e.Count == 0 ? null : (e.Min(), e.Max());
    }

    /// <summary>The kind a stored source text implies (profiles saved before layers existed carry only that text).</summary>
    public static HorizonSourceKind KindOf(string? label)
    {
        if (string.IsNullOrWhiteSpace(label)) return HorizonSourceKind.Unknown;
        if (label.StartsWith("terrain model", StringComparison.OrdinalIgnoreCase)) return HorizonSourceKind.Terrain;
        if (label.StartsWith("measured", StringComparison.OrdinalIgnoreCase)) return HorizonSourceKind.Measured;
        if (label.StartsWith("typed", StringComparison.OrdinalIgnoreCase)) return HorizonSourceKind.Typed;
        return HorizonSourceKind.Imported;
    }

    public static string KindName(HorizonSourceKind k) => k switch
    {
        HorizonSourceKind.Terrain => "terrain model",
        HorizonSourceKind.Measured => "measured",
        HorizonSourceKind.Imported => "imported",
        HorizonSourceKind.Typed => "typed",
        _ => "source not recorded",
    };

    /// <summary>
    /// Points pasted for a measured source: one per line, azimuth, apparent altitude and optionally the altitude ±
    /// (degrees); separators as <see cref="HorizonProfile.Parse"/>. Lines starting with # are skipped. A third number
    /// outside 0..10 is refused rather than guessed at (a terrain CSV's third column is a distance in metres).
    /// </summary>
    public static List<HorizonPoint> ParsePoints(string text)
    {
        var pts = new List<HorizonPoint>();
        int lineNo = 0;
        foreach (var raw in text.Split('\n'))
        {
            lineNo++;
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            var nums = line.Split(new[] { ',', ';', '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(t => double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : (double?)null)
                .ToList();
            if (nums.Count < 2 || nums[0] == null || nums[1] == null) continue; // a header or a note
            double az = nums[0]!.Value, alt = nums[1]!.Value;
            if (az < -360 || az > 720 || Math.Abs(alt) > 90) throw new FormatException($"Line {lineNo}: azimuth {az.ToString(CultureInfo.InvariantCulture)}, altitude {alt.ToString(CultureInfo.InvariantCulture)} is not a horizon point.");
            double? err = null;
            if (nums.Count >= 3 && nums[2] is { } e)
            {
                if (e < 0 || e > 10) throw new FormatException($"Line {lineNo}: the third number ({e.ToString(CultureInfo.InvariantCulture)}) is read as the altitude ± in degrees and must be 0 to 10.");
                err = e;
            }
            pts.Add(new HorizonPoint(az, alt, err));
        }
        return pts;
    }

    internal static List<HorizonPoint> Normalise(IEnumerable<HorizonPoint> points) =>
        points.Select(p => p with { Az = Mod(p.Az) })
            .GroupBy(p => Math.Round(p.Az, 4))
            .Select(g => new HorizonPoint(g.Key, g.Average(x => x.Alt), g.Any(x => x.Err != null) ? g.Max(x => x.Err ?? 0) : null))
            .OrderBy(p => p.Az).ToList();

    internal static double Mod(double a)
    {
        double m = ((a % 360) + 360) % 360;
        return m >= 360 ? 0 : m;
    }

    internal static double? Max(double? a, double? b) => a == null ? b : b == null ? a : Math.Max(a.Value, b.Value);

    private static string Clean(string s) => s.Replace('\r', ' ').Replace('\n', ' ').Trim();
}

/// <summary>
/// The stored form of a profile with several sources, and their description for the methods. The text keeps the merged
/// "az,alt" lines that every reader (and builds before 2026-12-18) understands, with the sources in comment lines
/// before them, which those readers skip:
/// <code>
/// #AstroTool horizon sources 1; blend 1
/// #layer terrain; err=; dem=16; from=; to=; label=terrain model: …
/// #p 0,0.52,0.031
/// …
/// 0,0.52
/// …
/// </code>
/// </summary>
public static class HorizonSources
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    public const string Header = "#AstroTool horizon sources 1";

    /// <summary>Put in a sightline's note when its altitude and ± came from the profile (the methods paragraph says so).</summary>
    public const string FromProfileNote = "altitude and ± from the horizon profile";

    /// <summary>Width (degrees) of the blend outside each overriding source's arc, where its edge value fades into the
    /// source below.</summary>
    public const double DefaultBlendDeg = 1;

    public static bool LooksLayered(string text) => text.Contains(Header, StringComparison.Ordinal);

    public static string Write(HorizonProfile p)
    {
        var sb = new StringBuilder();
        sb.Append(Header).Append("; blend ").Append(p.BlendDeg.ToString("R", Inv)).Append('\n');
        foreach (var l in p.Layers)
        {
            sb.Append("#layer ").Append(l.Kind.ToString().ToLowerInvariant())
              .Append("; err=").Append(N(l.ErrDeg))
              .Append("; dem=").Append(N(l.DemErrorM))
              .Append("; from=").Append(N(l.FromAz))
              .Append("; to=").Append(N(l.ToAz))
              .Append("; label=").Append(l.Label ?? "").Append('\n');
            foreach (var q in l.Points)
            {
                sb.Append("#p ").Append(q.Az.ToString("0.####", Inv)).Append(',').Append(q.Alt.ToString("0.####", Inv));
                if (q.Err is { } e) sb.Append(',').Append(e.ToString("0.#####", Inv));
                sb.Append('\n');
            }
        }
        sb.Append(p.ToText());
        return sb.ToString();
    }

    /// <summary>The profile the sources in <paramref name="text"/> give; FormatException when they do not parse.</summary>
    public static HorizonProfile Read(string text)
    {
        double blend = DefaultBlendDeg;
        var layers = new List<(HorizonSourceKind Kind, string? Label, double? Err, double? Dem, double? From, double? To, List<HorizonPoint> Pts)>();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (line.StartsWith(Header, StringComparison.Ordinal))
            {
                int b = line.IndexOf("blend ", StringComparison.Ordinal);
                if (b >= 0 && double.TryParse(line[(b + 6)..].Trim(), NumberStyles.Float, Inv, out var bv) && bv >= 0 && bv <= 30) blend = bv;
            }
            else if (line.StartsWith("#layer ", StringComparison.Ordinal))
            {
                string rest = line[7..];
                int li = rest.IndexOf("; label=", StringComparison.Ordinal);
                string? label = li >= 0 ? rest[(li + 8)..] : null;
                var fields = (li >= 0 ? rest[..li] : rest).Split(';').Select(f => f.Trim()).ToList();
                if (!Enum.TryParse<HorizonSourceKind>(fields[0], true, out var kind)) kind = HorizonSourceKind.Unknown;
                double? Get(string key)
                {
                    var f = fields.FirstOrDefault(x => x.StartsWith(key + "=", StringComparison.Ordinal));
                    if (f == null || f.Length == key.Length + 1) return null;
                    return double.TryParse(f[(key.Length + 1)..], NumberStyles.Float, Inv, out var v) ? v : throw new FormatException("Bad " + key + " in " + line);
                }
                layers.Add((kind, label, Get("err"), Get("dem"), Get("from"), Get("to"), new List<HorizonPoint>()));
            }
            else if (line.StartsWith("#p ", StringComparison.Ordinal))
            {
                if (layers.Count == 0) throw new FormatException("A point comes before any source.");
                var n = line[3..].Split(',');
                if (n.Length < 2) throw new FormatException("Bad point: " + line);
                double P(string s) => double.Parse(s, NumberStyles.Float, Inv);
                layers[^1].Pts.Add(new HorizonPoint(P(n[0]), P(n[1]), n.Length >= 3 ? P(n[2]) : null));
            }
        }
        if (layers.Count == 0) throw new FormatException("No horizon sources in the text.");
        try
        {
            return HorizonProfile.FromLayers(layers.Select(l => HorizonLayer.Create(l.Kind, l.Label, l.Pts, l.Err, l.From, l.To, demErrorM: l.Dem)), blend);
        }
        catch (ArgumentException ex) { throw new FormatException(ex.Message, ex); }
    }

    private static string N(double? v) => v is { } x ? x.ToString("R", Inv) : "";

    // ---------------------------------------------------------------- description

    /// <summary>"80°–110°"; the whole circle is "all round".</summary>
    public static string RangeText(double from, double to, bool allRound = false) =>
        allRound ? "all round" : $"{Deg(from)}–{Deg(to)}";

    /// <summary>The ± a layer states, for the methods and the source list: "±0.05°", "±0.02°–1.4°, atan(16 m ÷ distance
    /// to the skyline point)", "± not stated".</summary>
    public static string ErrText(HorizonLayer l)
    {
        if (l.ErrRange() is not { } r) return "± not stated";
        string range = Math.Abs(r.Max - r.Min) < 0.0005 ? "±" + Small(r.Min) : $"±{Small(r.Min)}–{Small(r.Max)}";
        int missing = l.Points.Count(p => (p.Err ?? l.ErrDeg) == null);
        if (missing > 0) range += $", not stated at {missing} of {l.Points.Count} points";
        if (l.DemErrorM is { } dem)
            range += $" from the DEM's {dem.ToString("0.#", Inv)} m vertical error over the distance to the skyline point; trees and buildings are not in the DEM";
        return range;
    }

    /// <summary>
    /// The sources per azimuth range, for the profile's <see cref="HorizonProfile.Source"/> when it has more than one:
    /// "mixed sources: terrain model: … (±…) at 0°–80° and 110°–360°; measured with theodolite (±0.05°) at 80°–110°;
    /// each measured span blends into the source below over 1° outside it".
    /// </summary>
    public static string Describe(HorizonProfile p)
    {
        var spans = p.Spans();
        var parts = new List<string>();
        foreach (var g in spans.GroupBy(s => s.Layer).OrderBy(g => g.Key))
        {
            var l = p.Layers[g.Key];
            parts.Add($"{l.Label ?? HorizonLayer.KindName(l.Kind)} ({ErrText(l)}) at {RangesText(g.ToList())}");
        }
        int hidden = p.Layers.Count - spans.Select(s => s.Layer).Distinct().Count();
        string text = "mixed sources: " + string.Join("; ", parts);
        if (p.BlendDeg > 0) text += $"; each overriding source blends into the one below over {p.BlendDeg.ToString("0.##", Inv)}° outside its range";
        if (hidden > 0) text += $" ({hidden} source{(hidden == 1 ? " is" : "s are")} wholly covered by later ones)";
        return text;
    }

    /// <summary>
    /// What a new base kept (<see cref="HorizonProfile.WithBase(HorizonProfile, out IReadOnlyList{HorizonLayer})"/>), for
    /// the save and import messages: "" when nothing was kept, else " Kept on top of it: measured with theodolite (…) at
    /// 80°–100°." A measured source that goes all round covers the new skyline everywhere, and the text says so.
    /// </summary>
    public static string KeptText(IReadOnlyList<HorizonLayer> kept)
    {
        if (kept.Count == 0) return "";
        var parts = kept.Select(l => $"{l.Label ?? HorizonLayer.KindName(l.Kind)} at " +
            (l.AllRound ? "all azimuths, so it still covers the new skyline everywhere (remove it in Horizon sources to use the new one)"
                        : RangeText(l.FromAz!.Value, l.ToAz!.Value))).ToList();
        return $" {(kept.Count == 1 ? "One measured source was" : $"{kept.Count} measured sources were")} kept on top of it: {string.Join("; ", parts)}.";
    }

    /// <summary>The measured sources of <paramref name="old"/> that <paramref name="replacement"/> no longer holds (same
    /// label and points), e.g. when a profile is replaced or cleared; empty when none would be lost.</summary>
    public static IReadOnlyList<HorizonLayer> MeasuredLost(HorizonProfile? old, HorizonProfile? replacement)
    {
        if (old == null) return Array.Empty<HorizonLayer>();
        var now = replacement?.Layers ?? Array.Empty<HorizonLayer>();
        return old.Layers.Where(l => l.Kind == HorizonSourceKind.Measured && !now.Any(n => SameSurvey(l, n))).ToList();
    }

    private static bool SameSurvey(HorizonLayer a, HorizonLayer b) =>
        a.Kind == b.Kind && a.Label == b.Label && a.Points.Count == b.Points.Count && a.Points.SequenceEqual(b.Points);

    /// <summary>The text of a profile kept aside before it was replaced: a comment line saying what it is, then
    /// <see cref="HorizonProfile.ToStorageText"/> (pasting it back into Settings › Horizon profile, or reading it with
    /// <see cref="HorizonProfile.Parse"/>, gives the profile with its sources).</summary>
    public static string SetAsideText(HorizonProfile old, string? place, double lat, double lon, DateTime utc) =>
        $"# AstroTool: the horizon profile of {(string.IsNullOrWhiteSpace(place) ? "an unnamed place" : place.Replace('\n', ' '))} " +
        $"({lat.ToString("0.000000", Inv)}, {lon.ToString("0.000000", Inv)}) as it was before it was replaced on {utc.ToString("yyyy-MM-dd HH:mm", Inv)} UT, " +
        "kept because it held measured points.\n" + old.ToStorageText();

    /// <summary>Spans as text in order of azimuth, one that passes north split there: "0°–80° and 100°–360°"; a single
    /// whole-circle span is "all round".</summary>
    public static string RangesText(IReadOnlyList<HorizonSpan> spans) =>
        spans.Count == 1 && spans[0].Length >= 360 ? "all round" : Join(Pieces(spans).Select(x => RangeText(x.From, x.To)).ToList());

    // Runs in order of azimuth, a run that passes north split there ("0°–80° and 100°–360°", not "100°–80°").
    private static IEnumerable<(double From, double To)> Pieces(IEnumerable<HorizonSpan> spans)
    {
        var list = new List<(double, double)>();
        foreach (var s in spans)
        {
            if (s.ToAz > s.FromAz || s.ToAz == 0) list.Add((s.FromAz, s.ToAz == 0 ? 360 : s.ToAz));
            else { list.Add((0, s.ToAz)); if (s.FromAz < 360) list.Add((s.FromAz, 360)); }
        }
        return list.OrderBy(x => x.Item1);
    }

    private static string Join(IReadOnlyList<string> items) => items.Count switch
    {
        0 => "",
        1 => items[0],
        _ => string.Join(", ", items.Take(items.Count - 1)) + " and " + items[^1],
    };

    private static string Deg(double d) => (Math.Abs(d - Math.Round(d)) < 0.005 ? Math.Round(d).ToString("0", Inv) : d.ToString("0.##", Inv)) + "°";
    private static string Small(double d) => d.ToString(d < 0.1 ? "0.###" : "0.##", Inv) + "°";
}
