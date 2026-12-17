using System.Text.Json;
using AstroTool.Core.Services;
using AstroTool.Core.Sky;

namespace AstroTool.Services;

/// <summary>Which event alerts are on, and how many minutes ahead to notify.</summary>
public sealed class AlertSettings
{
    public HashSet<string> Enabled { get; set; } = new();
    public int LeadMinutes { get; set; } = 10;
}

/// <summary>
/// Local notifications for sky events at the observer's saved location, in real time (not the simulated clock).
/// Android: AlarmManager + a BroadcastReceiver posting the notification; the next 14 days are scheduled whenever the
/// app starts or the choices/location change. The scheduled list is stored, and after a reboot or an app update
/// <c>BootReceiver</c> sets the still-future alarms again without opening the app.
/// Other platforms: settings are kept but nothing is scheduled.
/// </summary>
public sealed class AlertService
{
    private const string Key = "alerts.v1";
    private readonly AstronomyService _astro;
    public AlertSettings Settings { get; }

    /// <summary>Alert choices offered in the UI: AlertKey -> label.</summary>
    public static readonly (string Key, string Label)[] Choices =
    {
        ("sun.rise", "Sunrise"), ("sun.set", "Sunset"), ("sun.culmination", "Solar noon"),
        ("twilight.civildawn", "Civil dawn"), ("twilight.civildusk", "Civil dusk"),
        ("twilight.astronomicaldusk", "Astronomical dusk (dark sky)"),
        ("moon.rise", "Moonrise"), ("moon.set", "Moonset"), ("moon.culmination", "Lunar noon"),
        ("phase.newmoon", "New Moon"), ("phase.firstquarter", "First quarter"), ("phase.fullmoon", "Full Moon"), ("phase.lastquarter", "Last quarter"),
        ("eclipse.lunareclipse", "Lunar eclipse"), ("eclipse.solareclipse", "Solar eclipse (visible here)"),
        ("season.marchequinox", "Equinoxes and solstices"),
    };

    public AlertService(AstronomyService astro)
    {
        _astro = astro;
        Settings = SkySettings.Load<AlertSettings>(Key) ?? new AlertSettings();
    }

    public bool IsSupported => DeviceInfo.Platform == DevicePlatform.Android;

    public async Task SetAsync(string key, bool on)
    {
        if (on) Settings.Enabled.Add(key); else Settings.Enabled.Remove(key);
        SkySettings.Store(Key, Settings);
        if (on && IsSupported)
        {
            var status = await MainThread.InvokeOnMainThreadAsync(() => Permissions.RequestAsync<Permissions.PostNotifications>());
            NotificationsAllowed = status == PermissionStatus.Granted;
            if (!NotificationsAllowed) AppLog.Info("Alerts: notification permission " + status);
        }
        Reschedule();
    }

    public void SetLead(int minutes)
    {
        Settings.LeadMinutes = Math.Clamp(minutes, 0, 240);
        SkySettings.Store(Key, Settings);
        Reschedule();
    }

    private static bool Matches(SkyEvent e, HashSet<string> enabled) =>
        enabled.Contains(e.AlertKey) || (e.Category == SkyEventCategory.Season && enabled.Contains("season.marchequinox"));

    /// <summary>The alerts that would fire in the next <paramref name="days"/> days (real time).</summary>
    public List<SkyEvent> Upcoming(int days = 14)
    {
        if (Settings.Enabled.Count == 0) return new();
        var now = SkyTime.Now;
        // Alerts are for where the observer lives: the saved site, not a place visited from a tool or a tour.
        var home = LocationService.Saved;
        var where = home != null ? new GeoLocation(home.Latitude, home.Longitude, home.AltitudeMeters) : _astro.Where;
        return EventEngine.Find(now, now.AddDays(days), where, includePlanets: false)
            .Where(e => Matches(e, Settings.Enabled) && e.Time.AddMinutes(-Settings.LeadMinutes) > now)
            .ToList();
    }

    private readonly object _scheduleGate = new();

    /// <summary>True when notifications are allowed (or the platform has no such permission).</summary>
    public bool NotificationsAllowed { get; private set; } = true;

    public void Reschedule()
    {
        lock (_scheduleGate) RescheduleLocked();
    }

    private void RescheduleLocked()
    {
        try
        {
#if ANDROID
            var clock = _astro.Clock;
            var items = Upcoming().Take(200).Select(e =>
            {
                var local = clock.Local(e.Time);
                string when = $"{TimeText.Clock(local)} {clock.Offset(e.Time).Label}";
                string text = (Settings.LeadMinutes > 0 ? $"In {Settings.LeadMinutes} min, at {when}" : $"Now, {when}")
                    + (string.IsNullOrEmpty(e.Detail) ? "" : " · " + e.Detail);
                return new Platforms.Android.AlertAlarm(e.Time.AddMinutes(-Settings.LeadMinutes).UnixMilliseconds, e.Title, text);
            }).ToList();
            Platforms.Android.AlertScheduler.Schedule(items);
            AppLog.Info($"Alerts: scheduled {items.Count}");
#endif
        }
        catch (Exception ex) { AppLog.Error("AlertService.Reschedule", ex); }
    }
}
