using System.Globalization;

namespace AstroTool.Core.Sky;

// How far to trust the phone's compass (DECISIONS.md 2026-12-17, "Compass trust pack"). Pure maths only: the app feeds
// in the Android readings (magnetometer, gravity, sensor accuracy) and the platform's World Magnetic Model values.

/// <summary>The geomagnetic field a model expects at a place and date. Strengths in nanotesla, angles in degrees;
/// inclination (dip) is positive downwards, declination positive east of true north.</summary>
public sealed record MagneticExpectation(double FieldNt, double InclinationDeg, double DeclinationDeg, double HorizontalNt, string Model);

public enum FieldLevel { Unknown, Ok, Caution, Warning }

/// <summary>
/// The measured field compared with the model. <see cref="DisturbanceUt"/> is the smallest extra field (µT) that explains
/// the difference; <see cref="PossibleHeadingErrorDeg"/> is how far a disturbance that size turns a compass when it lies
/// across the horizontal field.
/// </summary>
public sealed record FieldCheck(
    FieldLevel Level, double MeasuredUt, double ExpectedUt, double StrengthDiffFraction,
    double? MeasuredDipDeg, double ExpectedDipDeg, double? DipDiffDeg,
    double DisturbanceUt, double PossibleHeadingErrorDeg, string? Message);

/// <summary>Measured magnetic field against the model: the phone as a dip meter, to catch local anomalies.</summary>
public static class MagneticCheck
{
    // Thresholds (DECISIONS.md 2026-12-17). The model is far tighter than these: WMM2025's error model gives 1σ of 138 nT
    // in total field (0.3% of a 50 µT field) and 0.20° in dip (NOAA NCEI). A healthy phone is the larger term: Android's
    // CDD §7.3.2 allows 1.5 µT standard deviation per axis, and calibration leaves offsets of a few µT, i.e. several
    // percent and a few degrees of dip. So caution starts at 10% / 5°, and the warning at 15% / 10°.
    public const double CautionStrengthFraction = 0.10, WarningStrengthFraction = 0.15;
    public const double CautionDipDeg = 5, WarningDipDeg = 10;

    /// <summary>NOAA's blackout zone (horizontal field under 2000 nT: compasses unreliable) and caution zone (under 6000 nT).</summary>
    public const double BlackoutHorizontalNt = 2000, CautionHorizontalNt = 6000;

    public static double Magnitude(double x, double y, double z) => Math.Sqrt(x * x + y * y + z * z);

    /// <summary>
    /// Dip of the field below the horizontal, degrees (positive down, as the models give it), from a magnetometer vector and
    /// the gravity sensor's vector in the same frame. Android's accelerometer and gravity sensor read +g along the axis that
    /// points up when the phone is still, so "up" is the gravity reading itself. Null when either vector is empty.
    /// </summary>
    public static double? InclinationDeg(double bx, double by, double bz, double gx, double gy, double gz)
    {
        double b = Magnitude(bx, by, bz), g = Magnitude(gx, gy, gz);
        if (b < 1e-9 || g < 1e-9) return null;
        double s = -(bx * gx + by * gy + bz * gz) / (b * g);
        return Math.Asin(Math.Clamp(s, -1, 1)) * 180 / Math.PI;
    }

    /// <summary>
    /// The smallest disturbance (same units as the strengths) that turns a field of <paramref name="expected"/> into one of
    /// <paramref name="measured"/> whose direction differs by at least <paramref name="dipDiffDeg"/> (law of cosines).
    /// </summary>
    public static double MinDisturbance(double measured, double expected, double? dipDiffDeg)
    {
        double a = (dipDiffDeg ?? 0) * Math.PI / 180;
        return Math.Sqrt(Math.Max(0, measured * measured + expected * expected - 2 * measured * expected * Math.Cos(a)));
    }

    /// <summary>How far a disturbance of this size turns a compass needle at worst (lying across the horizontal field), degrees.</summary>
    public static double HeadingErrorFromDisturbanceDeg(double disturbance, double horizontal) =>
        horizontal <= 0 || disturbance >= horizontal ? 90 : Math.Asin(disturbance / horizontal) * 180 / Math.PI;

    /// <summary>
    /// One-sigma error of the model's declination, degrees: the WMM2025 error model's sqrt(0.26² + (5417/H)²) with H in nT
    /// (NOAA NCEI, WMM2025 uncertainty table). Large near the magnetic poles, where H is small.
    /// </summary>
    public static double DeclinationSigmaDeg(double horizontalNt) =>
        horizontalNt <= 0 ? 90 : Math.Sqrt(0.26 * 0.26 + Math.Pow(5417 / horizontalNt, 2));

