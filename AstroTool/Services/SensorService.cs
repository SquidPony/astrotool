using System.Numerics;
using Microsoft.Maui.Devices.Sensors;
#if ANDROID
using Android.Runtime;
#endif

namespace AstroTool.Services;

/// <summary>
/// Device attitude for window mode: where the back camera points (true azimuth, altitude) and how the screen is
/// rolled. Uses the fused orientation sensor (Android rotation vector: gyro + accelerometer + magnetometer,
/// referenced to magnetic north), corrected to true north with the local magnetic declination.
/// </summary>
public class SensorService : IDisposable
{
    private bool _running;
    private double _correction, _altCorrection, _rollCorrection;

    /// <summary>Set the Sun-sight correction (degrees) and apply it from the next reading.</summary>
    public void SetHeadingCorrection(double degrees) => SetHeadingCorrection(degrees, "Sun sight");

    /// <summary>Set the compass correction (degrees) and apply it from the next reading; <paramref name="origin"/>
    /// ("Sun sight", "horizon match", "Moon sight"…) is kept with the time for the field log's methods.</summary>
    public void SetHeadingCorrection(double degrees, string origin)
    {
        HeadingCorrection = degrees; _correction = degrees;
        HeadingCorrectionOrigin = Origin(degrees, origin);
    }

    /// <summary>Set all three corrections (from a horizon match) and apply them from the next reading. A heading left
    /// as it was keeps its own origin (a level horizon corrects tilt and roll only).</summary>
    public void SetCorrections(double heading, double altitude, double roll, string origin = "horizon match")
    {
        if (heading != HeadingCorrection || heading == 0) SetHeadingCorrection(heading, origin);
        AltitudeCorrection = _altCorrection = altitude;
        RollCorrection = _rollCorrection = roll;
        TiltCorrectionOrigin = Origin(altitude == 0 && roll == 0 ? 0 : 1, origin);
    }

    public void ResetCorrections() => SetCorrections(0, 0, 0);

    /// <summary>Where the compass correction in use came from, with its UT time ("Sun sight, 2026-12-16 14:03 UT");
    /// "" when there is none, null when it was set before the app kept this.</summary>
    public string? HeadingCorrectionOrigin
    {
        get => Preferences.Default.Get<string?>("sensor.headingCorrectionOrigin", null);
        private set => Preferences.Default.Set("sensor.headingCorrectionOrigin", value);
    }

    /// <summary>As <see cref="HeadingCorrectionOrigin"/>, for the tilt and roll corrections.</summary>
    public string? TiltCorrectionOrigin
    {
        get => Preferences.Default.Get<string?>("sensor.tiltCorrectionOrigin", null);
        private set => Preferences.Default.Set("sensor.tiltCorrectionOrigin", value);
    }

    private static string Origin(double value, string origin) =>
        value == 0 ? "" : $"{origin}, {DateTime.UtcNow:yyyy-MM-dd HH:mm} UT";

    /// <summary>The magnetic model behind <see cref="MagneticDeclination"/> (set when the sensors start), for the field
    /// log's methods; null before the first start.</summary>
    public string? MagneticModelName { get; private set; }

    private Vector3 _dir, _up; // smoothed world vectors (east, north, up)

    public double Azimuth { get; private set; }   // degrees from true north, through east
    public double Altitude { get; private set; }  // degrees above the horizon
    public double Roll { get; private set; }      // degrees; rotates the sky on screen
    public double MagneticDeclination { get; private set; }

    /// <summary>Lying flat, screen up: true azimuth that the top edge of the screen points to (corrected).</summary>
    public double TopAzimuth { get; private set; }

    /// <summary>Extra heading correction (degrees, added to the azimuth) from a Sun sight or horizon match; persisted.</summary>
    public double HeadingCorrection
    {
        get => Preferences.Default.Get("sensor.headingCorrection", 0.0);
        set => Preferences.Default.Set("sensor.headingCorrection", value);
    }

    /// <summary>Tilt correction (degrees, added to the altitude) from a horizon match; persisted.</summary>
    public double AltitudeCorrection
    {
        get => Preferences.Default.Get("sensor.altitudeCorrection", 0.0);
        set => Preferences.Default.Set("sensor.altitudeCorrection", value);
    }

    /// <summary>Roll correction (degrees) from a horizon match; persisted.</summary>
    public double RollCorrection
    {
        get => Preferences.Default.Get("sensor.rollCorrection", 0.0);
        set => Preferences.Default.Set("sensor.rollCorrection", value);
    }

    /// <summary>
    /// How the live sky follows the phone: "auto" (flat on a table = table chart, flat overhead = overhead chart,
    /// raised = window), or locked to one of "window" (hold up), "table" (on a table, seen from above) or "overhead"
    /// (held flat above the head, seen from below). Until 2026-12-17 "table" meant either flat pose.
    /// </summary>
    public string LiveMode
    {
        get => Preferences.Default.Get("sensor.liveMode", "auto") switch { "window" => "window", "table" => "table", "overhead" => "overhead", _ => "auto" };
        set => Preferences.Default.Set("sensor.liveMode", value is "window" or "table" or "overhead" ? value : "auto");
    }

    /// <summary>Open the sky view with the live sky already on (owner request 2026-12-17).</summary>
    public bool StartLive
    {
        get => Preferences.Default.Get("sensor.startLive", false);
        set => Preferences.Default.Set("sensor.startLive", value);
    }

    /// <summary>The camera picture behind the live sky, remembered between visits.</summary>
    public bool CameraOn
    {
        get => Preferences.Default.Get("sensor.cameraOn", false);
        set => Preferences.Default.Set("sensor.cameraOn", value);
    }

