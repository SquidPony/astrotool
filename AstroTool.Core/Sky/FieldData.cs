using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Xml;

namespace AstroTool.Core.Sky;

/// <summary>The observer's own site, as written at the head of an export.</summary>
/// <param name="Horizon">The site's saved skyline as <see cref="HorizonProfile.ToText"/> ("az,alt" lines), or null.</param>
public sealed record FieldSite(string Name, double LatitudeDeg, double LongitudeDeg, double HeightM, string? Horizon = null);

/// <summary>What <see cref="FieldData.Parse"/> found in a file: sightlines that passed the checks, and why others did not.</summary>
public sealed record FieldImport(IReadOnlyList<Measurement> Measurements, IReadOnlyList<string> Problems, FieldSite? Site);

/// <summary>A merge worked out before anything is saved: what would be added and what is already in the log.</summary>
public sealed record FieldMerge(IReadOnlyList<Measurement> ToAdd, IReadOnlyList<Measurement> Duplicates);

/// <summary>
/// Field data files: the site and the field log's sightlines as KML (Google Earth) and GeoJSON (GIS, and re-import into
/// the app), each sightline a line drawn from the observer along its true azimuth. Written by hand (XmlWriter,
/// Utf8JsonWriter), numbers always in the invariant culture. Import is a pure parse: nothing is saved here.
/// </summary>
public static class FieldData
{
    /// <summary>The GeoJSON foreign member <c>astrotool.format</c> that marks a file as this app's.</summary>
    public const string Format = "astrotool-field-data";
    public const int Version = 1;
    public const string KmlNamespace = "http://www.opengis.net/kml/2.2";

    /// <summary>The field log's own JSON settings (as <c>SkySettings</c> saves <c>measurements.v1</c>), so a sightline
    /// read back is bit-for-bit the one written.</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // ---------------------------------------------------------------- geometry

    private const double WgsA = 6378137.0, WgsF = 1 / 298.257223563;

    /// <summary>
    /// The point <paramref name="distanceM"/> metres from (lat, lon) along the geodesic that leaves it at true azimuth
    /// <paramref name="azimuthDeg"/>, on the WGS84 ellipsoid (Vincenty 1975, the direct problem; sub-millimetre). A
    /// sphere would turn the line by up to 0.2° (its meridian and prime-vertical radii differ by 0.7%), which matters for
    /// a sightline. Longitude in −180..180.
    /// </summary>
    public static (double LatDeg, double LonDeg) Destination(double latDeg, double lonDeg, double azimuthDeg, double distanceM)
    {
        const double b = WgsA * (1 - WgsF);
        double d2r = Math.PI / 180;
        latDeg = Math.Clamp(latDeg, -89.9999999, 89.9999999);
        double a1 = azimuthDeg * d2r, sinA1 = Math.Sin(a1), cosA1 = Math.Cos(a1);
        double tanU1 = (1 - WgsF) * Math.Tan(latDeg * d2r);
        double cosU1 = 1 / Math.Sqrt(1 + tanU1 * tanU1), sinU1 = tanU1 * cosU1;
        double sigma1 = Math.Atan2(tanU1, cosA1);
        double sinAlpha = cosU1 * sinA1, cos2Alpha = 1 - sinAlpha * sinAlpha;
        double u2 = cos2Alpha * (WgsA * WgsA - b * b) / (b * b);
        double A = 1 + u2 / 16384 * (4096 + u2 * (-768 + u2 * (320 - 175 * u2)));
        double B = u2 / 1024 * (256 + u2 * (-128 + u2 * (74 - 47 * u2)));
        double sigma = distanceM / (b * A), sigmaP, cos2Sm, sinS, cosS;
        int guard = 0;
        do
        {
            cos2Sm = Math.Cos(2 * sigma1 + sigma);
            sinS = Math.Sin(sigma); cosS = Math.Cos(sigma);
            double dSigma = B * sinS * (cos2Sm + B / 4 * (cosS * (-1 + 2 * cos2Sm * cos2Sm)
                - B / 6 * cos2Sm * (-3 + 4 * sinS * sinS) * (-3 + 4 * cos2Sm * cos2Sm)));
            sigmaP = sigma;
            sigma = distanceM / (b * A) + dSigma;
        } while (Math.Abs(sigma - sigmaP) > 1e-13 && ++guard < 200);
        cos2Sm = Math.Cos(2 * sigma1 + sigma); sinS = Math.Sin(sigma); cosS = Math.Cos(sigma);
        double tmp = sinU1 * sinS - cosU1 * cosS * cosA1;
        double lat2 = Math.Atan2(sinU1 * cosS + cosU1 * sinS * cosA1, (1 - WgsF) * Math.Sqrt(sinAlpha * sinAlpha + tmp * tmp));
        double lambda = Math.Atan2(sinS * sinA1, cosU1 * cosS - sinU1 * sinS * cosA1);
        double C = WgsF / 16 * cos2Alpha * (4 + WgsF * (4 - 3 * cos2Alpha));
        double L = lambda - (1 - C) * WgsF * sinAlpha * (sigma + C * sinS * (cos2Sm + C * cosS * (-1 + 2 * cos2Sm * cos2Sm)));
        return (lat2 / d2r, NormLon(lonDeg + L / d2r));
    }

