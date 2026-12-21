using System.Buffers.Binary;
using System.IO.Compression;

namespace AstroTool.Core.Sky;

/// <summary>
/// A source of Terrarium-encoded elevation tiles (256×256 PNG, Web Mercator XYZ scheme). Returns the PNG bytes, or
/// null when the tile is not available (offline and not cached, or absent from a test fixture).
/// </summary>
public interface ITerrainTileSource
{
    Task<byte[]?> GetTileAsync(int z, int x, int y, CancellationToken ct = default);
}

/// <summary>
/// AWS Terrain Tiles (Mapzen/Tilezen "Terrarium" encoding, AWS Open Data, no key), with an on-disk cache so a site
/// computed once can be recomputed offline. The underlying DEMs differ by region and zoom (SRTM, EU-DEM, GMTED,
/// 3DEP/NED, UK Environment Agency LiDAR, ArcticDEM, ETOPO1 and others): see <see cref="Attribution"/>.
/// </summary>
public sealed class TerrariumHttpTileSource : ITerrainTileSource
{
    public const string DefaultUrlTemplate = "https://s3.amazonaws.com/elevation-tiles-prod/terrarium/{z}/{x}/{y}.png";

    /// <summary>
    /// Required attribution for the tiles (Tilezen joerd docs/attribution.md, summarised per source; the hosted
    /// service on AWS does not need the "Mapzen" credit).
    /// </summary>
    public const string Attribution =
        "Terrain: AWS Terrain Tiles (Tilezen joerd, Terrarium encoding). ArcticDEM terrain data DEM(s) were created from DigitalGlobe, Inc., imagery and funded under National Science Foundation awards 1043681, 1559691, and 1542736; " +
        "Australia terrain data © Commonwealth of Australia (Geoscience Australia) 2017; Austria terrain data © offene Daten Österreichs – Digitales Geländemodell (DGM) Österreich; " +
        "Canada terrain data contains information licensed under the Open Government Licence – Canada; Europe terrain data produced using Copernicus data and information funded by the European Union - EU-DEM layers; " +
        "Global ETOPO1 terrain data U.S. National Oceanic and Atmospheric Administration; Mexico terrain data source: INEGI, Continental relief, 2016; " +
        "New Zealand terrain data Copyright 2011 Crown copyright (c) Land Information New Zealand and the New Zealand Government (All rights reserved); Norway terrain data © Kartverket; " +
        "United Kingdom terrain data © Environment Agency copyright and/or database right 2015. All rights reserved; " +
        "United States 3DEP (formerly NED) and global GMTED2010 and SRTM terrain data courtesy of the U.S. Geological Survey.";

    private readonly HttpClient _http;
    private readonly string? _cacheDir;
    private readonly string _url;

    /// <summary>When true, only cached tiles are returned (no network).</summary>
    public bool OfflineOnly { get; set; }
    public int Downloaded => _downloaded;
    public int FromCache => _fromCache;
    private int _downloaded, _fromCache;

    public TerrariumHttpTileSource(HttpClient http, string? cacheDirectory, string urlTemplate = DefaultUrlTemplate)
    {
        _http = http; _cacheDir = cacheDirectory; _url = urlTemplate;
    }

    public string? CachePath(int z, int x, int y) => _cacheDir == null ? null : Path.Combine(_cacheDir, z.ToString(), x.ToString(), y + ".png");

    public async Task<byte[]?> GetTileAsync(int z, int x, int y, CancellationToken ct = default)
    {
        var path = CachePath(z, x, y);
        if (path != null && await ReadCacheAsync(path, ct) is { } cached) { Interlocked.Increment(ref _fromCache); return cached; }
        if (OfflineOnly) return null;
        var url = _url.Replace("{z}", z.ToString()).Replace("{x}", x.ToString()).Replace("{y}", y.ToString());
        using var resp = await _http.GetAsync(url, ct);
        if (resp.StatusCode is System.Net.HttpStatusCode.NotFound or System.Net.HttpStatusCode.Forbidden) return null;
        resp.EnsureSuccessStatusCode();
        var bytes = await resp.Content.ReadAsByteArrayAsync(ct);
        if (!TerrariumTile.IsPng(bytes)) throw new InvalidDataException($"Tile {z}/{x}/{y} is not a PNG");
        Interlocked.Increment(ref _downloaded);
        if (path != null)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                var tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                await File.WriteAllBytesAsync(tmp, bytes, ct);
                File.Move(tmp, path, overwrite: true);
            }
            catch (IOException) { } // the cache is best effort
            catch (UnauthorizedAccessException) { }
        }
        return bytes;
    }

    // A cached tile, or null when it is missing or not a whole PNG (truncated, unreadable): then it is fetched again and
    // the new copy moved over it (persistence audit 2026-12-21; a truncated tile used to reach Decode and throw).
    private static async Task<byte[]?> ReadCacheAsync(string path, CancellationToken ct)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var cached = await File.ReadAllBytesAsync(path, ct);
            return DeepLookImageSource.IsPng(cached) ? cached : null;
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }
}

