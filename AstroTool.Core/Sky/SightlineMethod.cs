using System.Globalization;
using System.Text.Json.Serialization;

namespace AstroTool.Core.Sky;

/// <summary>
/// How a sightline was measured, stored with it (Romain 2025, "True North and Direction-Finding for Archaeoastronomy":
/// papers rarely give the instrument, the magnetic declination value and its source, the datum or the imagery date).
/// Every field is optional: null means "not recorded", and nothing here is ever guessed. Null fields are left out of the
/// saved JSON, so a log without methods is saved exactly as before.
/// </summary>
public sealed record SightlineMethod
{
    /// <summary>One of <see cref="SightlineMethods"/>' kinds (phone-sensor, phone-sun-calibrated, phone-gyro, instrument,
    /// map, two-points, other). An unknown kind from a newer file is kept as it is and treated as "other".</summary>
    public string Kind { get; init; } = SightlineMethods.Other;

    /// <summary>The phone's maker and model for phone readings; the instrument (compass, theodolite, total station) for a
    /// typed reading; the map or imagery and its date for a map measurement.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Instrument { get; init; }

    /// <summary>The magnetic model that gave the declination, e.g. "World Magnetic Model, via Android GeomagneticField on Android 15".</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? MagneticModel { get; init; }

    /// <summary>Magnetic declination applied to turn magnetic headings into true ones (degrees, east positive).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? MagneticDeclinationDeg { get; init; }

    /// <summary>Heading (compass) correction in use, degrees added to the reading; 0 = none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? HeadingCorrectionDeg { get; init; }

    /// <summary>Tilt (altitude) correction in use, degrees added to the reading; 0 = none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? TiltCorrectionDeg { get; init; }

    /// <summary>Where the corrections came from: "heading: Sun sight, 2026-12-16 14:03 UT; tilt: horizon match, …",
    /// "none".</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? CorrectionSource { get; init; }

    /// <summary>Where the observer's position came from: "GPS", or "entered by hand or chosen from a list".</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? PositionSource { get; init; }

    /// <summary>The GPS fix's stated horizontal accuracy (metres, the platform's 68 % radius).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? GpsAccuracyM { get; init; }

    /// <summary>Geodetic datum of the position: "WGS84" for a GPS fix; null when not known.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Datum { get; init; }

    /// <summary>The horizon profile loaded at the site: "none, a level horizon at 0°", "typed or pasted profile",
    /// "terrain model: …".</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? HorizonSource { get; init; }

    /// <summary>AstroTool version that recorded the sightline.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? AppVersion { get; init; }

    /// <summary>For a typed azimuth read against magnetic or grid north: that north, the original value and the
    /// correction applied (null: typed as true, or recorded before 2026-12-18).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public NorthReference? North { get; init; }

    /// <summary>For an azimuth from an instrument set-up reduced by Sun sights: the sights and the orientation.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public InstrumentReductionRecord? Reduction { get; init; }

    /// <summary>For an azimuth computed from two surveyed points (kind <see cref="SightlineMethods.TwoPoints"/>): the
    /// points, their ± and the distance (null otherwise, and for sightlines recorded before 2026-12-18).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public PointPairRecord? PointPair { get; init; }
}

/// <summary>Method kinds, defaults and text for <see cref="SightlineMethod"/>.</summary>
public static class SightlineMethods
{
    public const string PhoneSensor = "phone-sensor";
    public const string PhoneSunCalibrated = "phone-sun-calibrated";
    /// <summary>Heading from the phone's gyroscope (game rotation vector, no magnetometer) anchored on a known direction;
    /// the anchor and the minutes since it are in <see cref="SightlineMethod.CorrectionSource"/>.</summary>
    public const string PhoneGyro = "phone-gyro";
    public const string Instrument = "instrument";
    public const string Map = "map";
    /// <summary>The geodesic azimuth between two surveyed points (GNSS fixes, saved sites or typed coordinates) with its
    /// ± from their horizontal ± (review 2026-12-18 item 12); the points are in <see cref="SightlineMethod.PointPair"/>.</summary>
    public const string TwoPoints = "two-points";
    public const string Other = "other";

