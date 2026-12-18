using AstroTool.Core.Services;
using AstroTool.Core.Sky;

namespace AstroTool.Services;

/// <summary>
/// What the app knows about how a sightline is being measured, gathered at the moment it is recorded (device, magnetic
/// model and declination, corrections and where they came from, GPS accuracy, horizon source, version). The rules
/// (kind, ±) are in Core's <see cref="SightlineMethods"/>.
/// </summary>
public static class SightlineMethodCapture
{
    /// <summary>A reading from the phone's orientation sensor in the live sky view; on the gyro heading, with its anchor,
    /// the minutes since it and the drift assumed (DECISIONS.md 2026-12-17, "Gyro heading").</summary>
    public static SightlineMethod Phone(SensorService sensors, AstronomyService astro) =>
        SightlineMethods.ForPhone(Device(), sensors.MagneticModelName, sensors.MagneticDeclination,
            sensors.HeadingCorrection, sensors.HeadingCorrectionOrigin, sensors.AltitudeCorrection, sensors.TiltCorrectionOrigin,
            PositionSource(astro), astro.Location.HorizontalAccuracyM, HorizonSource(astro), AppVersion(),
            sensors.UsingGyro && sensors.GyroAnchor is { } a
                ? GyroHeading.MethodText(a, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), sensors.TurnedSinceAnchorDeg, sensors.MeasuredDrift)
                : null);

    /// <summary>A reading typed in the Sightline panel: the observer's kind and instrument, the app's site facts.</summary>
    public static SightlineMethod Typed(string kind, string? instrument, AstronomyService astro) =>
        SightlineMethods.ForTyped(kind, instrument, PositionSource(astro), astro.Location.HorizontalAccuracyM,
            HorizonSource(astro), AppVersion());

    public static string? AppVersion()
    {
        try { return AppInfo.Current.VersionString; } catch { return null; }
    }

    private static string? Device()
    {
        try
        {
            var d = DeviceInfo.Current;
            string maker = d.Manufacturer?.Trim() ?? "", model = d.Model?.Trim() ?? "";
            string name = model.StartsWith(maker, StringComparison.OrdinalIgnoreCase) ? model : (maker + " " + model).Trim();
            return name.Length == 0 ? null : name;
        }
        catch { return null; }
    }

    // A place from a GPS fix carries its accuracy; one fixed before the app kept it is still named "GPS …".
    private static string PositionSource(AstronomyService astro) =>
        astro.Location.HorizontalAccuracyM != null || (astro.Location.Name ?? "").StartsWith("GPS ", StringComparison.Ordinal)
            ? SightlineMethods.PositionGps : SightlineMethods.PositionTyped;

    private static string HorizonSource(AstronomyService astro) =>
        astro.Horizon is not { } h ? SightlineMethods.NoHorizon : h.Source ?? "saved profile (source not recorded)";
}
