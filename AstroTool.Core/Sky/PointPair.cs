using System.Globalization;
using System.Text.Json.Serialization;

namespace AstroTool.Core.Sky;

/// <summary>
/// A surveyed point (a GNSS fix, a saved site or typed coordinates): WGS84 latitude and longitude, the horizontal ± in
/// metres, and optionally a height in metres with its ±. A class with init properties so it saves as plain JSON.
/// </summary>
public sealed class SurveyPoint
{
    public double LatDeg { get; init; }
    public double LonDeg { get; init; }
    /// <summary>Horizontal uncertainty (m): taken as the one-sigma error across the line (a GNSS "accuracy" is a 68 %
    /// radius, about 1.5 times the error along one axis, so using it errs wide).</summary>
    public double HorizontalErrM { get; init; }
    /// <summary>Height (m) of the ground at the point, or of the foresight's sighted top; null when not known. Both points'
    /// heights must be on the same datum (both above sea level, or both above the ellipsoid).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? HeightM { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? HeightErrM { get; init; }
    /// <summary>What the point is: "saved site Stone A", "typed", "GPS fix".</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Label { get; init; }

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>"52.000000, −1.000000 ±3 m, h 120.0 ±0.5 m (saved site Stone A)".</summary>
    public string Describe()
    {
        string s = string.Create(Inv, $"{LatDeg:F6}, {LonDeg:F6} ±{HorizontalErrM:0.###} m");
        if (HeightM is { } h) s += string.Create(Inv, $", h {h:0.0#}") + (HeightErrM is { } he ? string.Create(Inv, $" ±{he:0.0#} m") : " m");
        return s.Replace("-", "−") + (string.IsNullOrWhiteSpace(Label) ? "" : $" ({Label.Trim()})");
    }
}

/// <summary>The azimuth from one surveyed point to another, its ±, the distance, and (with heights) the apparent
/// altitude of the second point seen from the first.</summary>
public sealed record PointPairResult
{
    /// <summary>Geodetic azimuth from A to B at A, degrees from true north through east (Vincenty inverse, WGS84).</summary>
    public double AzimuthDeg { get; init; }
    /// <summary>σ_az = atan(√(σA² + σB²) / d), degrees.</summary>
    public double AzimuthErrDeg { get; init; }
    /// <summary>Geodesic distance A–B on the ellipsoid, metres.</summary>
    public double DistanceM { get; init; }
    /// <summary>Radius of curvature of the ellipsoid along the line at A (Euler), metres: the Earth's radius used for
    /// curvature and refraction.</summary>
    public double RadiusM { get; init; }
    /// <summary>Apparent altitude of B seen from A's eye (curvature and terrestrial refraction k), degrees; null without
    /// both heights.</summary>
    public double? ApparentAltitudeDeg { get; init; }
    /// <summary>Its ± from the heights' ± and the distance's (horizontal ±), degrees; refraction's day-to-day change is
    /// not in it (<see cref="AltitudePerTenthKDeg"/>).</summary>
    public double? AltitudeErrDeg { get; init; }
    /// <summary>The geometric altitude (no refraction), degrees.</summary>
    public double? GeometricAltitudeDeg { get; init; }
    /// <summary>The terrestrial refraction added, k·d/(2R), degrees.</summary>
    public double? RefractionDeg { get; init; }
    /// <summary>How much the apparent altitude moves when k changes by 0.1, degrees: 0.1·d/(2R).</summary>
    public double AltitudePerTenthKDeg { get; init; }
    public double RefractionK { get; init; }
    /// <summary>Eye height above A's ground used for the altitude, metres.</summary>
    public double EyeHeightM { get; init; }
    /// <summary>Set when the ± is large because the points are close for their uncertainties.</summary>
    public string? Warning { get; init; }
}

/// <summary>
/// The azimuth between two surveyed points with its error (feature-gaps 2026-12 §3 #10; review 2026-12-18 item 12):
/// the axis of a passage grave from GNSS fixes at its two ends, or an observer's stone to a foresight, without a compass.
/// </summary>
public static class PointPair
{
    private const double Deg = Math.PI / 180;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Coefficient of terrestrial refraction: the ray's curvature over the Earth's. 0.13 is Gauss's value for
    /// land surveys (1823), still the standard in geodesy; near the ground it varies from below 0 on a hot afternoon
    /// to over 0.5 on a cold still morning.</summary>
    public const double StandardK = 0.13;