    private static double NormLon(double lon)
    {
        if (lon > -180 && lon <= 180) return lon; // as given, bit for bit
        lon = ((lon + 180) % 360 + 360) % 360 - 180;
        return lon == -180 ? 180 : lon;
    }

    /// <summary>Points along a sightline from its observer, one every 500 m or so (at most 200 segments), so that a
    /// GeoJSON line, straight between its points in longitude and latitude, follows the geodesic.</summary>
    public static IReadOnlyList<(double LatDeg, double LonDeg)> SightlinePath(Measurement m, double lengthM)
    {
        int n = Math.Clamp((int)Math.Ceiling(lengthM / 500), 1, 200);
        var pts = new List<(double, double)>(n + 1) { (m.LatitudeDeg, NormLon(m.LongitudeDeg)) };
        for (int i = 1; i <= n; i++) pts.Add(Destination(m.LatitudeDeg, m.LongitudeDeg, m.AzimuthDeg, lengthM * i / n));
        return pts;
    }

    /// <summary>Split a path where it crosses ±180° of longitude (RFC 7946 §3.1.9), the crossing point on both pieces.</summary>
    public static List<List<(double LatDeg, double LonDeg)>> SplitAtAntimeridian(IReadOnlyList<(double LatDeg, double LonDeg)> path)
    {
        var parts = new List<List<(double, double)>> { new() };
        for (int i = 0; i < path.Count; i++)
        {
            var q = path[i];
            if (i > 0)
            {
                var p = path[i - 1];
                if (Math.Abs(q.LonDeg - p.LonDeg) > 180)
                {
                    double edge = p.LonDeg > 0 ? 180 : -180;
                    double qLon = q.LonDeg + (p.LonDeg > 0 ? 360 : -360);
                    double t = (edge - p.LonDeg) / (qLon - p.LonDeg);
                    double lat = p.LatDeg + t * (q.LatDeg - p.LatDeg);
                    parts[^1].Add((lat, edge));
                    parts.Add(new() { (lat, -edge) });
                }
            }
            parts[^1].Add(q);
        }
        return parts;
    }

    // ---------------------------------------------------------------- text shared by both formats

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static string F(double x, int decimals) => x.ToString("F" + decimals, Inv);
    private static string Signed(double x) => x.ToString("+0.00;-0.00;0.00", Inv);

    /// <summary>A sightline's short title: "δ +23.92° · az 49.70° · Stonehenge".</summary>
    public static string Title(Measurement m) =>
        $"δ {Signed(m.DeclinationDeg)}° · az {F(m.AzimuthDeg, 2)}°" + (string.IsNullOrWhiteSpace(m.Site) ? "" : " · " + m.Site.Trim());

