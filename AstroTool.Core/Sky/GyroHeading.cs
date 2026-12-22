using System.Globalization;
using System.Numerics;

namespace AstroTool.Core.Sky;

// Gyro heading (DECISIONS.md 2026-12-17, "Gyro heading"): when the magnetometer is disturbed or missing, the live sky can
// take its heading from Android's game rotation vector (gyroscope + accelerometer, no magnetometer). That frame's "north"
// is arbitrary and drifts, so it needs an anchor (an object in the crosshair, a surveyed bearing, or the compass while it
// was still trustworthy) and an honest, growing uncertainty. Pure maths only; the app feeds in the sensor quaternions.

/// <summary>
/// An anchor for the gyro heading: true azimuth = the game-rotation frame's azimuth + <see cref="OffsetDeg"/>. Kept for the
/// session only: the game frame's reference may change when the sensor is registered again. Times are Unix milliseconds.
/// </summary>
/// <param name="Method">"star sight", "Sun sight", "Moon sight", "planet sight", "known bearing", "compass hand-over",
/// "horizon match".</param>
/// <param name="Target">What it was anchored on: "Arcturus", "a landmark at 123.4°", "the compass", "the skyline".</param>
/// <param name="SigmaDeg">One-sigma error of the anchor itself (the sight, the bearing, or the compass at hand-over).</param>
public sealed record GyroAnchor(long UnixMs, string Method, string Target, double OffsetDeg, double SigmaDeg)
{
    /// <summary>The few words for the chip: "Arcturus", "landmark", "compass", "skyline".</summary>
    public string ShortTarget => Method switch
    {
        GyroHeading.KnownBearing => "landmark",
        GyroHeading.CompassHandOver => "compass",
        GyroHeading.HorizonMatch => "skyline",
        _ => Target,
    };
}

/// <summary>The compass's heading against the game frame at one moment, kept for a hand-over to the gyro.</summary>
public sealed record HandOverSample(long UnixMs, double OffsetDeg, double SigmaDeg);

/// <summary>Drift seen between two anchors: the frame's offset changed by <see cref="ChangeDeg"/> over <see cref="Minutes"/>.</summary>
public sealed record MeasuredDrift(double ChangeDeg, double Minutes)
{
    public double DegPerMinute => Minutes > 0 ? Math.Abs(ChangeDeg) / Minutes : 0;
}

public static class GyroHeading
{
    public const string KnownBearing = "known bearing", CompassHandOver = "compass hand-over", HorizonMatch = "horizon match";

    /// <summary>
    /// Assumed heading drift of the game rotation vector, degrees per minute (an assumption, DECISIONS.md 2026-12-17).
    /// Android publishes no bound for it ("allowed to drift by the same order of magnitude as the gyroscope drifts around
    /// the Z axis", source.android.com sensor types); the CDD only strongly recommends a stationary gyro calibration error
    /// under 0.01 rad/s (34°/min) for ordinary phones and under 0.002 rad/s (7°/min) for high-fidelity ones. Phones with
    /// a working online bias calibration do far better at rest; apps that integrate the gyro while the phone is moved
    /// about saw 25–65° within 10 minutes (Zhou et al., MobiCom 2014). 1°/min is a middle, stated value.
    /// </summary>
    public const double DriftDegPerMinute = 1.0;

    /// <summary>Assumed gyro scale error: this share of the net turn about the vertical since the anchor (assumption:
    /// 1%; the CDD's high-fidelity gyro asks for ≤ 0.2% non-linearity, ordinary phones are not bound).</summary>
    public const double TurnShare = 0.01;

    /// <summary>A pause in the game-rotation readings longer than this (app in the background, sensor stopped) loses
    /// the anchor: the frame may have been reset meanwhile.</summary>
    public const double MaxGapSeconds = 10;

    /// <summary>Two anchors at least this far apart give a measured drift.</summary>
    public const double MinDriftMinutes = 2;

    /// <summary>Above this one-sigma (degrees) a gyro heading is not recorded as a sightline: re-anchor first (review
    /// 2026-12-18 #8). About 25 minutes after an anchor at the assumed drift.</summary>
    public const double MaxRecordSigmaDeg = 25;