    /// <summary>The ± of the azimuth is large compared with what any instrument gives when it passes this (degrees).</summary>
    public const double WideAzimuthErrDeg = 2.0;

    /// <summary>How the azimuth and its ± are found, for notes and the methods paragraph.</summary>
    public const string AzimuthMethod = "WGS84 geodesic azimuth from A to B at A (Vincenty 1975 inverse), ± σ_az = atan(√(σA² + σB²) / d)";

    /// <summary>How the altitude is found.</summary>
    public const string AltitudeMethod = "apparent altitude of B from A's eye over a sphere of the ellipsoid's radius of curvature along the line, with terrestrial refraction k·d/(2R)";

    /// <summary>
    /// The ellipsoid's radius of curvature in the direction <paramref name="azDeg"/> at latitude <paramref name="latDeg"/>
    /// (Euler's formula): R = M·N / (N cos²α + M sin²α), with M the meridian radius and N the prime-vertical one.
    /// </summary>
    public static double RadiusAlong(double latDeg, double azDeg, double a = Geodesy.WgsA, double f = Geodesy.WgsF)
    {
        double e2 = f * (2 - f), s = Math.Sin(latDeg * Deg), w = 1 - e2 * s * s;
        double n = a / Math.Sqrt(w), m = a * (1 - e2) / (w * Math.Sqrt(w));
        double ca = Math.Cos(azDeg * Deg), sa = Math.Sin(azDeg * Deg);
        return m * n / (n * ca * ca + m * sa * sa);
    }

    /// <summary>
    /// Geometric altitude (degrees) of a point at height <paramref name="hB"/> seen from an eye at height
    /// <paramref name="hA"/>, <paramref name="distanceM"/> apart along the surface of a sphere of radius
    /// <paramref name="radiusM"/>: from the two points' positions, θ = d/R, alt = atan2((R + hB)·cos θ − (R + hA), (R + hB)·sin θ),
    /// computed as atan2(hB − hA − (R + hB)·2 sin²(θ/2), (R + hB)·sin θ) so that it stays exact for short lines.
    /// </summary>
    public static double GeometricAltitude(double hA, double hB, double distanceM, double radiusM)
    {
        double th = distanceM / radiusM, sh = Math.Sin(th / 2);
        return Math.Atan2(hB - hA - (radiusM + hB) * 2 * sh * sh, (radiusM + hB) * Math.Sin(th)) / Deg;
    }

    /// <summary>Terrestrial refraction (degrees) along a line of length d: the ray bends with radius R/k, raising the
    /// far point by k·d/(2R) at the eye.</summary>
    public static double TerrestrialRefraction(double distanceM, double radiusM, double k = StandardK) => k * distanceM / (2 * radiusM) / Deg;

    /// <summary>Apparent altitude (degrees): geometric plus terrestrial refraction.</summary>
    public static double ApparentAltitude(double hA, double hB, double distanceM, double radiusM, double k = StandardK) =>
        GeometricAltitude(hA, hB, distanceM, radiusM) + TerrestrialRefraction(distanceM, radiusM, k);

    /// <summary>
    /// The height of B above the eye's datum that gives apparent altitude <paramref name="apparentAltDeg"/> at distance
    /// <paramref name="distanceM"/> (eye at height 0): the inverse of <see cref="ApparentAltitude"/>,
    /// h = R / (cos θ − tan g · sin θ) − R with g the geometric altitude, computed as
    /// R·(2 sin²(θ/2) + tan g · sin θ) / (cos θ − tan g · sin θ). NaN when no height gives it (g ≥ 90° − θ).
    /// </summary>
    public static double HeightFor(double apparentAltDeg, double distanceM, double radiusM, double k = StandardK)
    {
        double th = distanceM / radiusM, g = (apparentAltDeg - TerrestrialRefraction(distanceM, radiusM, k)) * Deg;
        double sh = Math.Sin(th / 2), tg = Math.Tan(g);
        double den = Math.Cos(th) - tg * Math.Sin(th);
        return den > 0 ? radiusM * (2 * sh * sh + tg * Math.Sin(th)) / den : double.NaN;
    }