    /// <summary>The description lines (plain text) of one sightline.</summary>
    public static IReadOnlyList<string> Describe(Measurement m, double lineLengthM)
    {
        var t = new SkyTime(m.Ut);
        var lines = new List<string>
        {
            $"Declination {Signed(m.DeclinationDeg)}° ({Signed(m.DeclinationMinDeg)}° to {Signed(m.DeclinationMaxDeg)}°), of the horizon point, refraction removed ({F(m.PressureHPa, 0)} hPa, {F(m.TemperatureC, 0)} °C)",
            $"Azimuth {F(m.AzimuthDeg, 3)}° ± {F(m.AzimuthErrDeg, 3)}° (true), apparent altitude {F(m.ApparentAltitudeDeg, 3)}° ± {F(m.AltitudeErrDeg, 3)}°",
            $"Time {t} UT, JD {F(m.Ut + AstroCalendar.J2000, 6)}",
            $"Observer {(string.IsNullOrWhiteSpace(m.Site) ? "(no site name)" : m.Site.Trim())}: {F(m.LatitudeDeg, 6)}°, {F(m.LongitudeDeg, 6)}°, {F(m.HeightM, 1)} m",
            $"Source: {m.Source}",
            "Method: " + SightlineMethods.Summary(m.Method),
        };
        if (!string.IsNullOrWhiteSpace(m.Note)) lines.Add("Note: " + m.Note.Trim());
        lines.Add($"Line: {LengthText(lineLengthM)} along the true azimuth (geodesic, WGS84), a drawing of the direction only");
        return lines;
    }

    private static string LengthText(double m) => m >= 1000 ? (m / 1000).ToString("0.###", Inv) + " km" : m.ToString("0.#", Inv) + " m";

    // ---------------------------------------------------------------- KML

