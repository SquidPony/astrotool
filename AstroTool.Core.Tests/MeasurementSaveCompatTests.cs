using System.Text.Json;
using Xunit;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// Save-file safety: the field log is stored as JSON (System.Text.Json, Web defaults, as SkySettings does). A log
/// saved before the 2026-12-09 audit has no pressure/temperature; it must still load, unchanged, with the standard
/// atmosphere. If loading failed, the app would start with an empty log and overwrite the saved one on the next Add.
/// </summary>
public class MeasurementSaveCompatTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    // Exactly the shape the pre-audit record serialised to (no pressureHPa / temperatureC).
    private const string OldLog = """
        [{"ut":9473.25,"latitudeDeg":58.197,"longitudeDeg":-6.745,"heightM":40,"site":"Callanish \"main\"",
          "azimuthDeg":180.5,"apparentAltitudeDeg":0.62,"azimuthErrDeg":0.5,"altitudeErrDeg":0.1,
          "declinationDeg":-31.25,"declinationMinDeg":-31.5,"declinationMaxDeg":-31,
          "source":"compass","note":"Old entry, ünïcödé"},
         {"ut":-1000.5,"latitudeDeg":51.18,"longitudeDeg":-1.83,"heightM":100,"site":"Stonehenge",
          "azimuthDeg":49.7,"apparentAltitudeDeg":0.5,"azimuthErrDeg":0.2,"altitudeErrDeg":0.05,
          "declinationDeg":23.9,"declinationMinDeg":23.8,"declinationMaxDeg":24,"source":"sun","note":""}]
        """;

    [Fact]
    public void Old_log_loads_with_every_field_and_the_standard_atmosphere()
    {
        var list = JsonSerializer.Deserialize<List<Measurement>>(OldLog, Web);
        Assert.NotNull(list);
        Assert.Equal(2, list!.Count);
        var m = list[0];
        Assert.Equal(9473.25, m.Ut);
        Assert.Equal("Callanish \"main\"", m.Site);
        Assert.Equal(180.5, m.AzimuthDeg);
        Assert.Equal(-31.25, m.DeclinationDeg);
        Assert.Equal("Old entry, ünïcödé", m.Note);
        Assert.Equal(Archaeo.StandardPressureHPa, m.PressureHPa);
        Assert.Equal(Archaeo.StandardTemperatureC, m.TemperatureC);
        Assert.Equal(Archaeo.StandardPressureHPa, list[1].PressureHPa);
    }

    [Fact]
    public void New_log_round_trips_including_atmosphere()
    {
        var m = new Measurement(9473.25, 58.197, -6.745, 40, "Site", 180.5, 0.62, 0.5, 0.1, -31.25, -31.5, -31,
            "compass", "n", PressureHPa: 751, TemperatureC: -5);
        var json = JsonSerializer.Serialize(new List<Measurement> { m }, Web);
        var back = JsonSerializer.Deserialize<List<Measurement>>(json, Web)!;
        Assert.Equal(m, back[0]);
    }

    [Fact]
    public void Old_log_exports_to_csv_with_old_columns_first()
    {
        var list = JsonSerializer.Deserialize<List<Measurement>>(OldLog, Web)!;
        var csv = Measurements.ToCsv(list).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r')).ToArray();
        Assert.StartsWith("time_ut,jd_ut,site,latitude_deg,longitude_deg,height_m,azimuth_deg,azimuth_err_deg,apparent_altitude_deg,altitude_err_deg,declination_deg,declination_min_deg,declination_max_deg,source,note,", csv[0]);
        // Columns added later go after the older ones (the method columns since 2026-12-17), so old readers keep theirs.
        Assert.Contains(",note,declination_moon_centre_deg,pressure_hpa,temperature_c,method,", csv[0]);
        Assert.Equal(3, csv.Length);
        // Both old rows: the standard atmosphere, then empty method cells (not recorded); the quoted site and the note kept.
        Assert.EndsWith(",1010,10" + new string(',', SightlineMethods.CsvColumns.Length + SightlineMethods.CsvPointColumns.Length), csv[1]);
        Assert.EndsWith(",1010,10" + new string(',', SightlineMethods.CsvColumns.Length + SightlineMethods.CsvPointColumns.Length), csv[2]);
        Assert.Contains("\"Callanish \"\"main\"\"\"", csv[1]);
        Assert.Contains("Old entry, ünïcödé", csv[1]);
    }
}
