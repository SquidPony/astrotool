using System.Globalization;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>
/// Where a body appears at one UT instant if ΔT is its nominal value − σ … + σ. <see cref="Arc"/> holds
/// <see cref="Samples"/> topocentric apparent J2000 unit vectors (x, y, z one after another, as <see cref="SceneBody.V"/>)
/// evenly spaced in ΔT from − σ to + σ; <see cref="Nominal"/> is the place at the nominal ΔT (the drawn one).
/// Angles in arcminutes: <see cref="MinusArcmin"/> and <see cref="PlusArcmin"/> from the nominal place to the − σ and
/// + σ places, <see cref="SpreadArcmin"/> between those two.
/// </summary>
public sealed record BodySpread(string Id, Body Body, double SigmaSeconds, double[] Nominal, double[] Arc, int Samples,
    double MinusArcmin, double PlusArcmin, double SpreadArcmin);

/// <summary>
/// A rise or set at nominal ΔT and with ΔT − σ and + σ (null where the search found none near the nominal one), with
/// the azimuth of each. Shifts are in seconds of UT, later positive.
/// </summary>
public sealed record EventSpread(SkyTime Nominal, double NominalAzimuthDeg, SkyTime? Minus, double? MinusAzimuthDeg,
    SkyTime? Plus, double? PlusAzimuthDeg)
{
    public double? MinusShiftSeconds => Minus is { } m ? (m - Nominal) * 86400 : null;
    public double? PlusShiftSeconds => Plus is { } p ? (p - Nominal) * 86400 : null;
}