    /// <summary>
    /// KML 2.2: a "Site" folder with the observer's site and a "Sightlines" folder with one placemark per sightline, a
    /// point at its observer and a line along its azimuth for <paramref name="lineLengthM"/> metres; the description
    /// gives the declination, notes and the rest, and ExtendedData every value for other software.
    /// </summary>
    public static string ToKml(FieldSite? site, IReadOnlyList<Measurement> list, double lineLengthM)
    {
        var ms = new MemoryStream();
        var settings = new XmlWriterSettings { Indent = true, Encoding = new UTF8Encoding(false), NewLineChars = "\n" };
        using (var w = XmlWriter.Create(ms, settings))
        {
            w.WriteStartDocument();
            w.WriteStartElement("kml", KmlNamespace);
            w.WriteStartElement("Document");
            w.WriteElementString("name", "AstroTool field data" + (site is null ? "" : " · " + site.Name));
            w.WriteElementString("description", $"Exported by AstroTool: {list.Count} sightline{(list.Count == 1 ? "" : "s")}. Lines start at the observer and follow the measured true azimuth for {LengthText(lineLengthM)}.");

            w.WriteStartElement("Style"); w.WriteAttributeString("id", "sightline");
            w.WriteStartElement("IconStyle"); w.WriteElementString("color", "ff00d7ff"); w.WriteElementString("scale", "0.8"); w.WriteEndElement();
            w.WriteStartElement("LineStyle"); w.WriteElementString("color", "ff00d7ff"); w.WriteElementString("width", "2"); w.WriteEndElement();
            w.WriteEndElement();
            w.WriteStartElement("Style"); w.WriteAttributeString("id", "site");
            w.WriteStartElement("IconStyle"); w.WriteElementString("color", "ff0000ff"); w.WriteElementString("scale", "1.1"); w.WriteEndElement();
            w.WriteEndElement();

            if (site is not null)
            {
                w.WriteStartElement("Folder");
                w.WriteElementString("name", "Site");
                w.WriteStartElement("Placemark");
                w.WriteElementString("name", site.Name);
                var d = new List<string> { $"Observer's site: {F(site.LatitudeDeg, 6)}°, {F(site.LongitudeDeg, 6)}°, {F(site.HeightM, 1)} m" };
                if (!string.IsNullOrWhiteSpace(site.Horizon)) d.Add("Saved skyline (azimuth, altitude in degrees) in ExtendedData \"horizonProfile\"");
                WriteHtmlDescription(w, d);
                w.WriteElementString("styleUrl", "#site");
                w.WriteStartElement("ExtendedData");
                Data(w, "latitudeDeg", site.LatitudeDeg.ToString("R", Inv));
                Data(w, "longitudeDeg", site.LongitudeDeg.ToString("R", Inv));
                Data(w, "heightM", site.HeightM.ToString("R", Inv));
                if (!string.IsNullOrWhiteSpace(site.Horizon)) Data(w, "horizonProfile", site.Horizon);
                w.WriteEndElement();
                w.WriteStartElement("Point");
                w.WriteElementString("coordinates", Coord(site.LatitudeDeg, site.LongitudeDeg, site.HeightM));
                w.WriteEndElement();
                w.WriteEndElement(); // Placemark
                w.WriteEndElement(); // Folder
            }

            w.WriteStartElement("Folder");
            w.WriteElementString("name", "Sightlines");
            foreach (var m in list)
            {
                w.WriteStartElement("Placemark");
                w.WriteElementString("name", Title(m));
                WriteHtmlDescription(w, Describe(m, lineLengthM));
                w.WriteElementString("styleUrl", "#sightline");
                w.WriteStartElement("ExtendedData");
                Data(w, "timeUt", new SkyTime(m.Ut).ToString());
                Data(w, "ut", m.Ut.ToString("R", Inv));
                Data(w, "site", m.Site);
                Data(w, "latitudeDeg", m.LatitudeDeg.ToString("R", Inv));
                Data(w, "longitudeDeg", m.LongitudeDeg.ToString("R", Inv));
                Data(w, "heightM", m.HeightM.ToString("R", Inv));
                Data(w, "azimuthDeg", m.AzimuthDeg.ToString("R", Inv));
                Data(w, "azimuthErrDeg", m.AzimuthErrDeg.ToString("R", Inv));
                Data(w, "apparentAltitudeDeg", m.ApparentAltitudeDeg.ToString("R", Inv));
                Data(w, "altitudeErrDeg", m.AltitudeErrDeg.ToString("R", Inv));
                Data(w, "declinationDeg", m.DeclinationDeg.ToString("R", Inv));
                Data(w, "declinationMinDeg", m.DeclinationMinDeg.ToString("R", Inv));
                Data(w, "declinationMaxDeg", m.DeclinationMaxDeg.ToString("R", Inv));
                Data(w, "source", m.Source);
                Data(w, "note", m.Note);
                Data(w, "pressureHPa", m.PressureHPa.ToString("R", Inv));
                Data(w, "temperatureC", m.TemperatureC.ToString("R", Inv));
                // How it was measured (empty = not recorded), after the older fields.
                var mt = m.Method;
                Data(w, "methodKind", mt?.Kind);
                Data(w, "instrument", mt?.Instrument);
                Data(w, "magneticModel", mt?.MagneticModel);
                Data(w, "magneticDeclinationDeg", R(mt?.MagneticDeclinationDeg));
                Data(w, "headingCorrectionDeg", R(mt?.HeadingCorrectionDeg));
                Data(w, "tiltCorrectionDeg", R(mt?.TiltCorrectionDeg));
                Data(w, "correctionSource", mt?.CorrectionSource);
                Data(w, "positionSource", mt?.PositionSource);
                Data(w, "gpsAccuracyM", R(mt?.GpsAccuracyM));
                Data(w, "datum", mt?.Datum);
                Data(w, "horizonSource", mt?.HorizonSource);
                Data(w, "appVersion", mt?.AppVersion);
                w.WriteEndElement();
                w.WriteStartElement("MultiGeometry");
                w.WriteStartElement("Point");
                w.WriteElementString("coordinates", Coord(m.LatitudeDeg, m.LongitudeDeg, m.HeightM));
                w.WriteEndElement();
                w.WriteStartElement("LineString");
                w.WriteElementString("tessellate", "1");
                w.WriteElementString("coordinates", string.Join(" ", SightlinePath(m, lineLengthM).Select(p => Coord(p.LatDeg, p.LonDeg, null))));
                w.WriteEndElement();
                w.WriteEndElement(); // MultiGeometry
                w.WriteEndElement(); // Placemark
            }
            w.WriteEndElement(); // Folder
            w.WriteEndElement(); // Document
            w.WriteEndElement(); // kml
            w.WriteEndDocument();
        }
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    private static string? R(double? x) => x?.ToString("R", Inv);

    private static string Coord(double lat, double lon, double? h) =>
        NormLon(lon).ToString("0.#######", Inv) + "," + lat.ToString("0.#######", Inv) + (h is { } v ? "," + v.ToString("0.#", Inv) : "");

    private static void Data(XmlWriter w, string name, string? value)
    {
        w.WriteStartElement("Data"); w.WriteAttributeString("name", name);
        w.WriteElementString("value", value ?? "");
        w.WriteEndElement();
    }

    /// <summary>Description as HTML in CDATA (Google Earth shows it as HTML), each value encoded, so a note can hold
    /// anything, "]]>" and markup included (the encoding leaves no '>' or '&lt;').</summary>
    private static void WriteHtmlDescription(XmlWriter w, IEnumerable<string> lines)
    {
        w.WriteStartElement("description");
        w.WriteCData(string.Join("<br/>", lines.Select(l => Html(l).Replace("\n", "<br/>"))));
        w.WriteEndElement();
    }

    // Only the four characters that matter (WebUtility.HtmlEncode would also turn °, ± and ü into numeric entities).
    private static string Html(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

    // ---------------------------------------------------------------- GeoJSON

    private static readonly JsonWriterOptions WriterOptions = new() { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>
    /// GeoJSON (RFC 7946): a FeatureCollection with the site (Point, if given) and one LineString per sightline along its
    /// azimuth for <paramref name="lineLengthM"/> metres. Each sightline's properties hold readable values and, under
    /// <c>measurement</c>, the saved record itself, which is what <see cref="Parse"/> reads back.
    /// </summary>
    public static string ToGeoJson(FieldSite? site, IReadOnlyList<Measurement> list, double lineLengthM, DateTimeOffset? exportedUtc = null)
    {
        var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, WriterOptions))
        {
            w.WriteStartObject();
            w.WriteString("type", "FeatureCollection");
            w.WriteStartObject("astrotool");
            w.WriteString("format", Format);
            w.WriteNumber("version", Version);
            if (exportedUtc is { } e) w.WriteString("exportedUtc", e.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", Inv));
            w.WriteNumber("lineLengthM", lineLengthM);
            w.WriteNumber("sightlines", list.Count);
            w.WriteString("about", "Sightline lines start at the observer and follow the measured true azimuth along the WGS84 geodesic for lineLengthM metres: a drawing of the direction. properties.measurement is the saved record, read back on import.");
            w.WriteEndObject();
            w.WriteStartArray("features");
            if (site is not null)
            {
                w.WriteStartObject();
                w.WriteString("type", "Feature");
                w.WriteString("id", "site");
                w.WriteStartObject("geometry");
                w.WriteString("type", "Point");
                w.WriteStartArray("coordinates");
                Num(w, NormLon(site.LongitudeDeg)); Num(w, site.LatitudeDeg); Num(w, site.HeightM);
                w.WriteEndArray();
                w.WriteEndObject();
                w.WriteStartObject("properties");
                w.WriteString("kind", "site");
                w.WriteString("name", site.Name);
                w.WriteNumber("latitudeDeg", site.LatitudeDeg);
                w.WriteNumber("longitudeDeg", site.LongitudeDeg);
                w.WriteNumber("heightM", site.HeightM);
                if (!string.IsNullOrWhiteSpace(site.Horizon)) w.WriteString("horizonProfile", site.Horizon);
                w.WriteEndObject();
                w.WriteEndObject();
            }
            int k = 0;
            foreach (var m in list)
            {
                k++;
                w.WriteStartObject();
                w.WriteString("type", "Feature");
                w.WriteString("id", "sightline-" + k.ToString(Inv));
                w.WriteStartObject("geometry");
                var parts = SplitAtAntimeridian(SightlinePath(m, lineLengthM));
                w.WriteString("type", parts.Count == 1 ? "LineString" : "MultiLineString");
                w.WriteStartArray("coordinates");
                foreach (var part in parts)
                {
                    if (parts.Count > 1) w.WriteStartArray();
                    foreach (var p in part) { w.WriteStartArray(); Num(w, p.LonDeg); Num(w, p.LatDeg); w.WriteEndArray(); }
                    if (parts.Count > 1) w.WriteEndArray();
                }
                w.WriteEndArray();
                w.WriteEndObject();
                w.WriteStartObject("properties");
                w.WriteString("kind", "sightline");
                w.WriteString("name", Title(m));
                w.WriteString("timeUt", new SkyTime(m.Ut).ToString());
                w.WriteNumber("jdUt", Math.Round(m.Ut + AstroCalendar.J2000, 6));
                w.WriteString("site", m.Site);
                w.WriteNumber("azimuthDeg", m.AzimuthDeg);
                w.WriteNumber("azimuthErrDeg", m.AzimuthErrDeg);
                w.WriteNumber("apparentAltitudeDeg", m.ApparentAltitudeDeg);
                w.WriteNumber("altitudeErrDeg", m.AltitudeErrDeg);
                w.WriteNumber("declinationDeg", m.DeclinationDeg);
                w.WriteNumber("declinationMinDeg", m.DeclinationMinDeg);
                w.WriteNumber("declinationMaxDeg", m.DeclinationMaxDeg);
                w.WriteString("source", m.Source);
                w.WriteString("note", m.Note);
                w.WriteString("description", string.Join("\n", Describe(m, lineLengthM)));
                // How it was measured, flat for GIS attribute tables (null = not recorded); the record below has it too.
                var mt = m.Method;
                Str(w, "methodKind", mt?.Kind);
                Str(w, "instrument", mt?.Instrument);
                Str(w, "magneticModel", mt?.MagneticModel);
                NumOrNull(w, "magneticDeclinationDeg", mt?.MagneticDeclinationDeg);
                NumOrNull(w, "headingCorrectionDeg", mt?.HeadingCorrectionDeg);
                NumOrNull(w, "tiltCorrectionDeg", mt?.TiltCorrectionDeg);
                Str(w, "correctionSource", mt?.CorrectionSource);
                Str(w, "positionSource", mt?.PositionSource);
                NumOrNull(w, "gpsAccuracyM", mt?.GpsAccuracyM);
                Str(w, "datum", mt?.Datum);
                Str(w, "horizonSource", mt?.HorizonSource);
                Str(w, "appVersion", mt?.AppVersion);
                w.WritePropertyName("measurement");
                JsonSerializer.Serialize(w, m, Json);
                w.WriteEndObject();
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    private static void Str(Utf8JsonWriter w, string name, string? v) { if (v is null) w.WriteNull(name); else w.WriteString(name, v); }
    private static void NumOrNull(Utf8JsonWriter w, string name, double? v) { if (v is { } x) w.WriteNumber(name, x); else w.WriteNull(name); }

    // RFC 7946 §11.2: about 7 decimals (1 cm) is plenty for coordinates.
    private static void Num(Utf8JsonWriter w, double x) => w.WriteNumberValue(Math.Round(x, 7));

    // ---------------------------------------------------------------- import (parse only)

    // Every number of the record as first saved (2026-12-04); pressure and temperature came later and default.
    private static readonly string[] Required =
    {
        "ut", "latitudeDeg", "longitudeDeg", "heightM", "azimuthDeg", "apparentAltitudeDeg", "azimuthErrDeg",
        "altitudeErrDeg", "declinationDeg", "declinationMinDeg", "declinationMaxDeg",
    };

    /// <summary>
    /// Read sightlines from a file this app exported (GeoJSON, the saved record under each feature's
    /// <c>properties.measurement</c>), or from plain JSON: an array of saved records (the field log's own format) or an
    /// object with a <c>measurements</c> array. Each record is checked (every saved number present, finite, in range);
    /// those that fail are left out with the reason. Nothing is saved: the caller previews, then merges.
    /// </summary>
    public static FieldImport Parse(string text)
    {
        var found = new List<Measurement>();
        var problems = new List<string>();
        FieldSite? site = null;
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(text.TrimStart('﻿'), new JsonDocumentOptions
            {
                AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip, MaxDepth = 64,
            });
        }
        catch (JsonException ex)
        {
            problems.Add("Not readable as JSON: " + ex.Message);
            return new FieldImport(found, problems, null);
        }
        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Array)
                ReadRecords(root, "item", found, problems);
            else if (root.ValueKind == JsonValueKind.Object && Prop(root, "type") is { ValueKind: JsonValueKind.String } type
                     && type.GetString() is "FeatureCollection" or "Feature")
            {
                IEnumerable<JsonElement> features = type.GetString() == "Feature" ? new[] { root }
                    : Prop(root, "features") is { ValueKind: JsonValueKind.Array } fs ? fs.EnumerateArray() : Array.Empty<JsonElement>();
                int i = 0, other = 0;
                foreach (var f in features)
                {
                    i++;
                    var props = f.ValueKind == JsonValueKind.Object ? Prop(f, "properties") : null;
                    if (props is not { ValueKind: JsonValueKind.Object } p) { other++; continue; }
                    string? kind = Prop(p, "kind") is { ValueKind: JsonValueKind.String } kk ? kk.GetString() : null;
                    if (kind == "site") { site ??= ReadSite(p); continue; }
                    if (Prop(p, "measurement") is { ValueKind: JsonValueKind.Object } rec)
                    {
                        if (ReadRecord(rec, out var m, out var why)) found.Add(m!);
                        else problems.Add($"Feature {i}: {why}");
                    }
                    else if (kind == "sightline") problems.Add($"Feature {i}: a sightline without its saved record (properties.measurement)");
                    else other++;
                }
                if (other > 0) problems.Add($"{other} other feature{(other == 1 ? "" : "s")} (not AstroTool sightlines) left out");
            }
            else if (root.ValueKind == JsonValueKind.Object && Prop(root, "measurements") is { ValueKind: JsonValueKind.Array } arr)
                ReadRecords(arr, "measurement", found, problems);
            else
                problems.Add("Not an AstroTool field-data file: expected GeoJSON exported by AstroTool, or a list of saved sightlines.");
        }
        return new FieldImport(found, problems, site);
    }

    private static void ReadRecords(JsonElement arr, string what, List<Measurement> found, List<string> problems)
    {
        int i = 0;
        foreach (var el in arr.EnumerateArray())
        {
            i++;
            if (ReadRecord(el, out var m, out var why)) found.Add(m!);
            else problems.Add($"{char.ToUpperInvariant(what[0])}{what[1..]} {i}: {why}");
        }
    }

    // Web defaults match property names case-insensitively; do the same when checking which are present.
    private static JsonElement? Prop(JsonElement obj, string name)
    {
        if (obj.ValueKind != JsonValueKind.Object) return null;
        foreach (var p in obj.EnumerateObject())
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) return p.Value;
        return null;
    }

    private static FieldSite? ReadSite(JsonElement p)
    {
        double? D(string n) => Prop(p, n) is { ValueKind: JsonValueKind.Number } v && v.TryGetDouble(out var d) && double.IsFinite(d) ? d : null;
        if (D("latitudeDeg") is not { } lat || D("longitudeDeg") is not { } lon || Math.Abs(lat) > 90 || Math.Abs(lon) > 180) return null;
        string name = Prop(p, "name") is { ValueKind: JsonValueKind.String } n ? n.GetString() ?? "" : "";
        string? hz = Prop(p, "horizonProfile") is { ValueKind: JsonValueKind.String } h ? h.GetString() : null;
        return new FieldSite(name, lat, lon, D("heightM") ?? 0, hz);
    }

    /// <summary>One saved record, checked. Missing text fields become empty; missing atmosphere the standard one; a missing
    /// method stays null (not recorded), a method without a kind becomes "other".</summary>
    public static bool ReadRecord(JsonElement el, out Measurement? m, out string? why)
    {
        m = null;
        if (el.ValueKind != JsonValueKind.Object) { why = "not a record"; return false; }
        var missing = Required.Where(n => Prop(el, n) is not { ValueKind: JsonValueKind.Number }).ToList();
        if (missing.Count > 0) { why = "missing or not a number: " + string.Join(", ", missing); return false; }
        try { m = el.Deserialize<Measurement>(Json); }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException or FormatException)
        { why = "unreadable: " + ex.Message; return false; }
        if (m is null) { why = "empty"; return false; }
        m = m with { Site = m.Site ?? "", Source = m.Source ?? "", Note = m.Note ?? "" };
        if (m.Method is { } mt && string.IsNullOrWhiteSpace(mt.Kind)) m = m with { Method = mt with { Kind = SightlineMethods.Other } };
        why = Check(m);
        if (why != null) { m = null; return false; }
        return true;
    }