    public const string Wgs84 = "WGS84";
    public const string PositionGps = "GPS";
    public const string PositionTyped = "entered by hand or chosen from a list";
    public const string NoHorizon = "none, a level horizon at 0°";
    public const string TypedHorizon = "typed or pasted profile";
    public const string NoCorrection = "none";

    /// <summary>The "instrument" of a sightline whose azimuth and altitude were copied from the sky chart's view centre,
    /// panned by hand (kind <see cref="Other"/>): not a measurement (review 2026-12-18 #9).</summary>
    public const string ChartViewCentre = "the sky chart's view centre, set by hand: not a measurement";

    /// <summary>The kinds in the order a picker shows them.</summary>
    public static readonly IReadOnlyList<string> Kinds = new[] { PhoneSensor, PhoneSunCalibrated, PhoneGyro, Instrument, Map, TwoPoints, Other };

    /// <summary>The kind the Sightline panel may remember for the next typed reading: an instrument, a map or other.
    /// Never <see cref="TwoPoints"/> (it holds only for the sightline whose points were used, review 2 #4) nor a phone
    /// kind; anything else, including a two-points kind remembered by an earlier version, reads as an instrument.</summary>
    public static string RememberableKind(string? kind) => kind is Instrument or Map or Other ? kind : Instrument;

    /// <summary>A method with its kind changed by hand (the field-log editor): the two points go with any kind but
    /// <see cref="TwoPoints"/>, as they no longer describe how the azimuth was obtained (review 2 #4).</summary>
    public static SightlineMethod WithKind(SightlineMethod method, string kind) =>
        method with { Kind = kind, PointPair = kind == TwoPoints ? method.PointPair : null };

    public static string Label(string? kind) => kind switch
    {
        PhoneSensor => "Phone sensor",
        PhoneSunCalibrated => "Phone, Sun-calibrated compass",
        PhoneGyro => "Phone, gyro heading (no compass)",
        Instrument => "Instrument reading, typed in",
        Map => "Map or imagery",
        TwoPoints => "Two GNSS or surveyed points",
        null or "" => "Not recorded",
        _ => "Other",
    };

    public static bool IsPhone(string? kind) => kind is PhoneSensor or PhoneSunCalibrated or PhoneGyro;

    // ±: a phone compass outdoors scatters 2–3° against a conventional one (Tavani 2022, Geospatial Research tests in
    // docs/research/app-survey-2026-12/archaeo-tools.md); a Sun sight or a skyline match brings it to about 1° at best.
    // Tilt is the good part of a phone's sensors.
    public const double PhoneCorrectedAzErrDeg = 1.0, PhoneUncorrectedAzErrDeg = 2.0, PhoneAltErrDeg = 0.5;

    /// <summary>The ± (azimuth, altitude) a method implies, or the defaults given when it implies none (typed
    /// readings: the observer states their own; a gyro heading's azimuth ± grows with the time since its anchor and is
    /// recorded with the sightline, so it takes the default too).</summary>
    public static (double AzErrDeg, double AltErrDeg) Errors(SightlineMethod? m, double defaultAzErr, double defaultAltErr)
    {
        if (m is null || !IsPhone(m.Kind)) return (defaultAzErr, defaultAltErr);
        if (m.Kind == PhoneGyro) return (defaultAzErr, PhoneAltErrDeg);
        bool corrected = m.HeadingCorrectionDeg is { } h && Math.Abs(h) > 1e-9;
        return (corrected ? PhoneCorrectedAzErrDeg : PhoneUncorrectedAzErrDeg, PhoneAltErrDeg);
    }

