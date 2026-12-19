using Android.App;
using Android.Content;
using Android.OS;
using AstroTool.Core.Sky;

namespace AstroTool;

/// <summary>
/// Takes a view link tapped in another app (<c>astrotool://sky?…</c>) and hands it to <see cref="MainActivity"/>, then
/// closes. It shows nothing, keeps no history and stays out of Recents. MainActivity keeps the default launch mode, so
/// the link is forwarded with ReorderToFront and SingleTop (never ClearTop): the running app comes forward with the
/// link in OnNewIntent, and a camera or file picker it had open is not closed. When the app is not running, MainActivity
/// starts with the link (OnCreate).
/// </summary>
[Activity(Exported = true, NoHistory = true, ExcludeFromRecents = true, TaskAffinity = "", Theme = "@android:style/Theme.NoDisplay")]
[IntentFilter(new[] { Intent.ActionView },
    Categories = new[] { Intent.CategoryDefault, Intent.CategoryBrowsable },
    DataScheme = ViewLink.Scheme, DataHost = "sky")]
public class LinkActivity : Activity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        try
        {
            if (Intent?.Action == Intent.ActionView && Intent.Data is { } data)
            {
                var forward = new Intent(this, typeof(MainActivity));
                forward.SetAction(Intent.ActionView);
                forward.SetData(data);
                forward.AddFlags(ActivityFlags.NewTask | ActivityFlags.ReorderToFront | ActivityFlags.SingleTop);
                StartActivity(forward);
            }
        }
        catch (Exception ex) { AppLog.Error("LinkActivity", ex); }
        Finish();
    }
}