    /// <summary>Null when every value is finite and in range, else what is wrong.</summary>
    public static string? Check(Measurement m)
    {
        double[] all = { m.Ut, m.LatitudeDeg, m.LongitudeDeg, m.HeightM, m.AzimuthDeg, m.ApparentAltitudeDeg, m.AzimuthErrDeg,
            m.AltitudeErrDeg, m.DeclinationDeg, m.DeclinationMinDeg, m.DeclinationMaxDeg, m.PressureHPa, m.TemperatureC };
        if (all.Any(x => !double.IsFinite(x))) return "a value is not a finite number";
        if (Math.Abs(m.Ut) > 1e7) return "time out of range";
        if (Math.Abs(m.LatitudeDeg) > 90 || Math.Abs(m.LongitudeDeg) > 180) return "latitude or longitude out of range";
        if (Math.Abs(m.HeightM) > 10000) return "height out of range";
        if (m.AzimuthDeg < 0 || m.AzimuthDeg > 360) return "azimuth out of range (0–360°)";
        if (Math.Abs(m.ApparentAltitudeDeg) > 90 || Math.Abs(m.DeclinationDeg) > 90
            || Math.Abs(m.DeclinationMinDeg) > 90 || Math.Abs(m.DeclinationMaxDeg) > 90) return "altitude or declination out of range";
        // An azimuth ± over 180° means the direction is unknown; gyro sightlines recorded before the σ was capped
        // (review 2026-12-18 #8) can hold one, and they must still import.
        if (m.AzimuthErrDeg < 0 || m.AltitudeErrDeg < 0 || m.AltitudeErrDeg > 90) return "uncertainty out of range";
        if (m.DeclinationMinDeg > m.DeclinationMaxDeg) return "declination range reversed";
        if (m.PressureHPa <= 0 || m.PressureHPa > 2000 || m.TemperatureC < -100 || m.TemperatureC > 100) return "atmosphere out of range";
        return m.Method is { } mt ? SightlineMethods.Check(mt) : null;
    }

