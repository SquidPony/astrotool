using AstroTool.Core.Services;
using AstroTool.Core.Sky;

namespace AstroTool.Services;

/// <summary>
/// Computes the current site's horizon from AWS Terrain Tiles (<see cref="TerrainHorizon"/>), with the tiles cached in
/// the app's cache directory so a site computed once can be recomputed offline. One computation at a time; the job
/// lives here (not in the page) so it survives leaving Settings.
/// </summary>
public sealed class TerrainService
{
    private readonly AstronomyService _astro;
    private readonly LocationService _places;
    private readonly HttpClient _http;
    private CancellationTokenSource? _cts;

    public TerrainService(AstronomyService astro, LocationService places)
    {
        _astro = astro; _places = places;
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("AstroTool/1.0");
        Source = new TerrariumHttpTileSource(_http, CacheDir);
    }

    public static string CacheDir => Path.Combine(FileSystem.CacheDirectory, "terrarium");
    public TerrariumHttpTileSource Source { get; }

    public bool Busy { get; private set; }
    public TerrainHorizonProgress? Progress { get; private set; }
    public TerrainHorizonResult? Result { get; private set; }
    public string? Error { get; private set; }
    public TimeSpan Elapsed { get; private set; }
    public int Downloaded { get; private set; }

    /// <summary>Raised (from any thread) when progress, result or error change.</summary>
    public event Action? Changed;

    /// <summary>Tiles a computation needs and how many are already cached.</summary>
    public (int Tiles, int Cached) Estimate(double lat, double lon, TerrainHorizonOptions o)
    {
        var tiles = TerrainHorizon.PlanTiles(lat, lon, TerrainHorizon.PlanBands(lat, o));
        return (tiles.Count, tiles.Count(t => File.Exists(Source.CachePath(t.Z, t.X, t.Y))));
    }

    /// <summary>True when the result is for the observer's current place (to ~10 m).</summary>
    public bool ResultIsForCurrentSite =>
        Result is { } r && Math.Abs(r.Latitude - _astro.Location.Latitude) < 1e-4 && Math.Abs(r.Longitude - _astro.Location.Longitude) < 1e-4;

    public async Task<TerrainHorizonResult?> ComputeAsync(TerrainHorizonOptions o)
    {
        if (Busy) throw new InvalidOperationException("A horizon computation is already running.");
        var loc = _astro.Location;
        Busy = true; Error = null; Result = null; Progress = null;
        _cts = new CancellationTokenSource();
        int before = Source.Downloaded;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Changed?.Invoke();
        try
        {
            var progress = new Progress<TerrainHorizonProgress>(p => { Progress = p; Changed?.Invoke(); });
            Result = await TerrainHorizon.ComputeAsync(loc.Latitude, loc.Longitude, o, Source, progress, _cts.Token);
            return Result;
        }
        catch (OperationCanceledException) { Error = "Cancelled."; return null; }
        catch (HttpRequestException ex) { Error = "Could not download elevation tiles (" + ex.Message + "). Tiles already cached are kept; try again when online."; AppLog.Error("TerrainService", ex); return null; }
        catch (Exception ex) { Error = ex.Message; AppLog.Error("TerrainService", ex); return null; }
        finally
        {
            Elapsed = sw.Elapsed;
            Downloaded = Source.Downloaded - before;
            Busy = false;
            _cts.Dispose(); _cts = null;
            Changed?.Invoke();
        }
    }

    public void Cancel() => _cts?.Cancel();

    /// <summary>Save the computed horizon as the current site's profile. Measured sources already on the site's profile
    /// (the first one included) stay on top of the new terrain skyline; returns what was kept, as text for the message
    /// (<see cref="HorizonSources.KeptText"/>, and where a replaced survey was set aside, if one was): "" when nothing.</summary>
    public string Save()
    {
        if (Result == null) throw new InvalidOperationException("Nothing computed yet.");
        if (!ResultIsForCurrentSite) throw new InvalidOperationException("The computed horizon is for another place; compute it again here.");
        var terrain = Result.Profile.WithSource(Result.SourceText(DateTime.UtcNow));
        IReadOnlyList<HorizonLayer> kept = Array.Empty<HorizonLayer>();
        var profile = _astro.Horizon is { } current ? current.WithBase(terrain, out kept) : terrain;
        string? aside = _places.SetHorizon(profile);
        return HorizonSources.KeptText(kept) + (aside != null ? " " + aside : "");
    }

    /// <summary>Size of the tile cache (files, bytes).</summary>
    public static (int Files, long Bytes) CacheSize()
    {
        try
        {
            if (!Directory.Exists(CacheDir)) return (0, 0);
            var files = new DirectoryInfo(CacheDir).EnumerateFiles("*.png", SearchOption.AllDirectories).ToList();
            return (files.Count, files.Sum(f => f.Length));
        }
        catch (IOException) { return (0, 0); }
    }

    public static void ClearCache()
    {
        try { if (Directory.Exists(CacheDir)) Directory.Delete(CacheDir, recursive: true); }
        catch (IOException ex) { AppLog.Error("TerrainService.ClearCache", ex); }
    }
}
