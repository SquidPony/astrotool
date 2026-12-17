using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace AstroTool.Core.Sky;

/// <summary>Outcome of <see cref="DeepLookImageSource.GetAsync"/>: the picture's bytes and type, or a short message.</summary>
public sealed record LookImageResult(SurveyImageStatus Status, byte[]? Bytes, string? MimeType, string? Message)
{
    public bool HasImage => Bytes != null;
}

/// <summary>
/// The famous pictures of <see cref="FamousDeepLooks"/>, downloaded only when the user asks and cached on disk so a
/// picture is fetched once and can be shown offline later. Built like <see cref="SurveyImageSource"/>, with its own
/// file names and directory.
/// <para>Network safety: https only, and only from the exact hosts allowed (<see cref="FamousDeepLooks.ImageHosts"/>);
/// a redirect is followed only to the same host (the HttpClient given should not follow redirects itself; if it does,
/// a response from another host is refused); the answer must be a JPEG or PNG (by its bytes, matching the URL's
/// extension) of at most <see cref="MaxResponseBytes"/>.</para>
/// <para>Cache safety: files are named "look-" + a hash of the URL (never from ids or server data), live directly in the
/// cache directory given, and are written to a temp file first and then moved into place. Eviction and clean-up only
/// ever delete files whose names match this class's own patterns in that one directory (no recursion; the directory
/// itself is never deleted).</para>
/// </summary>
public sealed class DeepLookImageSource
{
    /// <summary>
    /// Largest picture accepted. The list's largest is Roman's Milky Way core, 6.0 MB (its smallest full-frame JPEG);
    /// the next are ~3.6 MB.
    /// </summary>
    public const int MaxResponseBytes = 8 * 1024 * 1024;
    /// <summary>Room for every picture in the list (~49 MB) nearly twice over.</summary>
    public const long DefaultCacheCapBytes = 96L * 1024 * 1024;
    public const int MaxRedirects = 3;

    private static readonly Regex CacheName = new("^look-[0-9a-f]{32}\\.(jpg|png)$", RegexOptions.CultureInvariant);
    private static readonly Regex TempName = new("^look-[0-9a-f]{32}\\.[0-9a-f]{32}\\.tmp$", RegexOptions.CultureInvariant);
    private static readonly TimeSpan StaleTemp = TimeSpan.FromHours(1);

    private readonly HttpClient _http;
    private readonly string _dir;
    private readonly HashSet<string> _hosts;

    public long CacheCapBytes { get; }
    /// <summary>Per-picture time limit (on top of the HttpClient's own): a 3 to 6 MB picture on a slow phone link.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(90);
    public string CacheDirectory => _dir;
    public IReadOnlyCollection<string> AllowedHosts => _hosts;

