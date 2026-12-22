using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace AstroTool.Core.Sky;

/// <summary>Settings for <see cref="TerrainHorizon.ComputeAsync"/>. Defaults suit a standing observer at a typical site.</summary>
public sealed record TerrainHorizonOptions
{
    /// <summary>Eye height above the DEM ground (m). 1.6 m: standing adult (skyscapeR and HeyWhatsThat use the same idea).</summary>
    public double EyeHeightM { get; init; } = 1.6;

    /// <summary>Ground elevation to use instead of the DEM value at the site (m above sea level), e.g. a surveyed height.</summary>
    public double? GroundElevationM { get; init; }

    /// <summary>
    /// With <see cref="GroundElevationM"/>: the DEM near the site is shifted by (given ground − DEM ground), in full out
    /// to a third of this distance and fading to nothing at it (m). DEM errors are spatially correlated, so ground next
    /// to a surveyed point is off by about as much as the point itself; without this, a site height a few metres below
    /// the DEM puts the eye under the modelled ground and the nearest ground becomes the skyline. 0 = no shift.
    /// </summary>
    public double GroundBlendM { get; init; } = 3000;

    /// <summary>How far each ray is traced (m). 50 km suits most sites; mountain views need 100-200 km.</summary>
    public double MaxDistanceM { get; init; } = 50_000;

    /// <summary>Azimuth spacing of the rays (degrees).</summary>
    public double AzimuthStepDeg { get; init; } = 0.25;

    /// <summary>
    /// Coefficient of terrestrial refraction k (ratio of Earth radius to light-ray radius). 0.13 is the classical
    /// geodetic value (Gauss; see Brunner 1984, Geodetic Refraction, Springer); HeyWhatsThat uses 0.14. Near the
    /// ground k varies strongly with the temperature gradient (Hirt et al. 2010, J. Geophys. Res. 115, D21102).
    /// </summary>
    public double RefractionK { get; init; } = 0.13;

    /// <summary>Target ground resolution near the site (m per DEM pixel); sets the finest zoom.</summary>
    public double NearResolutionM { get; init; } = 30;

    /// <summary>
    /// Coarser tiles are used once a pixel subtends less than this angle (radians) at the ray distance:
    /// 0.003 rad keeps a pixel under about 0.17° wherever it is used, so far tiles stay few.
    /// </summary>
    public double FarAngularResolution { get; init; } = 0.003;

    public int MaxZoom { get; init; } = 14;
    public int MinZoom { get; init; } = 7;

    /// <summary>Distance of the first sample (m); null = two near-field pixels (the DEM says little about closer ground).</summary>
    public double? MinDistanceM { get; init; }

    /// <summary>
    /// Vertical error of the elevation model (m), for each skyline altitude's ± = atan(error ÷ distance of the point
    /// that forms the skyline). 16 m is SRTM's mission specification (absolute height error at 90 %; Farr et al. 2007,
    /// Rev. Geophys. 45, RG2004), which sets most of the AWS mosaic outside Europe and the USA; EU-DEM and LiDAR areas are
    /// better, the coarse GMTED far tiles worse. The DEM is bare ground: trees and buildings are not in this ±.
    /// </summary>
    public double DemVerticalErrorM { get; init; } = 16;

    /// <summary>Explicit (from, to, zoom) bands instead of the automatic choice (tests, special cases).</summary>
    public IReadOnlyList<TerrainBand>? Bands { get; init; }
}

/// <summary>A distance band traced on tiles of one zoom level.</summary>
public sealed record TerrainBand(double FromM, double ToM, int Zoom);

/// <summary>The skyline point found on one ray.</summary>
public sealed record TerrainSkylinePoint(double Az, double Alt, double DistanceM, double Lat, double Lon, double ElevationM)
{
    /// <summary>Altitude ± (degrees) from a DEM vertical error (m) at this point's distance: atan(error ÷ distance).
    /// Null when no terrain was found on the ray (sea or missing tiles).</summary>
    public double? AltErr(double demErrorM) =>
        double.IsFinite(DistanceM) && DistanceM > 0 ? Math.Atan(demErrorM / DistanceM) * 180 / Math.PI : null;
}

