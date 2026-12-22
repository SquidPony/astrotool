using System.Globalization;
using System.Text.Json.Serialization;

namespace AstroTool.Core.Sky;

/// <summary>Which part of the Sun the crosshair was put on. Left and right as seen by eye facing the Sun (an inverting
/// telescope shows them swapped): the right limb is the one at the larger azimuth.</summary>
public enum SightedLimb { Centre, LeftLimb, RightLimb }

/// <summary>How the vertical circle reads: apparent altitude (0° level) or zenith angle (0° straight up).</summary>
public enum VerticalCircle { Altitude, ZenithAngle }

/// <summary>A Sun sight: the horizontal-circle reading (degrees, increasing clockwise as on every theodolite) at a
/// time (UT), the limb pointed at, and optionally the vertical-circle reading.</summary>
public sealed record SunSight(SkyTime Time, double CircleDeg, SightedLimb Limb = SightedLimb.Centre, double? VerticalDeg = null);

/// <summary>A target sighted in the same set-up: the structure's axis, a horizon feature, a marker.</summary>
public sealed record CircleTarget(string Name, double CircleDeg, double? VerticalDeg = null);

/// <summary>One Sun sight worked out: the Sun's computed true azimuth (topocentric, at the site) and apparent altitude,
/// the azimuth actually pointed at (limb applied), the circle orientation it gives, its residual from the mean, and how
/// fast the Sun's azimuth was changing (degrees per second of time).</summary>
public sealed record SunSightResult(SunSight Sight, double SunAzimuthDeg, double SunApparentAltitudeDeg, double LimbOffsetDeg,
    double OrientationDeg, double ResidualDeg, double AzimuthRateDegPerSec, double? VerticalCheckDeg);

/// <summary>A target's true azimuth and its ±, with its apparent altitude when the vertical circle was read.</summary>
public sealed record ReducedTarget(string Name, double CircleDeg, double TrueAzimuthDeg, double ErrDeg, double? ApparentAltitudeDeg);

/// <summary>The reduced set-up.</summary>
/// <param name="OrientationDeg">The circle's orientation: true azimuth = circle reading + orientation (mod 360).</param>
/// <param name="OrientationErrDeg">Its ±: the standard error of the mean of the sights when there are two or more (or
/// the error expected from pointing and timing, if that is larger); for one sight the expected error.</param>
/// <param name="ScatterDeg">Sample standard deviation of the sights' orientations (null for one sight).</param>
/// <param name="VerticalIndexDeg">Mean of computed minus read apparent altitude over the Sun sights with a vertical
/// reading: a check on the vertical circle's index error and on the refraction (not applied).</param>
public sealed record InstrumentReductionResult(IReadOnlyList<SunSightResult> Sights, double OrientationDeg, double OrientationErrDeg,
    double? ScatterDeg, IReadOnlyList<ReducedTarget> Targets, double? VerticalIndexDeg);

/// <summary>
/// How a sightline came from an instrument reduction, kept with it (the method record's <c>Reduction</c>).
/// </summary>
public sealed record InstrumentReductionRecord
{
    /// <summary>"Sun-sight reduction".</summary>
    public string Method { get; init; } = InstrumentReduction.SunSightMethod;
    public int SunSights { get; init; }
    public double OrientationDeg { get; init; }
    public double OrientationErrDeg { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? ScatterDeg { get; init; }
    /// <summary>The target's horizontal-circle reading.</summary>
    public double CircleReadingDeg { get; init; }
    /// <summary>The sights used, one per line: "2026-06-21 10:03:12.0 UT · circle 123.4560° · centre · Sun az 140.1234°".</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Sights { get; init; }
}

/// <summary>
/// Reduction of a theodolite, total-station or sighting-compass set-up by Sun sights (feature-gaps 2026-12 item 7): the
/// Sun's true azimuth at each sight time is computed for the site (topocentric, the app's ephemeris), the difference from
/// the horizontal-circle reading gives the circle's orientation, and the targets' readings plus that orientation give
/// their true azimuths. This is the "hour-angle method" of surveying texts with the almanac replaced by the ephemeris,
/// as described for archaeoastronomy by Romain 2025 (appendix 2) and as skyscapeR's <c>reduct.theodolite</c> does.
/// <para>
/// Limbs: the horizontal offset of a limb from the centre is asin(sin s / cos h) for semi-diameter s at altitude h
/// (spherical triangle with the zenith; it is s / cos h to first order). The semi-diameter is from the ephemeris
/// distance. Refraction moves the Sun vertically only, so it does not touch the azimuth.
/// </para>
/// <para>
/// Uncertainty of each sight: the pointing ± and the time ± times the rate the Sun's azimuth changes, in quadrature.
/// With several sights the orientation's ± is the larger of the standard error of their mean and the per-sight figure
/// divided by √n; a target's ± adds its own pointing ± in quadrature. Not included: an instrument not levelled (its
/// error grows with the Sun's altitude: keep sights low or read both faces) and collimation error (cancelled by face
/// left / face right pairs, which can be entered as separate sights).
/// </para>
/// </summary>
public static class InstrumentReduction
{
    public const string SunSightMethod = "Sun-sight reduction";

