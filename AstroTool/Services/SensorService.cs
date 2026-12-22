using System.Numerics;
using System.Text.Json;
using AstroTool.Core.Sky;
using Microsoft.Maui.Devices.Sensors;
#if ANDROID
using Android.Hardware;
using Android.Runtime;
#endif

namespace AstroTool.Services;

/// <summary>
/// Device attitude for window mode: where the back camera points (true azimuth, altitude) and how the screen is
/// rolled. Uses the fused orientation sensor (Android rotation vector: gyro + accelerometer + magnetometer,
/// referenced to magnetic north), corrected to true north with the local magnetic declination. Or, with the gyro heading
/// (Android's game rotation vector: gyro + accelerometer, no magnetometer), true north from a session anchor on an object,
/// a typed bearing or the compass before it was disturbed (DECISIONS.md 2026-12-17, "Gyro heading").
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
    /// as it was keeps its own origin (a level horizon corrects tilt and roll only); so do a tilt and roll left as they
    /// were (a sight too low to set the tilt passes the current one back: SkyCalibration.TiltOriginChanges).</summary>
    public void SetCorrections(double heading, double altitude, double roll, string origin = "horizon match")
    {
        if (heading != HeadingCorrection || heading == 0) SetHeadingCorrection(heading, origin);
        bool tiltOrigin = SkyCalibration.TiltOriginChanges(AltitudeCorrection, RollCorrection, altitude, roll);
        AltitudeCorrection = _altCorrection = altitude;
        RollCorrection = _rollCorrection = roll;
        if (tiltOrigin) TiltCorrectionOrigin = Origin(altitude == 0 && roll == 0 ? 0 : 1, origin);
    }

    /// <summary>Read the persisted corrections again (after a restore from backup wrote them: BackupService), so the live
    /// sky applies what Settings shows from the next reading.</summary>
    public void ReloadCorrections()
    {
        _correction = HeadingCorrection;
        _altCorrection = AltitudeCorrection;
        _rollCorrection = RollCorrection;
    }

    public void ResetCorrections()
    {
        SetCorrections(0, 0, 0);
        LastCalibration = null;
    }

    /// <summary>Where the compass correction in use came from, with its UT time ("Sun sight, 2026-12-16 14:03 UT");
    /// "" when there is none, null when it was set before the app kept this.</summary>
    public string? HeadingCorrectionOrigin
    {
        get => DeviceBoundPrefs.Get<string?>("sensor.headingCorrectionOrigin", null);
        private set => DeviceBoundPrefs.Set("sensor.headingCorrectionOrigin", value);
    }

    /// <summary>As <see cref="HeadingCorrectionOrigin"/>, for the tilt and roll corrections.</summary>
    public string? TiltCorrectionOrigin
    {
        get => DeviceBoundPrefs.Get<string?>("sensor.tiltCorrectionOrigin", null);
        private set => DeviceBoundPrefs.Set("sensor.tiltCorrectionOrigin", value);
    }

    private static string Origin(double value, string origin) =>
        value == 0 ? "" : $"{origin}, {DateTime.UtcNow:yyyy-MM-dd HH:mm} UT";

    /// <summary>The magnetic model behind <see cref="MagneticDeclination"/> (set when the sensors start), for the field
    /// log's methods; null before the first start.</summary>
    public string? MagneticModelName { get; private set; }

    private Vector3 _dir, _up;         // smoothed world vectors (east, north, up) from the magnetic rotation vector
    private Vector3 _gameDir, _gameUp; // the same from the game rotation vector (its own, arbitrary "north")
    private Quaternion _magQ, _gameQ;
    private bool _hasMagQ, _hasGameQ;

    public double Azimuth { get; private set; }   // degrees from true north, through east
    public double Altitude { get; private set; }  // degrees above the horizon
    public double Roll { get; private set; }      // degrees; rotates the sky on screen
    public double MagneticDeclination { get; private set; }

    /// <summary>Lying flat, screen up: true azimuth that the top edge of the screen points to (corrected).</summary>
    public double TopAzimuth { get; private set; }

    /// <summary>Extra heading correction (degrees, added to the azimuth) from a Sun sight or horizon match; persisted.</summary>
    public double HeadingCorrection
    {
        get => DeviceBoundPrefs.Get("sensor.headingCorrection", 0.0);
        set => DeviceBoundPrefs.Set("sensor.headingCorrection", value);
    }

    /// <summary>Tilt correction (degrees, added to the altitude) from a horizon match; persisted.</summary>
    public double AltitudeCorrection
    {
        get => DeviceBoundPrefs.Get("sensor.altitudeCorrection", 0.0);
        set => DeviceBoundPrefs.Set("sensor.altitudeCorrection", value);
    }

    /// <summary>Roll correction (degrees) from a horizon match; persisted.</summary>
    public double RollCorrection
    {
        get => DeviceBoundPrefs.Get("sensor.rollCorrection", 0.0);
        set => DeviceBoundPrefs.Set("sensor.rollCorrection", value);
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

    /// <summary>How steadily the live sky follows the phone: "responsive", "normal" (the smoothing before 2026-12-18)
    /// or "steady" (smoother, and changes under 0.3° ignored so names stop jittering while the phone is held still).
    /// Cached for the sensor callbacks, which run many times a second.</summary>
    public string Steadiness
    {
        get => _steadiness;
        set
        {
            _steadiness = value is SensorSmoothing.Responsive or SensorSmoothing.Steady ? value : SensorSmoothing.Normal;
            _smoothing = SensorSmoothing.For(_steadiness);
            Preferences.Default.Set("sensor.steadiness", _steadiness);
        }
    }
    private static string _steadiness = ReadSteadiness();
    private static Steadiness _smoothing = SensorSmoothing.For(_steadiness);
    private static string ReadSteadiness() => Preferences.Default.Get("sensor.steadiness", SensorSmoothing.Normal) switch
    {
        SensorSmoothing.Responsive => SensorSmoothing.Responsive,
        SensorSmoothing.Steady => SensorSmoothing.Steady,
        _ => SensorSmoothing.Normal,
    };

    /// <summary>Read the steadiness again from storage (after a restore wrote it: BackupService).</summary>
    public static void ReloadSteadiness() { _steadiness = ReadSteadiness(); _smoothing = SensorSmoothing.For(_steadiness); }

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

    /// <summary>The live sky can run: a compass-based orientation sensor, or at least the gyro's game rotation vector.</summary>
    public bool IsSupported => CompassAvailable || GyroSupported;

    /// <summary>The fused orientation sensor with the magnetometer (Android's rotation vector).</summary>
    public bool CompassAvailable => OrientationSensor.Default.IsSupported;

    public void Start(double latitude = 0, double longitude = 0, double heightM = 0)
    {
        if (_running || !IsSupported) return;
        _lat = latitude; _lon = longitude;
        Expected = Expectation(latitude, longitude, heightM);
        MagneticDeclination = Expected?.DeclinationDeg ?? 0;
        MagneticModelName = Expected?.Model ?? "none available on this device, no declination applied";
        _correction = HeadingCorrection;
        _altCorrection = AltitudeCorrection;
        _rollCorrection = RollCorrection;
        _running = true;
        if (CompassAvailable)
        {
            try
            {
                OrientationSensor.Default.ReadingChanged += OnReading;
                OrientationSensor.Default.Start(SensorSpeed.Game);
            }
            catch (Exception ex) { AppLog.Error("SensorService.Start", ex); }
        }
        StartFieldMonitor();
    }

    public void Stop()
    {
        if (!_running) return;
        if (CompassAvailable)
        {
            try
            {
                OrientationSensor.Default.Stop();
                OrientationSensor.Default.ReadingChanged -= OnReading;
            }
            catch (Exception ex) { AppLog.Error("SensorService.Stop", ex); }
        }
        _running = false;
        // Don't blend the next session's first reading with stale vectors.
        _dir = _up = _gameDir = _gameUp = Vector3.Zero;
        _hasMagQ = _hasGameQ = false;
        StopFieldMonitor();
        // The game frame's reference may change when its sensor is registered again: the anchor is for this session only.
        GyroAnchor = null; AutoGyro = false; MeasuredDrift = null; AnchorLostReason = null;
        _turned = 0; _lastGameMs = 0; _samples.Clear(); _fieldLeftOkMs = null;
    }

    private void OnReading(object? sender, OrientationSensorChangedEventArgs e)
    {
        var q = e.Reading.Orientation;
        _magQ = q; _hasMagQ = true;
        Smooth(ref _dir, ref _up, q);
        double az = GyroHeading.AzimuthDeg(_dir) + MagneticDeclination;
        UncorrectedAzimuth = GyroHeading.Normalize360(az);
        CompassAzimuth = GyroHeading.Normalize360(az + _correction);
        SampleHandOver();
        if (!GyroDrives) Publish(_dir, _up, MagneticDeclination + _correction);
    }

    /// <summary>A game rotation vector reading (Android, gyro + accelerometer): drives the view in gyro mode, and always
    /// counts the turn since the anchor and watches for pauses that lose it.</summary>
    private void OnGameReading(Quaternion q, long nowMs)
    {
        if (_lastGameMs > 0 && nowMs - _lastGameMs > GyroHeading.MaxGapSeconds * 1000 && GyroAnchor != null)
        {
            AnchorLostReason = $"the gyro readings paused for {(nowMs - _lastGameMs) / 1000.0:0} s (app in the background?), so its frame may have reset";
            AppLog.Info("Gyro anchor lost: " + AnchorLostReason);
            GyroAnchor = null;
        }
        _lastYawStep = _hasGameQ ? GyroHeading.YawChangeDeg(_gameQ, q) : 0;
        _turned += _lastYawStep;
        _gameQ = q; _hasGameQ = true; _lastGameMs = nowMs;
        Smooth(ref _gameDir, ref _gameUp, q);
        GameAzimuth = GyroHeading.AzimuthDeg(_gameDir);
        if (GyroDrives) Publish(_gameDir, _gameUp, GyroAnchor?.OffsetDeg ?? 0);
    }

    private static void Smooth(ref Vector3 dir, ref Vector3 up, Quaternion q)
    {
        // Device axes: x right, y top of the device, z out of the screen. World: x east, y north, z up.
        var d = Vector3.Transform(new Vector3(0, 0, -1), q); // back camera
        var screenUp = Rotation() switch
        {
            DisplayRotation.Rotation90 => new Vector3(1, 0, 0),
            DisplayRotation.Rotation180 => new Vector3(0, -1, 0),
            DisplayRotation.Rotation270 => new Vector3(-1, 0, 0),
            _ => new Vector3(0, 1, 0),
        };
        var u = Vector3.Transform(screenUp, q);
        // Smoothing against sensor jitter, as Settings › Live sky › Steadiness asks (normal: the old fixed 0.35 blend).
        var s = _smoothing;
        dir = SensorSmoothing.Step(dir, d, s);
        up = SensorSmoothing.Step(up, u, s);
    }

    /// <summary>Set the public attitude from one sensor's smoothed vectors; <paramref name="headingOffset"/> turns its
    /// frame's azimuths into true ones (declination + compass correction, or the gyro anchor's offset).</summary>
    private void Publish(Vector3 dir, Vector3 up, double headingOffset)
    {
        Azimuth = GyroHeading.Normalize360(GyroHeading.AzimuthDeg(dir) + headingOffset);
        RawAltitude = Math.Asin(Math.Clamp(dir.Z, -1, 1)) * 180 / Math.PI;
        Altitude = Math.Clamp(RawAltitude + _altCorrection, -90, 90);

        // Flat on a table the camera looks at the floor: the useful direction is where the screen's top edge points.
        TopAzimuth = GyroHeading.Normalize360(GyroHeading.AzimuthDeg(up) + headingOffset);

        // Roll: angle between the screen's up and "towards the zenith" in the plane facing the camera.
        var right = Vector3.Cross(dir, Vector3.UnitZ);
        if (right.LengthSquared() < 1e-6) right = Vector3.Cross(dir, Vector3.UnitY); // looking straight up/down
        right = Vector3.Normalize(right);
        var camUp = Vector3.Cross(right, dir);
        RawRoll = Math.Atan2(Vector3.Dot(up, right), Vector3.Dot(up, camUp)) * 180 / Math.PI;
        Roll = RawRoll + _rollCorrection;

        OnOrientationChanged?.Invoke();
    }

    // Two sensor streams at ~50 Hz each: read the display rotation at most every 200 ms rather than on every reading.
    private static DisplayRotation _rotation;
    private static long _rotationAt = -10_000;

    private static DisplayRotation Rotation()
    {
        long now = Environment.TickCount64;
        if (now - _rotationAt >= 200) { _rotation = CurrentRotation(); _rotationAt = now; }
        return _rotation;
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

    /// <summary>
    /// The field the platform's World Magnetic Model expects here and now (Android's <c>GeomagneticField</c>: declination,
    /// dip, total and horizontal strength), or null where there is no model (Windows).
    /// </summary>
    public static MagneticExpectation? Expectation(double lat, double lon, double heightM)
    {
#if ANDROID
        try
        {
            var field = new GeomagneticField((float)lat, (float)lon, (float)heightM, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            return new MagneticExpectation(field.FieldStrength, field.Inclination, field.Declination, field.HorizontalStrength,
                $"World Magnetic Model, Android {Android.OS.Build.VERSION.Release}'s built-in copy");
        }
        catch (Exception ex) { AppLog.Error("SensorService.Expectation", ex); }
#endif
        return null;
    }

    // ---------- compass trust: magnetometer check, sensor accuracy, calibrations (DECISIONS.md 2026-12-17) ----------

    private double _lat, _lon;

    /// <summary>The model's field for the place the live sky started at (null on Windows or before the first start).</summary>
    public MagneticExpectation? Expected { get; private set; }

    /// <summary>Measured field compared with the model; its level changes only after holding for a couple of seconds.</summary>
    public FieldCheck? Field { get; private set; }

    /// <summary>Smoothed total field strength from the magnetometer, µT (null until it reports).</summary>
    public double? FieldUt { get; private set; }

    /// <summary>Android's magnetometer status (3 high .. 0 unreliable), null where unknown.</summary>
    public int? MagnetometerStatus { get; private set; }

    /// <summary>Android's own heading accuracy estimate from the rotation vector, degrees, where the phone gives one.</summary>
    public double? RotationVectorAccuracyDeg { get; private set; }

    /// <summary>The last Sun, star or horizon calibration (with the corrections it set), persisted; null if none.</summary>
    public CompassCalibration? LastCalibration
    {
        get
        {
            var json = DeviceBoundPrefs.Get("sensor.calibration", "");
            if (json.Length == 0) return null;
            try { return JsonSerializer.Deserialize<CompassCalibration>(json); } catch { return null; }
        }
        set
        {
            if (value == null) DeviceBoundPrefs.Remove("sensor.calibration");
            else DeviceBoundPrefs.Set("sensor.calibration", JsonSerializer.Serialize(value));
        }
    }

    /// <summary>Keep how the corrections now in use were set: method ("star sight", "Sun sight", "horizon match"), object, sigma.</summary>
    public void NoteCalibration(string method, string target, double sightSigmaDeg) =>
        LastCalibration = new CompassCalibration(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), method, target,
            HeadingCorrection, AltitudeCorrection, sightSigmaDeg, FieldUt, _lat, _lon);

    /// <summary>How far to trust the compass right now (always an estimate; wide when nothing is known).</summary>
    public HeadingQuality CompassQuality => HeadingQualityModel.Estimate(new HeadingQualityInput(
        RotationVectorAccuracyDeg, MagnetometerStatus, Field, Expected, LastCalibration,
        DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), _lat, _lon, FieldUt));

    /// <summary>How far to trust the heading in use right now: the anchored gyro's drift model, or the compass's estimate.</summary>
    public HeadingQuality Quality
    {
        get
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (UsingGyro) return GyroHeading.Estimate(GyroAnchor!, now, _turned, MeasuredDrift);
            if (GyroDrives) return Lost(GyroHeading.NotAnchored());
            var q = CompassQuality;
            if (!GyroWanted) return q;
            var notes = new List<string> { "Gyro heading chosen but not anchored yet: the compass is used until you anchor it (☉ on an object, a known bearing, or the compass before it was disturbed)." };
            notes.AddRange(q.Notes);
            return Lost(q with { Label = q.Label + ", gyro not anchored", Notes = notes });
        }
    }

    private HeadingQuality Lost(HeadingQuality q) => AnchorLostReason is { } why
        ? q with { Notes = new[] { $"The gyro anchor was dropped: {why}. Anchor it again." }.Concat(q.Notes).ToList() }
        : q;

    /// <summary>One-sigma heading uncertainty, degrees: recorded as a sightline's azimuth error.</summary>
    public double HeadingSigmaDeg => Quality.SigmaDeg;

    // ---------- gyro heading (DECISIONS.md 2026-12-17, "Gyro heading"): game rotation vector + a session anchor ----------

    /// <summary>Where the live sky's heading comes from: "compass", "gyro" (game rotation vector, anchored) or "auto"
    /// (the compass; the gyro is offered when the field check warns). Persisted.</summary>
    public string HeadingSource
    {
        get => DeviceBoundPrefs.Get("sensor.headingSource", "compass") switch { "gyro" => "gyro", "auto" => "auto", _ => "compass" };
        set
        {
            DeviceBoundPrefs.Set("sensor.headingSource", value is "gyro" or "auto" ? value : "compass");
            if (value != "auto") AutoGyro = false;
        }
    }

    /// <summary>In Auto, the user took up the offer of the gyro heading (this session).</summary>
    public bool AutoGyro { get; set; }

    /// <summary>This device has a game rotation vector (Android: gyroscope + accelerometer). Never on Windows.</summary>
    public bool GyroSupported => _gyroSupported ??= HasGameRotationVector();
    private bool? _gyroSupported;

    /// <summary>The gyro heading is chosen (or the only heading there is, on a phone without a compass).</summary>
    public bool GyroWanted => GyroSupported && (!CompassAvailable || HeadingSource == "gyro" || (HeadingSource == "auto" && AutoGyro));

    /// <summary>The view follows the game rotation vector: anchored, or with no compass to fall back on.</summary>
    public bool GyroDrives => GyroWanted && _hasGameQ && (GyroAnchor != null || !CompassAvailable);

    /// <summary>The heading in use is the anchored gyro.</summary>
    public bool UsingGyro => GyroDrives && GyroAnchor != null;

    /// <summary>The anchor in use (session only), null when not anchored.</summary>
    public GyroAnchor? GyroAnchor { get; private set; }

    /// <summary>Drift seen between the last two independent anchors (session only).</summary>
    public MeasuredDrift? MeasuredDrift { get; private set; }

    /// <summary>Why the last anchor was dropped, until the next one.</summary>
    public string? AnchorLostReason { get; private set; }

    /// <summary>Azimuth of the back camera in the game rotation vector's own frame (arbitrary north), smoothed.</summary>
    public double GameAzimuth { get; private set; }

    /// <summary>The compass heading as corrected (declination and compass correction), whatever drives the view.</summary>
    public double CompassAzimuth { get; private set; }

    /// <summary>Net turn about the vertical since the anchor, degrees (signed; drives the scale-error part of the model).</summary>
    public double TurnedSinceAnchorDeg => _turned;

    private double _turned, _lastYawStep;
    private long _lastGameMs;

    /// <summary>Anchor the gyro heading. A drift between this anchor and the previous one is measured when they qualify.</summary>
    public void SetGyroAnchor(GyroAnchor a)
    {
        if (GyroHeading.Drift(GyroAnchor, a) is { } d) MeasuredDrift = d;
        GyroAnchor = a;
        AnchorLostReason = null;
        _turned = 0;
        AppLog.Info($"Gyro anchored: {a.Method} on {a.Target}, offset {a.OffsetDeg:F2}°, ±{a.SigmaDeg:F2}°" +
                    (MeasuredDrift is { } m ? $"; measured drift {m.ChangeDeg:+0.00;-0.00}° in {m.Minutes:F1} min" : ""));
    }

    /// <summary>Anchor the gyro on a direction now: true azimuth <paramref name="trueAzimuthDeg"/> where the game frame reads
    /// <paramref name="gameAzimuthDeg"/> (frozen when the user aimed).</summary>
    public void AnchorOn(long unixMs, string method, string target, double trueAzimuthDeg, double gameAzimuthDeg, double sigmaDeg) =>
        SetGyroAnchor(new GyroAnchor(unixMs, method, target, GyroHeading.OffsetDeg(trueAzimuthDeg, gameAzimuthDeg), sigmaDeg));

    // Compass hand-over: about once a second while the field check says "as expected", the compass's heading against the
    // game frame and its sigma, so the gyro can carry on from the compass as it was before a disturbance.
    private readonly List<HandOverSample> _samples = new();
    private long _lastSampleMs;
    private long? _fieldLeftOkMs;
    private FieldLevel _rawFieldLevel = FieldLevel.Unknown;

    private void SampleHandOver()
    {
        if (!_hasGameQ || !_hasMagQ) return;
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if (now - _lastSampleMs < 1000 || now - _lastGameMs > 1000) return;
        if (Expected == null || _rawFieldLevel != FieldLevel.Ok || Field?.Level != FieldLevel.Ok) return;
        if (Math.Abs(_lastYawStep) > 0.2) return; // turning (over ~10°/s): the two sensors' readings are not quite simultaneous
        _lastSampleMs = now;
        double offset = GyroHeading.Normalize360(GyroHeading.YawChangeDeg(_gameQ, _magQ) + MagneticDeclination + _correction);
        _samples.Add(new HandOverSample(now, offset, CompassQuality.SigmaDeg));
        if (_samples.Count > 150) _samples.RemoveRange(0, _samples.Count - 150);
    }

    /// <summary>The compass sample a hand-over would use now (from before the field changed), or null.</summary>
    public HandOverSample? HandOver =>
        GyroSupported && CompassAvailable ? GyroHeading.PickHandOver(_samples, _fieldLeftOkMs, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()) : null;

    /// <summary>Anchor the gyro on the compass as it was (see <see cref="HandOver"/>); false when there is no good sample.</summary>
    public bool HandOverToGyro()
    {
        if (HandOver is not { } s) return false;
        SetGyroAnchor(new GyroAnchor(s.UnixMs, GyroHeading.CompassHandOver, "the compass", s.OffsetDeg, s.SigmaDeg));
        return true;
    }

