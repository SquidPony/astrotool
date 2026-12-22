using AstroTool.Core.Models;
using AstroTool.Core.Services;
using AstroTool.Core.Sky;
using Microsoft.Maui.Devices.Sensors;

namespace AstroTool.Services;

/// <summary>
/// The observer's place: the list of saved sites (each with its own horizon; <see cref="SiteStore"/>, migrated on first
/// run from the single site earlier versions kept), GPS fixes, presets and manual entry, and places visited from tools or
/// tours. Applies every change to <see cref="AstronomyService.Location"/> and <see cref="AstronomyService.Horizon"/>.
/// </summary>
public class LocationService
{
    internal const string Key = SavedSites.LegacyLocationKey;

    /// <summary>The observer's own current site (not a visited or tour place), or null before one is chosen. Kept in step
    /// with the site list's current site, so alerts and older builds find it where they always did.</summary>
    public static ObserverLocation? Saved => SkySettings.Load<ObserverLocation>(Key);
    private readonly AstronomyService _astro;

    public bool IsLoading { get; private set; }
    public string? ErrorMessage { get; private set; }

    /// <summary>What the last GPS request did with the fix ("added", "already saved as …").</summary>
    public string? GpsNote { get; private set; }

    /// <summary>Raised when the site list or the current site changes (any thread).</summary>
    public event Action? Changed;

    public LocationService(AstronomyService astro) { _astro = astro; }

    // ---------- the saved-site list ----------

    private SiteStore? _store;
    private bool _storeFailed; // tried once this session and failed: not retried on every render
    private readonly object _storeGate = new();

    /// <summary>The site list, opened (and migrated) on first use; null only if the app's data folder cannot be used,
    /// in which case the single saved site still works as before.</summary>
    public SiteStore? Store
    {
        get
        {
            lock (_storeGate)
            {
                if (_store != null || _storeFailed) return _store;
                try
                {
                    Directory.CreateDirectory(FileSystem.AppDataDirectory); // the app's own folder; may not exist yet on Windows
                    _store = SiteStore.Open(FileSystem.AppDataDirectory, k => Preferences.Default.Get<string?>(k, null));
                    foreach (var n in _store.LoadNotes) AppLog.Info("Sites: " + n);
                }
                catch (Exception ex) { _storeFailed = true; AppLog.Error("LocationService.OpenSites", ex); }
                return _store;
            }
        }
    }

    public IReadOnlyList<SavedSite> Sites => Store?.Sites ?? Array.Empty<SavedSite>();

    /// <summary>Problems met when the site list was opened (its file set aside, the backup copy used), for Settings ›
    /// Saved sites; empty normally.</summary>
    public IReadOnlyList<string> SiteLoadProblems => Store?.LoadProblems ?? Array.Empty<string>();

    /// <summary>The current saved site (the observer's own), whether or not a guest place is shown just now.</summary>
    public SavedSite? CurrentSite => Store?.Current;

    /// <summary>True when a place was saved by an earlier run (or chosen in this one).</summary>
    public bool HasSaved => Sites.Count > 0 || SkySettings.Load<ObserverLocation>(Key) != null;

    /// <summary>Restore the current saved site, if any. Call once at startup.</summary>
    public void Restore()
    {
        if (CurrentSite is { } site) { Apply(site); return; }
        var saved = SkySettings.Load<ObserverLocation>(Key);
        if (saved != null) _astro.Location = saved;
        LoadHorizon();
    }

    /// <summary>Show a saved site and make it the current one (the guest place, if any, is closed).</summary>
    public bool UseSite(string id)
    {
        var store = Store;
        if (store == null || !store.SetCurrent(id) || store.Find(id) is not { } site) return false;
        Apply(site);
        return true;
    }