    public DeepLookImageSource(HttpClient http, string cacheDirectory, long cacheCapBytes = DefaultCacheCapBytes,
        IEnumerable<string>? allowedHosts = null)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentException.ThrowIfNullOrWhiteSpace(cacheDirectory);
        if (cacheCapBytes <= 0) throw new ArgumentOutOfRangeException(nameof(cacheCapBytes));
        _http = http;
        _dir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(cacheDirectory));
        _hosts = new HashSet<string>(allowedHosts ?? FamousDeepLooks.ImageHosts, StringComparer.OrdinalIgnoreCase);
        if (_hosts.Count == 0 || _hosts.Any(h => string.IsNullOrWhiteSpace(h) || h.Contains('/') || h.Contains(':')))
            throw new ArgumentException("Allowed hosts must be bare host names.", nameof(allowedHosts));
        CacheCapBytes = cacheCapBytes;
    }

    // ---------- what may be fetched ----------

    /// <summary>
    /// The picture's kind from its URL ("jpg" or "png"), or null when the URL may not be fetched: not absolute, not
    /// https, a port other than 443, user info, a host not exactly on the list, or a path not ending .jpg/.jpeg/.png.
    /// </summary>
    public string? KindOf(string? url)
    {
        if (url is null || !Uri.TryCreate(url, UriKind.Absolute, out var u)) return null;
        if (u.Scheme != Uri.UriSchemeHttps || !u.IsDefaultPort || u.UserInfo.Length > 0) return null;
        if (!_hosts.Contains(u.IdnHost)) return null;
        var path = u.AbsolutePath;
        if (path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)) return "jpg";
        if (path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return "png";
        return null;
    }

    public bool IsAllowed(string? url) => KindOf(url) != null;

    // ---------- cache ----------

    /// <summary>
    /// Cache file for a picture URL: "look-" + 32 hex digits of SHA-256 of the URL + ".jpg" or ".png", directly in the
    /// cache directory. Throws <see cref="ArgumentException"/> for a URL that may not be fetched.
    /// </summary>
    public string CachePath(string url)
    {
        var kind = KindOf(url) ?? throw new ArgumentException("Not an allowed picture URL.", nameof(url));
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(url));
        var path = Path.Combine(_dir, "look-" + Convert.ToHexStringLower(hash)[..32] + "." + kind);
        if (!string.Equals(Path.GetDirectoryName(path), _dir, StringComparison.Ordinal))
            throw new InvalidOperationException("Cache path escaped the cache directory."); // cannot happen: name is hex
        return path;
    }

    public bool IsCached(string url)
    {
        try { return File.Exists(CachePath(url)); }
        catch (ArgumentException) { return false; }
    }

    /// <summary>Total bytes of this class's cached pictures.</summary>
    public long CacheBytes() => OwnFiles().Where(f => CacheName.IsMatch(f.Name)).Sum(f => f.Length);

    /// <summary>A PNG: the 8-byte signature and the IEND chunk at the very end (so a truncated file is caught).</summary>
    public static bool IsPng(ReadOnlySpan<byte> b)
    {
        ReadOnlySpan<byte> sig = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        ReadOnlySpan<byte> iend = [0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82];
        return b.Length >= 45 && b[..8].SequenceEqual(sig) && b[^8..].SequenceEqual(iend);
    }

    private static bool IsKind(string kind, ReadOnlySpan<byte> b) =>
        kind == "png" ? IsPng(b) : SurveyImageSource.IsJpeg(b);

    private static string Mime(string kind) => kind == "png" ? "image/png" : "image/jpeg";

    // ---------- fetching ----------

    /// <summary>
    /// The picture at <paramref name="url"/>: from the cache when it holds a valid copy (no network), otherwise
    /// downloaded when <paramref name="online"/>. Never throws for network or server problems (they come back as
    /// <see cref="SurveyImageStatus.NeedsInternet"/> or <see cref="SurveyImageStatus.Failed"/>), nor for a URL that may
    /// not be fetched (Failed, nothing sent); throws <see cref="OperationCanceledException"/> only when
    /// <paramref name="ct"/> is cancelled.
    /// </summary>
    public async Task<LookImageResult> GetAsync(string url, bool online = true, CancellationToken ct = default)
    {
        var kind = KindOf(url);
        if (kind is null) return Fail("This picture's address isn't on the list of allowed sites; it was not downloaded.");
        var path = CachePath(url);

        var cached = await ReadCacheAsync(path, kind, ct);
        if (cached != null)
        {
            Touch(path);
            return new LookImageResult(SurveyImageStatus.FromCache, cached, Mime(kind), null);
        }
        if (!online)
            return new LookImageResult(SurveyImageStatus.NeedsInternet, null, null, "Needs internet: this picture hasn't been downloaded yet.");

        byte[]? bytes;
        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(Timeout);
            var target = new Uri(url);
            var host = target.IdnHost;
            for (int hop = 0; ; hop++)
            {
                using var msg = new HttpRequestMessage(HttpMethod.Get, target);
                using var resp = await _http.SendAsync(msg, HttpCompletionOption.ResponseHeadersRead, limit.Token);
                // A client that followed a redirect by itself: refuse anything that came from elsewhere.
                var answered = resp.RequestMessage?.RequestUri;
                if (answered != null && (answered.Scheme != Uri.UriSchemeHttps || !string.Equals(answered.IdnHost, host, StringComparison.OrdinalIgnoreCase)))
                    return Fail("The picture's server sent it on to another site; it was not downloaded.");
                int code = (int)resp.StatusCode;
                if (code is 301 or 302 or 303 or 307 or 308)
                {
                    var loc = resp.Headers.Location;
                    if (loc is null || hop >= MaxRedirects) return Fail("The picture's server kept redirecting; try again later.");
                    var next = loc.IsAbsoluteUri ? loc : new Uri(target, loc);
                    if (next.Scheme != Uri.UriSchemeHttps || !next.IsDefaultPort || next.UserInfo.Length > 0 ||
                        !string.Equals(next.IdnHost, host, StringComparison.OrdinalIgnoreCase))
                        return Fail("The picture's server sent it on to another site; it was not downloaded.");
                    target = next;
                    continue;
                }
                if (!resp.IsSuccessStatusCode)
                    return Fail($"The picture's server answered {code}; try again later.");
                var type = resp.Content.Headers.ContentType?.MediaType;
                if (type != null && !string.Equals(type, Mime(kind), StringComparison.OrdinalIgnoreCase))
                    return Fail("The server sent something that isn't the picture; it was not kept.");
                if (resp.Content.Headers.ContentLength is long len && len > MaxResponseBytes)
                    return TooLarge();
                await using var stream = await resp.Content.ReadAsStreamAsync(limit.Token);
                bytes = await ReadCappedAsync(stream, MaxResponseBytes, limit.Token);
                break;
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new LookImageResult(SurveyImageStatus.NeedsInternet, null, null, "The picture's server didn't answer in time; check the internet connection.");
        }
        catch (HttpRequestException)
        {
            return new LookImageResult(SurveyImageStatus.NeedsInternet, null, null, "Couldn't reach the picture's server; check the internet connection.");
        }
        catch (IOException)
        {
            return new LookImageResult(SurveyImageStatus.NeedsInternet, null, null, "The download was interrupted; try again.");
        }

        if (bytes == null) return TooLarge();
        if (!IsKind(kind, bytes))
            return Fail("The server sent something that isn't the picture; it was not kept.");

        await WriteCacheAsync(path, bytes);
        Evict(keep: path);
        return new LookImageResult(SurveyImageStatus.Downloaded, bytes, Mime(kind), null);
    }

    private static LookImageResult Fail(string message) => new(SurveyImageStatus.Failed, null, null, message);

    private static LookImageResult TooLarge() => Fail("The server sent an unexpectedly large file; it was not kept.");

    private static async Task<byte[]?> ReadCappedAsync(Stream s, int cap, CancellationToken ct)
    {
        using var ms = new MemoryStream();
        var buf = new byte[64 * 1024];
        int n;
        while ((n = await s.ReadAsync(buf, ct)) > 0)
        {
            if (ms.Length + n > cap) return null;
            ms.Write(buf, 0, n);
        }
        return ms.ToArray();
    }

    /// <summary>Valid cached bytes, or null. An unreadable, oversized or wrong-type cache file (ours, by name) is deleted.</summary>
    private async Task<byte[]?> ReadCacheAsync(string path, string kind, CancellationToken ct)
    {
        try
        {
            var fi = new FileInfo(path);
            if (!fi.Exists || (fi.Attributes & FileAttributes.ReparsePoint) != 0) return null;
            if (fi.Length <= MaxResponseBytes)
            {
                var b = await File.ReadAllBytesAsync(path, ct);
                if (IsKind(kind, b)) return b;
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
            var name = Path.GetFileName(path);
            tmp = Path.Combine(_dir, name[..name.IndexOf('.')] + "." + Guid.NewGuid().ToString("N") + ".tmp");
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
    /// Keep the cache under <see cref="CacheCapBytes"/> by deleting the least recently used pictures (never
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
            return dir.EnumerateFiles("look-*", SearchOption.TopDirectoryOnly).Where(IsOwn).ToList();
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