    // ---------------------------------------------------------------- merge (never deletes)

    /// <summary>Duplicate test: within one second of time and 0.0005° of azimuth (exported values keep full precision;
    /// the slack covers a file whose numbers were rounded by other software).</summary>
    public const double SameUtDays = 1.0 / 86400, SameAzimuthDeg = 0.0005;

    public static bool SameSighting(Measurement a, Measurement b)
    {
        double dAz = Math.Abs(a.AzimuthDeg - b.AzimuthDeg) % 360;
        return Math.Abs(a.Ut - b.Ut) <= SameUtDays && Math.Min(dAz, 360 - dAz) <= SameAzimuthDeg;
    }

    /// <summary>
    /// What merging <paramref name="incoming"/> into <paramref name="existing"/> would do: new sightlines (also unique
    /// among themselves) to append, and the ones already there. The existing log is only read.
    /// </summary>
    public static FieldMerge PlanMerge(IReadOnlyList<Measurement> existing, IEnumerable<Measurement> incoming)
    {
        var add = new List<Measurement>();
        var dup = new List<Measurement>();
        foreach (var m in incoming)
        {
            if (existing.Any(e => SameSighting(e, m)) || add.Any(a => SameSighting(a, m))) dup.Add(m);
            else add.Add(m);
        }
        return new FieldMerge(add, dup);
    }

    /// <summary>The log after a merge: every existing sightline, in order, then the new ones.</summary>
    public static List<Measurement> Merge(IReadOnlyList<Measurement> existing, IEnumerable<Measurement> incoming)
    {
        var result = new List<Measurement>(existing);
        result.AddRange(PlanMerge(existing, incoming).ToAdd);
        return result;
    }
}
