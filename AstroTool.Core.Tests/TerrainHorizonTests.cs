using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using AstroTool.Core.Sky;
using Xunit;
using Xunit.Abstractions;

namespace AstroTool.Core.Tests;

/// <summary>
/// Horizon from a DEM: geometry on synthetic terrain with known answers, the PNG/Terrarium decoder on a recorded real
/// tile (Chaco Canyon, Fixtures/terrarium, attribution in Fixtures/terrarium/README.md) against Open Topo Data, the disk
/// cache, and (opt-in, network) the validation cases in docs/research/terrain-horizon.md.
/// </summary>
public class TerrainHorizonTests
{
    private readonly ITestOutputHelper _out;
    public TerrainHorizonTests(ITestOutputHelper o) => _out = o;

    private const double Deg = Math.PI / 180;

    // ---------- synthetic terrain ----------

    /// <summary>Tiles generated from an elevation function of (lat, lon), Terrarium-encoded into real PNGs.</summary>
    private sealed class SyntheticSource(Func<double, double, double> elevation) : ITerrainTileSource
    {
        public int Requests;
        public Task<byte[]?> GetTileAsync(int z, int x, int y, CancellationToken ct = default)
        {
            Interlocked.Increment(ref Requests);
            var rgb = new byte[256 * 256 * 3];
            double n = 256.0 * (1 << z);
            for (int py = 0; py < 256; py++)
            {
                double lat = Math.Atan(Math.Sinh(Math.PI * (1 - 2 * (y * 256 + py + 0.5) / n))) / Deg;
                for (int px = 0; px < 256; px++)
                {
                    double lon = (x * 256 + px + 0.5) / n * 360 - 180;
                    double v = elevation(lat, lon) + 32768;
                    int i = (py * 256 + px) * 3;
                    rgb[i] = (byte)Math.Floor(v / 256);
                    rgb[i + 1] = (byte)Math.Floor(v % 256);
                    rgb[i + 2] = (byte)Math.Round((v - Math.Floor(v)) * 256);
                }
            }
            return Task.FromResult<byte[]?>(EncodePng(256, 256, rgb));
        }
    }

