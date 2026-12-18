using AstroTool.Core.Models;
using AstroTool.Core.Services;
using AstroTool.Core.Sky;
using Microsoft.Maui.Devices.Sensors;

namespace AstroTool.Services;

/// <summary>
/// The observer's place: GPS fixes, presets and manual entry, persisted between runs. Applies every change to
/// <see cref="AstronomyService.Location"/>.
/// </summary>
public class LocationService
{
    internal const string Key = "observer.location.v1";

    /// <summary>The observer's own saved site (not a visited or tour place), or null before one is chosen.</summary>
    public static ObserverLocation? Saved => SkySettings.Load<ObserverLocation>(Key);
    private readonly AstronomyService _astro;

    public bool IsLoading { get; private set; }
    public string? ErrorMessage { get; private set; }

    public LocationService(AstronomyService astro) { _astro = astro; }

    /// <summary>True when a place was saved by an earlier run (or chosen in this one).</summary>
    public bool HasSaved => SkySettings.Load<ObserverLocation>(Key) != null;

    /// <summary>Restore the saved place, if any. Call once at startup.</summary>
    public void Restore()
    {
        var saved = SkySettings.Load<ObserverLocation>(Key);
        if (saved != null) _astro.Location = saved;
        LoadHorizon();
    }

    public void Set(ObserverLocation loc)
    {
        _home = _guest = null;
        _homeHorizon = null;
        _astro.Location = loc;
        SkySettings.Store(Key, loc);
        LoadHorizon();
    }

    /// <summary>Go to a place without saving it as the observer's own (guided tours).</summary>
    public void Visit(ObserverLocation loc)
    {
        _astro.Location = loc;
        LoadHorizon();
    }

    // ---------- a place opened from a tool for this session (historical eclipses), with the way back ----------

    private ObserverLocation? _home, _guest;
    private HorizonProfile? _homeHorizon;

    /// <summary>True while the app shows a place opened from a tool and not the observer's own site.</summary>
    public bool IsGuest => _guest != null && ReferenceEquals(_astro.Location, _guest);

    /// <summary>The observer's own site while <see cref="IsGuest"/>, else null.</summary>
    public ObserverLocation? Home => IsGuest ? _home : null;

    /// <summary>The observer's own site: <see cref="Home"/> while a guest place is shown, else the current place.</summary>
    public ObserverLocation OwnSite => Home ?? _astro.Location;

    /// <summary>The measured horizon of <see cref="OwnSite"/>, or null.</summary>
    public HorizonProfile? OwnHorizon => IsGuest ? _homeHorizon : _astro.Horizon;

    /// <summary>
    /// Show another place until <see cref="ReturnHome"/>, a new choice in Settings or the end of the session. Nothing
    /// is saved: the next start is at the observer's own site again. The sky view names the place and offers the way back.
    /// </summary>
    public void VisitAsGuest(ObserverLocation loc)
    {
        if (!IsGuest) { _home = _astro.Location; _homeHorizon = _astro.Horizon; }
        _guest = loc;
        Visit(loc);
    }

    /// <summary>Back to the site that was current before <see cref="VisitAsGuest"/>.</summary>
    public void ReturnHome()
    {
        if (!IsGuest || _home is not { } home) return;
        _home = _guest = null;
        _homeHorizon = null;
        Visit(home);
    }

    // ---------- horizon profiles, one per site (keyed by position to ~100 m) ----------

    private string HorizonKey
    {
        get { var l = _astro.Location; return FormattableString.Invariant($"horizon.v1.{l.Latitude:F3},{l.Longitude:F3}"); }
    }

    private void LoadHorizon()
    {
        try
        {
            var text = Preferences.Default.Get<string?>(HorizonKey, null);
            _astro.Horizon = string.IsNullOrWhiteSpace(text) ? null
                : HorizonProfile.Parse(text).WithSource(Preferences.Default.Get<string?>(HorizonSourceKey, null));
        }
        catch (Exception ex) { AppLog.Error("LocationService.LoadHorizon", ex); _astro.Horizon = null; }
    }

    // Where the site's profile came from (HorizonProfile.Source), beside it; profiles saved before 2026-12-17 have none.
    private string HorizonSourceKey => "horizonsrc." + HorizonKey;

