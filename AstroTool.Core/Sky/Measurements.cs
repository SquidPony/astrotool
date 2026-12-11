using System.Globalization;
using System.Text;

namespace AstroTool.Core.Sky;

/// <summary>One recorded sightline at a site.</summary>
public sealed record Measurement(
    double Ut, double LatitudeDeg, double LongitudeDeg, double HeightM, string Site,
    double AzimuthDeg, double ApparentAltitudeDeg, double AzimuthErrDeg, double AltitudeErrDeg,
    double DeclinationDeg, double DeclinationMinDeg, double DeclinationMaxDeg,
    string Source, string Note = "",
    double PressureHPa = Archaeo.StandardPressureHPa, double TemperatureC = Archaeo.StandardTemperatureC);

/// <summary>Measurement helpers: reduction, compass calibration against the Sun, CSV export.</summary>
public static class Measurements
{
    /// <summary>Reduce az/alt at a site to a measurement (declination with its uncertainty box).</summary>
    public static Measurement Reduce(SkyTime t, GeoLocation where, string site, double az, double apparentAlt,
        double azErr, double altErr, string source, string note = "", double? pressureHPa = null, double? temperatureC = null)
    {
        var r = Archaeo.Sightline(az, apparentAlt, azErr, altErr, where, t, pressureHPa, temperatureC);
        return new Measurement(t.Ut, where.LatitudeDeg, where.LongitudeDeg, where.HeightM, site, az, apparentAlt, azErr, altErr,
            r.DeclinationDeg, r.MinDeg, r.MaxDeg, source, note, r.PressureHPa, r.TemperatureC);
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
    /// whose centre is seen there (mean parallax); the last two columns are the atmosphere used for the refraction.
    /// </summary>
    public static string ToCsv(IEnumerable<Measurement> list)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine("time_ut,jd_ut,site,latitude_deg,longitude_deg,height_m,azimuth_deg,azimuth_err_deg,apparent_altitude_deg,altitude_err_deg,declination_deg,declination_min_deg,declination_max_deg,source,note,declination_moon_centre_deg,pressure_hpa,temperature_c");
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
                r.Moon.CentreDeg.ToString("F3", inv), m.PressureHPa.ToString("F0", inv), m.TemperatureC.ToString("F0", inv)));
        }
        return sb.ToString();
    }

    private static string Q(string s) => s.IndexOfAny(new[] { ',', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
}
