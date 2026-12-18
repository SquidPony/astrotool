using System.Net;
using AstroTool.Core.Sky;
using Xunit;

namespace AstroTool.Core.Tests;

/// <summary>
/// The famous pictures' download and cache (<see cref="DeepLookImageSource"/>): no real network (a fake handler), a
/// fresh temp directory per test with a sibling directory and decoy files that must never be touched.
/// </summary>
public sealed class DeepLookImageTests : IDisposable
{
    private readonly string _root;
    private readonly string _cache;
    private readonly string _sibling;

    private const string Url = "https://cdn.esahubble.org/archives/images/screen/heic0406a.jpg";
    private const string Url2 = "https://cdn.esawebb.org/archives/images/publicationjpg/weic2209a.jpg";

    public DeepLookImageTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "astrotool-looks-tests-" + Guid.NewGuid().ToString("N"));
        _cache = Path.Combine(_root, "looks");
        _sibling = Path.Combine(_root, "survey");
        Directory.CreateDirectory(_cache);
        Directory.CreateDirectory(_sibling);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

    // ---------- helpers ----------

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Calls;
        public List<Uri> Uris { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls);
            Uris.Add(request.RequestUri!);
            return Task.FromResult(respond(request));
        }
    }

    private static byte[] Jpeg(int size = 1000, byte fill = 0x11)
    {
        var b = new byte[size];
        Array.Fill(b, fill);
        b[0] = 0xFF; b[1] = 0xD8; b[2] = 0xFF; b[3] = 0xE0;
        b[^2] = 0xFF; b[^1] = 0xD9;
        return b;
    }

    private static byte[] Png(int size = 1000)
    {
        var b = new byte[size];
        byte[] sig = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        byte[] iend = [0, 0, 0, 0, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82];
        sig.CopyTo(b, 0);
        iend.CopyTo(b, size - iend.Length);
        return b;
    }

    private static HttpResponseMessage Ok(byte[] body, string? type = "image/jpeg")
    {
        var r = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) };
        if (type != null) r.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(type);
        return r;
    }

    private static HttpResponseMessage Redirect(string location, HttpStatusCode code = HttpStatusCode.Found)
    {
        var r = new HttpResponseMessage(code);
        r.Headers.Location = new Uri(location, UriKind.RelativeOrAbsolute);
        return r;
    }

    private (DeepLookImageSource Source, FakeHandler Handler) Make(Func<HttpRequestMessage, HttpResponseMessage> respond, long cap = 1_000_000)
    {
        var h = new FakeHandler(respond);
        return (new DeepLookImageSource(new HttpClient(h), _cache, cap), h);
    }

    private string Decoy(string dir, string name, string text = "keep me")
    {
        var p = Path.Combine(dir, name);
        File.WriteAllText(p, text);
        return p;
    }

    // ---------- what may be fetched ----------

    [Theory]
    [InlineData("https://cdn.esahubble.org/archives/images/screen/x.jpg", "jpg")]
    [InlineData("https://CDN.ESAWEBB.ORG/archives/images/screen/x.JPEG", "jpg")]
    [InlineData("https://stsci-opo.org/STScI-01M8XXBV6589HK6PDE6W0Q163B.jpg", "jpg")] // STScI's outreach image host (Roman)
    [InlineData("https://www.stsci-opo.org/STScI-x.jpg", null)]                       // not exactly the allowed host
    [InlineData("https://stsci-opo.org.evil.example/STScI-x.jpg", null)]
    [InlineData("https://www.stsci.edu/contents/media/images/01M8PNH1R695ME1QFH6XFKF164", null)] // the page, not a picture
    [InlineData("http://stsci-opo.org/STScI-x.jpg", null)]                            // not https
    [InlineData("https://stsci-opo.org/STScI-x.tif", null)]                           // the 2 GB print files are never fetched
    [InlineData("https://cdn.eso.org/images/large/eso1907a.png", "png")]
    [InlineData("https://cdn.eso.org:443/images/large/eso1907a.jpg", "jpg")]
    [InlineData("http://cdn.esahubble.org/archives/images/screen/x.jpg", null)]       // not https
    [InlineData("https://esahubble.org/images/heic0406a/", null)]                     // the page, not the CDN; and not a picture
    [InlineData("https://esahubble.org/archives/images/screen/x.jpg", null)]          // not exactly the allowed host
    [InlineData("https://cdn.esahubble.org.evil.example/x.jpg", null)]
    [InlineData("https://evil.example/cdn.esahubble.org/x.jpg", null)]
    [InlineData("https://cdn.esahubble.org:8443/x.jpg", null)]                        // another port
    [InlineData("https://user@cdn.esahubble.org/x.jpg", null)]                        // user info
    [InlineData("https://cdn.esahubble.org/x.gif", null)]
    [InlineData("https://cdn.esahubble.org/x.jpg.html", null)]
    [InlineData("https://cdn.esahubble.org/", null)]
    [InlineData("file:///C:/Windows/win.ini", null)]
    [InlineData("/archives/images/screen/x.jpg", null)]
    [InlineData("", null)]
    public void Only_https_pictures_on_the_allowed_hosts(string url, string? kind)
    {
        var (src, _) = Make(_ => Ok(Jpeg()));
        Assert.Equal(kind, src.KindOf(url));
        Assert.Equal(kind != null, src.IsAllowed(url));
    }

    [Fact]
    public void Allowed_hosts_are_the_lists_three_by_default_and_must_be_bare_names()
    {
        var (src, _) = Make(_ => Ok(Jpeg()));
        Assert.Equal(["cdn.esahubble.org", "cdn.esawebb.org", "cdn.eso.org", "stsci-opo.org"], src.AllowedHosts.Order());
        Assert.Throws<ArgumentException>(() => new DeepLookImageSource(new HttpClient(), _cache, allowedHosts: ["https://cdn.eso.org"]));
        Assert.Throws<ArgumentException>(() => new DeepLookImageSource(new HttpClient(), _cache, allowedHosts: []));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DeepLookImageSource(new HttpClient(), _cache, 0));
    }

    [Fact]
    public async Task A_disallowed_url_is_refused_without_any_request()
    {
        var (src, h) = Make(_ => Ok(Jpeg()));
        var r = await src.GetAsync("https://evil.example/x.jpg");
        Assert.Equal(SurveyImageStatus.Failed, r.Status);
        Assert.Null(r.Bytes);
        Assert.Equal(0, h.Calls);
        Assert.Throws<ArgumentException>(() => src.CachePath("https://evil.example/x.jpg"));
        Assert.False(src.IsCached("https://evil.example/x.jpg"));
        Assert.Empty(Directory.GetFiles(_cache));
    }

    // ---------- cache naming ----------

    [Fact]
    public void Cache_files_are_named_from_a_hash_of_the_url_directly_in_the_cache_directory()
    {
        var (src, _) = Make(_ => Ok(Jpeg()));
        var p = src.CachePath(Url);
        Assert.Equal(Path.GetFullPath(_cache), Path.GetDirectoryName(p));
        Assert.Matches("^look-[0-9a-f]{32}\\.jpg$", Path.GetFileName(p));
        Assert.Equal(p, src.CachePath(Url));
        Assert.NotEqual(p, src.CachePath(Url2));
        Assert.Matches("^look-[0-9a-f]{32}\\.png$", Path.GetFileName(src.CachePath("https://cdn.eso.org/images/x.png")));
        // Every entry of the list gets its own file.
        var names = FamousDeepLooks.All.Select(l => src.CachePath(l.ImageUrl)).ToList();
        Assert.Equal(names.Count, names.Distinct().Count());
    }

    // ---------- fetching ----------

    [Fact]
    public async Task Downloads_once_then_serves_from_the_cache()
    {
        var body = Jpeg(5000);
        var (src, h) = Make(_ => Ok(body));
        Assert.False(src.IsCached(Url));
        var r = await src.GetAsync(Url);
        Assert.Equal(SurveyImageStatus.Downloaded, r.Status);
        Assert.Equal(body, r.Bytes);
        Assert.Equal("image/jpeg", r.MimeType);
        Assert.True(src.IsCached(Url));
        Assert.Equal(body, File.ReadAllBytes(src.CachePath(Url)));
        var again = await src.GetAsync(Url);
        Assert.Equal(SurveyImageStatus.FromCache, again.Status);
        Assert.Equal(body, again.Bytes);
        Assert.Equal(1, h.Calls);
        Assert.Equal(new Uri(Url), h.Uris[0]);
        Assert.Empty(Directory.GetFiles(_cache, "*.tmp"));
    }

    [Fact]
    public async Task Png_pictures_are_kept_as_png()
    {
        const string png = "https://cdn.eso.org/images/large/x.png";
        var (src, _) = Make(_ => Ok(Png(), "image/png"));
        var r = await src.GetAsync(png);
        Assert.Equal(SurveyImageStatus.Downloaded, r.Status);
        Assert.Equal("image/png", r.MimeType);
        Assert.EndsWith(".png", src.CachePath(png));
    }

    [Fact]
    public async Task Offline_without_a_copy_needs_internet_and_sends_nothing()
    {
        var (src, h) = Make(_ => Ok(Jpeg()));
        var r = await src.GetAsync(Url, online: false);
        Assert.Equal(SurveyImageStatus.NeedsInternet, r.Status);
        Assert.Contains("internet", r.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, h.Calls);
    }

    [Fact]
    public async Task Offline_with_a_copy_shows_the_copy()
    {
        var (src, h) = Make(_ => Ok(Jpeg(3000)));
        await src.GetAsync(Url);
        var r = await src.GetAsync(Url, online: false);
        Assert.Equal(SurveyImageStatus.FromCache, r.Status);
        Assert.NotNull(r.Bytes);
        Assert.Equal(1, h.Calls);
    }

    [Fact]
    public async Task Oversized_by_header_is_refused_and_not_cached()
    {
        var (src, _) = Make(_ => Ok(Jpeg(DeepLookImageSource.MaxResponseBytes + 1)));
        var r = await src.GetAsync(Url);
        Assert.Equal(SurveyImageStatus.Failed, r.Status);
        Assert.Contains("large", r.Message);
        Assert.Empty(Directory.GetFiles(_cache));
    }

    [Fact]
    public async Task Oversized_without_a_length_header_is_cut_off()
    {
        var big = Jpeg(DeepLookImageSource.MaxResponseBytes + 10);
        var (src, _) = Make(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new NoLengthStream(big)) });
        var r = await src.GetAsync(Url);
        Assert.Equal(SurveyImageStatus.Failed, r.Status);
        Assert.Empty(Directory.GetFiles(_cache));
    }

    private sealed class NoLengthStream(byte[] data) : Stream
    {
        private readonly MemoryStream _inner = new(data);
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    public static TheoryData<string, string?> WrongBodies => new()
    {
        { "html", "text/html" },
        { "html", null },
        { "png", "image/jpeg" },       // a PNG where a JPEG was asked for
        { "jpeg", "text/html" },       // a JPEG labelled as a web page
        { "jpeg", "image/png" },
        { "truncated", "image/jpeg" }, // no end-of-image marker
        { "empty", "image/jpeg" },
    };

    [Theory]
    [MemberData(nameof(WrongBodies))]
    public async Task Anything_but_the_picture_is_refused_and_not_cached(string body, string? type)
    {
        byte[] bytes = body switch
        {
            "html" => "<!doctype html><html><body>Page unavailable</body></html>"u8.ToArray(),
            "png" => Png(),
            "jpeg" => Jpeg(),
            "truncated" => Jpeg(2000)[..1500],
            _ => [],
        };
        var (src, _) = Make(_ => Ok(bytes, type));
        var r = await src.GetAsync(Url);
        Assert.Equal(SurveyImageStatus.Failed, r.Status);
        Assert.Null(r.Bytes);
        Assert.Empty(Directory.GetFiles(_cache));
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task Error_responses_are_reported_and_not_cached(HttpStatusCode code)
    {
        var (src, _) = Make(_ => new HttpResponseMessage(code) { Content = new ByteArrayContent(Jpeg()) });
        var r = await src.GetAsync(Url);
        Assert.Equal(SurveyImageStatus.Failed, r.Status);
        Assert.Contains(((int)code).ToString(), r.Message);
        Assert.Empty(Directory.GetFiles(_cache));
    }

    [Fact]
    public async Task Network_failure_means_needs_internet()
    {
        var (src, _) = Make(_ => throw new HttpRequestException("no route"));
        var r = await src.GetAsync(Url);
        Assert.Equal(SurveyImageStatus.NeedsInternet, r.Status);
        Assert.Empty(Directory.GetFiles(_cache));
    }

    [Fact]
    public async Task A_slow_server_times_out_as_needs_internet_and_cancelling_throws()
    {
        var src = new DeepLookImageSource(new HttpClient(new SlowHandler()), _cache) { Timeout = TimeSpan.FromMilliseconds(100) };
        var r = await src.GetAsync(Url);
        Assert.Equal(SurveyImageStatus.NeedsInternet, r.Status);
        // The caller's cancel must be the only thing that can end this call. With the 100 ms limit still set, a loaded
        // machine could run the limit's timer callback before the caller's 50 ms one (both due, thread pool order),
        // and the call then honestly reported a time-out instead of throwing (the flaky failure, 2026-12-18).
        src.Timeout = TimeSpan.FromMinutes(10);
        using var cts = new CancellationTokenSource(50);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => src.GetAsync(Url, ct: cts.Token));
        Assert.Empty(Directory.GetFiles(_cache));
    }

    private sealed class SlowHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            await Task.Delay(TimeSpan.FromSeconds(30), ct);
            return Ok(Jpeg());
        }
    }

    // ---------- redirects ----------

    [Theory]
    [InlineData("https://evil.example/x.jpg")]
    [InlineData("https://cdn.esawebb.org/archives/images/screen/x.jpg")] // an allowed host, but not the same one
    [InlineData("http://cdn.esahubble.org/archives/images/screen/x.jpg")] // same host, not https
    [InlineData("https://cdn.esahubble.org:8443/x.jpg")]
    public async Task Redirects_to_another_site_are_not_followed(string location)
    {
        var (src, h) = Make(_ => Redirect(location));
        var r = await src.GetAsync(Url);
        Assert.Equal(SurveyImageStatus.Failed, r.Status);
        Assert.Equal(1, h.Calls);
        Assert.Empty(Directory.GetFiles(_cache));
    }

    [Theory]
    [InlineData("https://cdn.esahubble.org/archives/images/screen/moved.jpg")]
    [InlineData("/archives/images/screen/moved.jpg")]
    public async Task Redirects_on_the_same_host_are_followed(string location)
    {
        var body = Jpeg(1234);
        var (src, h) = Make(req => req.RequestUri!.AbsolutePath.EndsWith("moved.jpg") ? Ok(body) : Redirect(location, HttpStatusCode.MovedPermanently));
        var r = await src.GetAsync(Url);
        Assert.Equal(SurveyImageStatus.Downloaded, r.Status);
        Assert.Equal(2, h.Calls);
        Assert.Equal("cdn.esahubble.org", h.Uris[1].Host);
        Assert.True(src.IsCached(Url)); // cached under the URL asked for
    }

    [Fact]
    public async Task Endless_redirects_give_up()
    {
        var (src, h) = Make(_ => Redirect("/loop.jpg", HttpStatusCode.TemporaryRedirect));
        var r = await src.GetAsync(Url);
        Assert.Equal(SurveyImageStatus.Failed, r.Status);
        Assert.Equal(DeepLookImageSource.MaxRedirects + 1, h.Calls);
    }

    [Fact]
    public async Task A_client_that_followed_a_redirect_to_another_host_is_caught()
    {
        // As if the HttpClient had followed a redirect by itself: the response says it came from elsewhere.
        var (src, _) = Make(req =>
        {
            var r = Ok(Jpeg());
            r.RequestMessage = new HttpRequestMessage(HttpMethod.Get, "https://evil.example/x.jpg");
            return r;
        });
        var res = await src.GetAsync(Url);
        Assert.Equal(SurveyImageStatus.Failed, res.Status);
        Assert.Empty(Directory.GetFiles(_cache));
    }

    // ---------- cache files ----------

    [Fact]
    public async Task A_corrupt_cache_file_is_dropped_and_fetched_again()
    {
        var (src, h) = Make(_ => Ok(Jpeg(2000)));
        await src.GetAsync(Url);
        File.WriteAllText(src.CachePath(Url), "not a picture");
        var r = await src.GetAsync(Url);
        Assert.Equal(SurveyImageStatus.Downloaded, r.Status);
        Assert.Equal(2, h.Calls);
        Assert.True(SurveyImageSource.IsJpeg(File.ReadAllBytes(src.CachePath(Url))));
    }

    [Fact]
    public async Task Eviction_keeps_the_cache_under_the_cap_least_recently_used_first()
    {
        const int size = 10_000;
        var (src, _) = Make(_ => Ok(Jpeg(size)), cap: 35_000); // room for three
        var urls = Enumerable.Range(0, 5).Select(i => $"https://cdn.esahubble.org/archives/images/screen/p{i}.jpg").ToList();
        var t0 = DateTime.UtcNow.AddHours(-1);
        for (int i = 0; i < 3; i++)
        {
            await src.GetAsync(urls[i]);
            File.SetLastWriteTimeUtc(src.CachePath(urls[i]), t0.AddMinutes(i));
        }
        Assert.Equal(SurveyImageStatus.FromCache, (await src.GetAsync(urls[0])).Status); // #0 used again: #1 goes first
        await src.GetAsync(urls[3]);
        Assert.True(src.CacheBytes() <= 35_000);
        Assert.True(src.IsCached(urls[0]));
        Assert.False(src.IsCached(urls[1]));
        Assert.True(src.IsCached(urls[2]));
        Assert.True(src.IsCached(urls[3]));
        await src.GetAsync(urls[4]);
        Assert.True(src.IsCached(urls[4]));
        Assert.Equal(3, Directory.GetFiles(_cache, "look-*.jpg").Length);
    }

    [Fact]
    public async Task Eviction_only_deletes_its_own_files_in_its_own_directory()
    {
        var (src, _) = Make(_ => Ok(Jpeg(10_000)), cap: 1); // everything but the newest must go
        const string hex = "0123456789abcdef0123456789abcdef";
        var decoys = new List<string>
        {
            Decoy(_cache, "survey-" + hex + ".jpg"),          // the survey cache's name pattern
            Decoy(_cache, "look-notes.txt"),
            Decoy(_cache, "look-" + hex + ".gif"),
            Decoy(_cache, "look-" + hex.ToUpperInvariant() + ".jpg"),
            Decoy(_cache, "look-" + hex + ".jpg.bak"),
            Decoy(_cache, "look-" + hex + "0.jpg"),
            Decoy(_cache, "picture.jpg"),
            Decoy(_cache, "other.tmp"),
            Decoy(_sibling, "look-" + hex + ".jpg"),          // right name, wrong directory
        };
        var sub = Path.Combine(_cache, "look-" + "fedcba9876543210fedcba9876543210" + ".jpg"); // a directory with our name
        Directory.CreateDirectory(sub);
        decoys.Add(Decoy(sub, "look-" + hex + ".jpg"));
        foreach (var d in decoys) File.SetLastWriteTimeUtc(d, DateTime.UtcNow.AddDays(-30));

        // An old file of ours, then the new one: the old one goes, the decoys stay.
        var old = src.CachePath(Url2);
        File.WriteAllBytes(old, Jpeg(10_000));
        File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddDays(-1));
        Assert.Equal(SurveyImageStatus.Downloaded, (await src.GetAsync(Url)).Status);

        Assert.False(File.Exists(old));
        Assert.True(src.IsCached(Url));
        Assert.All(decoys, d => Assert.True(File.Exists(d), d));
        Assert.True(Directory.Exists(sub));
        Assert.True(Directory.Exists(_cache));
        Assert.True(Directory.Exists(_sibling));
    }

    [Fact]
    public void Stale_temp_files_of_its_own_are_removed_fresh_ones_and_others_kept()
    {
        var (src, _) = Make(_ => Ok(Jpeg()));
        const string hex = "0123456789abcdef0123456789abcdef";
        var staleOwn = Decoy(_cache, $"look-{hex}.{hex}.tmp");
        var freshOwn = Decoy(_cache, $"look-{hex}.fedcba9876543210fedcba9876543210.tmp");
        var surveyTmp = Decoy(_cache, $"survey-{hex}.{hex}.tmp");
        File.SetLastWriteTimeUtc(staleOwn, DateTime.UtcNow.AddHours(-3));
        File.SetLastWriteTimeUtc(surveyTmp, DateTime.UtcNow.AddHours(-3));
        src.Evict();
        Assert.False(File.Exists(staleOwn));
        Assert.True(File.Exists(freshOwn));
        Assert.True(File.Exists(surveyTmp));
    }

    [Fact]
    public void Evict_on_a_missing_directory_does_nothing()
    {
        var src = new DeepLookImageSource(new HttpClient(), Path.Combine(_root, "never-made"));
        src.Evict();
        Assert.Equal(0, src.CacheBytes());
        Assert.False(Directory.Exists(Path.Combine(_root, "never-made")));
    }

    [Fact]
    public void Png_check()
    {
        Assert.True(DeepLookImageSource.IsPng(Png()));
        Assert.False(DeepLookImageSource.IsPng(Png()[..900]));
        Assert.False(DeepLookImageSource.IsPng(Jpeg()));
        Assert.False(DeepLookImageSource.IsPng([]));
    }
}
