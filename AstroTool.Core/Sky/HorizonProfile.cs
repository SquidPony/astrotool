using System.Globalization;

namespace AstroTool.Core.Sky;

/// <summary>
/// A measured horizon: apparent altitude (degrees) as a function of true azimuth (degrees), linearly interpolated and
/// wrapping at north. From a theodolite survey, HeyWhatsThat or similar; any text with azimuth and altitude columns.
/// </summary>
public sealed class HorizonProfile
{
    public IReadOnlyList<(double Az, double Alt)> Points { get; }

    /// <summary>Where the profile came from ("terrain model: …", "typed or pasted profile"); null when not recorded.
    /// Kept beside the profile, not in <see cref="ToText"/>.</summary>
    public string? Source { get; init; }

    /// <summary>The same points with another <see cref="Source"/>.</summary>
    public HorizonProfile WithSource(string? source) => new(Points) { Source = source };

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
    /// comment lines are skipped; separators may be commas, semicolons, tabs or spaces.
    /// </summary>
    public static HorizonProfile Parse(string text)
    {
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