public sealed record TerrainHorizonProgress(string Stage, int Done, int Total);

public sealed class TerrainHorizonResult
{
    public required HorizonProfile Profile { get; init; }
    public required IReadOnlyList<TerrainSkylinePoint> Points { get; init; }
    public required double Latitude { get; init; }
    public required double Longitude { get; init; }
    /// <summary>Ground elevation used (DEM at the site unless overridden), metres above sea level.</summary>
    public required double GroundElevationM { get; init; }
    public required double DemGroundElevationM { get; init; }
    public required double ObserverElevationM { get; init; }
    /// <summary>Shift applied to the DEM at the site (given ground − DEM ground), fading out by <see cref="TerrainHorizonOptions.GroundBlendM"/>.</summary>
    public double GroundShiftM { get; init; }
    public required TerrainHorizonOptions Options { get; init; }
    public required IReadOnlyList<TerrainBand> Bands { get; init; }
    public required int Tiles { get; init; }
    public required int MissingTiles { get; init; }
    /// <summary>Rays whose highest point lies in the last 2 % of the traced distance: a longer distance may raise them.</summary>
    public required int RaysAtLimit { get; init; }

    /// <summary>The profile's source for the field log's methods (<see cref="HorizonProfile.Source"/>): the elevation
    /// model and the settings that matter, e.g. "terrain model: AWS Terrain Tiles (Terrarium mosaic of SRTM, EU-DEM,
    /// GMTED and others by region), traced to 100 km, refraction k = 0.13, eye 1.6 m, no trees or buildings".</summary>
    public string SourceText(DateTime? computedUtc = null)
    {
        var c = CultureInfo.InvariantCulture;
        return string.Create(c, $"terrain model: AWS Terrain Tiles (Terrarium mosaic of SRTM, EU-DEM, GMTED and others by region), traced to {Options.MaxDistanceM / 1000:0} km, refraction k = {Options.RefractionK}, eye {Options.EyeHeightM:0.0} m, no trees or buildings, altitude ± = atan({Options.DemVerticalErrorM:0.#} m DEM error ÷ skyline distance)")
            + (computedUtc is { } t ? ", computed " + t.ToUniversalTime().ToString("yyyy-MM-dd", c) : "");
    }