    private void Apply(SavedSite site)
    {
        // A site saved before the list (or added at a place that had a horizon under the old per-position key) takes that
        // horizon over once; the old key is left where it is.
        if (site.Horizon == null && SavedSites.WithLegacyHorizon(site, k => Preferences.Default.Get<string?>(k, null)) is { } adopted)
        {
            try { if (Store?.Update(site.Id, s => s with { Horizon = adopted.Horizon, HorizonSource = adopted.HorizonSource }) == true) site = adopted; }
            catch (Exception ex) { AppLog.Error("LocationService.AdoptHorizon", ex); }
        }
        _home = _guest = null;
        _homeHorizon = null;
        PendingGps = null; // another site chosen: a GPS question still open is answered
        var loc = site.ToLocation();
        _astro.Location = loc;
        SkySettings.Store(Key, loc);
        _astro.Horizon = site.Profile();
        Changed?.Invoke();
    }

    /// <summary>
    /// Make a place the observer's own: the saved site with the same name and position if there is one, else a new
    /// site in the list. Used by presets, typed coordinates and GPS.
    /// </summary>
    public void Set(ObserverLocation loc) => AddSite(loc, makeCurrent: true);

    /// <summary>Add a place to the list (or find it there, same name within 15 m) and, optionally, switch to it. Returns
    /// the stored site; null when the list cannot be used (the place is then used as the single saved site).</summary>
    public SavedSite? AddSite(ObserverLocation loc, bool makeCurrent, string? notes = null, HorizonProfile? horizon = null)
    {
        var store = Store;
        if (store == null)
        {
            if (makeCurrent) { _home = _guest = null; _homeHorizon = null; _astro.Location = loc; SkySettings.Store(Key, loc); LoadHorizon(); }
            return null;
        }
        var site = SavedSite.FromLocation(loc, notes);
        if (horizon != null) site = site with { Horizon = horizon.ToStorageText(), HorizonSource = horizon.Source ?? SightlineMethods.TypedHorizon };
        var stored = store.FindSame(site) ?? store.Add(site, makeCurrent: false);
        if (makeCurrent) UseSite(stored.Id);
        else Changed?.Invoke();
        return stored;
    }

    /// <summary>Keep the guest place (opened from a tool) as a saved site, with the horizon shown for it, and make it
    /// current. False when no guest place is shown.</summary>
    public bool SaveGuestAsSite()
    {
        if (!IsGuest || _guest is not { } g) return false;
        AddSite(g, makeCurrent: true, horizon: _astro.Horizon);
        return true;
    }

    /// <summary>Change a site's name, height, time zone and notes (not its position: that would part it from its horizon).</summary>
    public void UpdateSite(string id, string name, double heightM, string? timeZoneId, string? notes)
    {
        var store = Store ?? throw new InvalidOperationException("The site list cannot be used on this device.");
        store.Update(id, s => s with
        {
            Name = name, HeightM = heightM, TimeZoneId = string.IsNullOrWhiteSpace(timeZoneId) ? null : timeZoneId,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        });
        if (store.Current?.Id == id && !IsGuest && store.Find(id) is { } site) Apply(site);
        else Changed?.Invoke();
    }

    /// <summary>Remove a saved site from the list (not the current one). The field log's sightlines are not touched.</summary>
    public bool DeleteSite(string id)
    {
        bool done = Store?.Remove(id) == true;
        if (done) Changed?.Invoke();
        return done;
    }

    /// <summary>Add the new sites of an import (never changes a saved one).</summary>
    public SiteMerge ImportSites(IEnumerable<SavedSite> sites)
    {
        var store = Store ?? throw new InvalidOperationException("The site list cannot be used on this device.");
        var done = store.Import(sites);
        if (done.ToAdd.Count > 0) Changed?.Invoke();
        return done;
    }

    /// <summary>Go to a place without saving it as the observer's own (guided tours).</summary>
    public void Visit(ObserverLocation loc)
    {
        _astro.Location = loc;
        LoadHorizon();
        Changed?.Invoke();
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
        var horizon = _homeHorizon;
        _home = _guest = null;
        _homeHorizon = null;
        _astro.Location = home;
        _astro.Horizon = horizon;
        Changed?.Invoke();
        ReturnedHome?.Invoke();
    }

