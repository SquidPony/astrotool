using System.Globalization;

namespace AstroTool.Core.Sky;

// On-target cue (DECISIONS.md 2026-12-18, "On-target cue (W33)"): while the live sky follows the phone, she picks a
// target (the selected object or a typed azimuth and altitude); the app says which way to turn and gives one short
// vibration when the view centre comes within a tolerance of it. Pure maths and state only; the app feeds in the
// phone's view centre and does the vibrating and speaking.

/// <summary>What the live sky guides to: a sky object (its position refreshed as time runs) or a fixed azimuth and altitude.</summary>
/// <param name="ObjectId">The sky object's id, or null for a typed direction that does not move.</param>
public sealed record GuideTarget(string Name, double AzimuthDeg, double AltitudeDeg, string? ObjectId = null);

/// <summary>
/// The target as seen from the view centre. <see cref="TurnDeg"/> is the change of azimuth to turn through, wrapped to
/// ±180° (positive: turn right, i.e. clockwise seen from above); <see cref="TiltDeg"/> the change of altitude (positive:
/// up). <see cref="SeparationDeg"/> is the true angle between the two directions (great circle), the one tested against
/// the tolerance. <see cref="ArrowDeg"/> points the on-screen arrow: degrees clockwise from straight up, with the turn
/// shrunk by cos(altitude) so it matches the sky's own scale (the phone held upright, roll ignored).
/// </summary>
public readonly record struct TargetOffset(double SeparationDeg, double TurnDeg, double TiltDeg, double ArrowDeg);

/// <summary>
/// The arrive / leave state with hysteresis: on target when the separation comes within <see cref="ToleranceDeg"/>, off
/// again only beyond <see cref="ExitDeg"/> (1.5 × the tolerance), so sensor jitter at the edge does not cue twice.
/// Leaving and coming back re-arms the cue.
/// </summary>
public sealed class OnTargetCue
{
    /// <summary>The tolerances offered (degrees).</summary>
    public static readonly double[] Tolerances = { 0.5, 1, 2 };
    public const double DefaultToleranceDeg = 1;
    /// <summary>Off target again only beyond this multiple of the tolerance.</summary>
    public const double ExitFactor = 1.5;

    private double _tol = DefaultToleranceDeg;

    /// <summary>On-target radius in degrees (clamped to 0.05–20°).</summary>
    public double ToleranceDeg
    {
        get => _tol;
        set => _tol = double.IsFinite(value) ? Math.Clamp(value, 0.05, 20) : DefaultToleranceDeg;
    }

    public double ExitDeg => _tol * ExitFactor;

    /// <summary>The view centre is on target now.</summary>
    public bool IsOn { get; private set; }

    /// <summary>Feeds one separation; true exactly once on each arrival (off → on).</summary>
    public bool Update(double separationDeg)
    {
        if (!double.IsFinite(separationDeg)) return false;
        if (IsOn)
        {
            if (separationDeg > ExitDeg) IsOn = false;
            return false;
        }
        if (separationDeg > _tol) return false;
        IsOn = true;
        return true;
    }

    /// <summary>A new target, or the phone no longer aims (flat on a table): off, and the next arrival cues again.</summary>
    public void Reset() => IsOn = false;

    public static double Wrap180(double deg)
    {
        double d = ((deg + 180) % 360 + 360) % 360 - 180;
        return d == -180 ? 180 : d;
    }

    /// <summary>The target as seen from the view centre (all degrees; azimuth from north through east).</summary>
    public static TargetOffset Offset(double viewAzDeg, double viewAltDeg, double targetAzDeg, double targetAltDeg)
    {
        double turn = Wrap180(targetAzDeg - viewAzDeg);
        double tilt = targetAltDeg - viewAltDeg;
        const double r = Math.PI / 180;
        double a1 = viewAltDeg * r, a2 = targetAltDeg * r, dAz = turn * r;
        // Haversine: well behaved for the small angles the cue cares about.
        double h = Math.Pow(Math.Sin((a2 - a1) / 2), 2) + Math.Cos(a1) * Math.Cos(a2) * Math.Pow(Math.Sin(dAz / 2), 2);
        double sep = 2 * Math.Asin(Math.Sqrt(Math.Clamp(h, 0, 1))) / r;
        double dx = turn * Math.Cos((viewAltDeg + targetAltDeg) / 2 * r);
        double arrow = dx == 0 && tilt == 0 ? 0 : Math.Atan2(dx, tilt) / r;
        return new TargetOffset(sep, turn, tilt, arrow);
    }

    /// <summary>"3.2° left, 1.0° up": the turn in azimuth and the change of altitude, either left out below 0.05°.</summary>
    public static string OffsetText(TargetOffset o)
    {
        var parts = new List<string>(2);
        if (Math.Abs(o.TurnDeg) >= 0.05) parts.Add($"{Deg(Math.Abs(o.TurnDeg))} {(o.TurnDeg > 0 ? "right" : "left")}");
        if (Math.Abs(o.TiltDeg) >= 0.05) parts.Add($"{Deg(Math.Abs(o.TiltDeg))} {(o.TiltDeg > 0 ? "up" : "down")}");
        return parts.Count == 0 ? "0.0°" : string.Join(", ", parts);
    }

    /// <summary>The spoken readout on arrival: "On target. Azimuth 123.4, altitude 2.1" (the target's position).</summary>
    public static string Spoken(double azimuthDeg, double altitudeDeg)
    {
        double az = ((Math.Round(azimuthDeg, 1) % 360) + 360) % 360;
        double a = Math.Round(altitudeDeg, 1);
        string alt = a < 0 ? "minus " + Num(-a) : Num(Math.Abs(a)); // Abs: no "-0.0"
        return $"On target. Azimuth {Num(az)}, altitude {alt}";
    }

    private static string Num(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
    private static string Deg(double v) => Num(v) + "°";
}