    /// <summary>NOAA's polar warning for this place, or null in most of the world.</summary>
    public static string? PolarNote(MagneticExpectation e) =>
        e.HorizontalNt < BlackoutHorizontalNt
            ? $"Near the magnetic pole (horizontal field {e.HorizontalNt / 1000:0.0} µT, NOAA's blackout zone): compasses are unreliable here; calibrate on the Sun or a star."
            : e.HorizontalNt < CautionHorizontalNt
                ? $"Close to the magnetic pole (horizontal field {e.HorizontalNt / 1000:0.0} µT, NOAA's caution zone): the compass is less steady here."
                : null;

    /// <summary>Compare a measured field strength (µT) and, when the phone is still, its dip, with the model.</summary>
    public static FieldCheck Compare(double measuredUt, double? measuredDipDeg, MagneticExpectation e)
    {
        double expectedUt = e.FieldNt / 1000;
        double diff = expectedUt > 0 ? measuredUt / expectedUt - 1 : 0;
        double? dipDiff = measuredDipDeg is { } d ? d - e.InclinationDeg : null;
        double dist = MinDisturbance(measuredUt, expectedUt, dipDiff);
        double heading = HeadingErrorFromDisturbanceDeg(dist, e.HorizontalNt / 1000);
        double ad = Math.Abs(diff), add = Math.Abs(dipDiff ?? 0);
        var level = ad >= WarningStrengthFraction || add >= WarningDipDeg ? FieldLevel.Warning
            : ad >= CautionStrengthFraction || add >= CautionDipDeg ? FieldLevel.Caution
            : FieldLevel.Ok;
        string? message = level == FieldLevel.Ok ? null : Message(level, diff, dipDiff, heading);
        return new FieldCheck(level, measuredUt, expectedUt, diff, measuredDipDeg, e.InclinationDeg, dipDiff, dist, heading, message);
    }

    private static string Message(FieldLevel level, double diff, double? dipDiff, double headingDeg)
    {
        var inv = CultureInfo.InvariantCulture;
        string what;
        if (Math.Abs(diff) >= CautionStrengthFraction)
            what = $"Magnetic field {Math.Abs(diff) * 100:0}% {(diff > 0 ? "stronger" : "weaker")} than expected here";
        else
            what = $"Magnetic field dips {Math.Abs(dipDiff ?? 0).ToString("0", inv)}° {((dipDiff ?? 0) > 0 ? "more" : "less")} steeply than expected here";
        string cause = ": metal, a magnet (phone case?) or magnetic rock nearby.";
        string turn = headingDeg >= 89.5
            ? " The compass cannot be trusted at all"
            : $" Heading may be off by several degrees (a disturbance this size can turn it by up to about {headingDeg:0}°)";
        string act = level == FieldLevel.Warning
            ? "; move away from metal, or calibrate on the Sun or a star."
            : "; calibrate on the Sun or a star to be sure.";
        return what + cause + turn + act;
    }
}

/// <summary>A compass calibration, kept with the corrections it set. Times are Unix milliseconds.</summary>
public sealed record CompassCalibration(
    long UnixMs, string Method, string Target, double HeadingDeg, double TiltDeg, double SightSigmaDeg,
    double? FieldUt, double LatitudeDeg, double LongitudeDeg);

public enum HeadingLevel { Unknown, Good, Fair, Poor }

/// <summary>What the estimate is built from. Sensor status: Android's SensorStatus (3 high, 2 medium, 1 low, 0 unreliable).</summary>
public sealed record HeadingQualityInput(
    double? RotationVectorAccuracyDeg, int? MagnetometerStatus, FieldCheck? Field, MagneticExpectation? Expected,
    CompassCalibration? Calibration, long NowUnixMs, double LatitudeDeg, double LongitudeDeg, double? FieldUtNow);

/// <summary>One-sigma heading uncertainty with a short label ("compass ±3°") and the reasons behind it.</summary>
public sealed record HeadingQuality(double SigmaDeg, HeadingLevel Level, string Label, IReadOnlyList<string> Notes);

/// <summary>
/// A plain, stated model of how far the heading can be trusted (DECISIONS.md 2026-12-17). Not a measurement: it says which
/// evidence there is (sensor accuracy, a recent sight, the field check) and errs on the wide side.
/// </summary>
public static class HeadingQualityModel
{
    /// <summary>Heading sigma by Android magnetometer status when the phone gives no accuracy in degrees.</summary>
    public static double StatusSigmaDeg(int? status) => status switch
    {
        3 => 5, 2 => 10, 1 => 20, 0 or -1 => 30, _ => 10,
    };