    /// <summary>Raised after <see cref="ReturnHome"/> (the sky view offers the live clock again when it is not live).</summary>
    public event Action? ReturnedHome;

    /// <summary>
    /// Why a reading from the phone's sensors (a sightline, a sight on the Sun or a star, a horizon match) cannot be
    /// taken now, or null. The phone measures where she stands, so not while another place is shown (a view link, the
    /// eclipse tool, "Show in sky"): it would be saved, or the compass corrected, for that place (review 3 #1). Its time
    /// is always the real time now (<see cref="SkyTime.Now"/>), whatever the clock shows.
    /// </summary>
    public string? PhoneReadingRefusal(string what) => IsGuest
        ? $"{what}: you are viewing {_astro.Location.Name ?? "another place"}, not your own site, and the phone measures where you stand. Go back to {Home?.Name ?? "your site"} first (↩ at the top)."
        : null;

    // ---------- horizon profiles: each saved site keeps its own; other places by position (to ~100 m) ----------

    private string HorizonKey { get { var l = _astro.Location; return SavedSites.LegacyHorizonKey(l.Latitude, l.Longitude); } }

    // Where the place's profile came from (HorizonProfile.Source), beside it; profiles saved before 2026-12-17 have none.
    private string HorizonSourceKey { get { var l = _astro.Location; return SavedSites.LegacyHorizonSourceKey(l.Latitude, l.Longitude); } }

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

    /// <summary>True when the place shown is the current saved site (not a guest, tour or unsaved place).</summary>
    private bool ShowingCurrentSite(out SavedSite site)
    {
        site = CurrentSite!;
        if (site == null || IsGuest) return false;
        var l = _astro.Location;
        return Math.Abs(l.Latitude - site.Latitude) < 1e-9 && Math.Abs(l.Longitude - site.Longitude) < 1e-9;
    }

    /// <summary>Save (or clear, with null) the measured horizon for the place shown, with where it came from
    /// (<paramref name="source"/>, else the profile's own <see cref="HorizonProfile.Source"/>, else typed): into the
    /// current saved site when that is the place shown, and under the place's position as before. When the profile it
    /// replaces held measured points the new one does not keep, that profile is first copied to a file in the app's data
    /// folder (<see cref="SetAsideFolder"/>); the returned note says where (null when nothing was set aside).</summary>
    public string? SetHorizon(HorizonProfile? profile, string? source = null)
    {
        string? note = KeepReplacedSurvey(_astro.Horizon, profile is { } np ? np.WithSource(source ?? np.Source ?? SightlineMethods.TypedHorizon) : null);
        if (profile == null) { Preferences.Default.Remove(HorizonKey); Preferences.Default.Remove(HorizonSourceKey); }
        else
        {
            source ??= profile.Source ?? SightlineMethods.TypedHorizon;
            profile = profile.WithSource(source);
            Preferences.Default.Set(HorizonKey, profile.ToStorageText()); // several sources: kept in # lines before the points
            Preferences.Default.Set(HorizonSourceKey, source);
        }
        if (ShowingCurrentSite(out var site))
        {
            try
            {
                Store!.Update(site.Id, s => s with { Horizon = profile?.ToStorageText(), HorizonSource = profile?.Source });
                Changed?.Invoke();
            }
            catch (Exception ex) { AppLog.Error("LocationService.SetHorizon", ex); }
        }
        _astro.Horizon = profile;
        return note;
    }

    /// <summary>Folder in the app's data directory where replaced horizon surveys are kept (never deleted by the app).</summary>
    public static string SetAsideFolder => Path.Combine(FileSystem.AppDataDirectory, "set-aside");

