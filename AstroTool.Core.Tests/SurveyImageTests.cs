using System.Net;
using AstroTool.Core.Sky;
using Xunit;

namespace AstroTool.Core.Tests;

/// <summary>
/// Survey photo fetch + cache (<see cref="SurveyImageSource"/>): no real network (a fake handler), a fresh temp
/// directory per test with a sibling directory and decoy files that must never be touched.
/// </summary>
public sealed class SurveyImageTests : IDisposable
{
    private readonly string _root;
    private readonly string _cache;
    private readonly string _sibling;

    public SurveyImageTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "astrotool-survey-tests-" + Guid.NewGuid().ToString("N"));
        _cache = Path.Combine(_root, "survey");
        _sibling = Path.Combine(_root, "terrarium");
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

    /// <summary>A minimal byte sequence that passes the JPEG checks (SOI, APP0-ish header, padding, EOI).</summary>
    private static byte[] Jpeg(int size = 1000, byte fill = 0x11)
    {
        var b = new byte[size];
        Array.Fill(b, fill);
        b[0] = 0xFF; b[1] = 0xD8; b[2] = 0xFF; b[3] = 0xE0;
        b[^2] = 0xFF; b[^1] = 0xD9;
        return b;
    }

    private static HttpResponseMessage Ok(byte[] body) =>
        new(HttpStatusCode.OK) { Content = new ByteArrayContent(body) };

    private (SurveyImageSource Source, FakeHandler Handler) Make(Func<HttpRequestMessage, HttpResponseMessage> respond, long cap = 1_000_000)
    {
        var h = new FakeHandler(respond);
        return (new SurveyImageSource(new HttpClient(h), _cache, cap), h);
    }

    private static SurveyRequest Req(double ra = 10.684708, double dec = 41.26875, double fov = 0.5) =>
        new(SurveyImageSource.Dss2Color, ra, dec, fov, SurveyImageSource.DefaultSizePx);

    private static Dictionary<string, string> Query(string url) =>
        new Uri(url).Query.TrimStart('?').Split('&').Select(p => p.Split('=', 2))
            .ToDictionary(p => p[0], p => Uri.UnescapeDataString(p[1]));

    private string Decoy(string dir, string name, string text = "keep me")
    {
        var p = Path.Combine(dir, name);
        File.WriteAllText(p, text);
        return p;
    }

    // ---------- URL building ----------

    [Fact]
    public void Url_is_https_hips2fits_with_all_parameters()
    {
        var (src, _) = Make(_ => throw new InvalidOperationException("no network in this test"));
        var url = src.BuildUrl(Req());
        var u = new Uri(url);
        Assert.Equal("https", u.Scheme);
        Assert.Equal("alasky.cds.unistra.fr", u.Host);
        Assert.Equal("/hips-image-services/hips2fits", u.AbsolutePath);
        var q = Query(url);
        Assert.Equal("CDS/P/DSS2/color", q["hips"]);
        Assert.Contains("hips=CDS%2FP%2FDSS2%2Fcolor", url);
        Assert.Equal("10.684708", q["ra"]);
        Assert.Equal("41.26875", q["dec"]);
        Assert.Equal("0.5", q["fov"]);
        Assert.Equal("800", q["width"]);
        Assert.Equal("800", q["height"]);
        Assert.Equal("TAN", q["projection"]);
        Assert.Equal("jpg", q["format"]);
    }

    [Fact]
    public void Url_numbers_ignore_the_current_culture()
    {
        var (src, _) = Make(_ => throw new InvalidOperationException());
        var old = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            var q = Query(src.BuildUrl(Req(ra: 83.822083, dec: -5.391111)));
            Assert.Equal("83.822083", q["ra"]);
            Assert.Equal("-5.391111", q["dec"]);
        }
        finally { Thread.CurrentThread.CurrentCulture = old; }
    }

    [Fact]
    public void Endpoint_must_be_https()
    {
        Assert.Throws<ArgumentException>(() => new SurveyImageSource(new HttpClient(), _cache, endpoint: "http://alasky.cds.unistra.fr/hips-image-services/hips2fits"));
        Assert.Throws<ArgumentException>(() => new SurveyImageSource(new HttpClient(), _cache, endpoint: "ftp://example.org/x"));
        Assert.Throws<ArgumentException>(() => new SurveyImageSource(new HttpClient(), _cache, endpoint: "https://example.org/x?hips=evil"));
    }

    [Theory]
    [InlineData(0, 15.0 / 60)]          // unknown size
    [InlineData(double.NaN, 15.0 / 60)]
    [InlineData(1, 10.0 / 60)]          // tiny: at least 10′
    [InlineData(6.25, 10.0 / 60)]       // 1.6 × 6.25′ = 10′
    [InlineData(20, 32.0 / 60)]         // 1.6 × 20′
    [InlineData(178, 3.0)]              // M31: capped at 3°
    [InlineData(10_000, 3.0)]
    public void Deep_sky_fov_is_1_6_times_the_major_axis_clamped(double majArcmin, double expectedDeg)
    {
        Assert.Equal(expectedDeg, SurveyImageSource.FovForDeepSky(majArcmin), 9);
    }

    [Fact]
    public void Requests_for_catalogue_objects()
    {
        var m31 = SurveyImageSource.ForObject("M31")!;
        Assert.Equal(3.0, m31.FovDeg, 9);
        Assert.Equal(10.68, m31.RaDeg, 1);
        Assert.Equal(41.27, m31.DecDeg, 1);
        Assert.Equal("3° across", m31.FovText);

        var m57 = SurveyImageSource.ForObject("M57")!; // Ring Nebula, ~1.4′: floor of 10′
        Assert.Equal(10.0 / 60, m57.FovDeg, 9);
        Assert.Equal("10′ across", m57.FovText);

        var sirius = SurveyImageSource.ForObject("hip:32349")!;
        Assert.Equal(-16.7, sirius.DecDeg, 1);
        Assert.InRange(sirius.FovDeg, 1.9, 2.0); // V −1.46: wider than its saturated disc (~27′ on DSS2)
        Assert.Equal(1.0, SurveyImageSource.ForObject("hip:91262")!.FovDeg, 1); // Vega, V 0.03
        Assert.Equal("12′ across", SurveyImageSource.ForObject("hip:60000")!.FovText); // a 4th-magnitude star
    }

    [Fact]
    public void Bright_stars_get_a_field_wider_than_their_plate_disc()
    {
        // 12′ for V 3.5 and fainter; 10^(0.2 ΔV) wider above it; never past 3°; NaN keeps the plain star field.
        Assert.Equal(SurveyImageSource.StarFovDeg, SurveyImageSource.FovForStar(3.5), 9);
        Assert.Equal(SurveyImageSource.StarFovDeg, SurveyImageSource.FovForStar(9.9), 9);
        Assert.Equal(SurveyImageSource.StarFovDeg, SurveyImageSource.FovForStar(double.NaN), 9);
        Assert.Equal(0.665, SurveyImageSource.FovForStar(0.89), 3); // V 0.89: 12′ × 10^0.522 = 40′
        Assert.Equal(SurveyImageSource.MaxFovDeg, SurveyImageSource.FovForStar(-5), 9);
        double prev = double.MaxValue;
        for (double v = -3; v <= 6; v += 0.25) { var f = SurveyImageSource.FovForStar(v); Assert.True(f <= prev); prev = f; }

        Assert.Null(SurveyImageSource.ForObject("jupiter")); // moving bodies: no survey photo
        Assert.Null(SurveyImageSource.ForObject("moon"));
        Assert.Null(SurveyImageSource.ForObject(""));
        Assert.Null(SurveyImageSource.ForObject(null));
    }

    [Fact]
    public void Normalize_clamps_everything_into_range()
    {
        var r = SurveyImageSource.Normalize(new SurveyRequest(SurveyImageSource.Dss2Color, -30, 95, 50, 100_000));
        Assert.Equal(330, r.RaDeg, 9);
        Assert.Equal(90, r.DecDeg, 9);
        Assert.Equal(SurveyImageSource.MaxFovDeg, r.FovDeg, 9);
        Assert.Equal(SurveyImageSource.MaxSizePx, r.SizePx);

        r = SurveyImageSource.Normalize(new SurveyRequest(SurveyImageSource.Dss2Color, 720.5, -100, 0.001, 1));
        Assert.Equal(0.5, r.RaDeg, 9);
        Assert.Equal(-90, r.DecDeg, 9);
        Assert.Equal(SurveyImageSource.MinFovDeg, r.FovDeg, 5); // rounded to 6 decimals in the URL
        Assert.Equal(SurveyImageSource.MinSizePx, r.SizePx);

        r = SurveyImageSource.Normalize(new SurveyRequest(SurveyImageSource.Dss2Color, 359.99999999, 0, -1, 800));
        Assert.Equal(0, r.RaDeg, 9);
        Assert.Equal(SurveyImageSource.UnknownSizeFovDeg, r.FovDeg, 9);

        Assert.Throws<ArgumentException>(() => SurveyImageSource.Normalize(new SurveyRequest("CDS/P/DSS2/color", double.NaN, 0, 1, 800)));
    }

    [Theory]
    [InlineData("../../etc/passwd")]
    [InlineData("CDS/P/DSS2/color&ra=0")]
    [InlineData("CDS/P/../../x")]
    [InlineData("a b")]
    [InlineData("")]
    public void Bad_survey_ids_are_rejected(string hips)
    {
        var (src, _) = Make(_ => throw new InvalidOperationException());
        var r = new SurveyRequest(hips, 1, 1, 0.5, 800);
        Assert.Throws<ArgumentException>(() => src.BuildUrl(r));
        Assert.Throws<ArgumentException>(() => src.CachePath(r));
    }

    // ---------- file names ----------

    [Theory]
    [InlineData("M31")]
    [InlineData("NGC 7000")]
    [InlineData("hip:32349")]
    [InlineData("../../../../Windows/System32/evil")]
    [InlineData("..\\..\\x")]
    [InlineData("/etc/passwd")]
    [InlineData("C:\\temp\\x.jpg")]
    [InlineData("M31\0.jpg")]
    public void Cache_file_names_never_leave_the_cache_directory(string id)
    {
        var (src, _) = Make(_ => throw new InvalidOperationException());
        // Unknown ids give no request at all; known ones give a hash name. Either way nothing outside the cache.
        var req = SurveyImageSource.ForObject(id);
        if (req == null) return;
        var path = src.CachePath(req);
        Assert.Equal(src.CacheDirectory, Path.GetDirectoryName(path));
        Assert.Matches("^survey-[0-9a-f]{32}\\.jpg$", Path.GetFileName(path));
        Assert.DoesNotContain(id, path);
    }

    [Fact]
    public void Cache_names_differ_by_request_and_are_stable()
    {
        var (src, _) = Make(_ => throw new InvalidOperationException());
        Assert.Equal(src.CachePath(Req()), src.CachePath(Req()));
        Assert.NotEqual(src.CachePath(Req()), src.CachePath(Req(fov: 0.6)));
        Assert.NotEqual(src.CachePath(Req()), src.CachePath(Req(ra: 10.7)));
        Assert.NotEqual(src.CachePath(Req()), src.CachePath(Req() with { SizePx = 600 }));
        Assert.NotEqual(src.CachePath(Req()), src.CachePath(Req() with { HipsId = "CDS/P/PanSTARRS/DR1/color-z-zg-g" }));
    }

    // ---------- download, validation ----------

    [Fact]
    public async Task Download_returns_and_caches_a_jpeg()
    {
        var jpeg = Jpeg();
        var (src, h) = Make(_ => Ok(jpeg));
        var r = await src.GetAsync(Req());
        Assert.Equal(SurveyImageStatus.Downloaded, r.Status);
        Assert.Equal(jpeg, r.Jpeg);
        Assert.Equal(1, h.Calls);
        Assert.Equal("https", h.Uris[0].Scheme);
        Assert.True(src.IsCached(Req()));
        Assert.Equal(jpeg, File.ReadAllBytes(src.CachePath(Req())));
        Assert.Empty(Directory.GetFiles(_cache, "*.tmp"));
    }

    [Fact]
    public async Task Cache_hit_does_not_touch_the_network()
    {
        var (src, h) = Make(_ => Ok(Jpeg()));
        await src.GetAsync(Req());
        var again = await src.GetAsync(Req());
        Assert.Equal(SurveyImageStatus.FromCache, again.Status);
        Assert.Equal(1, h.Calls);
    }

    public static TheoryData<string, byte[]> NotJpegs => new()
    {
        { "html error page", System.Text.Encoding.UTF8.GetBytes("<html><body>Error: hips not found</body></html>" + new string(' ', 100)) },
        { "png", [0x89, 0x50, 0x4E, 0x47, .. new byte[100]] },
        { "fits", System.Text.Encoding.ASCII.GetBytes("SIMPLE  =                    T" + new string(' ', 100)) },
        { "truncated jpeg", Jpeg()[..600] },
        { "empty", [] },
    };

    [Theory]
    [MemberData(nameof(NotJpegs))]
    public async Task Non_jpeg_responses_are_rejected_and_not_cached(string what, byte[] body)
    {
        _ = what;
        var (src, _) = Make(_ => Ok(body));
        var r = await src.GetAsync(Req());
        Assert.Equal(SurveyImageStatus.Failed, r.Status);
        Assert.Null(r.Jpeg);
        Assert.False(src.IsCached(Req()));
        Assert.Empty(Directory.GetFiles(_cache));
    }

    [Fact]
    public async Task Oversized_responses_are_rejected_and_not_cached()
    {
        var big = Jpeg(SurveyImageSource.MaxResponseBytes + 10);
        var (src, _) = Make(_ => Ok(big));
        var r = await src.GetAsync(Req());
        Assert.Equal(SurveyImageStatus.Failed, r.Status);
        Assert.Null(r.Jpeg);
        Assert.Empty(Directory.GetFiles(_cache));
    }

    [Fact]
    public async Task Oversized_responses_without_a_length_header_are_cut_off()
    {
        var big = Jpeg(SurveyImageSource.MaxResponseBytes + 10);
        var (src, _) = Make(_ =>
        {
            var content = new StreamContent(new NoLengthStream(big));
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        });
        var r = await src.GetAsync(Req());
        Assert.Equal(SurveyImageStatus.Failed, r.Status);
        Assert.Empty(Directory.GetFiles(_cache));
    }

    /// <summary>A read-only stream that does not report its length (so no Content-Length).</summary>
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

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task Error_responses_are_reported_and_not_cached(HttpStatusCode code)
    {
        var (src, _) = Make(_ => new HttpResponseMessage(code) { Content = new ByteArrayContent(Jpeg()) });
        var r = await src.GetAsync(Req());
        Assert.Equal(SurveyImageStatus.Failed, r.Status);
        Assert.Contains(((int)code).ToString(), r.Message);
        Assert.Empty(Directory.GetFiles(_cache));
    }

    [Fact]
    public async Task Corrupt_cached_file_is_ignored_and_fetched_again()
    {
        var jpeg = Jpeg();
        var (src, h) = Make(_ => Ok(jpeg));
        var path = src.CachePath(Req());
        File.WriteAllBytes(path, jpeg[..500]); // truncated write from an earlier crash
        var r = await src.GetAsync(Req());
        Assert.Equal(SurveyImageStatus.Downloaded, r.Status);
        Assert.Equal(1, h.Calls);
        Assert.Equal(jpeg, File.ReadAllBytes(path));

        File.WriteAllText(path, "garbage");
        r = await src.GetAsync(Req());
        Assert.Equal(SurveyImageStatus.Downloaded, r.Status);
        Assert.Equal(2, h.Calls);
    }

    // ---------- offline ----------

    [Fact]
    public async Task Offline_with_cache_shows_the_cached_image()
    {
        var (src, h) = Make(_ => Ok(Jpeg()));
        await src.GetAsync(Req());
        var r = await src.GetAsync(Req(), online: false);
        Assert.Equal(SurveyImageStatus.FromCache, r.Status);
        Assert.NotNull(r.Jpeg);
        Assert.Equal(1, h.Calls);
    }

    [Fact]
    public async Task Offline_without_cache_needs_internet_and_makes_no_request()
    {
        var (src, h) = Make(_ => Ok(Jpeg()));
        var r = await src.GetAsync(Req(), online: false);
        Assert.Equal(SurveyImageStatus.NeedsInternet, r.Status);
        Assert.Null(r.Jpeg);
        Assert.False(string.IsNullOrEmpty(r.Message));
        Assert.Equal(0, h.Calls);
    }

    [Fact]
    public async Task Unreachable_server_needs_internet_not_an_exception()
    {
        var (src, _) = Make(_ => throw new HttpRequestException("No such host is known."));
        var r = await src.GetAsync(Req());
        Assert.Equal(SurveyImageStatus.NeedsInternet, r.Status);
        Assert.Empty(Directory.GetFiles(_cache));
    }

    [Fact]
    public async Task Unreachable_server_still_shows_a_cached_copy()
    {
        bool down = false;
        var (src, _) = Make(_ => down ? throw new HttpRequestException("offline") : Ok(Jpeg()));
        await src.GetAsync(Req());
        down = true;
        var r = await src.GetAsync(Req());
        Assert.Equal(SurveyImageStatus.FromCache, r.Status);
    }

    [Fact]
    public async Task Slow_server_times_out_as_needs_internet()
    {
        var h = new SlowHandler();
        var src = new SurveyImageSource(new HttpClient(h), _cache) { Timeout = TimeSpan.FromMilliseconds(100) };
        var r = await src.GetAsync(Req());
        Assert.Equal(SurveyImageStatus.NeedsInternet, r.Status);
    }

    [Fact]
    public async Task Caller_cancellation_is_an_OperationCanceledException()
    {
        var src = new SurveyImageSource(new HttpClient(new SlowHandler()), _cache);
        using var cts = new CancellationTokenSource(50);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => src.GetAsync(Req(), ct: cts.Token));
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

    // ---------- eviction ----------

    [Fact]
    public async Task Eviction_keeps_the_cache_under_the_cap_least_recently_used_first()
    {
        const int size = 10_000;
        var (src, _) = Make(_ => Ok(Jpeg(size)), cap: 35_000); // room for three
        var reqs = Enumerable.Range(0, 6).Select(i => Req(ra: 10 + i)).ToList();
        var t0 = DateTime.UtcNow.AddHours(-1);
        for (int i = 0; i < 3; i++)
        {
            await src.GetAsync(reqs[i]);
            File.SetLastWriteTimeUtc(src.CachePath(reqs[i]), t0.AddMinutes(i));
        }
        // Use #0 again: it becomes the most recently used, so #1 goes first.
        Assert.Equal(SurveyImageStatus.FromCache, (await src.GetAsync(reqs[0])).Status);

        await src.GetAsync(reqs[3]);
        Assert.True(src.CacheBytes() <= 35_000);
        Assert.True(src.IsCached(reqs[0]));
        Assert.False(src.IsCached(reqs[1]));
        Assert.True(src.IsCached(reqs[2]));
        Assert.True(src.IsCached(reqs[3]));

        await src.GetAsync(reqs[4]);
        await src.GetAsync(reqs[5]);
        Assert.True(src.CacheBytes() <= 35_000);
        Assert.True(src.IsCached(reqs[5])); // the newest is always kept
        Assert.Equal(3, Directory.GetFiles(_cache, "survey-*.jpg").Length);
    }

    [Fact]
    public async Task Eviction_only_deletes_its_own_files()
    {
        // Decoys: in the cache dir (other names, look-alikes, big files), in a sub-directory, and in a sibling dir.
        var decoys = new List<string>
        {
            Decoy(_cache, "notes.txt"),
            Decoy(_cache, "survey-notes.jpg"),
            Decoy(_cache, "survey-0123456789abcdef0123456789ABCDEF.jpg"),   // upper-case hex: not ours
            Decoy(_cache, "survey-0123456789abcdef0123456789abcdef.jpeg"),  // wrong extension
            Decoy(_cache, "survey-0123456789abcdef0123456789abcdef.jpg.bak"),
            Decoy(_cache, "xsurvey-0123456789abcdef0123456789abcdef.jpg"),
            Decoy(_cache, "big.bin", new string('x', 200_000)),
            Decoy(_sibling, "survey-0123456789abcdef0123456789abcdef.jpg", new string('y', 200_000)),
            Decoy(_sibling, "1607.png"),
        };
        var sub = Directory.CreateDirectory(Path.Combine(_cache, "sub")).FullName;
        decoys.Add(Decoy(sub, "survey-fedcba9876543210fedcba9876543210.jpg", new string('z', 200_000)));
        foreach (var d in decoys) File.SetLastWriteTimeUtc(d, DateTime.UtcNow.AddDays(-30)); // the "oldest" files of all

        var (src, _) = Make(_ => Ok(Jpeg(10_000)), cap: 25_000);
        for (int i = 0; i < 8; i++) await src.GetAsync(Req(ra: 100 + i));
        src.Evict();

        foreach (var d in decoys) Assert.True(File.Exists(d), "decoy deleted: " + d);
        Assert.True(Directory.Exists(sub));
        Assert.True(Directory.Exists(_sibling));
        Assert.True(Directory.Exists(_cache));
        Assert.True(src.CacheBytes() <= 25_000);
        Assert.Equal(2, Directory.GetFiles(_cache, "survey-*.jpg").Count(f => System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(f), "^survey-[0-9a-f]{32}\\.jpg$")));
    }

    [Fact]
    public void Eviction_removes_only_its_own_stale_temp_files()
    {
        var (src, _) = Make(_ => throw new InvalidOperationException());
        var stale = Decoy(_cache, "survey-0123456789abcdef0123456789abcdef.0123456789abcdef0123456789abcdef.tmp", "partial");
        var fresh = Decoy(_cache, "survey-1123456789abcdef0123456789abcdef.0123456789abcdef0123456789abcdef.tmp", "writing");
        var other = Decoy(_cache, "download.tmp");
        var sibling = Decoy(_sibling, "survey-0123456789abcdef0123456789abcdef.0123456789abcdef0123456789abcdef.tmp");
        File.SetLastWriteTimeUtc(stale, DateTime.UtcNow.AddHours(-2));
        File.SetLastWriteTimeUtc(other, DateTime.UtcNow.AddHours(-2));
        File.SetLastWriteTimeUtc(sibling, DateTime.UtcNow.AddHours(-2));
        src.Evict();
        Assert.False(File.Exists(stale));
        Assert.True(File.Exists(fresh));
        Assert.True(File.Exists(other));
        Assert.True(File.Exists(sibling));
    }

    [Fact]
    public void Eviction_with_a_missing_cache_directory_does_nothing()
    {
        var src = new SurveyImageSource(new HttpClient(), Path.Combine(_root, "not-there"));
        src.Evict();
        Assert.False(Directory.Exists(Path.Combine(_root, "not-there")));
        Assert.Equal(0, src.CacheBytes());
    }

    [Fact]
    public async Task Cache_directory_is_created_on_first_download()
    {
        var dir = Path.Combine(_root, "fresh", "survey");
        var src = new SurveyImageSource(new HttpClient(new FakeHandler(_ => Ok(Jpeg()))), dir);
        var r = await src.GetAsync(Req());
        Assert.Equal(SurveyImageStatus.Downloaded, r.Status);
        Assert.Single(Directory.GetFiles(dir));
    }

    [Fact]
    public void Jpeg_check()
    {
        Assert.True(SurveyImageSource.IsJpeg(Jpeg()));
        var trailing = Jpeg().Concat(new byte[4]).ToArray(); // a few bytes after EOI are tolerated
        Assert.True(SurveyImageSource.IsJpeg(trailing));
        Assert.False(SurveyImageSource.IsJpeg(Jpeg()[..^2]));
        Assert.False(SurveyImageSource.IsJpeg(new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 }));
        Assert.False(SurveyImageSource.IsJpeg([]));
    }
}