    /// <summary>Azimuth before the Sun-sight correction (true north from the magnetic model only).</summary>
    public double UncorrectedAzimuth { get; private set; }

    /// <summary>Altitude and roll straight from the sensor, before the horizon-match corrections.</summary>
    public double RawAltitude { get; private set; }
    public double RawRoll { get; private set; }

    public event Action? OnOrientationChanged;

    public bool IsSupported => OrientationSensor.Default.IsSupported;

    public void Start(double latitude = 0, double longitude = 0, double heightM = 0)
    {
        if (_running || !IsSupported) return;
        var dec = Declination(latitude, longitude, heightM);
        MagneticDeclination = dec ?? 0;
        MagneticModelName = dec is null ? "none available on this device, no declination applied"
            : $"World Magnetic Model, via Android GeomagneticField on Android {DeviceInfo.Current.VersionString}";
        _correction = HeadingCorrection;
        _altCorrection = AltitudeCorrection;
        _rollCorrection = RollCorrection;
        try
        {
            OrientationSensor.Default.ReadingChanged += OnReading;
            OrientationSensor.Default.Start(SensorSpeed.Game);
            _running = true;
        }
        catch (Exception ex) { AppLog.Error("SensorService.Start", ex); }
    }

    public void Stop()
    {
        if (!_running) return;
        try
        {
            OrientationSensor.Default.Stop();
            OrientationSensor.Default.ReadingChanged -= OnReading;
        }
        catch (Exception ex) { AppLog.Error("SensorService.Stop", ex); }
        _running = false;
        _dir = _up = Vector3.Zero; // don't blend the next session's first reading with stale vectors
    }

    private void OnReading(object? sender, OrientationSensorChangedEventArgs e)
    {
        // Device axes: x right, y top of the device, z out of the screen. World: x east, y north, z up.
        var q = e.Reading.Orientation;
        var dir = Vector3.Transform(new Vector3(0, 0, -1), q); // back camera
        var screenUp = CurrentRotation() switch
        {
            DisplayRotation.Rotation90 => new Vector3(1, 0, 0),
            DisplayRotation.Rotation180 => new Vector3(0, -1, 0),
            DisplayRotation.Rotation270 => new Vector3(-1, 0, 0),
            _ => new Vector3(0, 1, 0),
        };
        var up = Vector3.Transform(screenUp, q);
        const float k = 0.35f; // light smoothing against sensor jitter
        _dir = _dir == Vector3.Zero ? dir : Vector3.Normalize(Vector3.Lerp(_dir, dir, k));
        _up = _up == Vector3.Zero ? up : Vector3.Normalize(Vector3.Lerp(_up, up, k));

        double az = Math.Atan2(_dir.X, _dir.Y) * 180 / Math.PI + MagneticDeclination;
        UncorrectedAzimuth = (az % 360 + 360) % 360;
        az += _correction;
        Azimuth = (az % 360 + 360) % 360;
        RawAltitude = Math.Asin(Math.Clamp(_dir.Z, -1, 1)) * 180 / Math.PI;
        Altitude = Math.Clamp(RawAltitude + _altCorrection, -90, 90);

        // Flat on a table the camera looks at the floor: the useful direction is where the screen's top edge points.
        double top = Math.Atan2(_up.X, _up.Y) * 180 / Math.PI + MagneticDeclination + _correction;
        TopAzimuth = (top % 360 + 360) % 360;

        // Roll: angle between the screen's up and "towards the zenith" in the plane facing the camera.
        var right = Vector3.Cross(_dir, Vector3.UnitZ);
        if (right.LengthSquared() < 1e-6) right = Vector3.Cross(_dir, Vector3.UnitY); // looking straight up/down
        right = Vector3.Normalize(right);
        var camUp = Vector3.Cross(right, _dir);
        RawRoll = Math.Atan2(Vector3.Dot(_up, right), Vector3.Dot(_up, camUp)) * 180 / Math.PI;
        Roll = RawRoll + _rollCorrection;

        OnOrientationChanged?.Invoke();
    }

    private static DisplayRotation CurrentRotation()
    {
#if ANDROID
        // Read live: MAUI's cached display info is not refreshed on a 180° landscape flip (no configuration change).
        try
        {
            var wm = global::Android.App.Application.Context.GetSystemService(global::Android.Content.Context.WindowService)
                .JavaCast<global::Android.Views.IWindowManager>();
#pragma warning disable CA1422 // DefaultDisplay is deprecated on API 30+ but still returns the current rotation
            var r = wm?.DefaultDisplay?.Rotation;
#pragma warning restore CA1422
            return r switch
            {
                global::Android.Views.SurfaceOrientation.Rotation90 => DisplayRotation.Rotation90,
                global::Android.Views.SurfaceOrientation.Rotation180 => DisplayRotation.Rotation180,
                global::Android.Views.SurfaceOrientation.Rotation270 => DisplayRotation.Rotation270,
                _ => DisplayRotation.Rotation0,
            };
        }
        catch { return DisplayRotation.Rotation0; }
#else
        try { return DeviceDisplay.Current.MainDisplayInfo.Rotation; }
        catch { return Microsoft.Maui.Devices.DisplayRotation.Rotation0; }
#endif
    }

    /// <summary>Magnetic declination (degrees east of true north) from the platform's World Magnetic Model.</summary>
    private static double? Declination(double lat, double lon, double heightM)
    {
#if ANDROID
        try
        {
            var field = new Android.Hardware.GeomagneticField((float)lat, (float)lon, (float)heightM,
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            return field.Declination;
        }
        catch (Exception ex) { AppLog.Error("SensorService.Declination", ex); }
#endif
        return null;
    }

    public void Dispose() => Stop();
}