/// <summary>
/// The ΔT uncertainty as an area: how far the Moon, Sun and planets move against the stars, and how far their rising
/// and setting move, when ΔT is σ smaller or larger (σ = <see cref="DeltaT.CautiousSigmaSeconds(double)"/>, the figure
/// the date notice gives).
/// <para>
/// At a fixed UT the Earth has turned the same amount whatever ΔT is, so the observer and the stars stay put; what
/// changes is TT = UT + ΔT, the moment of the bodies' orbits. Every place here is the engine's own, computed at the
/// same UT with ΔT shifted by ± σ (<see cref="DeltaT.ShiftOnThisThread(double)"/>): nothing is a rate times σ. The Moon
/// moves most (about 0.55″ per second of ΔT), the Sun about 0.04″, the planets between; stars not at all.
/// </para>
/// </summary>
public static class DeltaTSpread
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>The sky view draws the spread and the details sheet lists it for dates before this year (astronomical).</summary>
    public const int ShownBeforeYear = 1000;

    /// <summary>Spreads below this (arcminutes, − σ to + σ) are not drawn: less than a pixel at any ordinary zoom.</summary>
    public const double MinDrawnArcmin = 0.5;

    /// <summary>True for an instant before <see cref="ShownBeforeYear"/>.</summary>
    public static bool IsDeepTime(SkyTime t) => !double.IsNaN(t.Ut) && t.Year < ShownBeforeYear;

    /// <summary>The σ (seconds) used: <see cref="DeltaT.CautiousSigmaSeconds(double)"/> at the instant, current model.</summary>
    public static double Sigma(SkyTime t) => DeltaT.CautiousSigmaSeconds(t.Ut);

    /// <summary>The body's topocentric apparent J2000 unit vector at UT <paramref name="ut"/> with ΔT + <paramref name="shiftSeconds"/>.</summary>
    public static double[] PlaceAt(Body body, SkyTime ut, Observer obs, double shiftSeconds)
    {
        using var scope = DeltaT.ShiftOnThisThread(DeltaT.ShiftSecondsOnThisThread + shiftSeconds);
        var eq = AE.Equator(body, new AstroTime(ut.Ut), obs, EquatorEpoch.J2000, Aberration.Corrected);
        return SkyScene.UnitVector(eq.ra * 15, eq.dec);
    }

    /// <summary>Angle between two unit vectors, arcminutes (atan2 form: exact for tiny angles).</summary>
    public static double AngleArcmin(double[] a, double[] b)
    {
        double cx = a[1] * b[2] - a[2] * b[1], cy = a[2] * b[0] - a[0] * b[2], cz = a[0] * b[1] - a[1] * b[0];
        double dot = a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        return Math.Atan2(Math.Sqrt(cx * cx + cy * cy + cz * cz), dot) * 180 / Math.PI * 60;
    }

    /// <summary>
    /// The body's places at <paramref name="ut"/> for ΔT − σ … + σ. <paramref name="samples"/> 0 picks an odd number
    /// from the spread (3 for a short one, up to 17 when it is many degrees long, so the drawn arc follows the path).
    /// </summary>
    public static BodySpread Of(Body body, string id, SkyTime ut, GeoLocation where, double sigmaSeconds, int samples = 0)
    {
        var obs = where.ToObserver();
        var nominal = PlaceAt(body, ut, obs, 0);
        var minus = PlaceAt(body, ut, obs, -sigmaSeconds);
        var plus = PlaceAt(body, ut, obs, sigmaSeconds);
        double spread = AngleArcmin(minus, plus);
        if (samples <= 0) samples = Math.Clamp(2 * (int)Math.Ceiling(spread / 60 / 1.5) + 3, 3, 17);
        if (samples % 2 == 0) samples++;
        var arc = new double[samples * 3];
        int mid = samples / 2;
        for (int k = 0; k < samples; k++)
        {
            double[] v = k == 0 ? minus : k == samples - 1 ? plus : k == mid ? nominal
                : PlaceAt(body, ut, obs, sigmaSeconds * (2.0 * k / (samples - 1) - 1));
            arc[3 * k] = v[0]; arc[3 * k + 1] = v[1]; arc[3 * k + 2] = v[2];
        }
        return new BodySpread(id, body, sigmaSeconds, nominal, arc, samples,
            AngleArcmin(nominal, minus), AngleArcmin(nominal, plus), spread);
    }

    /// <summary>
    /// The spreads the sky view draws at <paramref name="ut"/>: none unless the date is before
    /// <see cref="ShownBeforeYear"/>; then every Sun, Moon and planet whose − σ … + σ spread is at least
    /// <see cref="MinDrawnArcmin"/>.
    /// </summary>
    public static List<BodySpread> ForSky(SkyTime ut, GeoLocation where)
    {
        var list = new List<BodySpread>();
        if (!IsDeepTime(ut)) return list;
        double sigma = Sigma(ut);
        if (!(sigma >= 1)) return list;
        var obs = where.ToObserver();
        bool plutoReady = SkyEngine.PlutoReady(ut);
        foreach (var b in SkyEngine.Bodies)
        {
            if (b.Body == Body.Pluto && !plutoReady) continue;
            // The two ends first: most planets stay below the threshold and need nothing more.
            double ends = AngleArcmin(PlaceAt(b.Body, ut, obs, -sigma), PlaceAt(b.Body, ut, obs, sigma));
            if (ends < MinDrawnArcmin) continue;
            list.Add(Of(b.Body, b.Id, ut, where, sigma));
        }
        return list;
    }

    /// <summary>
    /// The next rise or set after <paramref name="from"/> (within <paramref name="limitDays"/>) at nominal ΔT, and the
    /// same event with ΔT − σ and + σ, each searched from an hour (or 2σ, if more) before the nominal one. Null when the
    /// body does not rise or set in the window. Upper limb, standard refraction, as the app's other rise and set times.
    /// </summary>
    public static EventSpread? RiseSet(Body body, SkyTime from, GeoLocation where, Direction direction, double sigmaSeconds,
        double limitDays = 2)
    {
        var obs = where.ToObserver();
        var nominal = AE.SearchRiseSet(body, obs, direction, from.Astro, limitDays);
        if (nominal == null) return null;
        double lead = Math.Max(3600, 2 * sigmaSeconds) / 86400;
        (SkyTime? T, double? Az) Shifted(double shift)
        {
            using var scope = DeltaT.ShiftOnThisThread(DeltaT.ShiftSecondsOnThisThread + shift);
            var t = AE.SearchRiseSet(body, obs, direction, new AstroTime(nominal.ut - lead), 2 * lead);
            if (t == null) return (null, null);
            var time = new AstroTime(t.ut);
            return (SkyTime.FromAstro(time), AzimuthAt(body, time, obs));
        }
        var (m, mAz) = Shifted(-sigmaSeconds);
        var (p, pAz) = Shifted(sigmaSeconds);
        var nt = new AstroTime(nominal.ut);
        return new EventSpread(SkyTime.FromAstro(nt), AzimuthAt(body, nt, obs), m, mAz, p, pAz);
    }

    private static double AzimuthAt(Body body, AstroTime t, Observer obs)
    {
        var eq = AE.Equator(body, t, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        return AE.Horizon(t, obs, eq.ra, eq.dec, Refraction.Normal).azimuth;
    }

    // ---------- wording shared by the details sheet and the sky view ----------

    /// <summary>"2.4′", "0.3′", "1.25°" for an angle given in arcminutes.</summary>
    public static string AngleText(double arcmin) =>
        arcmin >= 90 ? (arcmin / 60).ToString("0.00", Inv) + "°" : arcmin.ToString(arcmin < 10 ? "0.0" : "0", Inv) + "′";

    /// <summary>A shift of a moment as the altitude graph writes it: "+3 min", "−40 s", "±0 s".</summary>
    public static string ShiftText(double seconds)
    {
        string sign = seconds > 0.5 ? "+" : seconds < -0.5 ? "−" : "±";
        return sign + DateReliability.Span(Math.Abs(seconds));
    }

    /// <summary>"ΔT −1σ: −3 min · ΔT +1σ: +3 min", the same words as the altitude graph's "ΔT +1σ: …" (empty if neither is known).</summary>
    public static string EventShiftText(EventSpread e)
    {
        var parts = new List<string>();
        if (e.MinusShiftSeconds is { } m) parts.Add($"ΔT −1σ: {ShiftText(m)}");
        if (e.PlusShiftSeconds is { } p) parts.Add($"ΔT +1σ: {ShiftText(p)}");
        return string.Join(" · ", parts);
    }
}