    private const double Deg = Math.PI / 180;

    /// <summary>Reduce the set-up. Throws <see cref="ArgumentException"/> with no Sun sights.</summary>
    public static InstrumentReductionResult Reduce(GeoLocation where, IReadOnlyList<SunSight> sights, IReadOnlyList<CircleTarget> targets,
        double pointingErrDeg = 0.01, double timeErrSec = 1, VerticalCircle vertical = VerticalCircle.Altitude)
    {
        if (sights.Count == 0) throw new ArgumentException("at least one Sun sight is needed", nameof(sights));
        pointingErrDeg = Math.Abs(pointingErrDeg); timeErrSec = Math.Abs(timeErrSec);
        var sun = SkyEngine.Bodies.First(b => b.Id == "sun");

        var raw = new List<(SunSight S, double Az, double Alt, double Limb, double Orientation, double Rate, double? VCheck)>();
        double sumVar = 0;
        foreach (var s in sights)
        {
            var p = SkyEngine.Place(sun, s.Time, where);
            // Rate from ±30 s (the azimuth is smooth; wrap-safe difference).
            double a1 = SkyEngine.Place(sun, s.Time.AddSeconds(-30), where).AzimuthDeg, a2 = SkyEngine.Place(sun, s.Time.AddSeconds(30), where).AzimuthDeg;
            double rate = Wrap180(a2 - a1) / 60;
            double semi = p.AngularDiameterArcsec / 7200; // degrees
            double cosH = Math.Cos(p.AltitudeDeg * Deg);
            double offset = cosH < 1e-6 ? 0 : Math.Asin(Math.Min(1, Math.Sin(semi * Deg) / cosH)) / Deg;
            double limb = s.Limb switch { SightedLimb.LeftLimb => -offset, SightedLimb.RightLimb => offset, _ => 0 };
            double pointed = p.AzimuthDeg + limb;
            double orientation = Norm(pointed - s.CircleDeg);
            double? vcheck = s.VerticalDeg is { } v ? p.AltitudeDeg - Altitude(v, vertical) : null;
            raw.Add((s, p.AzimuthDeg, p.AltitudeDeg, limb, orientation, rate, vcheck));
            double sigmaT = rate * timeErrSec;
            sumVar += pointingErrDeg * pointingErrDeg + sigmaT * sigmaT;
        }

        double mean = CircularMeanDeg(raw.Select(r => r.Orientation));
        var residuals = raw.Select(r => Wrap180(r.Orientation - mean)).ToList();
        int n = raw.Count;
        double expected = Math.Sqrt(sumVar) / n; // σ of the mean from per-sight errors
        double? scatter = null;
        double err = expected;
        if (n >= 2)
        {
            scatter = Math.Sqrt(residuals.Sum(x => x * x) / (n - 1));
            err = Math.Max(scatter.Value / Math.Sqrt(n), expected);
        }

        var results = raw.Select((r, i) => new SunSightResult(r.S, r.Az, r.Alt, r.Limb, r.Orientation, residuals[i], r.Rate, r.VCheck)).ToList();
        var vchecks = raw.Where(r => r.VCheck != null).Select(r => r.VCheck!.Value).ToList();
        double targetErr = Math.Sqrt(err * err + pointingErrDeg * pointingErrDeg);
        var reduced = targets.Select(t => new ReducedTarget(t.Name, t.CircleDeg, Norm(t.CircleDeg + mean), targetErr,
            t.VerticalDeg is { } v ? Altitude(v, vertical) : null)).ToList();
        return new InstrumentReductionResult(results, mean, err, scatter, reduced, vchecks.Count == 0 ? null : vchecks.Average());
    }

    /// <summary>The method record for a target saved as a sightline.</summary>
    public static InstrumentReductionRecord Record(InstrumentReductionResult r, ReducedTarget t) => new()
    {
        SunSights = r.Sights.Count,
        OrientationDeg = r.OrientationDeg,
        OrientationErrDeg = r.OrientationErrDeg,
        ScatterDeg = r.ScatterDeg,
        CircleReadingDeg = t.CircleDeg,
        Sights = string.Join("\n", r.Sights.Select(s =>
            $"{TimeOf(s.Sight.Time)} UT · circle {s.Sight.CircleDeg.ToString("F4", Inv)}° · {LimbText(s.Sight.Limb)} · Sun az {s.SunAzimuthDeg.ToString("F4", Inv)}°"
            + (s.Sight.VerticalDeg is { } v ? $" · vertical {v.ToString("F4", Inv)}°" : ""))),
    };

    public static string LimbText(SightedLimb l) => l switch
    {
        SightedLimb.LeftLimb => "left limb",
        SightedLimb.RightLimb => "right limb",
        _ => "centre",
    };