    /// <summary>The σ shown and recorded never exceeds this (degrees): beyond it the direction is simply unknown, and a
    /// field-log row stays within what <see cref="FieldData.Check"/> has always accepted.</summary>
    public const double MaxSigmaDeg = 180;

    /// <summary>Why a sightline may not be recorded on the gyro heading with this σ, or null when it may.</summary>
    public static string? RecordRefusal(double sigmaDeg) =>
        !double.IsFinite(sigmaDeg) || sigmaDeg > MaxRecordSigmaDeg
            ? $"Not recorded: the gyro heading has drifted to about ±{Num(Math.Min(sigmaDeg, MaxSigmaDeg))}° (over ±{MaxRecordSigmaDeg.ToString("0", Inv)}°). Re-anchor it first (☉ on an object, a known bearing, or the skyline), then record."
            : null;

    /// <summary>Default ± of a typed bearing (assumed: a bearing from a survey or a GIS measurement); the user can change it.</summary>
    public const double TypedBearingSigmaDeg = 0.5;

    /// <summary>Compass hand-over: the sample must be this much older than the moment the field check first left "as
    /// expected" (the check holds a level for 2.5 s before showing it), and at most this old.</summary>
    public const long HandOverSettleMs = 5000, HandOverMaxAgeMs = 120_000;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static double Normalize360(double d) => (d % 360 + 360) % 360;

    public static double Wrap180(double d) => ((d + 180) % 360 + 360) % 360 - 180;

    /// <summary>Azimuth of a world vector (x east, y north, z up), degrees from the frame's north through east.</summary>
    public static double AzimuthDeg(Vector3 v) => Normalize360(Math.Atan2(v.X, v.Y) * 180 / Math.PI);

    /// <summary>Offset from the game frame to true north: the object's true azimuth minus the frame's azimuth of the crosshair.</summary>
    public static double OffsetDeg(double trueAzimuthDeg, double frameAzimuthDeg) => Normalize360(trueAzimuthDeg - frameAzimuthDeg);

    /// <summary>True azimuth from the game frame's azimuth and an anchor's offset.</summary>
    public static double Apply(double frameAzimuthDeg, double offsetDeg) => Normalize360(frameAzimuthDeg + offsetDeg);

    /// <summary>
    /// How far a world frame turned about the vertical from <paramref name="from"/> to <paramref name="to"/> (device-to-world
    /// quaternions, world x east, y north, z up), as an azimuth change in degrees (clockwise seen from above, −180..180): a
    /// device vector with azimuth a under <paramref name="from"/> has azimuth a + result under <paramref name="to"/>, as
    /// far as the turn is about the vertical. Used both for the turn between two readings of one sensor and for the
    /// offset between the magnetic and the game frame (they share gravity, so they differ by a turn about the vertical).
    /// </summary>
    public static double YawChangeDeg(Quaternion from, Quaternion to)
    {
        var d = Quaternion.Multiply(to, Quaternion.Conjugate(from)); // world-frame rotation taking from to to
        if (Math.Abs(d.W) < 1e-9 && Math.Abs(d.Z) < 1e-9) return 0;   // a half-turn about a horizontal axis: no twist part
        double twist = 2 * Math.Atan2(d.Z, d.W) * 180 / Math.PI;      // counter-clockwise about up
        return Wrap180(-twist);
    }

    /// <summary>The rate the model uses: the assumed one, or a larger measured one (it never narrows below the assumption).</summary>
    public static double RateDegPerMinute(MeasuredDrift? measured) =>
        Math.Max(DriftDegPerMinute, measured?.DegPerMinute ?? 0);

    /// <summary>
    /// One-sigma error of the gyro heading: sqrt(anchor² + (rate × minutes)² + (<see cref="TurnShare"/> × |turn|)²).
    /// </summary>
    public static double SigmaDeg(GyroAnchor a, long nowUnixMs, double netTurnDeg, double rateDegPerMinute)
    {
        double minutes = Math.Max(0, (nowUnixMs - a.UnixMs) / 60000.0);
        double drift = rateDegPerMinute * minutes, turn = TurnShare * Math.Abs(netTurnDeg);
        return Math.Sqrt(a.SigmaDeg * a.SigmaDeg + drift * drift + turn * turn);
    }

