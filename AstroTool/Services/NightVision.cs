namespace AstroTool.Services;

/// <summary>Red-screen night mode (persisted). The layout applies the "night" class to the app root (and, through
/// js/screen.js, to the page root); MainPage turns its own background black and the system bars' icons dark.</summary>
public static class NightVision
{
    private const string Key = "ui.night";
    public static bool Enabled { get; private set; } = ReadSaved();
    public static event Action? Changed;

    // Read in the static initializer: a stored value that does not read (another type, after a restore or a damaged
    // settings file) falls back to off instead of breaking this class for the whole run (persistence audit 2026-12-21).
    private static bool ReadSaved()
    {
        try { return Preferences.Default.Get(Key, false); }
        catch (Exception ex) { AppLog.Error("NightVision.ReadSaved", ex); return false; }
    }

    public static void Set(bool on)
    {
        Enabled = on;
        Preferences.Default.Set(Key, on);
        ScreenSettings.Apply(); // the bars' icons
        Changed?.Invoke();
    }
}
