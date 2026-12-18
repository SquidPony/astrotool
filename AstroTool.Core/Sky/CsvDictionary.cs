namespace AstroTool.Core.Sky;

/// <summary>
/// What every CSV column the app writes holds: its unit and meaning, for the README and metadata.json of a deposit
/// bundle (<see cref="DepositBundle"/>). The bundle describes the columns it finds in the header rows of the files it
/// writes, so its dictionary follows the files; a column without an entry here is listed as "not described" (and
/// AstroTool.Core.Tests fails for every column array the app writes that is not covered).
/// </summary>
public static class CsvDictionary
{
    /// <summary>One column: name, unit ("" when it has none: text, yes/no) and meaning.</summary>
    public sealed record Entry(string Column, string Unit, string Meaning);

    /// <summary>Said of a column that has no entry.</summary>
    public const string NotDescribed = "not described in this version of the dictionary";

    private const string Deg = "degrees", M = "metres", Text = "", Utc = "UTC, ISO 8601 (yyyy-mm-ddThh:mm:ssZ)";
    private const string Empty = " Empty = not recorded.";

    private static readonly Entry[] All =
    {
        // ---- the field log's own columns (Measurements.CsvBaseColumns)
        new("time_ut", "UT", "Time of the sightline in Universal Time, ISO 8601 style (2026-12-18T14:03:12Z) with astronomical year numbering (year 0 = 1 BCE, -2499 = 2500 BCE); dates before 15 Oct 1582 are Julian calendar dates, marked \" (Julian)\"."),
        new("jd_ut", "days", "Julian Date of time_ut (UT scale)."),
        new("site", Text, "Site name as recorded with the sightline."),
        new("latitude_deg", Deg, "Observer's geodetic latitude, WGS84 when the position came from GPS (see datum), + north."),
        new("longitude_deg", Deg, "Observer's longitude, WGS84 when the position came from GPS (see datum), + east."),
        new("height_m", M, "Height above sea level as typed, or from GPS converted to the EGM2008 geoid by the phone (Android 14 and later; on older phones a GPS height may be above the WGS84 ellipsoid instead)."),
        new("azimuth_deg", Deg, "Azimuth of the sightline from true north, clockwise (east = 90)."),
        new("azimuth_err_deg", Deg, "Stated ± of azimuth_deg."),
        new("apparent_altitude_deg", Deg, "Apparent (refracted, as seen) altitude of the horizon point on the sightline."),
        new("altitude_err_deg", Deg, "Stated ± of apparent_altitude_deg."),
        new("declination_deg", Deg, "Declination of the horizon point, of date (the equator at the time of the sightline): refraction removed with pressure_hpa and temperature_c, no parallax; what a star seen there has."),
        new("declination_min_deg", Deg, "Lowest declination of the nine combinations of azimuth and altitude at their value and at ± their uncertainty."),
        new("declination_max_deg", Deg, "Highest declination of those nine combinations."),
        new("source", Text, "How the reading was taken, as the app recorded it at the time (e.g. phone sensors, typed)."),
        new("note", Text, "The observer's note."),
        new("declination_moon_centre_deg", Deg, "Geocentric declination of a Moon whose centre stands on the horizon point (mean lunar parallax 57.0′ × cos altitude)."),
        new("pressure_hpa", "hPa", "Air pressure used for the refraction correction (1010 hPa = Bennett's standard atmosphere)."),
        new("temperature_c", "°C", "Air temperature used for the refraction correction (10 °C = Bennett's standard atmosphere)."),

        // ---- how the sightline was measured (SightlineMethods.CsvColumns)
        new("method", Text, "How the azimuth was obtained: phone-sensor, phone-sun-calibrated, phone-gyro, instrument, map, two-points or other." + Empty),
        new("instrument", Text, "For phone readings the phone's maker and model; for typed readings the instrument as the observer named it; for a map, the map or imagery and its date." + Empty),
        new("magnetic_model", Text, "The magnetic model that gave the magnetic declination (e.g. World Magnetic Model via the phone's system)." + Empty),
        new("magnetic_declination_deg", Deg, "Magnetic declination applied to turn a magnetic heading into a true one, east positive." + Empty),
        new("heading_correction_deg", Deg, "Compass correction added to the phone's heading (0 = none)." + Empty),
        new("tilt_correction_deg", Deg, "Tilt correction added to the phone's altitude (0 = none)." + Empty),
        new("correction_source", Text, "Where the corrections came from (e.g. a Sun sight and its time), or \"none\"." + Empty),
        new("position_source", Text, "Where the observer's position came from: GPS, or entered by hand or chosen from a list." + Empty),
        new("gps_accuracy_m", M, "The GPS fix's stated horizontal accuracy (the platform's 68 % radius)." + Empty),
        new("datum", Text, "Geodetic datum of the position: WGS84 for a GPS fix." + Empty),
        new("horizon_source", Text, "The horizon profile loaded in the app when the sightline was recorded." + Empty),
        new("app_version", Text, "AstroTool version that recorded the sightline." + Empty),
        new("north_type", Text, "For an azimuth typed against another north: true, magnetic, utm, osgb, irish-grid or itm." + Empty),
        new("azimuth_as_read_deg", Deg, "The azimuth as read or typed against north_type, before conversion to true north." + Empty),
        new("north_correction_deg", Deg, "Correction added to turn azimuth_as_read_deg into a true azimuth (magnetic declination or minus the grid convergence)." + Empty),
        new("north_correction_err_deg", Deg, "± of north_correction_deg." + Empty),
        new("north_model", Text, "What gave north_correction_deg (magnetic model and date, or the grid and its projection)." + Empty),
        new("reading_date", "yyyy-mm-dd", "Date of a magnetic reading (Gregorian)." + Empty),
        new("reduction", Text, "For an instrument set-up oriented by Sun sights: the reduction method." + Empty),
        new("sun_sights", "count", "Number of Sun sights used to orient the instrument." + Empty),
        new("orientation_deg", Deg, "Orientation of the instrument's horizontal circle: true azimuth = circle reading + orientation." + Empty),
        new("orientation_err_deg", Deg, "± of orientation_deg." + Empty),
        new("orientation_scatter_deg", Deg, "Scatter of the Sun sights' orientations about their mean." + Empty),
        new("point_from", Text, "For a two-point azimuth: the first point (where the line starts) as text." + Empty),
        new("point_to", Text, "For a two-point azimuth: the second point as text." + Empty),
        new("point_distance_m", M, "Geodesic distance between the two points on the WGS84 ellipsoid." + Empty),
        new("altitude_from_heights", "yes/no", "Whether the apparent altitude was computed from the two points' heights (with terrestrial refraction) rather than read." + Empty),

        // ---- the two surveyed points as numbers (SightlineMethods.CsvPointColumns)
        new("point_from_lat_deg", Deg, "First point's latitude, WGS84." + Empty),
        new("point_from_lon_deg", Deg, "First point's longitude, WGS84." + Empty),
        new("point_from_err_m", M, "First point's horizontal ±." + Empty),
        new("point_from_height_m", M, "First point's height (same datum as the second point's)." + Empty),
        new("point_from_height_err_m", M, "± of the first point's height." + Empty),
        new("point_to_lat_deg", Deg, "Second point's latitude, WGS84." + Empty),
        new("point_to_lon_deg", Deg, "Second point's longitude, WGS84." + Empty),
        new("point_to_err_m", M, "Second point's horizontal ±." + Empty),
        new("point_to_height_m", M, "Second point's height (same datum as the first point's)." + Empty),
        new("point_to_height_err_m", M, "± of the second point's height." + Empty),

        // ---- survey sets (SurveySetExport.CsvColumns)
        new("survey_set", Text, "Name of the survey set."),
        new("survey_rules", Text, "The set's inclusion rules as last written (area, structure type, axis, measured by, date started, criteria)."),
        new("survey_rules_written_utc", Utc, "When the current rules were written." + Empty),
        new("survey_rules_versions", "count", "How many versions of the rules were written (the GeoJSON keeps every version)."),
        new("survey_set_closed_utc", Utc, "When the set was closed to new sightlines. Empty = still open."),
        new("joined_utc", Utc, "When the sightline joined the set."),
        new("included", "yes/no", "Whether the sightline is included in the set's analysis (excluded ones are kept with their reason)."),
        new("exclusion_reason", Text, "Why the sightline was excluded. Empty = included."),
        new("excluded_utc", Utc, "When it was excluded. Empty = included."),

        // ---- photos (SightlinePhotos.CsvColumns)
        new("photo_files", Text, "The sightline's photos, paths inside the bundle (photos/…), separated by \"; \"."),
        new("photo_labels", Text, "Each photo's label, in the same order, separated by \"; \" (a \";\" inside a label is written as \",\")."),

        // ---- sites/sites.csv (DepositBundle.SitesCsvColumns; the first six read back as AstroTool saved sites)
        new("name", Text, "Site name."),
        new("time_zone", Text, "IANA time zone of the site (e.g. Europe/London)." + Empty),
        new("notes", Text, "The observer's notes on the site." + Empty),
        new("site_folder", Text, "The site's folder in this bundle (sites/…), holding its horizon files when it has a horizon."),
        new("saved_site", "yes/no", "yes: a site saved in the app within 15 m of the sightlines; no: no saved site there, the position is that of the first sightline taken there and no horizon is included."),
        new("position_accuracy_m", M, "Stated horizontal accuracy of the GPS fix the saved site came from." + Empty),
        new("sightlines", "count", "Number of sightlines in this bundle measured at the site (within 15 m)."),
        new("horizon", Text, "Which horizon files the site's folder holds, or why there are none."),
        new("horizon_source_text", Text, "The horizon profile's source as the app states it (all its sources, with their azimuth ranges and ±)." + Empty),

        // ---- sites/<site>/horizon-sources.csv (DepositBundle.HorizonSourcesCsvColumns)
        new("from_az_deg", Deg, "Start of an azimuth range where one horizon source is in force, true azimuth; the range runs clockwise to to_az_deg and may pass north."),
        new("to_az_deg", Deg, "End of that azimuth range (0–360 for the whole circle)."),
        new("source_kind", Text, "terrain model, measured, imported, typed, or source not recorded."),
        new("instrument_or_model", Text, "The source as recorded: the terrain model (DEM) and its settings, the instrument a measured source was taken with, or the file it was imported from." + Empty),
        new("err_min_deg", Deg, "Smallest altitude ± the source states for its points." + Empty),
        new("err_max_deg", Deg, "Largest altitude ± the source states for its points." + Empty),
        new("err_text", Text, "The ± in words, including how a terrain model's ± was derived."),
        new("dem_vertical_error_m", M, "For a terrain model: the DEM's vertical error that its per-point ± came from (± = atan(error ÷ distance to the skyline point))." + Empty),
        new("points", "count", "Number of points the source holds (over its whole range, before later sources override part of it)."),

        // ---- sites/<site>/horizon-skyscaper.csv (HorizonFiles.ToSkyscapeRCsv)
        new("az", Deg, "Horizon point's true azimuth, clockwise from north (skyscapeR createHor's az)."),
        new("alt", Deg, "Apparent altitude of the skyline at az (skyscapeR createHor's alt)."),
    };

    private static readonly Dictionary<string, Entry> ByName = All.ToDictionary(e => e.Column, StringComparer.Ordinal);

    /// <summary>The entry for a column, or null when it has none.</summary>
    public static Entry? Find(string column) => ByName.TryGetValue(column, out var e) ? e : null;

    /// <summary>Every column described.</summary>
    public static IReadOnlyList<Entry> Entries => All;

    /// <summary>The column names of a CSV text: its header row, split as the app's CSV reader splits it.</summary>
    public static IReadOnlyList<string> Header(string csv)
    {
        var t = csv.TrimStart('\uFEFF');
        int nl = t.IndexOf('\n');
        var first = (nl < 0 ? t : t[..nl]).TrimEnd('\r');
        var rows = SavedSites.CsvRows(first);
        return rows.Count == 0 ? Array.Empty<string>() : rows[0].Select(c => c.Trim()).ToList();
    }

    /// <summary>An entry for every column in the header of <paramref name="csv"/>, in order; a column with no entry gets
    /// <see cref="NotDescribed"/>.</summary>
    public static IReadOnlyList<Entry> For(string csv) =>
        Header(csv).Select(c => Find(c) ?? new Entry(c, "", NotDescribed)).ToList();
}