/// <summary>A decoded Terrarium tile: elevations in metres, row-major, 256×256 (or whatever the PNG holds).</summary>
public sealed class TerrariumTile
{
    public int Width { get; }
    public int Height { get; }
    public float[] Heights { get; }

    private TerrariumTile(int w, int h, float[] e) { Width = w; Height = h; Heights = e; }

    public static bool IsPng(byte[] b) => b.Length > 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47;

    /// <summary>Terrarium encoding: elevation = R·256 + G + B/256 − 32768 metres.</summary>
    public static double Elevation(byte r, byte g, byte b) => r * 256.0 + g + b / 256.0 - 32768.0;

    public static TerrariumTile Decode(byte[] png)
    {
        var (w, h, channels, px) = Png.DecodeRgb(png);
        var e = new float[w * h];
        for (int i = 0; i < w * h; i++)
            e[i] = (float)Elevation(px[i * channels], px[i * channels + 1], px[i * channels + 2]);
        return new TerrariumTile(w, h, e);
    }
}

/// <summary>
/// Minimal PNG reader for 8-bit truecolour (RGB/RGBA) or palette images, non-interlaced: what terrain tiles use.
/// </summary>
public static class Png
{
    public static (int Width, int Height, int Channels, byte[] Pixels) DecodeRgb(byte[] png)
    {
        if (!TerrariumTile.IsPng(png)) throw new InvalidDataException("Not a PNG");
        int pos = 8, w = 0, h = 0, depth = 0, color = 0, interlace = 0;
        byte[]? palette = null;
        using var idat = new MemoryStream();
        while (pos + 8 <= png.Length)
        {
            int len = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(pos));
            var type = System.Text.Encoding.ASCII.GetString(png, pos + 4, 4);
            var data = png.AsSpan(pos + 8, len);
            switch (type)
            {
                case "IHDR":
                    w = BinaryPrimitives.ReadInt32BigEndian(data); h = BinaryPrimitives.ReadInt32BigEndian(data[4..]);
                    depth = data[8]; color = data[9]; interlace = data[12];
                    break;
                case "PLTE": palette = data.ToArray(); break;
                case "IDAT": idat.Write(data); break;
            }
            pos += 12 + len;
            if (type == "IEND") break;
        }
        if (depth != 8 || interlace != 0 || color is not (2 or 3 or 6))
            throw new NotSupportedException($"PNG depth {depth}, colour type {color}, interlace {interlace} not supported");
        int bpp = color switch { 2 => 3, 6 => 4, _ => 1 };
        int stride = w * bpp;
        var raw = new byte[h * stride];
        idat.Position = 0;
        using (var z = new ZLibStream(idat, CompressionMode.Decompress))
        {
            var prev = new byte[stride];
            var line = new byte[stride];
            var filter = new byte[1];
            for (int y = 0; y < h; y++)
            {
                z.ReadExactly(filter);
                z.ReadExactly(line);
                Unfilter(filter[0], line, prev, bpp);
                Buffer.BlockCopy(line, 0, raw, y * stride, stride);
                (prev, line) = (line, prev);
            }
        }
        if (color != 3) return (w, h, bpp, raw);
        if (palette == null) throw new InvalidDataException("Palette PNG without PLTE");
        var rgb = new byte[w * h * 3];
        for (int i = 0; i < w * h; i++) Buffer.BlockCopy(palette, raw[i] * 3, rgb, i * 3, 3);
        return (w, h, 3, rgb);
    }

    private static void Unfilter(byte f, byte[] cur, byte[] prev, int bpp)
    {
        switch (f)
        {
            case 0: return;
            case 1: for (int i = bpp; i < cur.Length; i++) cur[i] += cur[i - bpp]; return;
            case 2: for (int i = 0; i < cur.Length; i++) cur[i] += prev[i]; return;
            case 3:
                for (int i = 0; i < cur.Length; i++) cur[i] += (byte)(((i >= bpp ? cur[i - bpp] : 0) + prev[i]) >> 1);
                return;
            case 4:
                for (int i = 0; i < cur.Length; i++)
                {
                    int a = i >= bpp ? cur[i - bpp] : 0, b = prev[i], c = i >= bpp ? prev[i - bpp] : 0;
                    int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
                    cur[i] += (byte)(pa <= pb && pa <= pc ? a : pb <= pc ? b : c);
                }
                return;
            default: throw new InvalidDataException("Bad PNG filter " + f);
        }
    }
}