    /// <summary>
    /// The method of a sightline read from the phone's sensors, from what the app knew at that moment. Kind is
    /// Sun-calibrated only when the heading correction in use came from a Sun sight; a correction whose origin was
    /// not kept (set by an older version) is recorded as "source not recorded". With <paramref name="gyroHeading"/> (the
    /// anchor text from <see cref="GyroHeading.MethodText"/>) the heading came from the gyro: kind phone-gyro, and no
    /// magnetic model, declination or compass correction is recorded, because none was used.
    /// </summary>
    public static SightlineMethod ForPhone(string? device, string? magneticModel, double magneticDeclinationDeg,
        double headingCorrectionDeg, string? headingOrigin, double tiltCorrectionDeg, string? tiltOrigin,
        string? positionSource, double? gpsAccuracyM, string? horizonSource, string? appVersion, string? gyroHeading = null)
    {
        bool gyro = !string.IsNullOrWhiteSpace(gyroHeading);
        bool heading = !gyro && Math.Abs(headingCorrectionDeg) > 1e-9, tilt = Math.Abs(tiltCorrectionDeg) > 1e-9;
        var parts = new List<string>();
        if (gyro) parts.Add("heading: " + gyroHeading!.Trim());
        if (heading) parts.Add("heading: " + (string.IsNullOrWhiteSpace(headingOrigin) ? "source not recorded" : headingOrigin.Trim()));
        if (tilt) parts.Add("tilt: " + (string.IsNullOrWhiteSpace(tiltOrigin) ? "source not recorded" : tiltOrigin.Trim()));
        bool sun = heading && headingOrigin is { } o && o.TrimStart().StartsWith("Sun sight", StringComparison.OrdinalIgnoreCase);
        return new SightlineMethod
        {
            Kind = gyro ? PhoneGyro : sun ? PhoneSunCalibrated : PhoneSensor,
            Instrument = Blank(device),
            MagneticModel = gyro ? null : Blank(magneticModel),
            MagneticDeclinationDeg = gyro ? null : magneticDeclinationDeg,
            HeadingCorrectionDeg = gyro ? null : headingCorrectionDeg,
            TiltCorrectionDeg = tiltCorrectionDeg,
            CorrectionSource = parts.Count == 0 ? NoCorrection : string.Join("; ", parts),
            PositionSource = Blank(positionSource),
            GpsAccuracyM = gpsAccuracyM,
            Datum = positionSource == PositionGps ? Wgs84 : null,
            HorizonSource = Blank(horizonSource),
            AppVersion = Blank(appVersion),
        };
    }

    /// <summary>The method of a typed sightline: what the observer said, plus what the app knows (position, horizon,
    /// version). Nothing about the instrument is filled in for them.</summary>
    public static SightlineMethod ForTyped(string kind, string? instrument, string? positionSource, double? gpsAccuracyM,
        string? horizonSource, string? appVersion) => new()
    {
        Kind = string.IsNullOrWhiteSpace(kind) ? Other : kind,
        Instrument = Blank(instrument),
        PositionSource = Blank(positionSource),
        GpsAccuracyM = gpsAccuracyM,
        Datum = positionSource == PositionGps ? Wgs84 : null,
        HorizonSource = Blank(horizonSource),
        AppVersion = Blank(appVersion),
    };

