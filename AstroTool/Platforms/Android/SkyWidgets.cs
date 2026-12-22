using Android.App;
using Android.Appwidget;
using Android.Content;
using Android.OS;
using Android.Text;
using Android.Text.Style;
using Android.Widget;
using AstroTool.Core.Services;
using AstroTool.Core.Sky;
using AstroTool.Services;
using AColor = Android.Graphics.Color;
using ASizeF = Android.Util.SizeF;

namespace AstroTool.Platforms.Android;

/// <summary>
/// The "sky today" home-screen widgets (<see cref="SkyWidgetProvider"/> 4 × 2, <see cref="SkyWidgetCompactProvider"/>
/// 2 × 1): today at the observer's current saved site, computed on the phone with no network by Core's
/// <see cref="WidgetSnapshots"/> (the same engines as the app) on a background thread with a time limit. When anything
/// fails the widget says "Open AstroTool" rather than show numbers it is not sure of.
/// Updates: one non-waking alarm (<see cref="AlarmType.Rtc"/>, 10-minute window) just after the next listed event or local
/// midnight, whichever is first (<see cref="WidgetSnapshot.NextRefresh"/>); the refresh button; the app when the site
/// or night vision changes (<see cref="RequestUpdate"/>); a reboot or app update (BootReceiver); a change of the phone's
/// time or zone.
/// </summary>
public static class SkyWidgets
{
    public const string ActionRefresh = "com.squidpony.astrotool.widget.REFRESH";
    /// <summary>Extra on the intent that opens the app from the widget: open the sky view.</summary>
    public const string OpenSkyExtra = "astrotool.openSky";

    private const int AlarmRequest = 7100, OpenRequest = 7101, RefreshRequest = 7102;
    private const long AlarmWindowMs = 10 * 60_000;
    private static readonly TimeSpan ComputeLimit = TimeSpan.FromSeconds(8);
    /// <summary>After a failure, try again this much later (the user can also tap refresh).</summary>
    private static readonly TimeSpan RetryAfterFailure = TimeSpan.FromHours(1);

    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static (string Key, WidgetSnapshot Snap)? _last;
    private static volatile bool _again;

    // Colours: white on the app's navy, or red on black in night vision; the next event to come in amber (red, brighter).
    private static readonly AColor DayText = AColor.White, DayNext = AColor.ParseColor("#FFFFD166");
    private static readonly AColor NightText = AColor.ParseColor("#FFE5483C"), NightNext = AColor.ParseColor("#FFFF8A7A");

    // ---------- requests ----------

    private static readonly object DebounceGate = new();
    private static System.Threading.Timer? _debounce;

    /// <summary>Ask the widgets to recompute (the site, its skyline or night vision changed). Calls within 1.5 s are
    /// merged; nothing happens when no widget is placed.</summary>
    public static void RequestUpdate()
    {
        lock (DebounceGate)
        {
            _debounce?.Dispose();
            _debounce = new System.Threading.Timer(_ => SendRefresh(global::Android.App.Application.Context), null, 1500, Timeout.Infinite);
        }
    }

    /// <summary>Send the refresh broadcast now (explicit, to this app's provider).</summary>
    public static void SendRefresh(Context ctx)
    {
        try
        {
            if (AllIds(ctx, AppWidgetManager.GetInstance(ctx)!).Count == 0) return;
            ctx.SendBroadcast(RefreshIntent(ctx));
        }
        catch (Exception ex) { AppLog.Error("SkyWidgets.SendRefresh", ex); }
    }

    private static Intent RefreshIntent(Context ctx) => new Intent(ctx, typeof(SkyWidgetProvider)).SetAction(ActionRefresh)!;

    // ---------- the update ----------

    /// <summary>Recompute (or, with <paramref name="force"/> false, reuse a snapshot still current) and redraw every
    /// placed widget, then set the next alarm. Runs off the main thread; <paramref name="pending"/> is finished at the end.</summary>
    internal static void Refresh(Context ctx, BroadcastReceiver.PendingResult? pending, bool force)
    {
        var app = ctx.ApplicationContext ?? ctx;
        _ = Task.Run(async () =>
        {
            try { await RefreshAsync(app, force); }
            catch (Exception ex) { AppLog.Error("SkyWidgets.Refresh", ex); }
            finally { pending?.Finish(); }
        });
    }

