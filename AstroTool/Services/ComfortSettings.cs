using System.Globalization;

namespace AstroTool.Services;

/// <summary>
/// Settings › Display comfort settings (2026-12-18): the size of the app's text and colour-blind-safe sky lines. Saved in
/// Preferences. The layout puts the text size on the app's root as the CSS variable --ts (app.css scales its type by
/// it); the sky view passes both to the renderer with its options (<see cref="SkyOptions.TextScale"/>,
/// <see cref="SkyOptions.ColorSafe"/>). The defaults leave the app as it was.
/// </summary>
public static class ComfortSettings
{
    /// <summary>Raised after a setting changed (the layout re-renders with the new text size).</summary>
    public static event Action? Changed;

    public const string Normal = "normal", Large = "large", Larger = "larger";

    /// <summary>"normal" (100 %), "large" (115 %) or "larger" (130 %).</summary>
    public static string TextSize
    {
        get => Preferences.Default.Get("ui.textSize", Normal) switch { Large => Large, Larger => Larger, _ => Normal };
        set { Preferences.Default.Set("ui.textSize", value is Large or Larger ? value : Normal); Changed?.Invoke(); }
    }

    /// <summary>The text size as a factor of the normal size.</summary>
    public static double TextScale => TextSize switch { Large => 1.15, Larger => 1.3, _ => 1 };

    /// <summary>The value for the CSS variable --ts ("1", "1.15", "1.3").</summary>
    public static string TextScaleCss => TextScale.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>Draw the sky's coloured lines (solstice and standstill lines, the Sun's and Moon's paths, the ecliptic,
    /// the equator, a body's track, the skyline, deep-sky types) in colours that stay apart for red-green colour
    /// blindness (Okabe and Ito's palette, sky.js INKS). Night vision still turns everything red.</summary>
    public static bool ColorSafe
    {
        get => Preferences.Default.Get("ui.colorSafe", false);
        set { Preferences.Default.Set("ui.colorSafe", value); Changed?.Invoke(); }
    }

    /// <summary>After a restore wrote the values (BackupService): tell the layout.</summary>
    public static void Reload() => Changed?.Invoke();
}
