using AstroTool.Core.Sky;

namespace AstroTool.Services;

/// <summary>
/// Survey photos for the details sheet (<see cref="SurveyImageSource"/>: DSS2 colour from CDS hips2fits), cached in
/// the app's cache directory (50 MB, least recently used dropped first). Fetches only when the user taps.
/// </summary>
public sealed class SurveyService
{
    public SurveyService()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(45) };
        // Generic client name + project URL only: no personal or device data.
        http.DefaultRequestHeaders.UserAgent.ParseAdd("AstroTool/1.0 (open-source astronomy app; +https://github.com/SquidPony/astrotool)");
        Source = new SurveyImageSource(http, CacheDir);
    }

    public static string CacheDir => Path.Combine(FileSystem.CacheDirectory, "survey");
    public SurveyImageSource Source { get; }

    /// <summary>False only when the system says there is no network at all; anything else is worth a try.</summary>
    public static bool Online
    {
        get
        {
            try { return Connectivity.Current.NetworkAccess != NetworkAccess.None; }
            catch (Exception) { return true; }
        }
    }

    public async Task<SurveyImageResult> GetAsync(SurveyRequest request, CancellationToken ct)
    {
        try { return await Task.Run(() => Source.GetAsync(request, Online, ct), ct); }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            AppLog.Error("SurveyService", ex);
            return new SurveyImageResult(SurveyImageStatus.Failed, null, "Couldn't load the survey photo.");
        }
    }
}