    private static async Task RefreshAsync(Context ctx, bool force)
    {
        var mgr = AppWidgetManager.GetInstance(ctx)!;
        if (AllIds(ctx, mgr).Count == 0) { CancelAlarm(ctx); return; }
        // Another refresh running: leave it a note to run again when done (the broadcast's time is short, so no long wait).
        if (!await Gate.WaitAsync(TimeSpan.FromSeconds(2))) { _again = true; return; }
        try
        {
            bool night = Preferences.Default.Get("ui.night", false);
            WidgetSnapshot? snap = null;
            string message = "Open AstroTool";
            var now = SkyTime.Now;
            try
            {
                if (CurrentSite() is not { } site) message = "Open AstroTool to choose a site";
                else
                {
                    string key = site.Key;
                    if (!force && _last is { } l && l.Key == key && now < l.Snap.NextRefresh && now >= l.Snap.DayStart) snap = l.Snap;
                    else
                    {
                        using var cts = new CancellationTokenSource(ComputeLimit);
                        var where = site.Site;
                        var watch = System.Diagnostics.Stopwatch.StartNew();
                        snap = await Task.Run(() => WidgetSnapshots.Build(where, now, cts.Token), cts.Token).WaitAsync(ComputeLimit);
                        _last = (key, snap);
                        AppLog.Info($"SkyWidgets: computed in {watch.ElapsedMilliseconds} ms; next refresh {snap.NextRefresh}");
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SkyWidgets.Compute", ex);
                snap = null;
                _last = null;
            }

            WidgetText? text = null;
            try { if (snap != null) text = WidgetText.For(snap); }
            catch (Exception ex) { AppLog.Error("SkyWidgets.Text", ex); }

            foreach (var id in AllIds(ctx, mgr))
            {
                try { mgr.UpdateAppWidget(id, Views(ctx, mgr, id, text, message, night)); }
                catch (Exception ex) { AppLog.Error("SkyWidgets.Draw", ex); }
            }

            long next = text != null && snap != null
                ? snap.NextRefresh.UnixMilliseconds
                : DateTimeOffset.UtcNow.Add(RetryAfterFailure).ToUnixTimeMilliseconds();
            ScheduleAlarm(ctx, next);
        }
        finally
        {
            Gate.Release();
            if (_again) { _again = false; Refresh(ctx, null, force: true); }
        }
    }

    /// <summary>The observer's own current site (as the alerts use it): the saved-site list read without changing it,
    /// else the single saved place of older versions (no skyline). Null before any site is saved.</summary>
    private static (WidgetSite Site, string Key)? CurrentSite()
    {
        var saved = SiteStore.ReadCurrent(FileSystem.AppDataDirectory);
        if (saved != null)
        {
            var site = new WidgetSite(string.IsNullOrWhiteSpace(saved.Name) ? "My site" : saved.Name,
                new GeoLocation(saved.Latitude, saved.Longitude, saved.HeightM),
                SiteEventCalendar.ClockFor(saved.TimeZoneId, saved.Longitude, TimeZoneInfo.Local), saved.Profile());
            return (site, string.Join("|", saved.Id, saved.Name, saved.Latitude, saved.Longitude, saved.HeightM, saved.TimeZoneId,
                saved.Horizon?.GetHashCode(), TimeZoneInfo.Local.Id));
        }
        if (LocationService.Saved is { } loc)
        {
            var site = new WidgetSite(string.IsNullOrWhiteSpace(loc.Name) ? "My site" : loc.Name!,
                new GeoLocation(loc.Latitude, loc.Longitude, loc.AltitudeMeters),
                SiteEventCalendar.ClockFor(loc.TimeZoneId, loc.Longitude, TimeZoneInfo.Local));
            return (site, string.Join("|", "legacy", loc.Name, loc.Latitude, loc.Longitude, loc.AltitudeMeters, loc.TimeZoneId, TimeZoneInfo.Local.Id));
        }
        return null;
    }

    private static List<int> AllIds(Context ctx, AppWidgetManager mgr)
    {
        var ids = new List<int>();
        foreach (var t in new[] { typeof(SkyWidgetProvider), typeof(SkyWidgetCompactProvider) })
            ids.AddRange(mgr.GetAppWidgetIds(new ComponentName(ctx, Java.Lang.Class.FromType(t))) ?? Array.Empty<int>());
        return ids;
    }

    // ---------- alarm ----------

    private static PendingIntent AlarmIntent(Context ctx) =>
        PendingIntent.GetBroadcast(ctx, AlarmRequest, RefreshIntent(ctx), PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable)!;

    private static void ScheduleAlarm(Context ctx, long atUnixMs)
    {
        var am = (AlarmManager)ctx.GetSystemService(Context.AlarmService)!;
        // Not waking the phone: the widget only matters when the screen is on, and an alarm due while the phone sleeps
        // is delivered when it wakes. A 10-minute window, not Set, which Android may deliver an hour or more late (the
        // widget would show yesterday's rows as today's). SetWindow needs no exact-alarm permission.
        long at = Math.Max(atUnixMs, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 60_000);
        am.SetWindow(AlarmType.Rtc, at, AlarmWindowMs, AlarmIntent(ctx));
    }

    internal static void CancelAlarm(Context ctx)
    {
        var am = (AlarmManager)ctx.GetSystemService(Context.AlarmService)!;
        am.Cancel(AlarmIntent(ctx));
    }

    // ---------- drawing ----------

    /// <summary>On Android 12+ the launcher picks the layout for the size it gives (compact, 4 × 2, tall); before that,
    /// the size the launcher reports.</summary>
    private static RemoteViews Views(Context ctx, AppWidgetManager mgr, int id, WidgetText? text, string message, bool night)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            return new RemoteViews(new Dictionary<ASizeF, RemoteViews>
            {
                [new ASizeF(110, 40)] = Compact(ctx, text, message, night),
                [new ASizeF(220, 95)] = Full(ctx, text, message, night, tall: false),
                [new ASizeF(220, 165)] = Full(ctx, text, message, night, tall: true),
            });
        }
        var o = mgr.GetAppWidgetOptions(id);
        int w = o?.GetInt(AppWidgetManager.OptionAppwidgetMinWidth) ?? 0;
        int h = o?.GetInt(AppWidgetManager.OptionAppwidgetMaxHeight) ?? 0;
        bool compactProvider = mgr.GetAppWidgetInfo(id)?.Provider?.ClassName?.EndsWith(nameof(SkyWidgetCompactProvider), StringComparison.Ordinal) == true;
        if (w == 0 || h == 0) return compactProvider ? Compact(ctx, text, message, night) : Full(ctx, text, message, night, tall: false);
        if (w < 200 || h < 90) return Compact(ctx, text, message, night);
        return Full(ctx, text, message, night, tall: h >= 165);
    }

