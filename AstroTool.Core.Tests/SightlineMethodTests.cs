using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// How a sightline was measured (2026-12-17): stored with it, exported after the older fields, read back on import, and
/// turned into a methods paragraph that never claims what was not recorded.
/// </summary>
public class SightlineMethodTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly XNamespace Kml = FieldData.KmlNamespace;

    // A field log exactly as the app saved it before methods existed (and before the atmosphere was stored).
    private const string OldLog = """
        [{"ut":9473.25,"latitudeDeg":58.197,"longitudeDeg":-6.745,"heightM":40,"site":"Callanish",
          "azimuthDeg":180.5,"apparentAltitudeDeg":0.62,"azimuthErrDeg":1,"altitudeErrDeg":0.5,
          "declinationDeg":-31.25,"declinationMinDeg":-31.5,"declinationMaxDeg":-31,
          "source":"phone sensor (declination -3.1°, correction +0.0°)","note":"east stone"},
         {"ut":9480.5,"latitudeDeg":58.197,"longitudeDeg":-6.745,"heightM":40,"site":"Callanish",
          "azimuthDeg":49.7,"apparentAltitudeDeg":0.5,"azimuthErrDeg":0.2,"altitudeErrDeg":0.05,
          "declinationDeg":23.9,"declinationMinDeg":23.8,"declinationMaxDeg":24,"source":"manual","note":"",
          "pressureHPa":1005,"temperatureC":8}]
        """;

    private static readonly GeoLocation Callanish = new(58.197, -6.745, 40);

    private static SightlineMethod PhoneSun() => SightlineMethods.ForPhone("Google Pixel 8", "World Magnetic Model, via Android GeomagneticField on Android 15",
        -3.14, 2.3, "Sun sight, 2026-12-16 14:03 UT", 0, null, SightlineMethods.PositionGps, 4.2, SightlineMethods.NoHorizon, "1.23.0");

    private static Measurement Phone(double ut = 9473.25) =>
        Measurements.Reduce(new SkyTime(ut), Callanish, "Callanish", 180.5, 0.62, 1.0, 0.5, "phone sensor", "", null, null, PhoneSun());

    private static Measurement Typed() =>
        Measurements.Reduce(new SkyTime(9474.5), Callanish, "Callanish", 92.25, 1.1, 0.1, 0.05, "manual", "",
            null, null, SightlineMethods.ForTyped(SightlineMethods.Instrument, "Leica TS06 total station", SightlineMethods.PositionTyped, null,
                SightlineMethods.TypedHorizon, "1.23.0"));

    // ------------------------------------------------------------------ storage

    [Fact]
    public void Old_log_loads_with_no_method_and_saves_with_the_same_keys()
    {
        var list = JsonSerializer.Deserialize<List<Measurement>>(OldLog, Web)!;
        Assert.Equal(2, list.Count);
        Assert.All(list, m => Assert.Null(m.Method));
        Assert.Equal("east stone", list[0].Note);
        Assert.Equal(1005, list[1].PressureHPa);
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(list, Web));
        foreach (var rec in doc.RootElement.EnumerateArray())
            Assert.DoesNotContain(rec.EnumerateObject(), p => p.Name == "method");
    }

    [Fact]
    public void A_log_with_methods_round_trips_exactly()
    {
        var list = new List<Measurement> { Phone(), Typed(), Phone(9500) with { Method = null } };
        var json = JsonSerializer.Serialize(list, Web);
        var back = JsonSerializer.Deserialize<List<Measurement>>(json, Web)!;
        Assert.Equal(list, back);
        Assert.Equal(PhoneSun(), back[0].Method);
        // Fields not recorded are left out, not written as null.
        using var doc = JsonDocument.Parse(json);
        var typed = doc.RootElement[1].GetProperty("method");
        Assert.False(typed.TryGetProperty("gpsAccuracyM", out _));
        Assert.False(typed.TryGetProperty("magneticDeclinationDeg", out _));
        Assert.DoesNotContain("null", json);
    }

    // What an older build (a record without Method) makes of a newer file: it still loads every sightline.
    private sealed record OldMeasurement(
        double Ut, double LatitudeDeg, double LongitudeDeg, double HeightM, string Site,
        double AzimuthDeg, double ApparentAltitudeDeg, double AzimuthErrDeg, double AltitudeErrDeg,
        double DeclinationDeg, double DeclinationMinDeg, double DeclinationMaxDeg, string Source, string Note = "",
        double PressureHPa = Archaeo.StandardPressureHPa, double TemperatureC = Archaeo.StandardTemperatureC);

    [Fact]
    public void An_older_build_still_reads_a_log_with_methods()
    {
        var json = JsonSerializer.Serialize(new List<Measurement> { Phone(), Typed() }, Web);
        var old = JsonSerializer.Deserialize<List<OldMeasurement>>(json, Web)!;
        Assert.Equal(2, old.Count);
        Assert.Equal(180.5, old[0].AzimuthDeg);
        Assert.Equal(92.25, old[1].AzimuthDeg);
    }

    // ------------------------------------------------------------------ phone capture and ±

    [Fact]
    public void Phone_method_kind_and_errors_follow_the_correction()
    {
        var sun = PhoneSun();
        Assert.Equal(SightlineMethods.PhoneSunCalibrated, sun.Kind);
        Assert.Equal("heading: Sun sight, 2026-12-16 14:03 UT", sun.CorrectionSource);
        Assert.Equal(SightlineMethods.Wgs84, sun.Datum);
        Assert.Equal((1.0, 0.5), SightlineMethods.Errors(sun, 9, 9));

        var raw = SightlineMethods.ForPhone("X", "WMM", 1, 0, "", 0, "", SightlineMethods.PositionTyped, null, null, null);
        Assert.Equal(SightlineMethods.PhoneSensor, raw.Kind);
        Assert.Equal(SightlineMethods.NoCorrection, raw.CorrectionSource);
        Assert.Null(raw.Datum); // a typed position's datum is not known
        Assert.Equal((2.0, 0.5), SightlineMethods.Errors(raw, 9, 9));

        // A correction set by an older version: kept, its origin said to be unrecorded, not called a Sun sight.
        var old = SightlineMethods.ForPhone(null, null, 0, -1.5, null, 0.4, "horizon match, 2026-12-01 10:00 UT", SightlineMethods.PositionGps, null, null, null);
        Assert.Equal(SightlineMethods.PhoneSensor, old.Kind);
        Assert.Equal("heading: source not recorded; tilt: horizon match, 2026-12-01 10:00 UT", old.CorrectionSource);
        Assert.Null(old.Instrument);
        Assert.Equal((1.0, 0.5), SightlineMethods.Errors(old, 9, 9));

        // Typed readings keep the observer's own ±.
        Assert.Equal((0.1, 0.05), SightlineMethods.Errors(Typed().Method, 0.1, 0.05));
    }

    [Fact]
    public void New_errors_rework_the_declination_range_and_keep_everything_else()
    {
        var m = Phone() with { Note = "north stone" };
        var w = Measurements.WithErrors(m, 2, 0.5);
        var fresh = Measurements.Reduce(new SkyTime(m.Ut), Callanish, "Callanish", 180.5, 0.62, 2, 0.5, "phone sensor");
        Assert.Equal(fresh.DeclinationMinDeg, w.DeclinationMinDeg, 12);
        Assert.Equal(fresh.DeclinationMaxDeg, w.DeclinationMaxDeg, 12);
        Assert.Equal(m.DeclinationDeg, w.DeclinationDeg);
        Assert.True(w.DeclinationMaxDeg - w.DeclinationMinDeg > m.DeclinationMaxDeg - m.DeclinationMinDeg);
        Assert.Equal("north stone", w.Note);
        Assert.Equal(m.Method, w.Method);
    }

    // ------------------------------------------------------------------ exports and import

    [Fact]
    public void Csv_adds_the_method_columns_after_the_old_ones()
    {
        var old = JsonSerializer.Deserialize<List<Measurement>>(OldLog, Web)!;
        var lines = Measurements.ToCsv(old.Concat(new[] { Phone(), Typed() }).ToList())
            .Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r')).ToArray();
        Assert.Equal("time_ut,jd_ut,site,latitude_deg,longitude_deg,height_m,azimuth_deg,azimuth_err_deg,apparent_altitude_deg,altitude_err_deg,declination_deg,declination_min_deg,declination_max_deg,source,note,declination_moon_centre_deg,pressure_hpa,temperature_c," +
                     "method,instrument,magnetic_model,magnetic_declination_deg,heading_correction_deg,tilt_correction_deg,correction_source,position_source,gps_accuracy_m,datum,horizon_source,app_version," +
                     "north_type,azimuth_as_read_deg,north_correction_deg,north_correction_err_deg,north_model,reading_date," +
                     "reduction,sun_sights,orientation_deg,orientation_err_deg,orientation_scatter_deg," +
                     "point_from,point_to,point_distance_m,altitude_from_heights," +
                     "point_from_lat_deg,point_from_lon_deg,point_from_err_m,point_from_height_m,point_from_height_err_m,point_to_lat_deg,point_to_lon_deg,point_to_err_m,point_to_height_m,point_to_height_err_m", lines[0]);
        Assert.Equal(5, lines.Length);
        // Old sightlines: the method cells are empty (not recorded), and so are the point numbers after them.
        Assert.EndsWith(",1010,10" + new string(',', 27 + 10), lines[1]);
        Assert.EndsWith(",1005,8" + new string(',', 27 + 10), lines[2]);
        // The phone sightline: every recorded value, the correction source quoted (it holds a comma).
        Assert.EndsWith(",phone-sun-calibrated,Google Pixel 8,\"World Magnetic Model, via Android GeomagneticField on Android 15\"" +
                        ",-3.140,2.300,0.000,\"heading: Sun sight, 2026-12-16 14:03 UT\",GPS,4.2,WGS84,\"none, a level horizon at 0°\",1.23.0" + new string(',', 15 + 10), lines[3]);
        Assert.EndsWith(",instrument,Leica TS06 total station,,,,,,entered by hand or chosen from a list,,,typed or pasted profile,1.23.0" + new string(',', 15 + 10), lines[4]);
    }

    [Fact]
    public void Kml_and_GeoJson_carry_the_method_and_GeoJson_reads_it_back()
    {
        var list = new List<Measurement> { Phone(), Typed(), Phone(9500) with { Method = null } };
        var kml = XDocument.Parse(FieldData.ToKml(null, list, 1000));
        var pms = kml.Descendants(Kml + "Placemark").ToList();
        Dictionary<string, string> Data(XElement pm) => pm.Element(Kml + "ExtendedData")!.Elements(Kml + "Data")
            .ToDictionary(d => d.Attribute("name")!.Value, d => d.Element(Kml + "value")!.Value);
        var d0 = Data(pms[0]);
        Assert.Equal("phone-sun-calibrated", d0["methodKind"]);
        Assert.Equal(-3.14, double.Parse(d0["magneticDeclinationDeg"], CultureInfo.InvariantCulture));
        Assert.Equal("WGS84", d0["datum"]);
        Assert.Equal("1.23.0", d0["appVersion"]);
        // Older fields first, the method after them.
        var names = pms[0].Element(Kml + "ExtendedData")!.Elements(Kml + "Data").Select(d => d.Attribute("name")!.Value).ToList();
        Assert.True(names.IndexOf("temperatureC") < names.IndexOf("methodKind"));
        Assert.Equal("", Data(pms[2])["methodKind"]);
        Assert.Contains("Method: not recorded", pms[2].Element(Kml + "description")!.Value);
        Assert.Contains("Method: Phone, Sun-calibrated compass (Google Pixel 8)", pms[0].Element(Kml + "description")!.Value);

        var geo = FieldData.ToGeoJson(null, list, 1000);
        using (var doc = JsonDocument.Parse(geo))
        {
            var f = doc.RootElement.GetProperty("features");
            Assert.Equal("phone-sun-calibrated", f[0].GetProperty("properties").GetProperty("methodKind").GetString());
            Assert.Equal(4.2, f[0].GetProperty("properties").GetProperty("gpsAccuracyM").GetDouble());
            Assert.Equal(JsonValueKind.Null, f[2].GetProperty("properties").GetProperty("methodKind").ValueKind);
        }
        var back = FieldData.Parse(geo);
        Assert.Empty(back.Problems);
        Assert.Equal(list, back.Measurements);
    }

    [Fact]
    public void Import_checks_the_method_and_keeps_unknown_kinds()
    {
        var bad = Phone() with { Method = PhoneSun() with { MagneticDeclinationDeg = 400 } };
        var r = FieldData.Parse(JsonSerializer.Serialize(new[] { bad, Typed() }, FieldData.Json));
        Assert.Single(r.Measurements);
        Assert.Contains(r.Problems, p => p.Contains("magnetic declination"));

        var future = Typed() with { Method = Typed().Method! with { Kind = "gnss-baseline" } };
        var noKind = JsonSerializer.Serialize(new[] { Typed() }, FieldData.Json).Replace("\"kind\":\"instrument\",", "");
        var f = FieldData.Parse(JsonSerializer.Serialize(new[] { future }, FieldData.Json));
        Assert.Equal("gnss-baseline", Assert.Single(f.Measurements).Method!.Kind);
        Assert.Equal(SightlineMethods.Other, Assert.Single(FieldData.Parse(noKind).Measurements).Method!.Kind);
    }

    // ------------------------------------------------------------------ methods paragraph

    [Fact]
    public void Paragraph_for_old_sightlines_says_not_recorded_and_invents_nothing()
    {
        var old = JsonSerializer.Deserialize<List<Measurement>>(OldLog, Web)!;
        string p = MethodsParagraph.Write(old, "1.23.0", DeltaTModel.StephensonMorrisonHohenkerk);
        Assert.StartsWith("2 sightlines were recorded at Callanish between ", p);
        Assert.Contains("How 2 sightlines were measured was not recorded", p);
        Assert.Contains("\"manual\"", p); // the source notes the log does hold are quoted
        Assert.Contains("Observer positions came from a source that was not recorded.", p);
        Assert.Contains("Horizon profile loaded in the app at the site: not recorded.", p);
        Assert.Contains("The AstroTool version that recorded the sightlines was not recorded.", p);
        Assert.Contains("±0.2°–1.0° in azimuth", p);
        Assert.Contains("1010 hPa and 10 °C (one sightline); 1005 hPa and 8 °C (one sightline)", p);
        Assert.Contains("Stephenson, Morrison & Hohenkerk 2016", p);
        foreach (var invented in new[] { "WGS84", "GPS", "World Magnetic", "Sun sight", "smartphone", "magnetic declination of", "corrected:" })
            Assert.DoesNotContain(invented, p);
    }

    [Fact]
    public void Paragraph_reads_well_when_every_position_was_typed()
    {
        // QA 2026-12-18: read "Observer positions came entered by hand or chosen from a list".
        string p = MethodsParagraph.Write(new List<Measurement> { Typed(), Typed() }, "1.23.0", DeltaTModel.StephensonMorrisonHohenkerk);
        Assert.Contains("Observer positions came from coordinates entered by hand or chosen from a list (datum and accuracy not recorded).", p);
        var own = Typed() with { Method = Typed().Method! with { PositionSource = "handheld GPS" } };
        Assert.Contains("Observer positions came from handheld GPS (", MethodsParagraph.Write(new List<Measurement> { own }, "1.23.0", DeltaTModel.StephensonMorrisonHohenkerk));
    }

    [Fact]
    public void Paragraph_states_what_phone_and_instrument_sightlines_recorded()
    {
        var list = new List<Measurement> { Phone(), Phone(9473.3), Typed() };
        string p = MethodsParagraph.Write(list, "1.23.0", DeltaTModel.EspenakMeeus);
        Assert.Contains("3 sightlines were recorded at Callanish between ", p);
        Assert.Contains("Azimuths and altitudes (2 sightlines) were read in AstroTool's live sky view", p);
        Assert.Contains("Google Pixel 8", p);
        Assert.Contains("magnetic declination of −3.1° (World Magnetic Model, via Android GeomagneticField on Android 15)", p);
        Assert.Contains("the compass by +2.3° (Sun sight, 2026-12-16 14:03 UT)", p);
        Assert.Contains("phone: Google Pixel 8)", p);
        Assert.Contains("Azimuths (one sightline) were read from an instrument (Leica TS06 total station) and entered by hand as true azimuths", p);
        Assert.Contains("Whether a magnetic declination was applied, its value and its source were not recorded.", p);
        Assert.Contains("from the phone's GPS (WGS84; stated horizontal accuracy ±4 m) for 2 sightlines", p);
        Assert.Contains("entered by hand or chosen from a list (datum and accuracy not recorded) for one sightline", p);
        Assert.Contains("none, a level horizon at 0° (2 sightlines); typed or pasted profile (one sightline)", p);
        Assert.Contains("The sightlines were recorded with AstroTool 1.23.0.", p);
        Assert.Contains("This paragraph was written by AstroTool 1.23.0,", p);
        Assert.Contains("Espenak & Meeus 2006", p);
        Assert.Contains("Bennett's (1982) formula, scaled for the standard atmosphere (1010 hPa and 10 °C)", p);
        // The total station carries no declination: none is put to it.
        Assert.DoesNotContain("with their apparent altitudes. A magnetic", p);
    }

    [Fact]
    public void Paragraph_for_one_uncorrected_phone_sightline()
    {
        var m = Measurements.Reduce(new SkyTime(9473.25), Callanish, "", 180.5, 0.62, 2, 0.5, "phone sensor", "", null, null,
            SightlineMethods.ForPhone(null, null, 0, 0, null, 0, null, SightlineMethods.PositionTyped, null, null, null));
        string p = MethodsParagraph.Write(new[] { m }, null, DeltaTModel.StephensonMorrisonHohenkerk);
        Assert.StartsWith("One sightline was recorded at a site whose name was not recorded on ", p);
        Assert.Contains("phone: model not recorded).", p);
        Assert.Contains("magnetic declination of 0.0° (source not recorded)", p);
        Assert.Contains("No compass or tilt correction (Sun sight or skyline match) was in use.", p);
        Assert.Contains("Horizon profile loaded in the app at the site: not recorded.", p);
        Assert.Contains("The AstroTool version that recorded the sightlines was not recorded. This paragraph was written by AstroTool (version not known),", p);
        // Review 2026-12-18 #2: what was recorded, not a fixed figure the app may not have used.
        Assert.Contains("For the sightline read with the phone's compass the azimuth ± recorded with it is ±2.0°. For one sightline the AstroTool version was not recorded, so whether its ± is the live estimate or a fixed figure is not known.", p);
        Assert.DoesNotContain("without one", p);
    }

    // Review 2026-12-18 #2: phone sightlines record the live heading σ (compass trust) or the gyro's drift model; the
    // paragraph gives the recorded range and the model, and keeps an older version's fixed figure apart.
    [Fact]
    public void Paragraph_states_the_recorded_phone_uncertainty_and_its_model()
    {
        Measurement Compass(double azErr, string? version, double ut) => Measurements.Reduce(new SkyTime(ut), Callanish, "Callanish", 180.5, 0.62, azErr, 0.5,
            "phone sensor", "", null, null, PhoneSun() with { AppVersion = version });
        var gyroMethod = SightlineMethods.ForPhone("Google Pixel 8", null, 0, 0, null, 0, null, SightlineMethods.PositionGps, 4.2,
            SightlineMethods.NoHorizon, "1.24.0", "anchored on Arcturus (star sight, ±0.5°) 3 min before");
        var gyro = Measurements.Reduce(new SkyTime(9473.4), Callanish, "Callanish", 100, 1, 3.2, 0.5, "phone gyro", "", null, null, gyroMethod);

        var live = new[] { Compass(9.8, "1.24.0", 9473.25), Compass(4.2, "1.24.0", 9473.3) };
        string p = MethodsParagraph.Write(live, "1.24.0", DeltaTModel.EspenakMeeus);
        Assert.Contains("For all 2 sightlines read with the phone's compass the azimuth ± recorded with each is ±4.2°–9.8°. From AstroTool 1.23.0 on it is the app's live estimate", p);
        Assert.Contains("±5°, ±10°, ±20° or ±30° by its magnetometer accuracy status", p);
        Assert.Contains("grows from 25% to all of it over 120 minutes", p);
        Assert.Contains("The apparent altitude ± of the phone readings (±0.5°) is a working figure", p);
        foreach (var fixedFigure in new[] { "after a compass correction", "without one", "AstroTool sets ±" })
            Assert.DoesNotContain(fixedFigure, p);

        var mixed = new[] { Compass(9.8, "1.24.0", 9473.25), Compass(2.0, "1.22.3", 9473.3), Compass(1.0, null, 9473.35), gyro };
        p = MethodsParagraph.Write(mixed, "1.24.0", DeltaTModel.EspenakMeeus);
        Assert.Contains("For the 3 sightlines read with the phone's compass the azimuth ± recorded with each is ±1.0°–9.8° (±9.8° for the one sightline recorded by AstroTool 1.23.0 or later).", p);
        Assert.Contains("; for one sightline recorded by an earlier version it is a fixed working figure that version set (±2.0°), not the live estimate; for one sightline the AstroTool version was not recorded", p);
        Assert.Contains("For the one sightline read with the gyro heading the azimuth ± recorded with it is ±3.2°, the drift model above at the moment of recording.", p);
    }

    // Review 2026-12-18 #9: a sightline copied from the chart's view centre (panned by hand) says it is not a measurement.
    [Fact]
    public void A_chart_view_centre_is_labelled_as_not_a_measurement()
    {
        var method = SightlineMethods.ForTyped(SightlineMethods.Other, SightlineMethods.ChartViewCentre, SightlineMethods.PositionTyped, null,
            SightlineMethods.NoHorizon, "1.24.0");
        var m = Measurements.Reduce(new SkyTime(9473.25), Callanish, "Callanish", 120, 1, 0.5, 0.2, "sky chart view centre", "", null, null, method);
        Assert.False(SightlineMethods.IsPhone(method.Kind));
        Assert.Contains("not a measurement", SightlineMethods.Summary(method));
        Assert.Contains("obtained by another method (the sky chart's view centre, set by hand: not a measurement)",
            MethodsParagraph.Write(new[] { m }, "1.24.0", DeltaTModel.EspenakMeeus));
    }

    // ------------------------------------------------------------------ the two-points kind (review 2 #4)

    private static PointPairRecord Pair() => new()
    {
        From = new SurveyPoint { LatDeg = 58.197, LonDeg = -6.745, HorizontalErrM = 3 },
        To = new SurveyPoint { LatDeg = 58.207, LonDeg = -6.745, HorizontalErrM = 4 },
        DistanceM = 1113,
    };

    private static Measurement TwoPointRow(bool withPoints, double az = 0.5) =>
        Measurements.Reduce(new SkyTime(9475), Callanish, "Callanish", az, 0.3, 0.3, 0.1, "manual", "", null, null,
            SightlineMethods.ForTyped(SightlineMethods.TwoPoints, "Emlid Reach RS2", SightlineMethods.PositionTyped, null, null, "1.25.0")
                with { PointPair = withPoints ? Pair() : null });

    [Fact]
    public void TwoPoints_is_never_the_remembered_kind()
    {
        Assert.Equal(SightlineMethods.Instrument, SightlineMethods.RememberableKind(SightlineMethods.TwoPoints));
        Assert.Equal(SightlineMethods.Instrument, SightlineMethods.RememberableKind(null));
        Assert.Equal(SightlineMethods.Instrument, SightlineMethods.RememberableKind(SightlineMethods.PhoneSensor));
        Assert.Equal(SightlineMethods.Map, SightlineMethods.RememberableKind(SightlineMethods.Map));
        Assert.Equal(SightlineMethods.Other, SightlineMethods.RememberableKind(SightlineMethods.Other));
    }

    [Fact]
    public void Changing_the_kind_away_from_two_points_drops_the_points()
    {
        var m = TwoPointRow(withPoints: true).Method!;
        Assert.Null(SightlineMethods.WithKind(m, SightlineMethods.Map).PointPair);
        Assert.DoesNotContain("two points", SightlineMethods.Summary(SightlineMethods.WithKind(m, SightlineMethods.Map)), StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(SightlineMethods.WithKind(m, SightlineMethods.TwoPoints).PointPair);
    }

    [Fact]
    public void Paragraph_does_not_claim_Vincenty_for_two_point_rows_without_points()
    {
        string none = MethodsParagraph.Write(new[] { TwoPointRow(false), TwoPointRow(false, 93) }, "1.25.0", DeltaTModel.EspenakMeeus);
        Assert.DoesNotContain("Vincenty", none);
        Assert.DoesNotContain("σ_az", none);
        Assert.Contains("For 2 sightlines the two-point kind was recorded but the points were not stored", none);

        string mixed = MethodsParagraph.Write(new[] { TwoPointRow(true), TwoPointRow(false, 93) }, "1.25.0", DeltaTModel.EspenakMeeus);
        Assert.Contains("Azimuths (one sightline) were computed from the positions of two surveyed points", mixed);
        Assert.Contains("The points were 1113 m apart.", mixed);
        Assert.Contains("For one sightline the two-point kind was recorded but the points were not stored, so how its azimuth was obtained is not stated here", mixed);
    }

    [Fact]
    public void Csv_gives_the_two_points_as_numbers_last_with_an_ascii_minus()
    {
        // Review 2 #7: "−1.000000 ±3 m" in point_from is for reading; these columns are for skyscapeR, QGIS or a spreadsheet.
        var rec = new PointPairRecord
        {
            From = new SurveyPoint { LatDeg = 52.0000001, LonDeg = -1.25, HorizontalErrM = 3, HeightM = 120.5, HeightErrM = 0.25, Label = "saved site Stone A" },
            To = new SurveyPoint { LatDeg = -33.5, LonDeg = 151.125, HorizontalErrM = 0.02 },
            DistanceM = 1112.3,
        };
        var m = TwoPointRow(true) with { Method = TwoPointRow(true).Method! with { PointPair = rec } };
        var de = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE"); // a comma as the decimal separator must not leak in
            var lines = Measurements.ToCsv(new[] { m, Typed() }).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r')).ToArray();
            Assert.EndsWith(",point_distance_m,altitude_from_heights,point_from_lat_deg,point_from_lon_deg,point_from_err_m,point_from_height_m,point_from_height_err_m,point_to_lat_deg,point_to_lon_deg,point_to_err_m,point_to_height_m,point_to_height_err_m", lines[0]);
            Assert.EndsWith(",52.00000010,-1.25000000,3,120.5,0.25,-33.50000000,151.12500000,0.02,,", lines[1]);
            Assert.EndsWith(",1.23.0" + new string(',', 15 + 10), lines[2]);
            // Every column keeps its place: the point numbers are the last ten cells of each row.
            Assert.Equal(lines[0].Split(',').Length, Regex.Split(lines[2], ",(?=(?:[^\"]*\"[^\"]*\")*[^\"]*$)").Length);
        }
        finally { CultureInfo.CurrentCulture = de; }
    }

    [Fact]
    public void Paragraph_with_nothing_selected() =>
        Assert.Equal("No sightlines were selected.", MethodsParagraph.Write(Array.Empty<Measurement>(), "1", DeltaTModel.EspenakMeeus));
}