    // A survey's points are the one thing in a horizon that cannot be computed again: keep a copy of a profile that held
    // measured points before it is replaced by one without them (beyond sites.v1.json.bak, which the next save rotates).
    private string? KeepReplacedSurvey(HorizonProfile? old, HorizonProfile? replacement)
    {
        try
        {
            var lost = HorizonSources.MeasuredLost(old, replacement);
            if (lost.Count == 0) return null;
            var l = _astro.Location;
            var now = DateTime.UtcNow;
            string path = SetAside.Write(SetAsideFolder, "horizon-" + HorizonFiles.Slug(l.Name ?? "place"), "txt",
                HorizonSources.SetAsideText(old!, l.Name, l.Latitude, l.Longitude, now), now);
            AppLog.Info($"Horizon: the replaced profile held {lost.Count} measured source(s); kept as {path}");
            return $"The profile it replaced held measured points; a copy was kept in the app's data folder as set-aside/{Path.GetFileName(path)}.";
        }
        catch (Exception ex)
        {
            AppLog.Error("LocationService.KeepReplacedSurvey", ex);
            return "The profile it replaced held measured points, and a copy could not be kept (" + ex.Message + ").";
        }
    }

    /// <summary>A GPS fix near a saved site but not at it, waiting for "use that site" or "add a new site here".</summary>
    public sealed record GpsChoice(SavedSite Near, double DistanceM, ObserverLocation Fix);

    /// <summary>Set when the last GPS fix was near a saved site but not at it (<see cref="ResolveGps"/> answers it); null
    /// otherwise.</summary>
    public GpsChoice? PendingGps { get; private set; }

    /// <summary>Answer <see cref="PendingGps"/>: switch to the saved site, or add the fix as a new site and use it. Returns
    /// what was done, for the message; null when nothing was pending.</summary>
    public string? ResolveGps(bool useSaved)
    {
        if (PendingGps is not { } p) return null;
        PendingGps = null;
        if (useSaved && UseSite(p.Near.Id)) return $"Using your saved site \"{p.Near.Name}\" ({p.DistanceM:F0} m from the fix).";
        Set(p.Fix);
        return "Added your GPS position as a new site; rename it in the list below.";
    }

    /// <summary>Ask for a GPS fix and use it (with the device's time zone). Returns false with <see cref="ErrorMessage"/> set on failure.</summary>
    public async Task<bool> UseGpsAsync()
    {
        IsLoading = true;
        ErrorMessage = null;
        GpsNote = null;
        PendingGps = null;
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
            var here = new ObserverLocation
            {
                Latitude = fix.Latitude,
                Longitude = fix.Longitude,
                AltitudeMeters = height ?? 0,
                Name = $"GPS {fix.Latitude:F4}°, {fix.Longitude:F4}°" + (fix.Accuracy is { } a ? $" (±{a:F0} m)" : ""),
                TimeZoneId = TimeZoneInfo.Local.Id,
                HorizontalAccuracyM = fix.Accuracy,
            };
            // Standing at a saved site (within 15 m, or the fix's accuracy if smaller): switch to it, keeping its name,
            // height and horizon, rather than adding a near copy each time. A site a little further off (an outlier stone
            // tens of metres from the main one) is not taken silently: ask (review 2026-12-18 #5).
            var match = SavedSites.MatchGps(Sites, fix.Latitude, fix.Longitude, fix.Accuracy);
            if (match.At is { } at)
            {
                UseSite(at.Id);
                GpsNote = $"You are {match.DistanceM:F0} m from your saved site \"{at.Name}\"; using it.";
                return true;
            }
            if (match.Near is { } near)
            {
                PendingGps = new GpsChoice(near, match.DistanceM, here);
                GpsNote = $"Your saved site \"{near.Name}\" is {match.DistanceM:F0} m away" +
                          (fix.Accuracy is { } acc ? $" (this fix ±{acc:F0} m)" : "") + ". Use it, or add a new site here?";
                return true;
            }
            Set(here);
            GpsNote = "Added your GPS position as a new site; rename it in the list below.";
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