    /// <summary>
    /// Drift between a previous anchor and a new one, when both are independent fixes (a sight, a bearing or a skyline, not a
    /// hand-over from the compass) made at least <see cref="MinDriftMinutes"/> apart in one unbroken run of the sensor.
    /// The change includes the anchors' own errors and any drift from turning; it is shown, and only ever widens the model.
    /// </summary>
    public static MeasuredDrift? Drift(GyroAnchor? previous, GyroAnchor next)
    {
        if (previous == null || previous.Method == CompassHandOver || next.Method == CompassHandOver) return null;
        double minutes = (next.UnixMs - previous.UnixMs) / 60000.0;
        if (minutes < MinDriftMinutes) return null;
        return new MeasuredDrift(Wrap180(next.OffsetDeg - previous.OffsetDeg), minutes);
    }

    /// <summary>
    /// The compass sample to hand over to the gyro: with the field still as expected (<paramref name="fieldLeftOkMs"/> null)
    /// the newest one, if at most a few seconds old; after the field changed, the newest one taken at least
    /// <see cref="HandOverSettleMs"/> before it first left "as expected". Never older than <see cref="HandOverMaxAgeMs"/>.
    /// </summary>
    public static HandOverSample? PickHandOver(IReadOnlyList<HandOverSample> samples, long? fieldLeftOkMs, long nowUnixMs)
    {
        long latest = fieldLeftOkMs is { } left ? left - HandOverSettleMs : nowUnixMs;
        HandOverSample? best = null;
        foreach (var s in samples)
            if (s.UnixMs <= latest && nowUnixMs - s.UnixMs <= HandOverMaxAgeMs && (best == null || s.UnixMs > best.UnixMs)) best = s;
        if (best != null && fieldLeftOkMs == null && nowUnixMs - best.UnixMs > 5000) return null; // stale while the field is fine
        return best;
    }

