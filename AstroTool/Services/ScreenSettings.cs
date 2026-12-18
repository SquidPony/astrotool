namespace AstroTool.Services;

/// <summary>
/// How the app uses the phone's screen (owner request 2026-12-17): turn with the phone or stay in portrait or
/// landscape, and full screen (the status and navigation bars hidden; a swipe from the edge shows them for a moment).
/// Saved in Preferences and applied to the Android activity at start, on resume, on focus and when changed.
/// Other platforms keep the values but have nothing to apply.
/// </summary>
public static class ScreenSettings
{
    public const string Auto = "auto", Portrait = "portrait", Landscape = "landscape";

    /// <summary>"auto" (turns with the phone, as the system's auto-rotate allows), "portrait" or "landscape".</summary>
    public static string Orientation
    {
        get => Preferences.Default.Get("screen.orientation", Auto) switch { Portrait => Portrait, Landscape => Landscape, _ => Auto };
        set { Preferences.Default.Set("screen.orientation", value is Portrait or Landscape ? value : Auto); Apply(); }
    }

    /// <summary>Hide the status and navigation bars (on by default).</summary>
    public static bool FullScreen
    {
        get => Preferences.Default.Get("screen.fullscreen", true);
        set { Preferences.Default.Set("screen.fullscreen", value); Apply(); }
    }

    /// <summary>Apply both settings to the current activity (no-op off Android or before the activity exists).</summary>
    public static void Apply()
    {
#if ANDROID
        if (Platform.CurrentActivity is { } a) MainThread.BeginInvokeOnMainThread(() => Apply(a));
#endif
    }

#if ANDROID
    public static void Apply(Android.App.Activity activity)
    {
        try
        {
            var want = Orientation switch
            {
                // Portrait stays upright (a phone lying on a table must not flip the chart); landscape may use
                // either side, so the camera cutout can be left or right.
                Portrait => Android.Content.PM.ScreenOrientation.Portrait,
                Landscape => Android.Content.PM.ScreenOrientation.SensorLandscape,
                _ => Android.Content.PM.ScreenOrientation.Unspecified,
            };
            if (activity.RequestedOrientation != want) activity.RequestedOrientation = want;
            ApplyBars(activity);
        }
        catch (Exception ex) { AppLog.Error("ScreenSettings.Apply", ex); }
    }

    /// <summary>Hide or show the system bars. Android shows them again after some events (dialogs, the keyboard,
    /// a swipe), so this runs again whenever the window gets focus.</summary>
    public static void ApplyBars(Android.App.Activity activity)
    {
        var window = activity.Window;
        if (window == null) return;
        var c = AndroidX.Core.View.WindowCompat.GetInsetsController(window, window.DecorView);
        if (c == null) return;
        int bars = AndroidX.Core.View.WindowInsetsCompat.Type.SystemBars();
        if (FullScreen)
        {
            c.SystemBarsBehavior = AndroidX.Core.View.WindowInsetsControllerCompat.BehaviorShowTransientBarsBySwipe;
            c.Hide(bars);
        }
        else c.Show(bars);
    }
#endif
}