    /// <summary>NOAA: declination from the model is "generally within 30 minutes (0.5°)" when H is not known.</summary>
    public const double DefaultDeclinationSigmaDeg = 0.5;

    /// <summary>A calibration counts fully at first, then its weight fades to nothing over this time (minutes).</summary>
    public const double CalibrationFadeMinutes = 120;

    /// <summary>One sight fixes the compass in one direction only: this share of the sensor's error stays for the rest.</summary>
    public const double CalibrationFloorShare = 0.25;

    /// <summary>Colour bands: good up to 2° (a careful sight), fair up to 8° (a healthy, uncalibrated phone), poor beyond.</summary>
    public const double GoodDeg = 2, FairDeg = 8;

    public const double StaleHours = 12, StaleDistanceKm = 1, StaleFieldFraction = 0.05;

    /// <summary>Why a calibration no longer applies (too old, another place, the field changed), or null if it still does.</summary>
    public static string? StaleReason(CompassCalibration c, long nowUnixMs, double lat, double lon, double? fieldUtNow)
    {
        double hours = (nowUnixMs - c.UnixMs) / 3.6e6;
        if (hours > StaleHours || hours < 0) return $"the last calibration is {Ago(nowUnixMs - c.UnixMs)} old";
        if (DistanceKm(c.LatitudeDeg, c.LongitudeDeg, lat, lon) > StaleDistanceKm) return "the last calibration was made at another place";
        if (fieldUtNow is { } f && c.FieldUt is { } f0 && f0 > 0 && Math.Abs(f / f0 - 1) > StaleFieldFraction)
            return $"the magnetic field has changed by {Math.Abs(f / f0 - 1) * 100:0}% since the last calibration";
        return null;
    }

    public static HeadingQuality Estimate(HeadingQualityInput i)
    {
        var notes = new List<string>();
        double sensor;
        if (i.RotationVectorAccuracyDeg is > 0 and < 180 && double.IsFinite(i.RotationVectorAccuracyDeg.Value))
        {
            sensor = i.RotationVectorAccuracyDeg.Value;
            notes.Add($"Android's own estimate of the heading: ±{sensor:0}°.");
        }
        else
        {
            sensor = StatusSigmaDeg(i.MagnetometerStatus);
            notes.Add(i.MagnetometerStatus switch
            {
                3 => "Magnetometer accuracy: high (about ±5°).",
                2 => "Magnetometer accuracy: medium (about ±10°); a figure-of-eight wave may improve it.",
                1 => "Magnetometer accuracy: low (about ±20°); wave the phone in a figure of eight.",
                0 or -1 => "Magnetometer unreliable (±30° or worse); wave the phone in a figure of eight.",
                _ => "Magnetometer accuracy unknown (assumed ±10°).",
            });
        }
        if (i.Field is { Level: FieldLevel.Caution or FieldLevel.Warning } f)
        {
            sensor = Math.Max(sensor, f.PossibleHeadingErrorDeg);
            if (f.Message != null) notes.Add(f.Message);
        }
        if (i.Expected is { } e && MagneticCheck.PolarNote(e) is { } polar) notes.Add(polar);

        double decl = i.Expected is { } ex ? MagneticCheck.DeclinationSigmaDeg(ex.HorizontalNt) : DefaultDeclinationSigmaDeg;
        double sigma = Math.Sqrt(sensor * sensor + decl * decl);

        if (i.Calibration is { } c)
        {
            string? stale = StaleReason(c, i.NowUnixMs, i.LatitudeDeg, i.LongitudeDeg, i.FieldUtNow);
            if (stale != null) notes.Add($"Calibration not counted: {stale}.");
            else
            {
                double minutes = Math.Max(0, (i.NowUnixMs - c.UnixMs) / 60000.0);
                double share = CalibrationFloorShare + (1 - CalibrationFloorShare) * Math.Min(1, minutes / CalibrationFadeMinutes);
                double cal = Math.Sqrt(c.SightSigmaDeg * c.SightSigmaDeg + Math.Pow(share * sensor, 2));
                if (cal < sigma) sigma = cal;
                notes.Add($"Calibrated on {c.Target} ({c.Method}, ±{c.SightSigmaDeg:0.0#}°) {Ago(i.NowUnixMs - c.UnixMs)} ago.");
            }
        }
        else notes.Add("Not calibrated: tap ☉ with the Sun, the Moon, a planet or a bright star in the crosshair.");

        var level = sigma <= GoodDeg ? HeadingLevel.Good : sigma <= FairDeg ? HeadingLevel.Fair : HeadingLevel.Poor;
        return new HeadingQuality(sigma, level, Label(sigma), notes);
    }

