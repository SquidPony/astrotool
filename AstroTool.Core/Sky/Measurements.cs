using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;

namespace AstroTool.Core.Sky;

/// <summary>One recorded sightline at a site. <c>Method</c> (how it was measured), <c>Survey</c> (its survey set, if
/// any) and <c>Photos</c> (pictures kept in the app's own photo folder, <see cref="SightlinePhotos"/>) are left out of the
/// saved JSON when not recorded, so a log without them is saved exactly as before 2026-12-17.</summary>
public sealed record Measurement(
    double Ut, double LatitudeDeg, double LongitudeDeg, double HeightM, string Site,
    double AzimuthDeg, double ApparentAltitudeDeg, double AzimuthErrDeg, double AltitudeErrDeg,
    double DeclinationDeg, double DeclinationMinDeg, double DeclinationMaxDeg,
    string Source, string Note = "",
    double PressureHPa = Archaeo.StandardPressureHPa, double TemperatureC = Archaeo.StandardTemperatureC,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SightlineMethod? Method = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SurveyMembership? Survey = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<SightlinePhoto>? Photos = null);

/// <summary>Measurement helpers: reduction, compass calibration against the Sun, CSV export.</summary>
public static class Measurements
{
    /// <summary>Reduce az/alt at a site to a measurement (declination with its uncertainty box).</summary>
    public static Measurement Reduce(SkyTime t, GeoLocation where, string site, double az, double apparentAlt,
        double azErr, double altErr, string source, string note = "", double? pressureHPa = null, double? temperatureC = null,
        SightlineMethod? method = null)
    {
        var r = Archaeo.Sightline(az, apparentAlt, azErr, altErr, where, t, pressureHPa, temperatureC);
        return new Measurement(t.Ut, where.LatitudeDeg, where.LongitudeDeg, where.HeightM, site, az, apparentAlt, azErr, altErr,
            r.DeclinationDeg, r.MinDeg, r.MaxDeg, source, note, r.PressureHPa, r.TemperatureC, method);
    }

    /// <summary>
    /// The same sightline with new uncertainties: the declination range worked out again from the same reading, place,
    /// time and atmosphere. Everything else (note, method, source) is kept.
    /// </summary>
    public static Measurement WithErrors(Measurement m, double azErrDeg, double altErrDeg)
    {
        azErrDeg = Math.Abs(azErrDeg); altErrDeg = Math.Abs(altErrDeg);
        var r = Archaeo.Sightline(m.AzimuthDeg, m.ApparentAltitudeDeg, azErrDeg, altErrDeg,
            new GeoLocation(m.LatitudeDeg, m.LongitudeDeg, m.HeightM), new SkyTime(m.Ut), m.PressureHPa, m.TemperatureC);
        return m with { AzimuthErrDeg = azErrDeg, AltitudeErrDeg = altErrDeg, DeclinationMinDeg = r.MinDeg, DeclinationMaxDeg = r.MaxDeg };
    }

    /// <summary>
    /// Compass correction from a Sun sight: computed true azimuth of the Sun's centre minus the instrument reading,
    /// in degrees (−180..180). Add it to later readings.
    /// </summary>
    public static double SunSightCorrection(SkyTime t, GeoLocation where, double measuredAzimuthDeg)
    {
        var sun = SkyEngine.Place(SkyEngine.Bodies.First(b => b.Id == "sun"), t, where);
        return ((sun.AzimuthDeg - measuredAzimuthDeg + 540) % 360) - 180;
    }

    /// <summary>
    /// CSV with a header row; times in UT (ISO-like with astronomical year numbering: year 0 = 1 BCE, −2499 = 2500 BCE;
    /// Julian calendar before 15 Oct 1582, marked) and JD. <c>declination_deg</c> is that of the horizon point
    /// (refraction removed, no parallax); <c>declination_moon_centre_deg</c> is the geocentric declination of a Moon
    /// whose centre is seen there (mean parallax); then the atmosphere used for the refraction. The method columns
    /// (<see cref="SightlineMethods.CsvColumns"/>, empty = not recorded) come next, so readers of the older file keep theirs;
    /// the two surveyed points as numbers (<see cref="SightlineMethods.CsvPointColumns"/>) come last of all.
    /// </summary>
    public static string ToCsv(IEnumerable<Measurement> list) => ToCsv(list, Array.Empty<string>(), null);

    /// <summary>The first columns of the field log's CSV, in order (each described in <see cref="CsvDictionary"/>).</summary>
    public static readonly string[] CsvBaseColumns =
    {
        "time_ut", "jd_ut", "site", "latitude_deg", "longitude_deg", "height_m", "azimuth_deg", "azimuth_err_deg",
        "apparent_altitude_deg", "altitude_err_deg", "declination_deg", "declination_min_deg", "declination_max_deg",
        "source", "note", "declination_moon_centre_deg", "pressure_hpa", "temperature_c",
    };

    /// <summary>The same CSV with <paramref name="extraColumns"/> after the method columns, each row's cells from
    /// <paramref name="extraCells"/> (quoted as needed here); then the point columns, added last (review 2 #7) so that no
    /// column written before them moves, extras included.</summary>
    public static string ToCsv(IEnumerable<Measurement> list, IReadOnlyList<string> extraColumns, Func<Measurement, IEnumerable<string>>? extraCells)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", CsvBaseColumns) + ","
            + string.Join(",", SightlineMethods.CsvColumns) + (extraColumns.Count > 0 ? "," + string.Join(",", extraColumns) : "")
            + "," + string.Join(",", SightlineMethods.CsvPointColumns));
        foreach (var m in list)
        {
            var t = new SkyTime(m.Ut);
            var r = Archaeo.Sightline(m.AzimuthDeg, m.ApparentAltitudeDeg, m.AzimuthErrDeg, m.AltitudeErrDeg,
                new GeoLocation(m.LatitudeDeg, m.LongitudeDeg, m.HeightM), t, m.PressureHPa, m.TemperatureC);
            sb.AppendLine(string.Join(",",
                t.ToString(), (m.Ut + AstroCalendar.J2000).ToString("F6", inv), Q(m.Site),
                m.LatitudeDeg.ToString("F6", inv), m.LongitudeDeg.ToString("F6", inv), m.HeightM.ToString("F1", inv),
                m.AzimuthDeg.ToString("F3", inv), m.AzimuthErrDeg.ToString("F3", inv),
                m.ApparentAltitudeDeg.ToString("F3", inv), m.AltitudeErrDeg.ToString("F3", inv),
                m.DeclinationDeg.ToString("F3", inv), m.DeclinationMinDeg.ToString("F3", inv), m.DeclinationMaxDeg.ToString("F3", inv),
                Q(m.Source), Q(m.Note),
                r.Moon.CentreDeg.ToString("F3", inv), m.PressureHPa.ToString("F0", inv), m.TemperatureC.ToString("F0", inv))
                + "," + string.Join(",", SightlineMethods.CsvCells(m.Method).Select(Q))
                + (extraColumns.Count > 0 ? "," + string.Join(",", (extraCells?.Invoke(m) ?? Enumerable.Repeat("", extraColumns.Count)).Select(Q)) : "")
                + "," + string.Join(",", SightlineMethods.CsvPointCells(m.Method)));
        }
        return sb.ToString();
    }

    private static string Q(string s) => s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
}
