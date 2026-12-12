using AstroTool.Core.Sky;

namespace AstroTool.Services;

/// <summary>
/// The famous pictures of the "Famous deep looks" layer (<see cref="DeepLookImageSource"/>), cached in the app's cache
/// directory under "looks" (64 MB, least recently used dropped first; separate from the survey photos). Fetches only
/// when the user taps "Show the picture". The client never follows redirects by itself: the source follows a
/// redirect only to the same host.
/// </summary>
public sealed class DeepLookService
{
    public DeepLookService()
    {
        var handler = new HttpClientHandler { AllowAutoRedirect = false }; // the platform handler (AndroidMessageHandler on Android)
        var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(120) };
        // Generic client name + project URL only: no personal or device data.
        http.DefaultRequestHeaders.UserAgent.ParseAdd("AstroTool/1.0 (open-source astronomy app; +https://github.com/SquidPony/astrotool)");
        Source = new DeepLookImageSource(http, CacheDir);
    }

    public static string CacheDir => Path.Combine(FileSystem.CacheDirectory, "looks");
    public DeepLookImageSource Source { get; }

    public async Task<LookImageResult> GetAsync(string url, CancellationToken ct)
    {
        try { return await Task.Run(() => Source.GetAsync(url, SurveyService.Online, ct), ct); }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            AppLog.Error("DeepLookService", ex);
            return new LookImageResult(SurveyImageStatus.Failed, null, null, "Couldn't load the picture.");
        }
    }
}