    /// <summary>CSV: comment header with the model settings, then azimuth, altitude, distance, skyline lat/lon/elevation.</summary>
    public string ToCsv()
    {
        var c = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine(string.Create(c, $"# Horizon computed from a digital elevation model (AWS Terrain Tiles, Terrarium) at {Latitude:F5}, {Longitude:F5}"));
        sb.AppendLine(string.Create(c, $"# ground {GroundElevationM:F1} m (DEM {DemGroundElevationM:F1} m) + eye {Options.EyeHeightM:F1} m; refraction k = {Options.RefractionK}; traced to {Options.MaxDistanceM / 1000:F0} km"));
        if (GroundShiftM != 0)
            sb.AppendLine(string.Create(c, $"# DEM near the site shifted by {GroundShiftM:+0.0;-0.0} m to the given ground, fading to 0 at {Options.GroundBlendM / 1000:0.#} km (skyline_elev_m includes it)"));
        sb.AppendLine("# Model data: no trees, buildings or other near-field features. Altitudes are apparent (terrestrial refraction included).");
        sb.AppendLine(string.Create(c, $"# altitude_err_deg = atan({Options.DemVerticalErrorM:0.#} m DEM vertical error / distance_m); empty where no terrain was found"));
        sb.AppendLine("azimuth_deg,altitude_deg,distance_m,skyline_lat,skyline_lon,skyline_elev_m,altitude_err_deg");
        foreach (var p in Points)
            sb.AppendLine(string.Create(c, $"{p.Az:0.###},{p.Alt:0.###},{p.DistanceM:0},{p.Lat:F5},{p.Lon:F5},{p.ElevationM:F1},{p.AltErr(Options.DemVerticalErrorM)?.ToString("0.####", c) ?? ""}"));
        return sb.ToString();
    }
}

/// <summary>
/// Computes a site's horizon (skyline) from a digital elevation model. Rays leave the observer every
/// <see cref="TerrainHorizonOptions.AzimuthStepDeg"/> along WGS84 geodesics (Vincenty direct); along each ray the DEM is
/// sampled bilinearly every half pixel and the altitude of each ground point is computed exactly from Earth-centred
/// coordinates (so Earth's curvature, on the ellipsoid, is built in), then raised by terrestrial refraction
/// k·d/(2R). The skyline is the highest apparent altitude on the ray.
/// </summary>
public static class TerrainHorizon
{
    private const double A = 6378137.0, F = 1 / 298.257223563, B = A * (1 - F), E2 = F * (2 - F);
    private const double Deg = Math.PI / 180;

    /// <summary>Ground size of one tile pixel at a latitude (m).</summary>
    public static double PixelSize(int zoom, double latDeg) => 2 * Math.PI * A * Math.Cos(latDeg * Deg) / (256.0 * (1 << zoom));

    /// <summary>The distance bands and zooms used for a site.</summary>
    public static IReadOnlyList<TerrainBand> PlanBands(double latDeg, TerrainHorizonOptions o)
    {
        if (o.Bands is { Count: > 0 } explicitBands) return explicitBands;
        int z = o.MinZoom;
        while (z < o.MaxZoom && PixelSize(z, latDeg) > o.NearResolutionM) z++;
        var bands = new List<TerrainBand>();
        double from = 0;
        while (true)
        {
            // Step down a zoom once the next coarser pixel subtends less than FarAngularResolution.
            double to = z > o.MinZoom ? PixelSize(z - 1, latDeg) / o.FarAngularResolution : double.PositiveInfinity;
            if (to >= o.MaxDistanceM) { bands.Add(new TerrainBand(from, o.MaxDistanceM, z)); break; }
            if (to > from) bands.Add(new TerrainBand(from, to, z));
            from = Math.Max(from, to);
            z--;
        }
        return bands;
    }

    /// <summary>The tiles a computation will fetch (z, x, y).</summary>
    public static IReadOnlyList<(int Z, int X, int Y)> PlanTiles(double latDeg, double lonDeg, IReadOnlyList<TerrainBand> bands)
    {
        var set = new HashSet<(int, int, int)>();
        double phi = latDeg * Deg, s = Math.Sin(phi);
        double n = A / Math.Sqrt(1 - E2 * s * s), m = A * (1 - E2) / Math.Pow(1 - E2 * s * s, 1.5);
        foreach (var band in bands)
        {
            int tiles = 1 << band.Zoom;
            double margin = 2 * PixelSize(band.Zoom, latDeg) + band.ToM * 0.03;
            double reach = band.ToM + margin;
            double dLat = reach / m / Deg, dLon = reach / (n * Math.Cos(phi)) / Deg;
            var (x0, y0) = TileXY(Math.Min(85, latDeg + dLat), lonDeg - dLon, band.Zoom);
            var (x1, y1) = TileXY(Math.Max(-85, latDeg - dLat), lonDeg + dLon, band.Zoom);
            for (int tx = (int)Math.Floor(x0); tx <= (int)Math.Floor(x1); tx++)
            for (int ty = Math.Max(0, (int)Math.Floor(y0)); ty <= Math.Min(tiles - 1, (int)Math.Floor(y1)); ty++)
            {
                // Distance range of the tile from the site (local equirectangular; margin covers the approximation).
                double latN = TileLat(ty, band.Zoom), latS = TileLat(ty + 1, band.Zoom);
                double lonW = tx * 360.0 / tiles - 180, lonE = (tx + 1) * 360.0 / tiles - 180;
                double yN = (latN - latDeg) * Deg * m, yS = (latS - latDeg) * Deg * m;
                double xW = (lonW - lonDeg) * Deg * n * Math.Cos(phi), xE = (lonE - lonDeg) * Deg * n * Math.Cos(phi);
                double nx = Math.Max(0, Math.Max(xW, -xE)), ny = Math.Max(0, Math.Max(yS, -yN));
                double near = Math.Sqrt(nx * nx + ny * ny);
                double fx = Math.Max(Math.Abs(xW), Math.Abs(xE)), fy = Math.Max(Math.Abs(yN), Math.Abs(yS));
                double far = Math.Sqrt(fx * fx + fy * fy);
                if (near > band.ToM + margin || far < band.FromM - margin) continue;
                set.Add((band.Zoom, ((tx % tiles) + tiles) % tiles, ty));
            }
        }
        // The site's own tile at the finest zoom (ground elevation).
        int zf = bands.Max(b => b.Zoom);
        var (sx, sy) = TileXY(latDeg, lonDeg, zf);
        set.Add((zf, (int)Math.Floor(sx), (int)Math.Floor(sy)));
        return set.OrderBy(t => t.Item1).ThenBy(t => t.Item2).ThenBy(t => t.Item3).ToList();
    }

    private static (double X, double Y) TileXY(double latDeg, double lonDeg, int z)
    {
        double n = 1 << z;
        double s = Math.Sin(latDeg * Deg);
        return ((lonDeg + 180) / 360 * n, (1 - Math.Atanh(s) / Math.PI) / 2 * n);
    }

    private static double TileLat(int y, int z) => Math.Atan(Math.Sinh(Math.PI * (1 - 2.0 * y / (1 << z)))) / Deg;

    public static async Task<TerrainHorizonResult> ComputeAsync(double latDeg, double lonDeg, TerrainHorizonOptions options,
        ITerrainTileSource source, IProgress<TerrainHorizonProgress>? progress = null, CancellationToken ct = default)
    {
        if (latDeg is < -85 or > 85) throw new ArgumentOutOfRangeException(nameof(latDeg), "Terrain tiles cover latitudes up to ±85°.");
        if (options.AzimuthStepDeg is <= 0 or > 90) throw new ArgumentOutOfRangeException(nameof(options), "Azimuth step must be in (0, 90]°.");
        var bands = PlanBands(latDeg, options);
        var tiles = PlanTiles(latDeg, lonDeg, bands);
        var loaded = new ConcurrentDictionary<(int, int, int), float[]>();
        int done = 0, missing = 0;
        progress?.Report(new("Fetching elevation tiles", 0, tiles.Count));
        using (var gate = new SemaphoreSlim(6))
        {
            await Task.WhenAll(tiles.Select(async t =>
            {
                await gate.WaitAsync(ct);
                try
                {
                    var png = await source.GetTileAsync(t.Z, t.X, t.Y, ct);
                    if (png == null) Interlocked.Increment(ref missing);
                    else
                    {
                        var tile = await Task.Run(() => TerrariumTile.Decode(png), ct);
                        if (tile.Width != 256 || tile.Height != 256) throw new InvalidDataException($"Tile {t.Z}/{t.X}/{t.Y} is {tile.Width}×{tile.Height}, expected 256×256");
                        loaded[t] = tile.Heights;
                    }
                }
                finally { gate.Release(); }
                progress?.Report(new("Fetching elevation tiles", Interlocked.Increment(ref done), tiles.Count));
            }));
        }
        ct.ThrowIfCancellationRequested();
        var grid = new TileGrid(loaded);
        return await Task.Run(() => Trace(latDeg, lonDeg, options, bands, grid, tiles.Count, missing, progress, ct), ct);
    }

    /// <summary>Elevation (m) at a place from the loaded tiles, finest zoom first; NaN if not covered.</summary>
    internal sealed class TileGrid
    {
        private readonly ConcurrentDictionary<(int, int, int), float[]> _tiles;
        public readonly int[] Zooms;
        public TileGrid(ConcurrentDictionary<(int, int, int), float[]> tiles)
        {
            _tiles = tiles;
            Zooms = tiles.Keys.Select(k => k.Item1).Distinct().OrderByDescending(z => z).ToArray();
        }

        /// <summary>Per-thread lookup with a one-tile cache.</summary>
        public sealed class Sampler(TileGrid g)
        {
            private (int, int, int) _key = (-1, 0, 0);
            private float[]? _data;

            private float Pixel(int z, long gx, long gy)
            {
                long n = 256L << z;
                gx = ((gx % n) + n) % n;
                if (gy < 0) gy = 0; else if (gy >= n) gy = n - 1;
                var key = (z, (int)(gx >> 8), (int)(gy >> 8));
                if (key != _key) { _key = key; _data = g._tiles.TryGetValue(key, out var d) ? d : null; }
                return _data == null ? float.NaN : _data[(gy & 255) * 256 + (gx & 255)];
            }

            /// <summary>Bilinear elevation at a zoom (pixel centres), or NaN when a needed tile is missing.</summary>
            public double At(int z, double lonDeg, double sinLat)
            {
                double n = 256.0 * (1 << z);
                double x = (lonDeg + 180) / 360 * n - 0.5, y = (1 - Math.Atanh(sinLat) / Math.PI) / 2 * n - 0.5;
                long x0 = (long)Math.Floor(x), y0 = (long)Math.Floor(y);
                double fx = x - x0, fy = y - y0;
                double a = Pixel(z, x0, y0), b = Pixel(z, x0 + 1, y0), c = Pixel(z, x0, y0 + 1), d = Pixel(z, x0 + 1, y0 + 1);
                return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy;
            }

            /// <summary>At the requested zoom, falling back to coarser loaded zooms.</summary>
            public double AtOrCoarser(int z, double lonDeg, double sinLat)
            {
                double v = At(z, lonDeg, sinLat);
                if (!double.IsNaN(v)) return v;
                foreach (var zz in g.Zooms)
                    if (zz < z && !double.IsNaN(v = At(zz, lonDeg, sinLat))) return v;
                return double.NaN;
            }

            public double Finest(double lonDeg, double sinLat)
            {
                foreach (var zz in g.Zooms) { double v = At(zz, lonDeg, sinLat); if (!double.IsNaN(v)) return v; }
                return double.NaN;
            }
        }
    }

    private static TerrainHorizonResult Trace(double latDeg, double lonDeg, TerrainHorizonOptions o, IReadOnlyList<TerrainBand> bands,
        TileGrid grid, int tileCount, int missing, IProgress<TerrainHorizonProgress>? progress, CancellationToken ct)
    {
        double phi = latDeg * Deg, lam = lonDeg * Deg, sphi = Math.Sin(phi), cphi = Math.Cos(phi);
        var siteSampler = new TileGrid.Sampler(grid);
        double demGround = siteSampler.Finest(lonDeg, sphi);
        if (double.IsNaN(demGround) && o.GroundElevationM == null)
            throw new InvalidOperationException("No elevation data at the site (tile missing).");
        double ground = o.GroundElevationM ?? demGround;
        double hObs = ground + o.EyeHeightM;
        // Re-level the DEM around the site to the given ground height (see GroundBlendM).
        double shift = o.GroundElevationM != null && !double.IsNaN(demGround) && o.GroundBlendM > 0 ? ground - demGround : 0;
        double blendFull = o.GroundBlendM / 3, blendEnd = o.GroundBlendM;
        double ShiftAt(double d) => shift == 0 || d >= blendEnd ? 0
            : d <= blendFull ? shift
            : shift * 0.5 * (1 + Math.Cos(Math.PI * (d - blendFull) / (blendEnd - blendFull)));
        // Sea and lakes: ETOPO1 gives sea-floor depths, so ground below sea level is read as sea level, unless the
        // site itself lies below it (Dead Sea, polders), where the site's level is the floor instead.
        double floor = Math.Min(0, ground);

        double nObs = A / Math.Sqrt(1 - E2 * sphi * sphi), mObs = A * (1 - E2) / Math.Pow(1 - E2 * sphi * sphi, 1.5);
        double ox = (nObs + hObs) * cphi * Math.Cos(lam), oy = (nObs + hObs) * cphi * Math.Sin(lam), oz = (nObs * (1 - E2) + hObs) * sphi;
        double ux = cphi * Math.Cos(lam), uy = cphi * Math.Sin(lam), uz = sphi;

        // Sample distances: half a pixel of each band's zoom.
        var dist = new List<(double D, int Z)>();
        double start = o.MinDistanceM ?? 2 * PixelSize(bands.Max(b => b.Zoom), latDeg);
        foreach (var band in bands)
        {
            double step = PixelSize(band.Zoom, latDeg) / 2;
            for (double d = Math.Max(start, band.FromM); d < band.ToM; d += step) dist.Add((d, band.Zoom));
        }
        dist.Add((o.MaxDistanceM, bands[^1].Zoom));
        const double KnotSpacing = 2000;
        int knots = (int)Math.Ceiling(o.MaxDistanceM / KnotSpacing) + 1;

        int nAz = (int)Math.Round(360 / o.AzimuthStepDeg);
        var points = new TerrainSkylinePoint[nAz];
        int traced = 0;
        Parallel.For(0, nAz, new ParallelOptions { CancellationToken = ct }, i =>
        {
            double az = i * 360.0 / nAz;
            var knotLat = new double[knots];
            var knotLon = new double[knots];
            for (int k = 0; k < knots; k++) (knotLat[k], knotLon[k]) = Direct(phi, lam, az * Deg, k * KnotSpacing);
            double ca = Math.Cos(az * Deg), sa = Math.Sin(az * Deg);
            double rA = mObs * nObs / (nObs * ca * ca + mObs * sa * sa); // normal-section radius along this azimuth
            var sampler = new TileGrid.Sampler(grid);
            double best = double.NegativeInfinity, bestD = double.NaN, bestLat = double.NaN, bestLon = double.NaN, bestH = double.NaN;
            foreach (var (d, z) in dist)
            {
                double kf = d / KnotSpacing;
                int k0 = Math.Min((int)kf, knots - 2);
                double t = kf - k0;
                double pl = knotLat[k0] + (knotLat[k0 + 1] - knotLat[k0]) * t;
                double pm = knotLon[k0] + (knotLon[k0 + 1] - knotLon[k0]) * t;
                double sp = Math.Sin(pl), cp = Math.Cos(pl);
                double h = sampler.AtOrCoarser(z, pm / Deg, sp);
                if (double.IsNaN(h)) continue;
                h += ShiftAt(d);
                if (h < floor) h = floor;
                double n = A / Math.Sqrt(1 - E2 * sp * sp);
                double vx = (n + h) * cp * Math.Cos(pm) - ox, vy = (n + h) * cp * Math.Sin(pm) - oy, vz = (n * (1 - E2) + h) * sp - oz;
                double len = Math.Sqrt(vx * vx + vy * vy + vz * vz);
                double alt = Math.Asin((vx * ux + vy * uy + vz * uz) / len) + o.RefractionK * d / (2 * rA);
                if (alt > best) { best = alt; bestD = d; bestLat = pl; bestLon = pm; bestH = h; }
            }
            points[i] = double.IsNegativeInfinity(best)
                ? new TerrainSkylinePoint(az, 0, double.NaN, double.NaN, double.NaN, double.NaN)
                : new TerrainSkylinePoint(az, best / Deg, bestD, bestLat / Deg, NormLon(bestLon / Deg), bestH);
            int now = Interlocked.Increment(ref traced);
            if (now % 64 == 0 || now == nAz) progress?.Report(new("Tracing the skyline", now, nAz));
        });

        return new TerrainHorizonResult
        {
            // One terrain source with each point's ± from the DEM error at its distance (label set when it is saved).
            Profile = HorizonProfile.FromLayers(new[]
            {
                HorizonLayer.Create(HorizonSourceKind.Terrain, null,
                    points.Select(p => new HorizonPoint(p.Az, Math.Round(p.Alt, 3), p.AltErr(o.DemVerticalErrorM) is { } e ? Math.Round(e, 4) : null)),
                    demErrorM: o.DemVerticalErrorM),
            }),
            Points = points,
            Latitude = latDeg,
            Longitude = lonDeg,
            GroundElevationM = ground,
            DemGroundElevationM = demGround,
            ObserverElevationM = hObs,
            GroundShiftM = shift,
            Options = o,
            Bands = bands,
            Tiles = tileCount,
            MissingTiles = missing,
            RaysAtLimit = points.Count(p => p.DistanceM >= 0.98 * o.MaxDistanceM),
        };
    }

    private static double NormLon(double lon) => ((lon + 540) % 360) - 180;

    /// <summary>Vincenty's direct geodesic on WGS84: the point at distance s (m) along azimuth alpha from (phi1, lam1), radians.
    /// Longitude is returned unwrapped (continuous along a ray).</summary>
    public static (double Lat, double Lon) Direct(double phi1, double lam1, double alpha1, double s)
    {
        if (s == 0) return (phi1, lam1);
        double sa1 = Math.Sin(alpha1), ca1 = Math.Cos(alpha1);
        double tanU1 = (1 - F) * Math.Tan(phi1), cosU1 = 1 / Math.Sqrt(1 + tanU1 * tanU1), sinU1 = tanU1 * cosU1;
        double sigma1 = Math.Atan2(tanU1, ca1);
        double sinAlpha = cosU1 * sa1, cos2Alpha = 1 - sinAlpha * sinAlpha;
        double u2 = cos2Alpha * (A * A - B * B) / (B * B);
        double bigA = 1 + u2 / 16384 * (4096 + u2 * (-768 + u2 * (320 - 175 * u2)));
        double bigB = u2 / 1024 * (256 + u2 * (-128 + u2 * (74 - 47 * u2)));
        double sigma = s / (B * bigA), sigmaP, cos2Sm, sinS, cosS;
        int iter = 0;
        do
        {
            cos2Sm = Math.Cos(2 * sigma1 + sigma); sinS = Math.Sin(sigma); cosS = Math.Cos(sigma);
            double dSigma = bigB * sinS * (cos2Sm + bigB / 4 * (cosS * (-1 + 2 * cos2Sm * cos2Sm)
                - bigB / 6 * cos2Sm * (-3 + 4 * sinS * sinS) * (-3 + 4 * cos2Sm * cos2Sm)));
            sigmaP = sigma;
            sigma = s / (B * bigA) + dSigma;
        } while (Math.Abs(sigma - sigmaP) > 1e-12 && ++iter < 100);
        cos2Sm = Math.Cos(2 * sigma1 + sigma); sinS = Math.Sin(sigma); cosS = Math.Cos(sigma);
        double tmp = sinU1 * sinS - cosU1 * cosS * ca1;
        double phi2 = Math.Atan2(sinU1 * cosS + cosU1 * sinS * ca1, (1 - F) * Math.Sqrt(sinAlpha * sinAlpha + tmp * tmp));
        double lambda = Math.Atan2(sinS * sa1, cosU1 * cosS - sinU1 * sinS * ca1);
        double c = F / 16 * cos2Alpha * (4 + F * (4 - 3 * cos2Alpha));
        double l = lambda - (1 - c) * F * sinAlpha * (sigma + c * sinS * (cos2Sm + c * cosS * (-1 + 2 * cos2Sm * cos2Sm)));
        return (phi2, lam1 + l);
    }
}
