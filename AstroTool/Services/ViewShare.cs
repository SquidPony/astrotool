using AstroTool.Core.Models;
using AstroTool.Core.Services;
using AstroTool.Core.Sky;

namespace AstroTool.Services;

/// <summary>
/// A view link that arrived from outside (Android: an <c>astrotool://sky?…</c> link tapped in another app), held until
/// the sky view takes it. Set with <see cref="LaunchRequest.Open"/>("sky") so the app goes to the sky view.
/// </summary>
public static class ViewLinkInbox
{
    private static string? _pending;
    private static readonly object Gate = new();

    /// <summary>Raised when a link arrives (any thread).</summary>
    public static event Action? Arrived;

    public static void Put(string link)
    {
        lock (Gate) _pending = link;
        Arrived?.Invoke();
    }

    public static string? Take()
    {
        lock (Gate) { var l = _pending; _pending = null; return l; }
    }
}

/// <summary>
/// "Share this view" (sky view › Layers): the link, caption and picture of the view on screen, and opening a link
/// again. A link's place is shown as a guest place with the way back (as the eclipse tool does): it never changes the
/// saved sites. Its layers are shown but not saved (<see cref="SkySettings.ShowLayers"/>; refraction stays hers); its ΔT
/// model is named, not switched to (that is a setting).
/// </summary>
public static class ViewShare
{
    /// <summary>The view on screen as link data.</summary>
    public static ViewLinkData Current(AstronomyService astro, SkyOptions o, (double Az, double Alt, double Fov) view)
    {
        var loc = astro.Location;
        return new ViewLinkData
        {
            Lat = loc.Latitude, Lon = loc.Longitude, HeightM = loc.AltitudeMeters, Name = loc.Name,
            Time = astro.Now, Az = view.Az, Alt = view.Alt, Fov = view.Fov,
            Layers = ViewLink.LayerNames.Where(n => Layer(o, n) is { } p && p.GetValue(o) is true).ToList(),
            Grid = o.Grid, DeltaT = astro.DeltaTModel,
        };
    }

    private static System.Reflection.PropertyInfo? Layer(SkyOptions o, string name)
    {
        var p = typeof(SkyOptions).GetProperty(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.IgnoreCase);
        return p is { CanWrite: true } && p.PropertyType == typeof(bool) ? p : null;
    }

    private static string Version()
    {
        try { return AppInfo.Current.VersionString; } catch (Exception) { return "?"; }
    }

    /// <summary>The caption facts of the view on screen, with its link.</summary>
    public static ViewCaptionInput Caption(AstronomyService astro, SkyOptions o, (double Az, double Alt, double Fov) view)
    {
        var loc = astro.Location;
        var horizon = astro.Horizon;
        return new ViewCaptionInput
        {
            PlaceName = string.IsNullOrWhiteSpace(loc.Name) ? "Unnamed place" : loc.Name!,
            Lat = loc.Latitude, Lon = loc.Longitude, HeightM = loc.AltitudeMeters, Time = astro.Now, Clock = astro.Clock,
            Az = view.Az, Alt = view.Alt, Fov = view.Fov, DeltaT = astro.DeltaTModel, Refraction = o.Refraction,
            HasHorizon = horizon != null, HorizonSource = horizon?.Source, AppVersion = Version(),
            Link = ViewLink.Build(Current(astro, o, view)),
        };
    }

    /// <summary>What opening a link did, for the panel.</summary>
    public sealed record Opened(ViewLinkData? View, string Message);

    /// <summary>
    /// Show the view a link describes: its place as a guest place (unless it is the place on screen), its time (paused),
    /// its layers (shown, not saved: <see cref="SkySettings.ShowLayers"/>). Nothing changes when the link is refused.
    /// The caller turns the view and redraws.
    /// </summary>
    public static Opened Open(string text, AstronomyService astro, LocationService places, SkySettings settings, (double Az, double Alt, double Fov) view)
    {
        var o = settings.Options;
        var r = ViewLink.Parse(text);
        if (!r.Ok) return new(null, "Not opened: " + r.Error);
        var v = r.View!.WithDefaults(Current(astro, o, view));
        var msgs = new List<string>();

        var here = astro.Location;
        if (r.View.HasPlace && (Math.Abs(here.Latitude - v.Lat!.Value) > 1e-6 || Math.Abs(here.Longitude - v.Lon!.Value) > 1e-6
                                || Math.Abs(here.AltitudeMeters - v.HeightM!.Value) > 0.5))
        {
            // Local mean time: the link does not carry a time zone, and UT is in the caption.
            places.VisitAsGuest(new ObserverLocation
            {
                Latitude = v.Lat!.Value, Longitude = v.Lon!.Value, AltitudeMeters = v.HeightM ?? 0,
                Name = v.Name ?? "Shared view", TimeZoneId = LocalTimeZones.MeanId,
            });
            msgs.Add($"Showing {v.Name ?? "the shared place"} as a visit (your saved sites are unchanged; tap the place name at the top to go back).");
        }
        if (r.View.Time is { } t)
        {
            astro.StopRange();
            astro.SetSimulatedTime(t);
            astro.SetRate(0);
        }
        var shown = ViewLink.ShownOptions(r.View);
        if (shown.Count > 0)
        {
            settings.ShowLayers(shown);
            if (settings.ShowingLinkLayers)
                msgs.Add("Layers as in the link, for this view only: your own are kept (Keep these layers makes them yours).");
        }
        if (r.View.Layers != null && r.View.Layers.Contains(ViewLink.KeptLayer, StringComparer.OrdinalIgnoreCase) != o.Refraction)
            msgs.Add($"The link was made with refraction {(o.Refraction ? "off" : "on")}; yours is kept {(o.Refraction ? "on" : "off")} (Layers).");
        if (r.View.DeltaT is { } m && m != astro.DeltaTModel)
            msgs.Add($"The link was made with ΔT {DeltaT.ShortName(m)}; you use {DeltaT.ShortName(astro.DeltaTModel)} (Settings › Time), so the Moon and planets may sit slightly differently.");
        msgs.AddRange(r.Notes);
        return new(v, "Opened the shared view. " + string.Join(" ", msgs));
    }

    /// <summary>Write the picture (caption strip and text chunks) and share it; returns the path.</summary>
    public static async Task<string> SharePicture(byte[] canvasPng, ViewCaptionInput c)
    {
        var png = PngText.Add(canvasPng, ViewCaption.Pairs(c));
        var paths = await FileTransfer.ExportAsync("Sky view", new[] { new FileTransfer.Item("sky-view", "png", png) });
        return paths[0];
    }
}