    /// <summary>Blank text to null, otherwise trimmed.</summary>
    public static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    /// <summary>Null when the method's numbers are in range, else what is wrong.</summary>
    public static string? Check(SightlineMethod m)
    {
        static bool Bad(double? x, double limit) => x is { } v && (!double.IsFinite(v) || Math.Abs(v) > limit);
        if (Bad(m.MagneticDeclinationDeg, 180)) return "method: magnetic declination out of range";
        if (Bad(m.HeadingCorrectionDeg, 180) || Bad(m.TiltCorrectionDeg, 90)) return "method: correction out of range";
        if (m.GpsAccuracyM is { } a && (!double.IsFinite(a) || a < 0 || a > 1e6)) return "method: GPS accuracy out of range";
        if (m.North is { } n && (!double.IsFinite(n.OriginalAzimuthDeg) || Bad(n.CorrectionDeg, 180) || Bad(n.CorrectionErrDeg, 180)))
            return "method: north conversion out of range";
        if (m.Reduction is { } r && (r.SunSights < 1 || !double.IsFinite(r.OrientationDeg) || Bad(r.OrientationErrDeg, 180)))
            return "method: instrument reduction out of range";
        if (m.PointPair is { } pp && (!double.IsFinite(pp.DistanceM) || pp.DistanceM < 0 || Bad(pp.RefractionK, 10) || Bad(pp.EyeHeightM, 1000)
                                      || BadPoint(pp.From) || BadPoint(pp.To)))
            return "method: two-point positions out of range";
        return null;

        static bool BadPoint(SurveyPoint? p) => p is { } q && (!double.IsFinite(q.LatDeg) || Math.Abs(q.LatDeg) > 90 || !double.IsFinite(q.LonDeg)
            || Math.Abs(q.LonDeg) > 360 || !double.IsFinite(q.HorizontalErrM) || q.HorizontalErrM < 0 || Bad(q.HeightM, 1e5) || Bad(q.HeightErrM, 1e5));
    }

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Signed degrees with a true minus sign: "+1.2°", "−0.4°".</summary>
    public static string Deg(double v, int decimals = 1)
    {
        string s = Math.Abs(v).ToString("F" + decimals, Inv);
        bool zero = s.Trim('0', '.').Length == 0;
        return (zero ? "" : v < 0 ? "−" : "+") + s + "°";
    }