    /// <summary>"compass ±0.6°" under 1°, else whole degrees.</summary>
    public static string Label(double sigma) =>
        "compass ±" + (sigma < 1 ? sigma.ToString("0.0", CultureInfo.InvariantCulture) : Math.Round(sigma).ToString("0", CultureInfo.InvariantCulture)) + "°";

    public static string Ago(long ms)
    {
        double min = Math.Max(0, ms / 60000.0);
        return min < 1 ? "under a minute" : min < 90 ? $"{min:0} min" : min < 48 * 60 ? $"{min / 60:0} h" : $"{min / 1440:0} days";
    }

    /// <summary>Great-circle distance, km (mean Earth radius 6371 km).</summary>
    public static double DistanceKm(double lat1, double lon1, double lat2, double lon2)
    {
        double r = Math.PI / 180, dLat = (lat2 - lat1) * r, dLon = (lon2 - lon1) * r;
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) + Math.Cos(lat1 * r) * Math.Cos(lat2 * r) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * 6371 * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }
}

/// <summary>An object the compass can be calibrated on, where it appears now (refracted, topocentric, degrees).</summary>
public sealed record CalibrationTarget(string Id, string Name, SkyObjectKind Kind, double AzimuthDeg, double AltitudeDeg,
    double? Magnitude, double SeparationDeg);

/// <summary>The corrections a sight gives, or why it cannot be used.</summary>
public sealed record SightOffsets(double HeadingDeg, double TiltDeg, bool TiltUsed, double SigmaDeg, string? Refusal);

/// <summary>Calibrating the compass on the Sun, the Moon, a planet or a bright star in the crosshair.</summary>
public static class SkyCalibration
{
    /// <summary>Stars this bright or brighter (V) are offered; Polaris (V 2.0) is just inside.</summary>
    public const double StarMagnitudeLimit = 2.1;

    /// <summary>How far from the crosshair to look: the Sun and Moon are unmistakable, a star needs its name confirmed.</summary>
    public const double SearchRadiusDeg = 10, SunMoonRadiusDeg = 30;

    /// <summary>Above this the azimuth of a point is ill-defined (its error grows as 1/cos(altitude)).</summary>
    public const double MaxAltitudeDeg = 70;

    /// <summary>Below this, refraction is too uncertain to correct the tilt; the heading is still fine.</summary>
    public const double MinTiltAltitudeDeg = 3;

    /// <summary>Beyond these the sight is more likely the wrong object than a bad sensor.</summary>
    public const double MaxHeadingDeg = 30, MaxTiltDeg = 8; // 30° as the Sun sight has refused since 1.0 (tour text)

    private static readonly string[] Planets = { "mercury", "venus", "mars", "jupiter", "saturn" };

    /// <summary>Angle between two directions given as azimuth and altitude, degrees.</summary>
    public static double SeparationDeg(double az1, double alt1, double az2, double alt2)
    {
        double r = Math.PI / 180;
        double c = Math.Sin(alt1 * r) * Math.Sin(alt2 * r) + Math.Cos(alt1 * r) * Math.Cos(alt2 * r) * Math.Cos((az1 - az2) * r);
        return Math.Acos(Math.Clamp(c, -1, 1)) / r;
    }

    public static double Wrap180(double d) => ((d + 180) % 360 + 360) % 360 - 180;

    /// <summary>
    /// Objects near the crosshair (azimuth and altitude as the app shows them), nearest first, at most <paramref name="max"/>.
    /// Apparent topocentric places with standard refraction, as the sky view draws them. Stars are left out while the Sun is up.
    /// </summary>
    public static IReadOnlyList<CalibrationTarget> Candidates(SkyTime t, GeoLocation where, double az, double alt, int max = 3)
    {
        var list = new List<CalibrationTarget>();
        foreach (var (o, sunMoon) in Eligible(t, where))
        {
            double sep = SeparationDeg(o.AzimuthDeg, o.AltitudeDeg, az, alt);
            if (sep <= (sunMoon ? SunMoonRadiusDeg : SearchRadiusDeg)) list.Add(o with { SeparationDeg = sep });
        }
        return list.OrderBy(c => c.SeparationDeg).Take(max).ToList();
    }