    /// <summary>A typed true azimuth: "123.4", "123,4", "123.4°", "123° 24′", "123 24". Null if it is not one (0 ≤ az &lt; 360).</summary>
    public static double? ParseBearing(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var t = text.Trim().Replace(',', '.').Replace("°", " ").Replace("′", " ").Replace("'", " ").Replace("″", " ").Replace("\"", " ");
        var parts = t.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length is 0 or > 3) return null;
        double total = 0, scale = 1;
        for (int i = 0; i < parts.Length; i++)
        {
            if (!double.TryParse(parts[i], NumberStyles.Float, Inv, out var v) || !double.IsFinite(v) || v < 0) return null;
            if (i > 0 && v >= 60) return null;
            total += v / scale;
            scale *= 60;
        }
        return total is >= 0 and < 360 ? total : null;
    }

    /// <summary>One-sigma error of an anchor on a typed bearing: the bearing's own ± and the aim, which grows as 1/cos(altitude).</summary>
    public static double BearingAnchorSigmaDeg(double bearingSigmaDeg, double pointingSigmaDeg, double altitudeDeg) =>
        Math.Sqrt(bearingSigmaDeg * bearingSigmaDeg + Math.Pow(pointingSigmaDeg / Math.Cos(Math.Min(Math.Abs(altitudeDeg), 80) * Math.PI / 180), 2));

    /// <summary>"gyro ±4°, 4 min since Arcturus" (under 1°: one decimal).</summary>
    public static string Label(double sigma, GyroAnchor a, long nowUnixMs) =>
        "gyro ±" + Num(sigma) + "°, " + Since(nowUnixMs - a.UnixMs) + " since " + a.ShortTarget;

    private static string Num(double sigma) =>
        sigma < 1 ? sigma.ToString("0.0", Inv) : Math.Round(sigma).ToString("0", Inv);

    private static string Since(long ms)
    {
        double min = Math.Max(0, ms / 60000.0);
        return min < 1 ? "<1 min" : min < 90 ? $"{Math.Floor(min).ToString("0", Inv)} min" : $"{(min / 60).ToString("0.0", Inv)} h";
    }

    /// <summary>The quality the live sky shows while the heading comes from the anchored gyro.</summary>
    public static HeadingQuality Estimate(GyroAnchor a, long nowUnixMs, double netTurnDeg, MeasuredDrift? measured)
    {
        double rate = RateDegPerMinute(measured);
        double sigma = Math.Min(MaxSigmaDeg, SigmaDeg(a, nowUnixMs, netTurnDeg, rate));
        double minutes = Math.Max(0, (nowUnixMs - a.UnixMs) / 60000.0);
        var notes = new List<string>
        {
            "Heading from the gyroscope (Android's game rotation vector: gyroscope and accelerometer, no magnetometer), " +
            $"anchored on {a.Target} ({a.Method}, ±{a.SigmaDeg.ToString("0.0#", Inv)}°) {HeadingQualityModel.Ago(nowUnixMs - a.UnixMs)} ago.",
            $"It drifts: assumed {DriftDegPerMinute.ToString("0.0", Inv)}° a minute (Android publishes no bound for this sensor; a stated assumption) " +
            $"plus {(TurnShare * 100).ToString("0", Inv)}% of the {Math.Abs(netTurnDeg).ToString("0", Inv)}° turned since: " +
            $"{(rate * minutes).ToString("0.0", Inv)}° and {(TurnShare * Math.Abs(netTurnDeg)).ToString("0.0", Inv)}° so far.",
        };
        if (measured != null)
            notes.Add($"Drift measured between the last two anchors: {SightlineMethods.Deg(measured.ChangeDeg)} in {measured.Minutes.ToString("0", Inv)} min " +
                      $"({measured.DegPerMinute.ToString("0.0#", Inv)}° a minute, including the anchors' own errors)" +
                      (measured.DegPerMinute > DriftDegPerMinute ? "; the estimate uses it." : "; the estimate keeps the assumed rate."));
        if (sigma > MaxRecordSigmaDeg)
            notes.Insert(0, $"Over ±{MaxRecordSigmaDeg.ToString("0", Inv)}°: sightlines are not recorded on it until it is anchored again.");
        notes.Add("The magnetic field does not affect it. Re-anchor (☉ on an object, or a known bearing) to reset the drift.");
        var level = sigma <= HeadingQualityModel.GoodDeg ? HeadingLevel.Good : sigma <= HeadingQualityModel.FairDeg ? HeadingLevel.Fair : HeadingLevel.Poor;
        return new HeadingQuality(sigma, level, Label(sigma, a, nowUnixMs) + (sigma > MaxRecordSigmaDeg ? ", re-anchor" : ""), notes);
    }

    /// <summary>The quality while the gyro heading is chosen but not anchored and there is no compass to fall back on.</summary>
    public static HeadingQuality NotAnchored() => new(180, HeadingLevel.Unknown, "gyro: north not set",
        new[] { "Heading from the gyroscope, not anchored yet: north is unknown. Put the Sun, the Moon, a planet or a bright star in the crosshair and tap ☉, or aim at a landmark of known bearing." });

    /// <summary>
    /// The method text kept with a sightline recorded on the gyro heading: "gyro heading anchored on Arcturus (star sight,
    /// ±0.6°) at 2026-12-17 14:03 UT, 4 min before; drift assumed 1.0°/min plus 1% of 95° turned".
    /// </summary>
    public static string MethodText(GyroAnchor a, long nowUnixMs, double netTurnDeg, MeasuredDrift? measured)
    {
        double rate = RateDegPerMinute(measured);
        double minutes = Math.Max(0, (nowUnixMs - a.UnixMs) / 60000.0);
        string when = DateTimeOffset.FromUnixTimeMilliseconds(a.UnixMs).UtcDateTime.ToString("yyyy-MM-dd HH:mm", Inv);
        return $"gyro heading anchored on {a.Target} ({a.Method}, ±{a.SigmaDeg.ToString("0.0#", Inv)}°) at {when} UT, " +
               $"{minutes.ToString(minutes < 10 ? "0.0" : "0", Inv)} min before; drift {(rate > DriftDegPerMinute ? "measured" : "assumed")} " +
               $"{rate.ToString("0.0#", Inv)}°/min plus {(TurnShare * 100).ToString("0", Inv)}% of {Math.Abs(netTurnDeg).ToString("0", Inv)}° turned";
    }
}
