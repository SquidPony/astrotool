namespace AstroTool.Services;

/// <summary>
/// In-app dimmer, for going darker than the system's own brightness slider allows (field use at night,
/// docs/research/feature-gaps-2026-12.md "Night and screen"). One level, 0 = off, saved in Preferences:
/// <list type="bullet">
/// <item>On Android any level above 0 puts this window's backlight at the lowest value the platform allows
/// (<c>WindowManager.LayoutParams.ScreenBrightness</c>). That is never above the system's own level, so the dimmer
/// cannot make the screen brighter; Android drops the override by itself whenever another app is in front.</item>
/// <item>Above the first step, a black layer over the whole page (no touches) takes away a further share of the
/// light, up to <see cref="MaxOverlay"/>, so some of the screen always stays readable.</item>
/// </list>
/// Elsewhere (Windows) there is no backlight to set and the level drives the black layer alone.
/// </summary>
public static class ScreenDimmer
{
    private const string Key = "screen.dim";

    /// <summary>The black layer never takes away more than this share of the light.</summary>
    public const double MaxOverlay = 0.85;

    /// <summary>Slider step; on Android the first step is "backlight at its lowest" with no black layer yet.</summary>
    public const double Step = 0.05;

    /// <summary>The backlight's lowest override. 0 is documented as "the lowest value", but a few older devices
    /// switch the backlight off at 0, which would leave the screen unreadable; 0.01 is the usual floor.</summary>
    public const float LowestBacklight = 0.01f;

    public static double Level { get; private set; } = ReadSaved();

    // Read in the static initializer: a stored value that does not read, or is not a number (NaN passes Math.Clamp),
    // falls back to off instead of breaking this class for the whole run (persistence audit 2026-12-21).
    private static double ReadSaved()
    {
        try
        {
            double v = Preferences.Default.Get(Key, 0.0);
            return double.IsFinite(v) ? Math.Clamp(v, 0, 1) : 0;
        }
        catch (Exception ex) { AppLog.Error("ScreenDimmer.ReadSaved", ex); return 0; }
    }
    public static event Action? Changed;

    public static bool On => Level > 0;

    /// <summary>Whether this platform lets the app turn its window's backlight down.</summary>
    public static bool HasBacklight => DeviceInfo.Current.Platform == DevicePlatform.Android;

    /// <summary>Opacity of the black layer for the current level (0 = none).</summary>
    public static double OverlayOpacity => Overlay(Level, HasBacklight);

    public static double Overlay(double level, bool backlight)
    {
        if (level <= 0) return 0;
        double t = backlight ? (level - Step) / (1 - Step) : level;
        return Math.Clamp(t, 0, 1) * MaxOverlay;
    }

    /// <summary>A few words for the level, as shown beside the slider.</summary>
    public static string Describe(double level, bool backlight)
    {
        if (level <= 0) return "off";
        double o = Overlay(level, backlight);
        if (!backlight) return $"{o * 100:0}% darker";
        return o <= 0 ? "backlight at its lowest" : $"lowest backlight, then {o * 100:0}% darker";
    }

    public static void Set(double level)
    {
        level = Math.Clamp(Math.Round(level / Step) * Step, 0, 1);
        if (level == Level) return;
        Level = level;
        Preferences.Default.Set(Key, level);
        Apply();
        Changed?.Invoke();
    }

    /// <summary>Apply the backlight part to the current activity (no-op off Android).</summary>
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
            var window = activity.Window;
            if (window?.Attributes is not { } lp) return;
            // -1 (BRIGHTNESS_OVERRIDE_NONE): the system's own level, as if the dimmer did not exist.
            float want = On ? LowestBacklight : -1f;
            if (Math.Abs(lp.ScreenBrightness - want) < 1e-4) return;
            lp.ScreenBrightness = want;
            window.Attributes = lp;
        }
        catch (Exception ex) { AppLog.Error("ScreenDimmer.Apply", ex); }
    }
#endif
}
