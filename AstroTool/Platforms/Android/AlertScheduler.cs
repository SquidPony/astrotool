using Android.App;
using Android.Content;
using AndroidX.Core.App;

namespace AstroTool.Platforms.Android;

public sealed record AlertAlarm(long AtUnixMs, string Title, string Text);

/// <summary>Schedules event alarms with AlarmManager; <see cref="AlertReceiver"/> turns each into a notification.</summary>
public static class AlertScheduler
{
    public const string Channel = "sky-events";
    private const int BaseRequest = 7000;
    private const string CountKey = "alerts.scheduledCount";

    public static void Schedule(IReadOnlyList<AlertAlarm> alarms)
    {
        var ctx = global::Android.App.Application.Context;
        EnsureChannel(ctx);
        var am = (AlarmManager)ctx.GetSystemService(Context.AlarmService)!;
        var prefs = ctx.GetSharedPreferences("astrotool.alerts", FileCreationMode.Private)!;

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
            intent.PutExtra("id", HashCode.Combine(a.AtUnixMs / 60000, a.Title) & 0x7fffffff);
            var pi = PendingIntent.GetBroadcast(ctx, BaseRequest + i, intent, PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable)!;
            // Inexact but allowed while idle: no special exact-alarm permission needed; Android may delay a few minutes.
            am.SetAndAllowWhileIdle(AlarmType.RtcWakeup, a.AtUnixMs, pi);
        }
        prefs.Edit()!.PutInt(CountKey, alarms.Count)!.Apply();
    }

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
