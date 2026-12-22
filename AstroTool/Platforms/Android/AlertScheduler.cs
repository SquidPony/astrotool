using System.Text.Json;
using Android.App;
using Android.Content;
using AndroidX.Core.App;

namespace AstroTool.Platforms.Android;

public sealed record AlertAlarm(long AtUnixMs, string Title, string Text);

/// <summary>
/// Schedules event alarms with AlarmManager; <see cref="AlertReceiver"/> turns each into a notification. The list is
/// also stored, so <see cref="BootReceiver"/> can set the still-future alarms again after a reboot or an app update
/// (Android drops all alarms then) without opening the app.
/// </summary>
public static class AlertScheduler
{
    public const string Channel = "sky-events";
    private const int BaseRequest = 7000;
    private const string Prefs = "astrotool.alerts";
    private const string CountKey = "alerts.scheduledCount";
    private const string ListKey = "alerts.pending.v1";

    public static void Schedule(IReadOnlyList<AlertAlarm> alarms) => Schedule(global::Android.App.Application.Context, alarms);

    public static void Schedule(Context ctx, IReadOnlyList<AlertAlarm> alarms)
    {
        lock (Gate)
        {
            EnsureChannel(ctx);
            var am = (AlarmManager)ctx.GetSystemService(Context.AlarmService)!;
            var prefs = ctx.GetSharedPreferences(Prefs, FileCreationMode.Private)!;

            // Cancel what the last call scheduled (count written before scheduling, so a failure part-way can't orphan alarms).
            int old = Math.Max(prefs.GetInt(CountKey, 0), 0);
            for (int i = 0; i < old; i++)
            {
                var pi = PendingIntent.GetBroadcast(ctx, BaseRequest + i, new Intent(ctx, typeof(AlertReceiver)),
                    PendingIntentFlags.NoCreate | PendingIntentFlags.Immutable);
                if (pi != null) { am.Cancel(pi); pi.Cancel(); }
            }

            prefs.Edit()!.PutInt(CountKey, Math.Max(old, alarms.Count))!.Commit();
            for (int i = 0; i < alarms.Count; i++)
            {
                var a = alarms[i];
                var intent = new Intent(ctx, typeof(AlertReceiver));
                intent.PutExtra("title", a.Title);
                intent.PutExtra("text", a.Text);
                // Notification id tied to the event (minute + title), not the list position.
                intent.PutExtra("id", NotificationId(a));
                var pi = PendingIntent.GetBroadcast(ctx, BaseRequest + i, intent, PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable)!;
                // Inexact but allowed while idle: no special exact-alarm permission needed; Android may delay a few minutes.
                am.SetAndAllowWhileIdle(AlarmType.RtcWakeup, a.AtUnixMs, pi);
            }
            prefs.Edit()!.PutInt(CountKey, alarms.Count)!.PutString(ListKey, JsonSerializer.Serialize(alarms))!.Commit();
        }
    }

    /// <summary>Set the stored alarms again, dropping those whose time has passed. Returns how many were set.</summary>
    public static int RestoreStored(Context ctx)
    {
        var json = ctx.GetSharedPreferences(Prefs, FileCreationMode.Private)!.GetString(ListKey, null);
        if (string.IsNullOrEmpty(json)) return 0;
        List<AlertAlarm>? stored;
        try { stored = JsonSerializer.Deserialize<List<AlertAlarm>>(json); }
        catch (JsonException) { return 0; }
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var future = (stored ?? new()).Where(a => a.AtUnixMs > now && a.Title != null && a.Text != null).ToList();
        Schedule(ctx, future);
        return future.Count;
    }

    private static readonly object Gate = new();

    private static int NotificationId(AlertAlarm a) => HashCode.Combine(a.AtUnixMs / 60000, a.Title) & 0x7fffffff;

    public static void EnsureChannel(Context ctx)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(26))
        {
            var nm = (NotificationManager)ctx.GetSystemService(Context.NotificationService)!;
            if (nm.GetNotificationChannel(Channel) == null)
                nm.CreateNotificationChannel(new NotificationChannel(Channel, "Sky events", NotificationImportance.Default)
                {
                    Description = "Sunrise, moonrise, phases and other events you chose in AstroTool",
                });
        }
    }
}

[BroadcastReceiver(Enabled = true, Exported = false)]
public class AlertReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context == null || intent == null) return;
        AlertScheduler.EnsureChannel(context);
        var open = context.PackageManager?.GetLaunchIntentForPackage(context.PackageName!);
        var contentIntent = open == null ? null : PendingIntent.GetActivity(context, 0, open, PendingIntentFlags.Immutable);
        var n = new NotificationCompat.Builder(context, AlertScheduler.Channel)
            .SetSmallIcon(Resource.Drawable.ic_stat_sky)
            .SetColor(unchecked((int)0xFF4FA3E0))
            .SetContentTitle(intent.GetStringExtra("title"))
            .SetContentText(intent.GetStringExtra("text"))
            .SetAutoCancel(true)
            .SetContentIntent(contentIntent)
            .Build();
        NotificationManagerCompat.From(context).Notify(intent.GetIntExtra("id", 1), n);
    }
}

/// <summary>
/// After a reboot or an update of this app, Android has dropped every alarm: set the stored ones again (no UI), and
/// refresh the home-screen widget (<see cref="SkyWidgets"/>), which sets its own alarm again.
/// Both broadcasts are protected (only the system can send them), so exporting the receiver is safe; Android 8+
/// still delivers them to manifest receivers.
/// </summary>
[BroadcastReceiver(Enabled = true, Exported = true, DirectBootAware = false)]
[IntentFilter(new[] { Intent.ActionBootCompleted, Intent.ActionMyPackageReplaced })]
public class BootReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context == null) return;
        var action = intent?.Action;
        if (action != Intent.ActionBootCompleted && action != Intent.ActionMyPackageReplaced) return;
        try
        {
            int n = AlertScheduler.RestoreStored(context);
            AppLog.Info($"Alerts: restored {n} after {action}");
        }
        catch (Exception ex) { AppLog.Error("BootReceiver", ex); }
        // The home-screen widget's alarm was dropped too: recompute it now (nothing happens without a widget).
        SkyWidgets.SendRefresh(context);
    }
}