    /// <summary>
    /// Objects at about the crosshair's altitude, whatever their azimuth, for when the heading is not known at all (a gyro
    /// heading not yet anchored on a phone without a usable compass). <see cref="CalibrationTarget.SeparationDeg"/> is the
    /// altitude difference; nearest in altitude first, then brightest. The user must confirm the name.
    /// </summary>
    public static IReadOnlyList<CalibrationTarget> CandidatesAtAltitude(SkyTime t, GeoLocation where, double alt,
        double toleranceDeg = 4, int max = 4) =>
        Eligible(t, where)
            .Select(x => x.Target with { SeparationDeg = Math.Abs(x.Target.AltitudeDeg - alt) })
            .Where(c => c.SeparationDeg <= toleranceDeg)
            .OrderBy(c => Math.Round(c.SeparationDeg, 1)).ThenBy(c => c.Magnitude ?? 99)
            .Take(max).ToList();

    /// <summary>The Sun, Moon, Mercury to Saturn and (with the Sun down) stars of V ≤ <see cref="StarMagnitudeLimit"/> that
    /// are up now; SeparationDeg is 0 here.</summary>
    private static IEnumerable<(CalibrationTarget Target, bool SunMoon)> Eligible(SkyTime t, GeoLocation where)
    {
        bool sunUp = false;
        var list = new List<(CalibrationTarget, bool)>();
        foreach (var b in SkyEngine.Bodies)
        {
            bool sunMoon = b.Id is "sun" or "moon";
            if (!sunMoon && Array.IndexOf(Planets, b.Id) < 0) continue;
            var p = SkyEngine.Place(b, t, where);
            if (b.Id == "sun") sunUp = p.AltitudeDeg > 0;
            if (p.AltitudeDeg >= -0.5) list.Add((new CalibrationTarget(b.Id, b.Name, b.Kind, p.AzimuthDeg, p.AltitudeDeg, p.Magnitude, 0), sunMoon));
        }
        if (!sunUp)
        {
            var proj = new SkyEngine.StarProjector(t, where);
            foreach (var s in SkyCatalog.BrightStars)
            {
                if (s.VMag > StarMagnitudeLimit) break; // brightest first
                var p = proj.Project(s);
                // -0.5°: set (the Sun's upper limb is still up at -0.5°)
                if (p.AltDeg >= -0.5) list.Add((new CalibrationTarget(s.Id, s.DisplayName, SkyObjectKind.Star, p.AzDeg, p.AltDeg, s.VMag, 0), false));
            }
        }
        return list;
    }

    /// <summary>
    /// Corrections from a sight: the object's true place minus the raw sensor reading (heading after the magnetic
    /// declination, before any correction). The tilt is kept as <paramref name="currentTiltDeg"/> below
    /// <see cref="MinTiltAltitudeDeg"/>. <paramref name="pointingSigmaDeg"/> is how well the object was centred; the heading
    /// sigma is that over cos(altitude).
    /// </summary>
    public static SightOffsets Offsets(CalibrationTarget target, double rawAzimuthDeg, double rawAltitudeDeg,
        double currentTiltDeg, double pointingSigmaDeg)
    {
        double heading = Wrap180(target.AzimuthDeg - rawAzimuthDeg);
        bool tiltUsed = target.AltitudeDeg >= MinTiltAltitudeDeg;
        double tilt = tiltUsed ? target.AltitudeDeg - rawAltitudeDeg : currentTiltDeg;
        double sigma = pointingSigmaDeg / Math.Cos(Math.Min(target.AltitudeDeg, 89) * Math.PI / 180);
        string? refusal = null;
        if (target.AltitudeDeg > MaxAltitudeDeg)
            refusal = $"{target.Name} is {target.AltitudeDeg:0}° high: too near the zenith to set the compass. Use an object below {MaxAltitudeDeg:0}°.";
        else if (Math.Abs(heading) > MaxHeadingDeg || (tiltUsed && Math.Abs(tilt) > MaxTiltDeg))
            refusal = $"That reading is {Math.Abs(heading):0}° in heading and {Math.Abs(tilt):0}° in tilt from {target.Name}: centre it in the crosshair and try again, or pick another object.";
        return new SightOffsets(heading, tilt, tiltUsed, sigma, refusal);
    }

    /// <summary>
    /// Whether setting the tilt and roll corrections to these values gives them a new origin (review 2026-12-18 #4): only
    /// when either actually changes, or both become zero (no origin then). A sight below <see cref="MinTiltAltitudeDeg"/>
    /// keeps the tilt as it was (<see cref="SightOffsets.TiltUsed"/> false), so it must not take the credit for it.
    /// </summary>
    public static bool TiltOriginChanges(double oldTiltDeg, double oldRollDeg, double newTiltDeg, double newRollDeg) =>
        newTiltDeg != oldTiltDeg || newRollDeg != oldRollDeg || (newTiltDeg == 0 && newRollDeg == 0);
}
