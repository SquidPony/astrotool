namespace AstroTool.Services;

/// <summary>
/// How the app uses the phone's screen (owner request 2026-12-17): turn with the phone or stay in portrait or
/// landscape, and full screen (the status and navigation bars hidden; a swipe from the edge shows them for a moment).
/// Saved in Preferences and applied to the Android activity at start, on resume, on focus and when changed.
/// Other platforms keep the values but have nothing to apply.
/// While full screen is on the page runs edge to edge (MainPage): the sky is drawn under the camera cutout too, and
/// <see cref="Insets"/> tells the page how far its controls must keep clear of it.
/// </summary>
public static class ScreenSettings
{
    /// <summary>Raised after a setting changed (MainPage switches its safe area, the layout re-reads the insets).</summary>
    public static event Action? Changed;

    public const string Auto = "auto", Portrait = "portrait", Landscape = "landscape";

    /// <summary>"auto" (turns with the phone, as the system's auto-rotate allows), "portrait" or "landscape".</summary>
    public static string Orientation
    {
        get => Preferences.Default.Get("screen.orientation", Auto) switch { Portrait => Portrait, Landscape => Landscape, _ => Auto };
        set { Preferences.Default.Set("screen.orientation", value is Portrait or Landscape ? value : Auto); Apply(); Changed?.Invoke(); }
    }

    /// <summary>Hide the status and navigation bars (on by default).</summary>
    public static bool FullScreen
    {
        get => Preferences.Default.Get("screen.fullscreen", true);
        set { Preferences.Default.Set("screen.fullscreen", value); Apply(); Changed?.Invoke(); }
    }

    /// <summary>A tap on empty sky hides or shows the sky view's buttons (on by default; 2026-12-18).</summary>
    public static bool TapSkyHides
    {
        get => Preferences.Default.Get("screen.tapsky", true);
        set { Preferences.Default.Set("screen.tapsky", value); Changed?.Invoke(); }
    }

    /// <summary>Whether the page runs edge to edge now (full screen on Android).</summary>
    public static bool EdgeToEdge => FullScreen && DeviceInfo.Current.Platform == DevicePlatform.Android;

    /// <summary>
    /// How far (CSS pixels: left, top, right, bottom) the page's controls must keep clear of the screen's edges: the
    /// display cutout while the page runs edge to edge, else nothing (the page then sits inside the bars and the
    /// cutout, as before). Read natively because Android's web view does not reliably fill in env(safe-area-inset-*).
    /// Called by the layout and by the page itself after a resize (js/screen.js).
    /// </summary>
    [Microsoft.JSInterop.JSInvokable("ScreenInsets")]
    public static double[] Insets()
    {
#if ANDROID
        try
        {
            if (EdgeToEdge && Platform.CurrentActivity?.Window?.DecorView is { } decor
                && AndroidX.Core.View.ViewCompat.GetRootWindowInsets(decor) is { } wi)
            {
                var cut = wi.GetInsets(AndroidX.Core.View.WindowInsetsCompat.Type.DisplayCutout());
                double d = decor.Resources?.DisplayMetrics?.Density is float f && f > 0 ? f : 1;
                return new[] { cut.Left / d, cut.Top / d, cut.Right / d, cut.Bottom / d };
            }
        }
        catch (Exception ex) { AppLog.Error("ScreenSettings.Insets", ex); }
#endif
        return new double[4];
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
        // The bars' icons cannot be turned red. In night vision they are drawn dark on the page's black (MainPage), so
        // a bar that shows (full screen off, or swiped in) gives off almost no light; otherwise light on the dark page.
        bool night = NightVision.Enabled;
        c.AppearanceLightStatusBars = night;
        c.AppearanceLightNavigationBars = night;
        // No grey scrim behind three-button navigation (Android 10+ draws one over edge-to-edge apps).
        if (OperatingSystem.IsAndroidVersionAtLeast(29)) { window.NavigationBarContrastEnforced = false; window.StatusBarContrastEnforced = false; }
        if (FullScreen)
        {
            c.SystemBarsBehavior = AndroidX.Core.View.WindowInsetsControllerCompat.BehaviorShowTransientBarsBySwipe;
            c.Hide(bars);
        }
        else c.Show(bars);
    }
#endif
}
