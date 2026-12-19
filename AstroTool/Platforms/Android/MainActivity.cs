using Android.App;
using Android.Content.PM;
using Android.OS;
using AstroTool.Core.Sky;
using AstroTool.Services;

namespace AstroTool;

// The default launch mode: singleTask (or a ClearTop intent) would close whatever runs above this activity in its
// task when the icon or the widget brings the app back, such as the camera of a sightline photo or a file picker.
// View links (astrotool://sky?…) come in through LinkActivity, which forwards them here.
[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    // Screen orientation lock and full screen (Settings › Screen): applied at start and again whenever Android may
    // have brought the bars back (resume, focus). The dimmer's backlight override lives on this window, so Android
    // drops it whenever another app is in front; it is set again on resume.
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        ScreenSettings.Apply(this);
        ScreenDimmer.Apply(this);
        FromWidget(Intent);
        // Not when Android starts the app again from Recents with the intent it was first opened by: that link was used.
        if (savedInstanceState == null && (Intent?.Flags & Android.Content.ActivityFlags.LaunchedFromHistory) == 0) FromLink(Intent);
    }

    // Opened from the home-screen widget: show the sky view (the app may be on another page).
    protected override void OnNewIntent(Android.Content.Intent? intent)
    {
        base.OnNewIntent(intent);
        FromWidget(intent);
        FromLink(intent);
    }

    // A view link (Share this view, forwarded by LinkActivity): the sky view opens it as a visit, with the way back;
    // nothing is saved.
    private static void FromLink(Android.Content.Intent? intent)
    {
        if (intent?.Action != Android.Content.Intent.ActionView || intent.DataString is not { } link
            || !link.StartsWith(ViewLink.Scheme + ":", StringComparison.OrdinalIgnoreCase)) return;
        intent.SetAction(null); // handled once
        ViewLinkInbox.Put(link);
        LaunchRequest.Open("sky");
    }

    private static void FromWidget(Android.Content.Intent? intent)
    {
        if (intent?.GetBooleanExtra(AstroTool.Platforms.Android.SkyWidgets.OpenSkyExtra, false) != true) return;
        intent.RemoveExtra(AstroTool.Platforms.Android.SkyWidgets.OpenSkyExtra);
        LaunchRequest.Open("sky");
    }

    protected override void OnResume()
    {
        base.OnResume();
        ScreenSettings.Apply(this);
        ScreenDimmer.Apply(this);
    }

    public override void OnWindowFocusChanged(bool hasFocus)
    {
        base.OnWindowFocusChanged(hasFocus);
        if (hasFocus) ScreenSettings.ApplyBars(this);
    }
}
