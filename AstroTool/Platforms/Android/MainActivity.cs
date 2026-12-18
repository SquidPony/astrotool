using Android.App;
using Android.Content.PM;
using Android.OS;
using AstroTool.Services;

namespace AstroTool;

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
    }

    // Opened from the home-screen widget: show the sky view (the app may be on another page).
    protected override void OnNewIntent(Android.Content.Intent? intent)
    {
        base.OnNewIntent(intent);
        FromWidget(intent);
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
