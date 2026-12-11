using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace AstroTool.Core.Sky;

/// <summary>
/// One sky-survey cutout: HiPS survey id, centre (J2000 degrees), field of view across (degrees) and the square image
/// size in pixels. Always a TAN (gnomonic) projection with north up and east left.
/// </summary>
public sealed record SurveyRequest(string HipsId, double RaDeg, double DecDeg, double FovDeg, int SizePx)
{
    public double FovArcmin => FovDeg * 60;

    /// <summary>"30′ across" / "1.5° across".</summary>
    public string FovText => FovDeg < 1
        ? string.Create(CultureInfo.InvariantCulture, $"{FovArcmin:0}′ across")
        : string.Create(CultureInfo.InvariantCulture, $"{FovDeg:0.#}° across");
}

public enum SurveyImageStatus
{
    /// <summary>Fetched now and cached.</summary>
    Downloaded,
    /// <summary>From the on-device cache (no network used).</summary>
    FromCache,
    /// <summary>Not cached, and offline or the server could not be reached.</summary>
    NeedsInternet,
    /// <summary>The server answered with an error or with something that is not a usable JPEG.</summary>
    Failed,
}

/// <summary>Outcome of <see cref="SurveyImageSource.GetAsync"/>: JPEG bytes when there is an image, else a short message.</summary>
public sealed record SurveyImageResult(SurveyImageStatus Status, byte[]? Jpeg, string? Message)
{
    public bool HasImage => Jpeg != null;
}

/// <summary>
/// Sky-survey photos of one patch of sky from the CDS hips2fits cutout service (DSS2 colour by default: all-sky; terms
/// and credit in DECISIONS.md 2026-12-09), cached on disk so a field is fetched once and can be shown offline later.
/// <para>Cache safety: files are named only from a hash of the request (never from object ids), live directly in the
/// cache directory given, and eviction or clean-up only ever deletes files whose names match this class's own patterns
/// in that one directory (no recursion; the directory itself is never deleted).</para>
/// </summary>
public sealed class SurveyImageSource
{
    public const string DefaultEndpoint = "https://alasky.cds.unistra.fr/hips-image-services/hips2fits";
    public const string Dss2Color = "CDS/P/DSS2/color";

    /// <summary>Credit line shown under every DSS2 colour image (STScI copyright notice: CC BY-NC-SA 4.0).</summary>
    public const string DssCredit =
        "Digitized Sky Survey (DSS2) – STScI/NASA; POSS-II plates © Caltech/Palomar, UK Schmidt plates © UK SERC/PPARC and AAO. " +
        "Coloured by CDS (CNRS/Unistra); cutout from CDS hips2fits. CC BY-NC-SA 4.0.";
    public const string DssLicenceUrl = "https://archive.stsci.edu/dss/copyright.html";

    /// <summary>800 px square: sharp on a ~350 CSS px sheet at device pixel ratio 2-3.5, typically 50-150 KB.</summary>
    public const int DefaultSizePx = 800;
    public const int MinSizePx = 64, MaxSizePx = 2048;
    public const long DefaultCacheCapBytes = 50L * 1024 * 1024;
    /// <summary>Responses larger than this are rejected (an 800 px JPEG of a dense star field is ~200 KB).</summary>
    public const int MaxResponseBytes = 2 * 1024 * 1024;

    public const double MinFovDeg = 10.0 / 60;
    public const double StarFovDeg = 12.0 / 60;
    public const double UnknownSizeFovDeg = 15.0 / 60;
    public const double MaxFovDeg = 3.0;
    public const double DeepSkyFovFactor = 1.6;

    private static readonly Regex CacheName = new("^survey-[0-9a-f]{32}\\.jpg$", RegexOptions.CultureInvariant);
    private static readonly Regex TempName = new("^survey-[0-9a-f]{32}\\.[0-9a-f]{32}\\.tmp$", RegexOptions.CultureInvariant);
    private static readonly Regex HipsIdChars = new("^[A-Za-z0-9/_.\\-]{1,100}$", RegexOptions.CultureInvariant);
    private static readonly TimeSpan StaleTemp = TimeSpan.FromHours(1);

    private readonly HttpClient _http;
    private readonly string _dir;
    private readonly string _endpoint;

    public long CacheCapBytes { get; }
    /// <summary>Per-request time limit (on top of the HttpClient's own).</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);
    public string CacheDirectory => _dir;

