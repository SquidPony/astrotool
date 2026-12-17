using System.Globalization;
using AstroTool.Core.Sky;
using Xunit;
using Xunit.Abstractions;

namespace AstroTool.Core.Tests;

/// <summary>
/// Opt-in validation against live tiles (network): <c>ASTROTOOL_TERRAIN_DIR=&lt;dir&gt; dotnet test --filter TerrainHorizonLive</c>.
/// Tiles are cached under &lt;dir&gt;/tiles; each site's CSV is written to &lt;dir&gt;. If &lt;dir&gt;/hwt-HIFVTBGK.csv exists
/// (HeyWhatsThat panorama HIFVTBGK, https://www.heywhatsthat.com/api/horizon.csv?id=HIFVTBGK&amp;resolution=.125) the
/// computed horizon is compared with it. Results are recorded in docs/research/terrain-horizon.md.
/// </summary>
public class TerrainHorizonLiveValidation
{
    private readonly ITestOutputHelper _out;
    public TerrainHorizonLiveValidation(ITestOutputHelper o) => _out = o;
    private static string? Dir => Environment.GetEnvironmentVariable("ASTROTOOL_TERRAIN_DIR");
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;

    private async Task<TerrainHorizonResult> Run(string name, double lat, double lon, TerrainHorizonOptions o)
    {
        // ASTROTOOL_TERRAIN_FAR overrides FarAngularResolution (radians) to study the coarse-tile trade-off.
        if (double.TryParse(Environment.GetEnvironmentVariable("ASTROTOOL_TERRAIN_FAR"), NumberStyles.Float, C, out var far))
        {
            o = o with { FarAngularResolution = far };
            name += "-far" + far.ToString(C);
        }
        using var http = new HttpClient();
        var src = new TerrariumHttpTileSource(http, Path.Combine(Dir!, "tiles"));
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var r = await TerrainHorizon.ComputeAsync(lat, lon, o, src);
        File.WriteAllText(Path.Combine(Dir!, name + ".csv"), r.ToCsv());
        _out.WriteLine($"{name}: {r.Tiles} tiles ({src.Downloaded} downloaded, {src.FromCache} cached, {r.MissingTiles} missing), {sw.ElapsedMilliseconds} ms; " +
                       $"ground {r.DemGroundElevationM:F1} m; alt {r.Points.Min(p => p.Alt):F2}..{r.Points.Max(p => p.Alt):F2}°; rays at limit {r.RaysAtLimit}");
        _out.WriteLine("  bands " + string.Join(" | ", r.Bands.Select(b => $"z{b.Zoom} {b.FromM / 1000:F1}-{b.ToM / 1000:F1} km")));
        return r;
    }

    [Fact]
    public async Task TerrainHorizonLiveSites()
    {
        if (string.IsNullOrEmpty(Dir)) return;
        Directory.CreateDirectory(Dir);
        var sites = new (string Name, double Lat, double Lon, double MaxKm, double[] Az)[]
        {
            // Azimuths of interest: solstice rise/set and lunar standstill directions at each site (approximate).
            ("stonehenge", 51.17886, -1.82621, 50, [50, 130, 230, 310]),
            ("newgrange", 53.69473, -6.47552, 50, [45, 135, 225, 315]),
            ("callanish", 58.19753, -6.74533, 100, [150, 160, 170, 180, 190]),
            ("chaco-pueblo-bonito", 36.0604, -107.9614, 50, [0, 60, 120, 180, 240, 300]),
            ("kintraw", 56.1912, -5.4954, 100, [220, 225, 230]),
        };
        foreach (var s in sites)
        {
            var r = await Run(s.Name, s.Lat, s.Lon, new TerrainHorizonOptions { MaxDistanceM = s.MaxKm * 1000 });
            foreach (var az in s.Az)
            {
                var p = r.Points.MinBy(q => Math.Abs(q.Az - az))!;
                _out.WriteLine(string.Create(C, $"  az {p.Az,6:F2}: alt {p.Alt,6:F3}° at {p.DistanceM / 1000,6:F2} km ({p.Lat:F4}, {p.Lon:F4}, {p.ElevationM:F0} m)"));
            }
        }
    }

    /// <summary>Liverpool Cathedral tower (HeyWhatsThat's own example panorama): observer 100.6 m above 57.9 m ground.</summary>
    [Fact]
    public async Task TerrainHorizonLiveVersusHeyWhatsThat()
    {
        if (string.IsNullOrEmpty(Dir)) return;
        var csv = Path.Combine(Dir, "hwt-HIFVTBGK.csv");
        if (!File.Exists(csv)) { _out.WriteLine("no " + csv); return; }
        var hwt = File.ReadLines(csv).Skip(1).Select(l => l.Split(','))
            .Select(f => (Az: double.Parse(f[1], C), Alt: double.Parse(f[2], C), Dist: double.Parse(f[3], C))).ToList();
        // Panorama page: 53.397405 N, 2.973304 W; 330 ft above ground, 520 ft above sea level. HWT's default k is 0.14.
        var o = new TerrainHorizonOptions
        {
            GroundElevationM = (520 - 330) * 0.3048, EyeHeightM = 330 * 0.3048, RefractionK = 0.14,
            MaxDistanceM = 160_000, AzimuthStepDeg = 0.125,
        };
        var r = await Run("liverpool-hwt", 53.397405, -2.973304, o);
        foreach (double shift in new[] { -2.0, -1.0, 0.0, 1.0, 2.0 })
        {
            var d = hwt.Select(h => r.Profile.AltitudeAt(h.Az + shift) - h.Alt).ToList();
            _out.WriteLine(string.Create(C, $"  shift {shift:+0.0;-0.0}°: mean {d.Average():+0.000;-0.000}°, rms {Math.Sqrt(d.Average(x => x * x)):F3}°"));
        }
        var diffs = hwt.Select(h => (h.Az, h.Alt, Ours: r.Profile.AltitudeAt(h.Az), h.Dist,
            OurDist: r.Points[(int)Math.Round(h.Az / 0.125) % r.Points.Count].DistanceM)).ToList();
        var dd = diffs.Select(x => x.Ours - x.Alt).OrderBy(x => x).ToList();
        _out.WriteLine(string.Create(C, $"  diff (ours - HWT): median {dd[dd.Count / 2]:+0.000;-0.000}°, 5-95% {dd[dd.Count / 20]:+0.000;-0.000}..{dd[dd.Count * 19 / 20]:+0.000;-0.000}°, max |d| {dd.Max(Math.Abs):F3}°"));
        foreach (var x in diffs.Where((_, i) => i % 240 == 0))
            _out.WriteLine(string.Create(C, $"  az {x.Az,7:F2}: HWT {x.Alt,6:F3}° at {x.Dist / 1000,6:F1} km, ours {x.Ours,6:F3}° at {x.OurDist / 1000,6:F1} km"));
        var sameFeature = diffs.Where(x => Math.Abs(x.Dist - x.OurDist) < 0.1 * x.Dist).Select(x => x.Ours - x.Alt).ToList();
        _out.WriteLine(string.Create(C, $"  same skyline feature (distance within 10%): {sameFeature.Count}/{diffs.Count}, rms {Math.Sqrt(sameFeature.Average(x => x * x)):F3}°"));
        Assert.True(Math.Abs(dd[dd.Count / 2]) < 0.1);
    }
}