#if ANDROID
    private static bool HasGameRotationVector()
    {
        try
        {
            var sm = Android.App.Application.Context.GetSystemService(Android.Content.Context.SensorService).JavaCast<SensorManager>();
            return sm?.GetDefaultSensor(SensorType.GameRotationVector) != null;
        }
        catch (Exception ex) { AppLog.Error("SensorService.HasGameRotationVector", ex); return false; }
    }
#else
    private static bool HasGameRotationVector() => false;
#endif

    private const long FieldHoldMs = 2500; // a level must hold this long before it shows (no flicker while moving)
    private FieldLevel _pendingLevel = FieldLevel.Unknown;
    private long _pendingSince;

    private void OnField(double bx, double by, double bz, double? gx, double? gy, double? gz, long nowMs)
    {
        double f = MagneticCheck.Magnitude(bx, by, bz);
        FieldUt = f;
        if (Expected is not { } e) return;
        double? dip = null;
        if (gx is { } x && gy is { } y && gz is { } z)
        {
            double g = MagneticCheck.Magnitude(x, y, z);
            if (g is > 9.0 and < 10.6) dip = MagneticCheck.InclinationDeg(bx, by, bz, x, y, z); // still enough to trust
        }
        var raw = MagneticCheck.Compare(f, dip, e);
        // For the compass hand-over: when the raw level first left "as expected", before the 2.5 s hold shows it.
        _rawFieldLevel = raw.Level;
        if (raw.Level != FieldLevel.Ok) _fieldLeftOkMs ??= nowMs;
        else if (Field?.Level is FieldLevel.Ok or null) _fieldLeftOkMs = null;
        if (Field == null || raw.Level == Field.Level) { Field = raw; _pendingLevel = raw.Level; _pendingSince = nowMs; return; }
        if (raw.Level != _pendingLevel) { _pendingLevel = raw.Level; _pendingSince = nowMs; return; }
        if (nowMs - _pendingSince >= FieldHoldMs) Field = raw;
    }