    private static RemoteViews Full(Context ctx, WidgetText? t, string message, bool night, bool tall)
    {
        var v = new RemoteViews(ctx.PackageName, Resource.Layout.sky_widget);
        Common(ctx, v, night);
        var fg = night ? NightText : DayText;
        foreach (int tv in new[] { Resource.Id.widget_site, Resource.Id.widget_asof, Resource.Id.widget_sun, Resource.Id.widget_twilight,
                     Resource.Id.widget_moon, Resource.Id.widget_phase, Resource.Id.widget_next, Resource.Id.widget_next_when,
                     Resource.Id.widget_standstill, Resource.Id.widget_message })
            v.SetTextColor(tv, fg);
        v.SetInt(Resource.Id.widget_refresh, "setColorFilter", fg.ToArgb());
        v.SetOnClickPendingIntent(Resource.Id.widget_refresh,
            PendingIntent.GetBroadcast(ctx, RefreshRequest, new Intent(ctx, typeof(SkyWidgetProvider)).SetAction(ActionRefresh)!,
                PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable));

        if (t == null)
        {
            v.SetTextViewText(Resource.Id.widget_site, "AstroTool");
            v.SetTextViewText(Resource.Id.widget_asof, "");
            v.SetTextViewText(Resource.Id.widget_message, message);
            v.SetViewVisibility(Resource.Id.widget_content, global::Android.Views.ViewStates.Gone);
            v.SetViewVisibility(Resource.Id.widget_message, global::Android.Views.ViewStates.Visible);
            return v;
        }
        v.SetTextViewText(Resource.Id.widget_site, t.Site);
        v.SetTextViewText(Resource.Id.widget_asof, t.AsOf);
        var sun = new List<WidgetSpan>(t.Sun) { new(" · " + t.HorizonShort) };
        v.SetTextViewText(Resource.Id.widget_sun, Spans(sun, night));
        v.SetTextViewText(Resource.Id.widget_twilight, Spans(t.Twilight, night));
        if (tall)
        {
            v.SetTextViewText(Resource.Id.widget_moon, Spans(t.Moon, night));
            v.SetTextViewText(Resource.Id.widget_phase, t.Phase);
            v.SetTextViewText(Resource.Id.widget_next, t.NextTitle ?? "");
            v.SetTextViewText(Resource.Id.widget_next_when, t.NextWhen ?? "");
            v.SetTextViewText(Resource.Id.widget_standstill, t.Standstill ?? "");
            Show(v, Resource.Id.widget_phase, true);
            Show(v, Resource.Id.widget_next, t.NextTitle != null);
            Show(v, Resource.Id.widget_next_when, t.NextWhen != null);
            Show(v, Resource.Id.widget_standstill, t.Standstill != null);
        }
        else
        {
            // Four lines under the header: the Moon with its phase in one, the next event in one.
            v.SetTextViewText(Resource.Id.widget_moon, Spans(t.Moon.Append(new WidgetSpan(" · " + t.Lit)), night));
            v.SetTextViewText(Resource.Id.widget_next, t.NextTitle != null ? t.NextTitle + ", " + t.NextWhen : "");
            Show(v, Resource.Id.widget_phase, false);
            Show(v, Resource.Id.widget_next, t.NextTitle != null);
            Show(v, Resource.Id.widget_next_when, false);
            Show(v, Resource.Id.widget_standstill, false);
        }
        return v;
    }