    /// <summary>One line for lists and file descriptions: "Phone sensor (Google Pixel 8) · declination +1.2° (World
    /// Magnetic Model …) · heading correction +2.3° (heading: Sun sight, …) · GPS ±5 m, WGS84 · horizon: none …".</summary>
    public static string Summary(SightlineMethod? m)
    {
        if (m is null) return "not recorded";
        var parts = new List<string> { Label(m.Kind) + (m.Instrument is { } i ? $" ({i})" : "") };
        if (m.MagneticDeclinationDeg is { } d) parts.Add($"declination {Deg(d)}" + (m.MagneticModel is { } mm ? $" ({mm})" : ""));
        else if (m.MagneticModel is { } mm2) parts.Add("magnetic model: " + mm2);
        if (m.HeadingCorrectionDeg is { } h && Math.Abs(h) > 1e-9) parts.Add($"heading correction {Deg(h)}");
        if (m.TiltCorrectionDeg is { } t && Math.Abs(t) > 1e-9) parts.Add($"tilt correction {Deg(t)}");
        if (m.CorrectionSource is { } cs) parts.Add(cs == NoCorrection ? "no compass or tilt correction" : "corrections from " + cs);
        if (m.PositionSource is { } ps)
            parts.Add("position: " + ps + (m.GpsAccuracyM is { } a ? " ±" + a.ToString("0", Inv) + " m" : "") + (m.Datum is { } dt ? ", " + dt : ""));
        if (m.North is { } n) parts.Add("typed against " + NorthTypes.Describe(n));
        if (m.Reduction is { } r)
            parts.Add($"{r.Method}: {r.SunSights} Sun sight{(r.SunSights == 1 ? "" : "s")}, orientation {r.OrientationDeg.ToString("F4", Inv)}° ±{r.OrientationErrDeg.ToString("0.000#", Inv)}°"
                      + (r.ScatterDeg is { } sc ? $" (scatter {sc.ToString("0.000#", Inv)}°)" : ""));
        if (m.PointPair is { } pp)
            parts.Add($"from {pp.From?.Describe() ?? "a point not recorded"} to {pp.To?.Describe() ?? "a point not recorded"}, {pp.DistanceM.ToString("0.###", Inv)} m"
                      + (pp.AltitudeFromHeights ? $"; altitude from the heights, k = {(pp.RefractionK ?? PointPair.StandardK).ToString("0.###", Inv)}, eye {(pp.EyeHeightM ?? 0).ToString("0.0#", Inv)} m" : ""));
        if (m.HorizonSource is { } hs) parts.Add("horizon: " + hs);
        if (m.AppVersion is { } v) parts.Add("AstroTool " + v);
        return string.Join(" · ", parts);
    }

    /// <summary>The CSV columns this adds at the end of the field-log CSV (old readers keep their columns).</summary>
    public static readonly string[] CsvColumns =
    {
        "method", "instrument", "magnetic_model", "magnetic_declination_deg", "heading_correction_deg", "tilt_correction_deg",
        "correction_source", "position_source", "gps_accuracy_m", "datum", "horizon_source", "app_version",
        "north_type", "azimuth_as_read_deg", "north_correction_deg", "north_correction_err_deg", "north_model", "reading_date",
        "reduction", "sun_sights", "orientation_deg", "orientation_err_deg", "orientation_scatter_deg",
        "point_from", "point_to", "point_distance_m", "altitude_from_heights",
    };

    /// <summary>The cells for <see cref="CsvColumns"/>, unquoted (empty = not recorded).</summary>
    public static string[] CsvCells(SightlineMethod? m) => m is null
        ? new string[CsvColumns.Length].Select(_ => "").ToArray()
        : new[]
        {
            m.Kind, m.Instrument ?? "", m.MagneticModel ?? "", N(m.MagneticDeclinationDeg, "F3"), N(m.HeadingCorrectionDeg, "F3"),
            N(m.TiltCorrectionDeg, "F3"), m.CorrectionSource ?? "", m.PositionSource ?? "", N(m.GpsAccuracyM, "F1"), m.Datum ?? "",
            m.HorizonSource ?? "", m.AppVersion ?? "",
            m.North?.Type ?? "", N(m.North?.OriginalAzimuthDeg, "F3"), N(m.North?.CorrectionDeg, "F3"), N(m.North?.CorrectionErrDeg, "F3"),
            m.North?.Model ?? "", m.North?.ReadingDate ?? "",
            m.Reduction?.Method ?? "", m.Reduction is { } r ? r.SunSights.ToString(Inv) : "", N(m.Reduction?.OrientationDeg, "F4"),
            N(m.Reduction?.OrientationErrDeg, "F4"), N(m.Reduction?.ScatterDeg, "F4"),
            m.PointPair?.From?.Describe() ?? "", m.PointPair?.To?.Describe() ?? "", N(m.PointPair?.DistanceM, "F3"),
            m.PointPair is { } p2 ? (p2.AltitudeFromHeights ? "yes" : "no") : "",
        };

    /// <summary>
    /// The two surveyed points as numbers (review 2 #7), for skyscapeR, QGIS or a spreadsheet: for each point its
    /// latitude and longitude (degrees, WGS84), horizontal ± (m), height and height ± (m); invariant culture, ASCII minus,
    /// empty when not recorded. <c>point_from</c> and <c>point_to</c> keep their readable descriptions. These columns come
    /// after every other column of each CSV (<see cref="Measurements.ToCsv(IEnumerable{Measurement}, IReadOnlyList{string}, Func{Measurement, IEnumerable{string}}?)"/>),
    /// so no column written before them moves.
    /// </summary>
    public static readonly string[] CsvPointColumns =
    {
        "point_from_lat_deg", "point_from_lon_deg", "point_from_err_m", "point_from_height_m", "point_from_height_err_m",
        "point_to_lat_deg", "point_to_lon_deg", "point_to_err_m", "point_to_height_m", "point_to_height_err_m",
    };

    /// <summary>The cells for <see cref="CsvPointColumns"/> (empty = not recorded).</summary>
    public static string[] CsvPointCells(SightlineMethod? m)
    {
        static IEnumerable<string> Point(SurveyPoint? p) => p is null ? new[] { "", "", "", "", "" } : new[]
        {
            Num(p.LatDeg, "F8"), Num(p.LonDeg, "F8"), Num(p.HorizontalErrM, "0.###"), N(p.HeightM, "0.###"), N(p.HeightErrM, "0.###"),
        };
        return Point(m?.PointPair?.From).Concat(Point(m?.PointPair?.To)).ToArray();
    }

    private static string Num(double x, string format) => double.IsFinite(x) ? x.ToString(format, Inv) : "";
    private static string N(double? x, string format) => x is { } v ? v.ToString(format, Inv) : "";
}