    public SurveyImageSource(HttpClient http, string cacheDirectory, long cacheCapBytes = DefaultCacheCapBytes,
        string endpoint = DefaultEndpoint)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentException.ThrowIfNullOrWhiteSpace(cacheDirectory);
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var u) || u.Scheme != Uri.UriSchemeHttps || u.Query.Length > 0)
            throw new ArgumentException("The survey endpoint must be an https URL without a query.", nameof(endpoint));
        if (cacheCapBytes <= 0) throw new ArgumentOutOfRangeException(nameof(cacheCapBytes));
        _http = http;
        _dir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(cacheDirectory));
        _endpoint = endpoint;
        CacheCapBytes = cacheCapBytes;
    }

    // ---------- what to ask for ----------

    /// <summary>Field of view for a deep-sky object of major axis <paramref name="majorArcmin"/>: 1.6× it, 10′ to 3°.</summary>
    public static double FovForDeepSky(double majorArcmin) =>
        double.IsFinite(majorArcmin) && majorArcmin > 0
            ? Math.Clamp(majorArcmin * DeepSkyFovFactor / 60, MinFovDeg, MaxFovDeg)
            : UnknownSizeFovDeg;

    /// <summary>
    /// Field of view for a star of magnitude <paramref name="vMag"/>: 12′ for V 3.5 and fainter, wider for brighter
    /// stars (×10^(0.2 (3.5 − V)), up to 3°). On the survey plates a bright star is a saturated disc that grows with
    /// its brightness (Altair's is wider than 12′, Sirius's about 27′): a 12′ cutout of it showed only the disc's
    /// flat colour or noise (Vega, Arcturus, Sirius, Altair; Tier 2 checks 2026-12-11). Vega gets 1°, Sirius about 2°.
    /// </summary>
    public static double FovForStar(double vMag) =>
        double.IsFinite(vMag) && vMag < BrightStarMag
            ? Math.Min(StarFovDeg * Math.Pow(10, 0.2 * (BrightStarMag - vMag)), MaxFovDeg)
            : StarFovDeg;

    /// <summary>Stars brighter than this get a wider survey field (<see cref="FovForStar"/>).</summary>
    public const double BrightStarMag = 3.5;

    /// <summary>
    /// The DSS2 colour cutout for a catalogue star ("hip:32349") or deep-sky object ("M31", "NGC 7000"); null for
    /// anything else (planets, the Moon: they move, a survey plate shows the wrong field). Stars use the catalogue's
    /// J2000-epoch position, close to the plates' own epochs.
    /// </summary>
    public static SurveyRequest? ForObject(string? id, int sizePx = DefaultSizePx)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (SkyCatalog.Star(id) is { } s) return new SurveyRequest(Dss2Color, s.RaDeg, s.DecDeg, FovForStar(s.VMag), sizePx);
        if (FaintStars.Find(id) is { } f) return new SurveyRequest(Dss2Color, f.RaDeg, f.DecDeg, StarFovDeg, sizePx);
        if (SkyCatalog.DeepSky(id) is { } d) return new SurveyRequest(Dss2Color, d.RaDeg, d.DecDeg, FovForDeepSky(d.MajorArcmin), sizePx);
        return null;
    }

    /// <summary>Clamp and normalise a request (RA into [0, 360), Dec, fov and size into range); throws on a bad survey id.</summary>
    public static SurveyRequest Normalize(SurveyRequest r)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (r.HipsId is null || !HipsIdChars.IsMatch(r.HipsId) || r.HipsId.Contains(".."))
            throw new ArgumentException("Bad HiPS survey id.", nameof(r));
        if (!double.IsFinite(r.RaDeg) || !double.IsFinite(r.DecDeg)) throw new ArgumentException("Bad coordinates.", nameof(r));
        double ra = Math.Round(r.RaDeg % 360, 6); if (ra < 0) ra += 360; if (ra >= 360) ra -= 360;
        double dec = Math.Round(Math.Clamp(r.DecDeg, -90, 90), 6);
        double fov = double.IsFinite(r.FovDeg) && r.FovDeg > 0 ? Math.Clamp(r.FovDeg, MinFovDeg, MaxFovDeg) : UnknownSizeFovDeg;
        int size = Math.Clamp(r.SizePx, MinSizePx, MaxSizePx);
        return new SurveyRequest(r.HipsId, ra, dec, Math.Round(fov, 6), size);
    }

    /// <summary>The hips2fits URL for a request (normalised first). Always https, TAN projection, JPEG.</summary>
    public string BuildUrl(SurveyRequest request)
    {
        var r = Normalize(request);
        var c = CultureInfo.InvariantCulture;
        return _endpoint +
            "?hips=" + Uri.EscapeDataString(r.HipsId) +
            "&ra=" + r.RaDeg.ToString("0.######", c) +
            "&dec=" + r.DecDeg.ToString("0.######", c) +
            "&fov=" + r.FovDeg.ToString("0.######", c) +
            "&width=" + r.SizePx.ToString(c) + "&height=" + r.SizePx.ToString(c) +
            "&projection=TAN&format=jpg";
    }

    // ---------- cache ----------

    /// <summary>Cache file for a request: "survey-" + 32 hex digits of SHA-256 of the URL + ".jpg", directly in the cache directory.</summary>
    public string CachePath(SurveyRequest request)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(BuildUrl(request)));
        var path = Path.Combine(_dir, "survey-" + Convert.ToHexStringLower(hash)[..32] + ".jpg");
        if (!string.Equals(Path.GetDirectoryName(path), _dir, StringComparison.Ordinal))
            throw new InvalidOperationException("Cache path escaped the cache directory."); // cannot happen: name is hex
        return path;
    }

    public bool IsCached(SurveyRequest request)
    {
        try { return File.Exists(CachePath(request)); }
        catch (ArgumentException) { return false; }
    }

    /// <summary>Total bytes of this class's cached images.</summary>
    public long CacheBytes() => OwnFiles().Where(f => CacheName.IsMatch(f.Name)).Sum(f => f.Length);

    /// <summary>
    /// A JPEG: starts with SOI + a marker (FF D8 FF) and has the EOI marker (FF D9) in its last 16 bytes, so a
    /// truncated download or cache file is caught.
    /// </summary>
    public static bool IsJpeg(ReadOnlySpan<byte> b)
    {
        if (b.Length < 32 || b[0] != 0xFF || b[1] != 0xD8 || b[2] != 0xFF) return false;
        var tail = b[Math.Max(3, b.Length - 16)..];
        for (int i = tail.Length - 2; i >= 0; i--)
            if (tail[i] == 0xFF && tail[i + 1] == 0xD9) return true;
        return false;
    }

    // ---------- fetching ----------

    /// <summary>
    /// The image for <paramref name="request"/>: from the cache when it holds a valid copy (no network), otherwise
    /// downloaded when <paramref name="online"/>. Never throws for network or server problems (they come back as
    /// <see cref="SurveyImageStatus.NeedsInternet"/> or <see cref="SurveyImageStatus.Failed"/>); throws
    /// <see cref="OperationCanceledException"/> only when <paramref name="ct"/> is cancelled.
    /// </summary>
    public async Task<SurveyImageResult> GetAsync(SurveyRequest request, bool online = true, CancellationToken ct = default)
    {
        var r = Normalize(request);
        var path = CachePath(r);

        var cached = await ReadCacheAsync(path, ct);
        if (cached != null)
        {
            Touch(path);
            return new SurveyImageResult(SurveyImageStatus.FromCache, cached, null);
        }
        if (!online)
            return new SurveyImageResult(SurveyImageStatus.NeedsInternet, null, "Needs internet: this photo hasn't been downloaded yet.");

        byte[]? bytes;
        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(Timeout);
            using var msg = new HttpRequestMessage(HttpMethod.Get, BuildUrl(r));
            using var resp = await _http.SendAsync(msg, HttpCompletionOption.ResponseHeadersRead, limit.Token);
            if (!resp.IsSuccessStatusCode)
                return new SurveyImageResult(SurveyImageStatus.Failed, null, $"The survey server answered {(int)resp.StatusCode}; try again later.");
            if (resp.Content.Headers.ContentLength is long len && len > MaxResponseBytes)
                return TooLarge();
            await using var stream = await resp.Content.ReadAsStreamAsync(limit.Token);
            bytes = await ReadCappedAsync(stream, MaxResponseBytes, limit.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new SurveyImageResult(SurveyImageStatus.NeedsInternet, null, "The survey server didn't answer in time; check the internet connection.");
        }
        catch (HttpRequestException)
        {
            return new SurveyImageResult(SurveyImageStatus.NeedsInternet, null, "Couldn't reach the survey server; check the internet connection.");
        }
        catch (IOException)
        {
            return new SurveyImageResult(SurveyImageStatus.NeedsInternet, null, "The download was interrupted; try again.");
        }

        if (bytes == null) return TooLarge();
        if (!IsJpeg(bytes))
            return new SurveyImageResult(SurveyImageStatus.Failed, null, "The survey server sent something that isn't a photo; try again later.");

        await WriteCacheAsync(path, bytes);
        Evict(keep: path);
        return new SurveyImageResult(SurveyImageStatus.Downloaded, bytes, null);
    }

    private static SurveyImageResult TooLarge() =>
        new(SurveyImageStatus.Failed, null, "The survey server sent an unexpectedly large file; it was not kept.");

    private static async Task<byte[]?> ReadCappedAsync(Stream s, int cap, CancellationToken ct)
    {
        using var ms = new MemoryStream();
        var buf = new byte[16 * 1024];
        int n;
        while ((n = await s.ReadAsync(buf, ct)) > 0)
        {
            if (ms.Length + n > cap) return null;
            ms.Write(buf, 0, n);
        }
        return ms.ToArray();
    }

    /// <summary>Valid cached bytes, or null. An unreadable, oversized or non-JPEG cache file (ours, by name) is deleted.</summary>
    private async Task<byte[]?> ReadCacheAsync(string path, CancellationToken ct)
    {
        try
        {
            var fi = new FileInfo(path);
            if (!fi.Exists || (fi.Attributes & FileAttributes.ReparsePoint) != 0) return null;
            if (fi.Length <= MaxResponseBytes)
            {
                var b = await File.ReadAllBytesAsync(path, ct);
                if (IsJpeg(b)) return b;
            }
            TryDeleteOwn(fi); // corrupt: drop it so it is fetched again
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return null;
    }

    private static void Touch(string path)
    {
        try { File.SetLastWriteTimeUtc(path, DateTime.UtcNow); } // LRU stamp (access times are unreliable on Android)
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private async Task WriteCacheAsync(string path, byte[] bytes)
    {
        string? tmp = null;
        try
        {
            Directory.CreateDirectory(_dir);
            tmp = Path.Combine(_dir, Path.GetFileNameWithoutExtension(path) + "." + Guid.NewGuid().ToString("N") + ".tmp");
            await File.WriteAllBytesAsync(tmp, bytes);
            File.Move(tmp, path, overwrite: true);
            tmp = null;
        }
        catch (IOException) { } // the cache is best effort
        catch (UnauthorizedAccessException) { }
        finally
        {
            if (tmp != null) TryDeleteOwn(new FileInfo(tmp));
        }
    }

    /// <summary>
    /// Keep the cache under <see cref="CacheCapBytes"/> by deleting the least recently used images (never
    /// <paramref name="keep"/>), and remove this class's own temp files older than an hour.
    /// </summary>
    public void Evict(string? keep = null)
    {
        var files = OwnFiles();
        var now = DateTime.UtcNow;
        foreach (var f in files.Where(f => TempName.IsMatch(f.Name) && now - f.LastWriteTimeUtc > StaleTemp))
            TryDeleteOwn(f);

        var images = files.Where(f => CacheName.IsMatch(f.Name)).OrderBy(f => f.LastWriteTimeUtc).ToList();
        long total = images.Sum(f => f.Length);
        foreach (var f in images)
        {
            if (total <= CacheCapBytes) break;
            if (keep != null && string.Equals(f.FullName, keep, StringComparison.Ordinal)) continue;
            long length = f.Length; // before deleting: FileInfo.Length throws once the file is gone
            if (TryDeleteOwn(f)) total -= length;
        }
    }

    /// <summary>Plain files directly in the cache directory whose names match this class's patterns.</summary>
    private List<FileInfo> OwnFiles()
    {
        try
        {
            var dir = new DirectoryInfo(_dir);
            if (!dir.Exists) return [];
            return dir.EnumerateFiles("survey-*", SearchOption.TopDirectoryOnly)
                .Where(IsOwn)
                .ToList();
        }
        catch (IOException) { return []; }
        catch (UnauthorizedAccessException) { return []; }
    }

    private bool IsOwn(FileInfo f) =>
        (CacheName.IsMatch(f.Name) || TempName.IsMatch(f.Name)) &&
        (f.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Directory)) == 0 &&
        string.Equals(Path.GetDirectoryName(f.FullName), _dir, StringComparison.Ordinal);

    /// <summary>Deletes <paramref name="f"/> only if it is one of this class's own files; true when deleted.</summary>
    private bool TryDeleteOwn(FileInfo f)
    {
        try
        {
            f.Refresh();
            if (!f.Exists || !IsOwn(f)) return false;
            f.Delete();
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }
}
