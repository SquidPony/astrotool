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
    private const string Key = "observer.location.v1";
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
            _astro.Horizon = string.IsNullOrWhiteSpace(text) ? null : HorizonProfile.Parse(text);
        }
        catch (Exception ex) { AppLog.Error("LocationService.LoadHorizon", ex); _astro.Horizon = null; }
    }

    /// <summary>Save (or clear, with null) the measured horizon for the current site.</summary>
    public void SetHorizon(HorizonProfile? profile)
    {
        if (profile == null) Preferences.Default.Remove(HorizonKey);
        else Preferences.Default.Set(HorizonKey, profile.ToText());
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

            Set(new ObserverLocation
            {
                Latitude = fix.Latitude,
                Longitude = fix.Longitude,
                AltitudeMeters = fix.Altitude ?? 0,
                Name = $"GPS {fix.Latitude:F4}°, {fix.Longitude:F4}°" + (fix.Accuracy is { } a ? $" (±{a:F0} m)" : ""),
                TimeZoneId = TimeZoneInfo.Local.Id,
            });
            return true;
        }
        catch (FeatureNotSupportedException) { ErrorMessage = "This device has no location service."; return false; }
        catch (FeatureNotEnabledException) { ErrorMessage = "Location is turned off in the device settings."; return false; }
        catch (PermissionException) { ErrorMessage = "Location permission was not granted."; return false; }
        catch (Exception ex) { AppLog.Error("LocationService.UseGps", ex); ErrorMessage = "Location error: " + ex.Message; return false; }
        finally { IsLoading = false; }
    }
}
