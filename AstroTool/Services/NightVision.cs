namespace AstroTool.Services;

/// <summary>Red-screen night mode (persisted). The layout applies the "night" class to the app root.</summary>
public static class NightVision
{
    private const string Key = "ui.night";
    public static bool Enabled { get; private set; } = Preferences.Default.Get(Key, false);
    public static event Action? Changed;

    public static void Set(bool on)
    {
        Enabled = on;
        Preferences.Default.Set(Key, on);
        Changed?.Invoke();
    }
}