    internal static byte[] EncodePng(int w, int h, byte[] rgb)
    {
        using var raw = new MemoryStream();
        for (int y = 0; y < h; y++)
        {
            // Alternate filters so the decoder's Sub/Up/Average/Paeth paths are exercised, not only None.
            byte f = (byte)(y % 5);
            raw.WriteByte(f);
            var line = rgb.AsSpan(y * w * 3, w * 3);
            var prev = y > 0 ? rgb.AsSpan((y - 1) * w * 3, w * 3) : new byte[w * 3];
            for (int i = 0; i < line.Length; i++)
            {
                int a = i >= 3 ? line[i - 3] : 0, b = prev[i], c = i >= 3 ? prev[i - 3] : 0;
                int pred = f switch
                {
                    1 => a, 2 => b, 3 => (a + b) >> 1,
                    4 => Paeth(a, b, c),
                    _ => 0,
                };
                raw.WriteByte((byte)(line[i] - pred));
            }
        }
        using var z = new MemoryStream();
        using (var zs = new ZLibStream(z, CompressionLevel.Fastest, leaveOpen: true)) zs.Write(raw.ToArray());
        using var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr, w); BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), h);
        ihdr[8] = 8; ihdr[9] = 2;
        Chunk(png, "IHDR", ihdr); Chunk(png, "IDAT", z.ToArray()); Chunk(png, "IEND", []);
        return png.ToArray();
    }

    private static int Paeth(int a, int b, int c)
    {
        int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }

    private static void Chunk(Stream s, string type, byte[] data)
    {
        var len = new byte[4]; BinaryPrimitives.WriteInt32BigEndian(len, data.Length); s.Write(len);
        var td = System.Text.Encoding.ASCII.GetBytes(type).Concat(data).ToArray();
        s.Write(td);
        var crc = new byte[4]; BinaryPrimitives.WriteUInt32BigEndian(crc, Crc32(td)); s.Write(crc);
    }

    private static uint Crc32(byte[] d)
    {
        uint c = 0xFFFFFFFF;
        foreach (var b in d) { c ^= b; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1; }
        return ~c;
    }

    [Fact]
    public void PngRoundTripAllFilters()
    {
        var rgb = new byte[256 * 256 * 3];
        var rnd = new Random(7);
        rnd.NextBytes(rgb);
        var (w, h, ch, px) = Png.DecodeRgb(EncodePng(256, 256, rgb));
        Assert.Equal((256, 256, 3), (w, h, ch));
        Assert.Equal(rgb, px);
    }

    [Fact]
    public void TerrariumEncoding()
    {
        Assert.Equal(0, TerrariumTile.Elevation(128, 0, 0));
        Assert.Equal(-32768, TerrariumTile.Elevation(0, 0, 0));
        Assert.Equal(1234.5, TerrariumTile.Elevation(132, 210, 128), 6);
    }

    /// <summary>Vincenty's own test line (Flinders Peak to Buninyong, Survey Review 1975), reproduced to 1 cm.</summary>
    [Fact]
    public void VincentyDirectFlindersPeakToBuninyong()
    {
        double Dms(int d, int m, double s) => Math.Sign(d) * (Math.Abs(d) + m / 60.0 + s / 3600.0);
        var (lat, lon) = TerrainHorizon.Direct(Dms(-37, 57, 3.72030) * Deg, Dms(144, 25, 29.52440) * Deg, Dms(306, 52, 5.37) * Deg, 54972.271);
        Assert.Equal(Dms(-37, 39, 10.15610), lat / Deg, 1e-7); // 1e-7° = 1 cm
        Assert.Equal(Dms(143, 55, 35.38390), lon / Deg, 1e-7);
    }

    /// <summary>
    /// Flat ground at sea level seen from 100 m: the horizon is the sea-level dip, which with terrestrial refraction
    /// is sqrt(2h(1-k)/R) (refraction as an enlarged effective Earth radius R/(1-k)).
    /// </summary>
    [Theory]
    [InlineData(45.0, 100.0, 0.13)]
    [InlineData(10.0, 300.0, 0.0)]
    [InlineData(60.0, 50.0, 0.13)]
    public async Task FlatGroundGivesTheDip(double lat, double eye, double k)
    {
        var src = new SyntheticSource((_, _) => 0);
        var o = new TerrainHorizonOptions
        {
            EyeHeightM = eye, RefractionK = k, AzimuthStepDeg = 5, MaxDistanceM = 90_000,
            Bands = [new TerrainBand(0, 90_000, 9)],
        };
        var r = await TerrainHorizon.ComputeAsync(lat, 10, o, src);
        double expected = -Math.Sqrt(2 * eye * (1 - k) / 6371000) / Deg;
        double horizonKm = Math.Sqrt(2 * eye * 6371000 / (1 - k)) / 1000;
        _out.WriteLine($"lat {lat} eye {eye} k {k}: expected {expected:F4}°, got {r.Points.Min(p => p.Alt):F4}..{r.Points.Max(p => p.Alt):F4}°, distance {r.Points.Average(p => p.DistanceM) / 1000:F1} km (theory {horizonKm:F1})");
        Assert.All(r.Points, p => Assert.Equal(expected, p.Alt, 0.004));
        Assert.All(r.Points, p => Assert.InRange(p.DistanceM / 1000, horizonKm * 0.85, horizonKm * 1.15));
        Assert.Equal(0, r.GroundElevationM, 3);
        Assert.Equal(0, r.MissingTiles);
    }

    /// <summary>
    /// A site height 10 m below the DEM (a GPS height, or a DEM error): the nearby ground is re-levelled to it, so the
    /// skyline is the unshifted ground past the blend distance (a fraction of a degree), not the ground next to the eye.
    /// Without the shift the eye sits under the modelled ground and the nearest sample becomes the skyline.
    /// </summary>
    [Fact]
    public async Task SiteHeightBelowTheDemIsBlendedIn()
    {
        var src = new SyntheticSource((_, _) => 100);
        var o = new TerrainHorizonOptions
        {
            GroundElevationM = 90, EyeHeightM = 1.6, AzimuthStepDeg = 30, MaxDistanceM = 20_000,
            Bands = [new TerrainBand(0, 20_000, 12)],
        };
        var r = await TerrainHorizon.ComputeAsync(45, 7, o, src);
        // Ground 8.4 m above the eye from 3 km out, less the curvature drop: highest at the blend's end.
        double expected = Math.Atan((8.4 - 3000.0 * 3000 * (1 - 0.13) / (2 * 6371000)) / 3000) / Deg;
        _out.WriteLine($"shifted: {r.Points.Min(p => p.Alt):F3}..{r.Points.Max(p => p.Alt):F3}° at {r.Points.Min(p => p.DistanceM):F0} m (expected about {expected:F3}°)");
        Assert.Equal(-10, r.GroundShiftM, 6);
        Assert.All(r.Points, p => Assert.Equal(expected, p.Alt, 0.02));
        Assert.All(r.Points, p => Assert.InRange(p.DistanceM, 2500, 3500));

        var raw = await TerrainHorizon.ComputeAsync(45, 7, o with { GroundBlendM = 0 }, src);
        _out.WriteLine($"unshifted: {raw.Points.Min(p => p.Alt):F2}° at {raw.Points.Min(p => p.DistanceM):F0} m");
        Assert.All(raw.Points, p => Assert.True(p.Alt > 5 && p.DistanceM < 100));
    }

    /// <summary>
    /// A 500 m plateau whose edge runs east-west 10 km north of the site: due north the skyline is the plateau edge,
    /// at atan(Δh/d − d/2R) + k·d/2R; due south the flat ground gives the eye-height dip.
    /// </summary>
    [Fact]
    public async Task PlateauEdgeToTheNorth()
    {
        const double lat0 = 45, lon0 = 7, edgeKm = 10, height = 500;
        // Meridian radius of curvature at 45°: latitude offset of the edge.
        double m = 6378137 * (1 - 0.00669437999014) / Math.Pow(1 - 0.00669437999014 * 0.5, 1.5);
        double edgeLat = lat0 + edgeKm * 1000 / m / Deg;
        var src = new SyntheticSource((lat, _) => lat >= edgeLat ? height : 0);
        var o = new TerrainHorizonOptions { AzimuthStepDeg = 1, MaxDistanceM = 20_000, Bands = [new TerrainBand(0, 20_000, 12)] };
        var r = await TerrainHorizon.ComputeAsync(lat0, lon0, o, src);
        double d = edgeKm * 1000, dh = height - 1.6, R = m;
        double expected = (Math.Atan(dh / d - d / (2 * R)) + 0.13 * d / (2 * R)) / Deg;
        var north = r.Points.Single(p => p.Az == 0);
        _out.WriteLine($"north: {north.Alt:F4}° at {north.DistanceM:F0} m (expected {expected:F4}° at {d:F0} m)");
        Assert.Equal(expected, north.Alt, 0.02);
        Assert.InRange(north.DistanceM, d - 40, d + 40);
        // A ray 50° off north meets the edge at d/cos(50°).
        var ne = r.Points.Single(p => p.Az == 50);
        double d60 = d / Math.Cos(50 * Deg);
        double exp60 = (Math.Atan(dh / d60 - d60 / (2 * R)) + 0.13 * d60 / (2 * R)) / Deg;
        Assert.Equal(exp60, ne.Alt, 0.02);
        // South: flat, open; the dip for 1.6 m is about 0.038°.
        var south = r.Points.Single(p => p.Az == 180);
        Assert.InRange(south.Alt, -0.06, -0.02);
        Assert.Equal(1.6, r.ObserverElevationM, 3);
        Assert.Equal(1.0, r.Profile.AltitudeAt(0) / north.Alt, 3);
    }

    /// <summary>
    /// Each skyline point's altitude ± in the computed profile is atan(DEM vertical error ÷ distance of the point that
    /// forms it): the plateau edge 10 km north with a 16 m error gives atan(16/10000).
    /// </summary>
    [Fact]
    public async Task ProfileCarriesTheDemErrorOverDistance()
    {
        const double lat0 = 45, lon0 = 7, edgeKm = 10, height = 500;
        double m = 6378137 * (1 - 0.00669437999014) / Math.Pow(1 - 0.00669437999014 * 0.5, 1.5);
        double edgeLat = lat0 + edgeKm * 1000 / m / Deg;
        var src = new SyntheticSource((lat, _) => lat >= edgeLat ? height : 0);
        var o = new TerrainHorizonOptions { AzimuthStepDeg = 10, MaxDistanceM = 20_000, Bands = [new TerrainBand(0, 20_000, 12)], DemVerticalErrorM = 16 };
        var r = await TerrainHorizon.ComputeAsync(lat0, lon0, o, src);
        var north = r.Points.Single(p => p.Az == 0);
        var layer = Assert.Single(r.Profile.Layers);
        Assert.Equal(HorizonSourceKind.Terrain, layer.Kind);
        Assert.Equal(16, layer.DemErrorM);
        Assert.Equal(Math.Round(Math.Atan(16 / north.DistanceM) / Deg, 4), r.Profile.UncertaintyAt(0)!.Value, 9);
        Assert.InRange(r.Profile.UncertaintyAt(0)!.Value, Math.Atan(16 / 10_040.0) / Deg, Math.Atan(16 / 9_960.0) / Deg);
        // The CSV carries the same ± as its last column.
        Assert.Contains("altitude_err_deg", r.ToCsv());
        // Saved with its source text, it is stored with the ± and comes back with it.
        var saved = r.Profile.WithSource(r.SourceText());
        var back = HorizonProfile.Parse(saved.ToStorageText());
        Assert.Equal(saved.UncertaintyAt(0), back.UncertaintyAt(0));
        Assert.StartsWith("terrain model:", back.Source);
    }

    /// <summary>Ground below sea level is sea (ETOPO1 bathymetry is not a skyline), unless the site is itself lower.</summary>
    [Fact]
    public async Task SeaFloorIsNotTerrain()
    {
        var src = new SyntheticSource((lat, _) => lat > 45.01 ? -2000 : 0);
        var o = new TerrainHorizonOptions { AzimuthStepDeg = 90, MaxDistanceM = 20_000, Bands = [new TerrainBand(0, 20_000, 10)] };
        var r = await TerrainHorizon.ComputeAsync(45, 0, o, src);
        var north = r.Points.Single(p => p.Az == 0);
        Assert.InRange(north.Alt, -0.06, -0.02);
    }

    [Fact]
    public async Task MissingTilesAreCountedNotFatal()
    {
        var inner = new SyntheticSource((_, _) => 100);
        int siteX = (int)Math.Floor((7.3 + 180) / 360 * 2048);
        // Tiles east of the site's own tile are unavailable: those rays are traced only as far as data exists.
        var src = new FuncSource((z, x, y) => x <= siteX ? inner.GetTileAsync(z, x, y) : Task.FromResult<byte[]?>(null));
        var o = new TerrainHorizonOptions { AzimuthStepDeg = 30, MaxDistanceM = 30_000, Bands = [new TerrainBand(0, 30_000, 11)] };
        var r = await TerrainHorizon.ComputeAsync(45.3, 7.3, o, src);
        Assert.True(r.MissingTiles > 0);
        Assert.Equal(12, r.Points.Count);
        Assert.All(r.Points, p => Assert.False(double.IsNaN(p.DistanceM)));
    }

    private sealed class FuncSource(Func<int, int, int, Task<byte[]?>> f) : ITerrainTileSource
    {
        public Task<byte[]?> GetTileAsync(int z, int x, int y, CancellationToken ct = default) => f(z, x, y);
    }

    [Theory]
    [InlineData(51.18, 50_000)]
    [InlineData(36.06, 50_000)]
    [InlineData(58.2, 150_000)]
    [InlineData(0.0, 100_000)]
    public void BandsCoverTheDistanceWithNearPixelsUnder30m(double lat, double maxD)
    {
        var o = new TerrainHorizonOptions { MaxDistanceM = maxD };
        var bands = TerrainHorizon.PlanBands(lat, o);
        _out.WriteLine(string.Join(" | ", bands.Select(b => $"z{b.Zoom} {b.FromM / 1000:F1}-{b.ToM / 1000:F1} km ({TerrainHorizon.PixelSize(b.Zoom, lat):F0} m)")));
        Assert.Equal(0, bands[0].FromM);
        Assert.True(TerrainHorizon.PixelSize(bands[0].Zoom, lat) <= 30);
        Assert.Equal(maxD, bands[^1].ToM);
        for (int i = 1; i < bands.Count; i++)
        {
            Assert.Equal(bands[i - 1].ToM, bands[i].FromM);
            Assert.True(bands[i].Zoom < bands[i - 1].Zoom);
        }
        // Angular size of a pixel at the start of its band stays under the target (except the near band).
        foreach (var b in bands.Skip(1)) Assert.True(TerrainHorizon.PixelSize(b.Zoom, lat) / b.FromM <= o.FarAngularResolution * 1.0001);
        var tiles = TerrainHorizon.PlanTiles(lat, 10, bands);
        _out.WriteLine($"{tiles.Count} tiles");
        Assert.InRange(tiles.Count, 4, 200);
    }

    // ---------- the recorded real tile ----------

    private static string FixtureDir => Path.Combine(AppContext.BaseDirectory, "Fixtures", "terrarium");

    private sealed class FixtureSource : ITerrainTileSource
    {
        public Task<byte[]?> GetTileAsync(int z, int x, int y, CancellationToken ct = default)
        {
            var p = Path.Combine(FixtureDir, z.ToString(), x.ToString(), y + ".png");
            return Task.FromResult(File.Exists(p) ? File.ReadAllBytes(p) : null);
        }
    }

    // Pueblo Bonito, Chaco Canyon (New Mexico): below the canyon's north cliff.
    private const double ChacoLat = 36.0604, ChacoLon = -107.9614;

    /// <summary>
    /// The real tile 12/819/1607 decoded and sampled bilinearly, against Open Topo Data point elevations (3DEP/NED 10 m
    /// and SRTM 30 m, fetched 2026-12-03; see docs/research/terrain-horizon.md). Tolerance covers the 31 m pixels.
    /// </summary>
    [Theory]
    [MemberData(nameof(OpenTopoPoints))]
    public async Task RealTileMatchesOpenTopoData(double lat, double lon, double ned10m, double srtm30m)
    {
        var o = new TerrainHorizonOptions { AzimuthStepDeg = 90, MaxDistanceM = 100, MinDistanceM = 50, Bands = [new TerrainBand(0, 100, 12)] };
        var r = await TerrainHorizon.ComputeAsync(lat, lon, o, new FixtureSource());
        _out.WriteLine($"{lat:F5},{lon:F5}: tile {r.DemGroundElevationM:F1} m, NED {ned10m:F1}, SRTM {srtm30m:F1}");
        Assert.Equal(ned10m, r.DemGroundElevationM, 6.0);
        Assert.Equal(srtm30m, r.DemGroundElevationM, 12.0);
    }

    public static IEnumerable<object[]> OpenTopoPoints() => OpenTopoReference.Select(p => new object[] { p.Lat, p.Lon, p.Ned, p.Srtm });

    // Filled from https://api.opentopodata.org/v1/{ned10m,srtm30m}?locations=... on 2026-12-03.
    internal static readonly (double Lat, double Lon, double Ned, double Srtm)[] OpenTopoReference =
    [
        (36.0604, -107.9614, 1870.26, 1872), // Pueblo Bonito
        (36.0625, -107.9614, 1905.61, 1908), // north rim above it
        (36.0450, -107.9700, 1891.02, 1898), // South Mesa slope
        (36.0700, -107.9900, 1854.05, 1859),
        (36.0550, -107.9400, 1917.79, 1915),
        (36.0800, -107.9500, 1924.49, 1924),
        (36.0400, -108.0000, 2001.68, 2005),
        (36.0650, -107.9580, 1922.26, 1925),
    ];
}
