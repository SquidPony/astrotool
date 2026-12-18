namespace AstroTool.Services;

/// <summary>
/// A page the app was asked to open from outside (the home-screen widget opens the sky view). Set by the platform
/// (Android's MainActivity, at start or when brought forward) and taken by the layout, which navigates.
/// </summary>
public static class LaunchRequest
{
    private static string? _pending;
    private static readonly object Gate = new();

    /// <summary>Raised when a request arrives (any thread).</summary>
    public static event Action? Arrived;

    public static void Open(string route)
    {
        lock (Gate) _pending = route;
        Arrived?.Invoke();
    }

    /// <summary>The waiting request, taken (null when none).</summary>
    public static string? Take()
    {
        lock (Gate)
        {
            var r = _pending;
            _pending = null;
            return r;
        }
    }
}