    /// <summary>
    /// Azimuth from <paramref name="a"/> (the observer) to <paramref name="b"/> (the foresight) with its ±, the distance,
    /// and, when both heights are given, the apparent altitude of B from an eye <paramref name="eyeHeightM"/> above A
    /// with its ±. Null when the points coincide, are nearly antipodal or are not valid coordinates.
    /// <para>
    /// The azimuth's ± is σ_az = atan(√(σA² + σB²) / d): each point's horizontal ± taken as its error across the line.
    /// The altitude's ± is the height part atan(√(σhA² + σhB²) / d) and the distance part (the altitude's change when d
    /// moves by √(σA² + σB²)), in quadrature. Refraction's own variation is stated apart (per 0.1 of k), not added.
    /// </para>
    /// </summary>
    public static PointPairResult? Solve(SurveyPoint a, SurveyPoint b, double eyeHeightM = 0, double k = StandardK)
    {
        if (!Valid(a) || !Valid(b) || !double.IsFinite(eyeHeightM) || !double.IsFinite(k)) return null;
        if (Geodesy.Inverse(a.LatDeg, a.LonDeg, b.LatDeg, b.LonDeg) is not { } g || !(g.DistanceM > 0)) return null;
        double d = g.DistanceM, az = g.InitialBearingDeg;
        double sh = Math.Sqrt(a.HorizontalErrM * a.HorizontalErrM + b.HorizontalErrM * b.HorizontalErrM);
        double azErr = Math.Atan(sh / d) / Deg;
        double r = RadiusAlong(a.LatDeg, az);
        double? alt = null, altErr = null, geo = null, refr = null;
        if (a.HeightM is { } ha && b.HeightM is { } hb && double.IsFinite(ha) && double.IsFinite(hb))
        {
            double hA = ha + eyeHeightM;
            geo = GeometricAltitude(hA, hb, d, r);
            refr = TerrestrialRefraction(d, r, k);
            alt = geo + refr;
            double sA = Math.Abs(a.HeightErrM ?? 0), sB = Math.Abs(b.HeightErrM ?? 0);
            double heightPart = Math.Atan(Math.Sqrt(sA * sA + sB * sB) / d) / Deg;
            double distPart = sh > 0
                ? Math.Abs(ApparentAltitude(hA, hb, d + sh, r, k) - ApparentAltitude(hA, hb, Math.Max(d - sh, d * 1e-3), r, k)) / 2
                : 0;
            altErr = Math.Sqrt(heightPart * heightPart + distPart * distPart);
        }
        string? warn = azErr > WideAzimuthErrDeg
            ? string.Create(Inv, $"The points are {d:0.#} m apart and their ± combine to {sh:0.##} m: the azimuth is uncertain by ±{azErr:0.0}°. Fixes further apart, or with a smaller ±, narrow it.")
            : null;
        return new PointPairResult
        {
            AzimuthDeg = az, AzimuthErrDeg = azErr, DistanceM = d, RadiusM = r,
            ApparentAltitudeDeg = alt, AltitudeErrDeg = altErr, GeometricAltitudeDeg = geo, RefractionDeg = refr,
            AltitudePerTenthKDeg = TerrestrialRefraction(d, r, 0.1), RefractionK = k, EyeHeightM = eyeHeightM, Warning = warn,
        };
    }

    private static bool Valid(SurveyPoint p) =>
        double.IsFinite(p.LatDeg) && double.IsFinite(p.LonDeg) && Math.Abs(p.LatDeg) <= 90 && Math.Abs(p.LonDeg) <= 360
        && double.IsFinite(p.HorizontalErrM) && p.HorizontalErrM >= 0
        && (p.HeightErrM is null || (double.IsFinite(p.HeightErrM.Value) && p.HeightErrM.Value >= 0));
}

/// <summary>How a sightline's azimuth (and perhaps its altitude) came from two surveyed points, kept with it (the
/// method record's <c>PointPair</c>).</summary>
public sealed record PointPairRecord
{
    public string Method { get; init; } = PointPair.AzimuthMethod;
    public SurveyPoint? From { get; init; }
    public SurveyPoint? To { get; init; }
    public double DistanceM { get; init; }
    /// <summary>True when the sightline's apparent altitude was also computed from the two heights (with
    /// <see cref="RefractionK"/> and <see cref="EyeHeightM"/>); false when it was read or typed.</summary>
    public bool AltitudeFromHeights { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? RefractionK { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? EyeHeightM { get; init; }
}