    private static RemoteViews Compact(Context ctx, WidgetText? t, string message, bool night)
    {
        var v = new RemoteViews(ctx.PackageName, Resource.Layout.sky_widget_compact);
        Common(ctx, v, night);
        var fg = night ? NightText : DayText;
        foreach (int tv in new[] { Resource.Id.widget_csun, Resource.Id.widget_cmoon, Resource.Id.widget_message })
            v.SetTextColor(tv, fg);
        if (t == null)
        {
            v.SetTextViewText(Resource.Id.widget_message, message);
            v.SetViewVisibility(Resource.Id.widget_content, global::Android.Views.ViewStates.Gone);
            v.SetViewVisibility(Resource.Id.widget_message, global::Android.Views.ViewStates.Visible);
            return v;
        }
        v.SetTextViewText(Resource.Id.widget_csun, Spans(t.CompactSun, night));
        v.SetTextViewText(Resource.Id.widget_cmoon, Spans(t.CompactMoon, night));
        return v;
    }

    /// <summary>Background for day or night, and a tap anywhere opens the app on the sky view.</summary>
    private static void Common(Context ctx, RemoteViews v, bool night)
    {
        v.SetInt(Resource.Id.widget_root, "setBackgroundResource", night ? Resource.Drawable.widget_bg_night : Resource.Drawable.widget_bg);
        var open = new Intent(ctx, typeof(MainActivity));
        open.SetAction(Intent.ActionMain);
        open.AddCategory(Intent.CategoryLauncher);
        // Bring the running app forward (onNewIntent when the sky activity is on top), or start it. Not ClearTop: that
        // would close the camera or a file picker running above it, losing a photo.
        open.AddFlags(ActivityFlags.NewTask | ActivityFlags.SingleTop);
        open.PutExtra(OpenSkyExtra, true);
        v.SetOnClickPendingIntent(Resource.Id.widget_root,
            PendingIntent.GetActivity(ctx, OpenRequest, open, PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable));
    }

