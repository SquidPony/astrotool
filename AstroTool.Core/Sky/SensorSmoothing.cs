using System.Numerics;

namespace AstroTool.Core.Sky;

/// <summary>
/// How steadily the live sky follows the phone (Settings › Live sky, 2026-12-18): each new sensor direction is blended
/// into the smoothed one by a fraction <see cref="Steadiness.K"/>, and in "steady" a change smaller than a dead band is
/// ignored, so names stop jittering while the phone is held still. Pure maths; the app feeds in the sensor vectors.
/// </summary>
public static class SensorSmoothing
{
    public const string Responsive = "responsive", Normal = "normal", Steady = "steady";

    /// <summary>The blend and the dead band for a setting ("normal", the app's smoothing before 2026-12-18, for
    /// anything unknown).</summary>
    public static Steadiness For(string? setting) => setting switch
    {
        Responsive => new(0.6f, 0),
        Steady => new(0.15f, 0.3f),
        _ => new(0.35f, 0),
    };

    /// <summary>
    /// One smoothing step from <paramref name="smoothed"/> (unit vector, or zero before the first reading) towards the
    /// new reading <paramref name="reading"/> (unit vector). Within the dead band of the smoothed direction the reading
    /// is ignored; past it the step is the usual blend, so a slow turn is followed once it adds up to the band.
    /// </summary>
    public static Vector3 Step(Vector3 smoothed, Vector3 reading, Steadiness s)
    {
        if (smoothed == Vector3.Zero) return reading;
        if (s.DeadBandDeg > 0 && AngleDeg(smoothed, reading) < s.DeadBandDeg) return smoothed;
        return Vector3.Normalize(Vector3.Lerp(smoothed, reading, s.K));
    }

    /// <summary>Angle between two unit vectors, degrees (atan2 form: accurate for the tiny angles the dead band tests).</summary>
    public static double AngleDeg(Vector3 a, Vector3 b) =>
        Math.Atan2(Vector3.Cross(a, b).Length(), Vector3.Dot(a, b)) * 180 / Math.PI;
}

/// <param name="K">Fraction of the way to the new reading taken at each one (1 = no smoothing).</param>
/// <param name="DeadBandDeg">Changes smaller than this are ignored (0 = none).</param>
public readonly record struct Steadiness(float K, float DeadBandDeg);