#if ANDROID
    private FieldListener? _fieldListener;

    private void StartFieldMonitor()
    {
        if (_fieldListener != null) return;
        try
        {
            var sm = Android.App.Application.Context.GetSystemService(Android.Content.Context.SensorService).JavaCast<SensorManager>();
            if (sm == null) return;
            var mag = sm.GetDefaultSensor(SensorType.MagneticField);
            var game = sm.GetDefaultSensor(SensorType.GameRotationVector);
            if (mag == null && game == null) return;
            _fieldListener = new FieldListener(this, sm);
            // Gyro heading: the game rotation vector runs whenever the live sky does, so a switch or hand-over is instant.
            if (game != null) sm.RegisterListener(_fieldListener, game, SensorDelay.Game);
            if (mag == null) return;
            sm.RegisterListener(_fieldListener, mag, SensorDelay.Ui);
            var grav = sm.GetDefaultSensor(SensorType.Gravity);
            _fieldListener.GravityIsFiltered = grav != null;
            grav ??= sm.GetDefaultSensor(SensorType.Accelerometer);
            if (grav != null) sm.RegisterListener(_fieldListener, grav, SensorDelay.Ui);
            var rv = sm.GetDefaultSensor(SensorType.RotationVector);
            if (rv != null) sm.RegisterListener(_fieldListener, rv, SensorDelay.Ui);
        }
        catch (Exception ex) { AppLog.Error("SensorService.StartFieldMonitor", ex); }
    }

    private void StopFieldMonitor()
    {
        if (_fieldListener == null) return;
        try { _fieldListener.Manager.UnregisterListener(_fieldListener); }
        catch (Exception ex) { AppLog.Error("SensorService.StopFieldMonitor", ex); }
        _fieldListener.Dispose();
        _fieldListener = null;
    }

    /// <summary>Raw magnetometer (µT, calibrated by Android), gravity and the rotation vector's accuracy at UI rate; the game
    /// rotation vector at game rate.</summary>
    private sealed class FieldListener(SensorService owner, SensorManager manager) : Java.Lang.Object, ISensorEventListener
    {
        public SensorManager Manager { get; } = manager;
        public bool GravityIsFiltered { get; set; }
        private const float K = 0.15f; // ~1 s smoothing at the UI rate
        private Vector3 _b, _g;
        private bool _hasB, _hasG;

        public void OnAccuracyChanged(Sensor? sensor, [GeneratedEnum] SensorStatus accuracy)
        {
            if (sensor?.Type == SensorType.MagneticField) owner.MagnetometerStatus = (int)accuracy;
        }

        public void OnSensorChanged(SensorEvent? e)
        {
            if (e?.Sensor == null || e.Values == null || e.Values.Count < 3) return;
            try
            {
                var v = new Vector3(e.Values[0], e.Values[1], e.Values[2]);
                switch (e.Sensor.Type)
                {
                    case SensorType.MagneticField:
                        _b = _hasB ? Vector3.Lerp(_b, v, K) : v; _hasB = true;
                        owner.MagnetometerStatus = (int)e.Accuracy;
                        owner.OnField(_b.X, _b.Y, _b.Z, _hasG ? _g.X : null, _hasG ? _g.Y : null, _hasG ? _g.Z : null,
                            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                        break;
                    case SensorType.Gravity:
                    case SensorType.Accelerometer:
                        _g = _hasG ? Vector3.Lerp(_g, v, GravityIsFiltered ? 0.5f : K) : v; _hasG = true;
                        break;
                    case SensorType.GameRotationVector:
                        // values: x, y, z (axis × sin(θ/2)) and, on API 18+, w = cos(θ/2); same frame convention as MAUI's reading.
                        float w = e.Values.Count > 3 ? e.Values[3] : MathF.Sqrt(MathF.Max(0, 1 - v.LengthSquared()));
                        owner.OnGameReading(Quaternion.Normalize(new Quaternion(v, w)), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                        break;
                    case SensorType.RotationVector:
                        // values[4]: estimated heading accuracy in radians, -1 if unavailable (Android SensorEvent docs).
                        owner.RotationVectorAccuracyDeg = e.Values.Count > 4 && e.Values[4] > 0 ? e.Values[4] * 180 / Math.PI : null;
                        break;
                }
            }
            catch (Exception ex) { AppLog.Error("SensorService.FieldListener", ex); }
        }
    }
#else
    private void StartFieldMonitor() { }
    private void StopFieldMonitor() { }
#endif

    public void Dispose() => Stop();
}