    /// <summary>Apparent altitude from a vertical-circle reading.</summary>
    /// <summary>What a target is assumed to have as its altitude ± when it has no vertical reading and the horizon profile
    /// states none at its azimuth (degrees); said so in the sightline's note.</summary>
    public const double UnstatedProfileErrDeg = 0.2;

    /// <summary>
    /// A target's apparent altitude when it has no vertical reading: the horizon profile at its TRUE azimuth, with the ±
    /// of the source in force there (rounded up to 0.001°, as the Sightline panel does, so it is never smaller than the
    /// source states) and a note naming that source (<see cref="HorizonSources.FromProfileNote"/>, which the methods
    /// paragraph counts). A source that states no ± gets <see cref="UnstatedProfileErrDeg"/>, and the note says it was assumed.
    /// </summary>
    public static (double Alt, double Err, string Note) AltitudeFromProfile(HorizonProfile hp, double trueAzimuthDeg)
    {
        var r = hp.At(trueAzimuthDeg);
        string note = HorizonSources.FromProfileNote + ": " + (r.Source ?? "source not recorded");
        return r.Err is { } e
            ? (r.Alt, Math.Ceiling(e * 1000 - 1e-6) / 1000, note)
            : (r.Alt, UnstatedProfileErrDeg, note + $" (± not stated there; {UnstatedProfileErrDeg.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}° assumed)");
    }

    public static double Altitude(double reading, VerticalCircle kind) => kind == VerticalCircle.ZenithAngle ? 90 - reading : reading;

    /// <summary>Parse a clock time "hh:mm", "hh:mm:ss" or "hh:mm:ss.s" (also with spaces or 'h m s'), to seconds after
    /// midnight; null if it is not one. Hours 0–47 so a set-up past midnight can stay on one date.</summary>
    public static double? ParseClock(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var parts = text.Trim().Replace('h', ':').Replace('m', ':').Replace("s", "").Replace(' ', ':')
            .Split(':', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length is < 2 or > 3) return null;
        if (!int.TryParse(parts[0], NumberStyles.None, Inv, out int h) || !int.TryParse(parts[1], NumberStyles.None, Inv, out int m)) return null;
        double s = 0;
        if (parts.Length == 3 && !double.TryParse(parts[2], NumberStyles.AllowDecimalPoint, Inv, out s)) return null;
        if (h > 47 || m > 59 || s >= 60) return null;
        return h * 3600 + m * 60 + s;
    }

    /// <summary>
    /// Parse a circle reading: decimal degrees ("123.4567"), degrees minutes seconds ("123 27 24.1", "123°27′24.1″",
    /// "123d27'24.1\""), or with <paramref name="gon"/> a reading in gon (400 to the circle, as many European total
    /// stations read), returned in degrees. A decimal comma is accepted. Null if it is not one.
    /// </summary>
    public static double? ParseAngle(string? text, bool gon = false)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        string t = text.Trim();
        if (!t.Contains('.')) t = t.Replace(',', '.');
        bool neg = t.StartsWith('-') || t.StartsWith('−');
        if (neg) t = t[1..];
        if (gon)
        {
            t = t.Replace("gon", "").Replace("g", "").Trim();
            return double.TryParse(t, NumberStyles.AllowDecimalPoint, Inv, out double g) ? (neg ? -g : g) * 0.9 : null;
        }
        foreach (var sym in new[] { "°", "′", "″", "'", "\"", "d", "m", "s" }) t = t.Replace(sym, " ");
        var parts = t.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length is < 1 or > 3) return null;
        var v = new double[parts.Length];
        for (int i = 0; i < parts.Length; i++)
            if (!double.TryParse(parts[i], NumberStyles.AllowDecimalPoint, Inv, out v[i])) return null;
        if (parts.Length >= 2 && (v[1] >= 60 || v[0] != Math.Floor(v[0]))) return null;
        if (parts.Length == 3 && (v[2] >= 60 || v[1] != Math.Floor(v[1]))) return null;
        double deg = v[0] + (parts.Length > 1 ? v[1] / 60 : 0) + (parts.Length > 2 ? v[2] / 3600 : 0);
        return neg ? -deg : deg;
    }

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static string TimeOf(SkyTime t)
    {
        var d = AstroCalendar.FromUtDays(t.Ut);
        double sec = (t.Ut + 0.5 - Math.Floor(t.Ut + 0.5)) * 86400;
        sec = Math.Round(sec, 1);
        int hh = (int)(sec / 3600), mm = (int)(sec % 3600 / 60);
        double ss = sec - hh * 3600 - mm * 60;
        return $"{AstroCalendar.DateText(d, false)} {hh:00}:{mm:00}:{ss.ToString("00.0", Inv)}";
    }

    public static double CircularMeanDeg(IEnumerable<double> deg)
    {
        double sx = 0, sy = 0;
        foreach (var d in deg) { sx += Math.Cos(d * Deg); sy += Math.Sin(d * Deg); }
        return Norm(Math.Atan2(sy, sx) / Deg);
    }

    private static double Norm(double x) => ((x % 360) + 360) % 360;
    private static double Wrap180(double x) => ((x % 360) + 540) % 360 - 180;
}