    /// <summary>Save (or clear, with null) the measured horizon for the current site, with where it came from
    /// (<paramref name="source"/>, else the profile's own <see cref="HorizonProfile.Source"/>, else typed).</summary>
    public void SetHorizon(HorizonProfile? profile, string? source = null)
    {
        if (profile == null) { Preferences.Default.Remove(HorizonKey); Preferences.Default.Remove(HorizonSourceKey); }
        else
        {
            source ??= profile.Source ?? SightlineMethods.TypedHorizon;
            profile = profile.WithSource(source);
            Preferences.Default.Set(HorizonKey, profile.ToText());
            Preferences.Default.Set(HorizonSourceKey, source);
        }
        _astro.Horizon = profile;
    }

    /// <summary>Ask for a GPS fix and use it (with the device's time zone). Returns false with <see cref="ErrorMessage"/> set on failure.</summary>
    public async Task<bool> UseGpsAsync()
    {
        IsLoading = true;
        ErrorMessage = null;
        try
        {
            var status = await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                var s = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
                return s == PermissionStatus.Granted ? s : await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
            });
            if (status != PermissionStatus.Granted) { ErrorMessage = "Location permission was not granted."; return false; }

            var fix = await Geolocation.Default.GetLocationAsync(new GeolocationRequest(GeolocationAccuracy.Best, TimeSpan.FromSeconds(20)))
                      ?? await Geolocation.Default.GetLastKnownLocationAsync();
            if (fix == null) { ErrorMessage = "No GPS fix yet. Try again outdoors."; return false; }

            double? height = fix.Altitude;
#if ANDROID
            // Android's GPS height is above the WGS84 ellipsoid; site heights (and the elevation models) are above sea
            // level, which differs by the geoid height (-106 to +85 m, typically 20-50 m). Android 14+ converts it.
            if (height is { } hE && fix.AltitudeReferenceSystem == AltitudeReferenceSystem.Ellipsoid)
                height = await SeaLevelHeightAsync(fix.Latitude, fix.Longitude, hE);
#endif
            Set(new ObserverLocation
            {
                Latitude = fix.Latitude,
                Longitude = fix.Longitude,
                AltitudeMeters = height ?? 0,
                Name = $"GPS {fix.Latitude:F4}°, {fix.Longitude:F4}°" + (fix.Accuracy is { } a ? $" (±{a:F0} m)" : ""),
                TimeZoneId = TimeZoneInfo.Local.Id,
                HorizontalAccuracyM = fix.Accuracy,
            });
            return true;
        }
        catch (FeatureNotSupportedException) { ErrorMessage = "This device has no location service."; return false; }
        catch (FeatureNotEnabledException) { ErrorMessage = "Location is turned off in the device settings."; return false; }
        catch (PermissionException) { ErrorMessage = "Location permission was not granted."; return false; }
        catch (Exception ex) { AppLog.Error("LocationService.UseGps", ex); ErrorMessage = "Location error: " + ex.Message; return false; }
        finally { IsLoading = false; }
    }

#if ANDROID
    /// <summary>Height above sea level (EGM2008 geoid, via Android's AltitudeConverter) from an ellipsoidal one; the
    /// ellipsoidal height unchanged before Android 14 or if the conversion fails.</summary>
    private static Task<double> SeaLevelHeightAsync(double lat, double lon, double ellipsoidal) => Task.Run(() =>
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(34)) return ellipsoidal;
        try
        {
            var loc = new Android.Locations.Location("gps") { Latitude = lat, Longitude = lon, Altitude = ellipsoidal };
            new Android.Locations.Altitude.AltitudeConverter().AddMslAltitudeToLocation(Android.App.Application.Context, loc); // disk I/O: off the UI thread
            if (loc.HasMslAltitude)
            {
                AppLog.Info($"GPS height {ellipsoidal:F1} m (ellipsoid) = {loc.MslAltitudeMeters:F1} m above sea level");
                return loc.MslAltitudeMeters;
            }
        }
        catch (Exception ex) { AppLog.Error("LocationService.SeaLevelHeight", ex); }
        return ellipsoidal;
    });
#endif
}