    private static void Show(RemoteViews v, int id, bool on) =>
        v.SetViewVisibility(id, on ? global::Android.Views.ViewStates.Visible : global::Android.Views.ViewStates.Gone);

    /// <summary>The line as styled text: the next time to come in bold and the accent colour.</summary>
    private static SpannableStringBuilder Spans(IEnumerable<WidgetSpan> line, bool night)
    {
        var sb = new SpannableStringBuilder();
        foreach (var s in line)
        {
            int start = sb.Length();
            sb.Append(s.Text);
            if (!s.Next || s.Text.Length == 0) continue;
            sb.SetSpan(new StyleSpan(global::Android.Graphics.TypefaceStyle.Bold), start, sb.Length(), SpanTypes.ExclusiveExclusive);
            sb.SetSpan(new ForegroundColorSpan(night ? NightNext : DayNext), start, sb.Length(), SpanTypes.ExclusiveExclusive);
        }
        return sb;
    }
}

/// <summary>Shared by both widget sizes: draws through <see cref="SkyWidgets"/>.</summary>
public abstract class SkyWidgetProviderBase : AppWidgetProvider
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context == null) return;
        switch (intent?.Action)
        {
            case SkyWidgets.ActionRefresh:
                SkyWidgets.Refresh(context, GoAsync(), force: true);
                return;
            case Intent.ActionTimezoneChanged:
            case Intent.ActionTimeChanged:
                TimeZoneInfo.ClearCachedData(); // the zone the site's clock falls back to
                SkyWidgets.Refresh(context, GoAsync(), force: true);
                return;
        }
        base.OnReceive(context, intent);
    }

    public override void OnUpdate(Context? context, AppWidgetManager? appWidgetManager, int[]? appWidgetIds)
    {
        if (context != null) SkyWidgets.Refresh(context, GoAsync(), force: false);
    }

    public override void OnAppWidgetOptionsChanged(Context? context, AppWidgetManager? appWidgetManager, int appWidgetId, Bundle? newOptions)
    {
        // Resized: draw again (Android 11 and older pick the layout from the size); the snapshot is reused.
        if (context != null) SkyWidgets.Refresh(context, GoAsync(), force: false);
    }

    public override void OnDisabled(Context? context)
    {
        // The last widget of this size is gone; the refresh cancels the alarm when no widget of either size is left.
        if (context != null) SkyWidgets.Refresh(context, GoAsync(), force: false);
    }
}

/// <summary>The 4 × 2 widget. Also receives the refresh alarm and the phone's time and zone changes (for both sizes;
/// both broadcasts may still be declared by apps on Android 8+).</summary>
[BroadcastReceiver(Label = "AstroTool: sky today", Exported = true)]
[IntentFilter(new[] { AppWidgetManager.ActionAppwidgetUpdate })]
[IntentFilter(new[] { Intent.ActionTimezoneChanged, Intent.ActionTimeChanged })]
[MetaData("android.appwidget.provider", Resource = "@xml/sky_widget_info")]
public class SkyWidgetProvider : SkyWidgetProviderBase { }

/// <summary>The 2 × 1 widget: today's Sun and Moon only.</summary>
[BroadcastReceiver(Label = "AstroTool: Sun and Moon", Exported = true)]
[IntentFilter(new[] { AppWidgetManager.ActionAppwidgetUpdate })]
[MetaData("android.appwidget.provider", Resource = "@xml/sky_widget_compact_info")]
public class SkyWidgetCompactProvider : SkyWidgetProviderBase { }
