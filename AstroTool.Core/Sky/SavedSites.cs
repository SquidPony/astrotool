using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;
using System.Xml;
using AstroTool.Core.Models;

namespace AstroTool.Core.Sky;

/// <summary>
/// One of the observer's saved sites: where it is, its time zone and notes, and its own horizon profile with where that
/// came from. Saved as JSON (Web defaults) in the site list (<see cref="SiteBook"/>); a record so a change makes a new
/// value and the list is never half-edited.
/// </summary>
public sealed record SavedSite
{
    /// <summary>A stable id (32 hex digits) so renaming never loses the site.</summary>
    public string Id { get; init; } = NewId();
    public string Name { get; init; } = "";
    public double Latitude { get; init; }    // degrees, + north
    public double Longitude { get; init; }   // degrees, + east
    public double HeightM { get; init; }     // metres above sea level
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? TimeZoneId { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Notes { get; init; }

    /// <summary>The site's horizon as <see cref="HorizonProfile.ToText"/> ("az,alt" lines), or null for a level horizon.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Horizon { get; init; }

    /// <summary>Where the horizon came from (<see cref="HorizonProfile.Source"/>); null when not recorded.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? HorizonSource { get; init; }

    /// <summary>Stated accuracy (m) of the GPS fix the site came from; null when typed or imported.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? HorizontalAccuracyM { get; init; }

    /// <summary>When the site was added to the list (UTC); null for one migrated from before the list existed.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public DateTimeOffset? Added { get; init; }

    public static string NewId() => Guid.NewGuid().ToString("N");

    public ObserverLocation ToLocation() => new()
    {
        Latitude = Latitude, Longitude = Longitude, AltitudeMeters = HeightM, Name = Name,
        TimeZoneId = TimeZoneId, HorizontalAccuracyM = HorizontalAccuracyM,
    };

    public static SavedSite FromLocation(ObserverLocation l, string? notes = null) => new()
    {
        Name = SavedSites.CleanName(l.Name), Latitude = l.Latitude, Longitude = SavedSites.NormLon(l.Longitude),
        HeightM = l.AltitudeMeters, TimeZoneId = string.IsNullOrWhiteSpace(l.TimeZoneId) ? null : l.TimeZoneId,
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes, HorizontalAccuracyM = l.HorizontalAccuracyM,
    };

    /// <summary>The saved horizon, or null when there is none or its text no longer parses (it is then left untouched).</summary>
    public HorizonProfile? Profile()
    {
        if (string.IsNullOrWhiteSpace(Horizon)) return null;
        try { return global::AstroTool.Core.Sky.HorizonProfile.Parse(Horizon).WithSource(HorizonSource); }
        catch (ArgumentException) { return null; }
    }
}

/// <summary>The saved-site list as kept on the device: the sites and which one is current.</summary>
public sealed class SiteBook
{
    /// <summary>File format; a later version may add fields (older builds ignore what they do not know).</summary>
    public int Format { get; set; } = 1;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? CurrentId { get; set; }
    public List<SavedSite> Sites { get; set; } = new();

    [JsonIgnore] public SavedSite? Current => CurrentId == null ? null : Sites.Find(s => s.Id == CurrentId);
}

/// <summary>An import worked out before anything is saved: new sites, and those already in the list (same name and
/// place) or repeated in the file.</summary>
public sealed record SiteMerge(IReadOnlyList<SavedSite> ToAdd, IReadOnlyList<SavedSite> Duplicates);

/// <summary>What a site file held: sites that passed the checks, and why others did not.</summary>
public sealed record SiteImport(IReadOnlyList<SavedSite> Sites, IReadOnlyList<string> Problems);

/// <summary>A GPS fix against the saved sites (<see cref="SavedSites.MatchGps"/>): <see cref="At"/> when standing at one
/// (use it), else <see cref="Near"/> when one is close enough to ask "use it, or add a new site here?", else neither.</summary>
public sealed record GpsSiteMatch(SavedSite? At, SavedSite? Near, double DistanceM);

/// <summary>
/// Saved-site files: KML Placemarks (Google Earth, GIS) and CSV (name, latitude, longitude, height, time zone, notes),
/// both ways, and the duplicate rule for imports. Pure functions: nothing is saved here (Services/SiteStore does that).
/// </summary>
public static class SavedSites
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    public const string KmlNamespace = "http://www.opengis.net/kml/2.2";

    /// <summary>Two sites are the same when their names match (ignoring case and outer spaces) and they lie within this
    /// distance of each other (metres): a file exported here and read back, or the same file imported twice.</summary>
    public const double SamePlaceM = 15;

    /// <summary>A GPS fix within this distance of a saved site (metres), or within the fix's stated accuracy when that is
    /// smaller, is taken as standing at it (review 2026-12-18 #5: stones a few tens of metres apart keep their own
    /// positions).</summary>
    public const double GpsAtSiteM = 15;

    /// <summary>A saved site within this distance (or the fix's stated accuracy, when larger) but not at it is offered:
    /// "use it, or add a new site here".</summary>
    public const double GpsNearSiteM = 150;

    /// <summary>The nearest saved site to a GPS fix, and whether the fix is at it (switch to it), near it (ask) or neither
    /// (add a new site). <paramref name="accuracyM"/>: the fix's stated horizontal accuracy, if any.</summary>
    public static GpsSiteMatch MatchGps(IEnumerable<SavedSite> sites, double lat, double lon, double? accuracyM)
    {
        var nearest = sites.Select(s => (Site: s, D: DistanceM(s.Latitude, s.Longitude, lat, lon))).OrderBy(x => x.D).FirstOrDefault();
        if (nearest.Site is null) return new GpsSiteMatch(null, null, double.NaN);
        double acc = accuracyM is { } a && double.IsFinite(a) && a > 0 ? a : double.NaN;
        double at = double.IsNaN(acc) ? GpsAtSiteM : Math.Min(GpsAtSiteM, acc);
        double near = double.IsNaN(acc) ? GpsNearSiteM : Math.Max(GpsNearSiteM, acc);
        if (nearest.D <= at) return new GpsSiteMatch(nearest.Site, null, nearest.D);
        if (nearest.D <= near) return new GpsSiteMatch(null, nearest.Site, nearest.D);
        return new GpsSiteMatch(null, null, nearest.D);
    }

    /// <summary>The CSV columns, in order.</summary>
    public static readonly string[] CsvColumns = { "name", "latitude_deg", "longitude_deg", "height_m", "time_zone", "notes" };

    public static string CleanName(string? name)
    {
        var n = (name ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
        return n.Length == 0 ? "Unnamed site" : n.Length > 120 ? n[..120] : n;
    }

    public static double NormLon(double lon)
    {
        if (lon >= -180 && lon <= 180) return lon;
        lon = ((lon + 180) % 360 + 360) % 360 - 180;
        return lon == -180 ? 180 : lon;
    }

    /// <summary>Great-circle distance in metres (mean Earth radius; ample for a 15 m duplicate test).</summary>
    public static double DistanceM(double lat1, double lon1, double lat2, double lon2)
    {
        double d2r = Math.PI / 180, dLat = (lat2 - lat1) * d2r, dLon = (lon2 - lon1) * d2r;
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) + Math.Cos(lat1 * d2r) * Math.Cos(lat2 * d2r) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * 6371008.8 * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }

    public static bool Same(SavedSite a, SavedSite b) =>
        string.Equals(a.Name.Trim(), b.Name.Trim(), StringComparison.OrdinalIgnoreCase)
        && DistanceM(a.Latitude, a.Longitude, b.Latitude, b.Longitude) <= SamePlaceM;

    /// <summary>Which incoming sites are new against <paramref name="existing"/> (and earlier rows of the same file).
    /// Never changes an existing site: a same-named site elsewhere is added as a new one.</summary>
    public static SiteMerge PlanMerge(IEnumerable<SavedSite> existing, IEnumerable<SavedSite> incoming)
    {
        var have = existing.ToList();
        var add = new List<SavedSite>();
        var dup = new List<SavedSite>();
        foreach (var s in incoming)
        {
            if (have.Any(h => Same(h, s)) || add.Any(h => Same(h, s))) dup.Add(s);
            else add.Add(s);
        }
        return new SiteMerge(add, dup);
    }

    /// <summary>Checks a site read from a file; null when it is fine, else the reason.</summary>
    public static string? Problem(SavedSite s)
    {
        if (!double.IsFinite(s.Latitude) || s.Latitude < -90 || s.Latitude > 90) return $"latitude {s.Latitude.ToString(Inv)} is outside −90…90";
        if (!double.IsFinite(s.Longitude) || s.Longitude < -180 || s.Longitude > 180) return $"longitude {s.Longitude.ToString(Inv)} is outside −180…180";
        if (!double.IsFinite(s.HeightM) || s.HeightM < -500 || s.HeightM > 9000) return $"height {s.HeightM.ToString(Inv)} m is not a height on land";
        return null;
    }

    // ---------------------------------------------------------------- CSV

    /// <summary>One row per site under a header line (<see cref="CsvColumns"/>); RFC 4180 quoting, invariant numbers,
    /// six decimals for position (0.1 m). The horizon is not in the CSV (use KML or the horizon exports).</summary>
    public static string ToCsv(IEnumerable<SavedSite> sites)
    {
        var sb = new StringBuilder();
        sb.Append(string.Join(",", CsvColumns)).Append("\r\n");
        foreach (var s in sites)
            sb.Append(string.Join(",", Q(s.Name), s.Latitude.ToString("0.######", Inv), s.Longitude.ToString("0.######", Inv),
                s.HeightM.ToString("0.#", Inv), Q(s.TimeZoneId ?? ""), Q(s.Notes ?? ""))).Append("\r\n");
        return sb.ToString();
    }

    private static string Q(string s) => s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 || s != s.Trim() ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;

    /// <summary>
    /// Read a CSV of sites. With a header row the columns are found by name (name/site; lat/latitude; lon/lng/long/
    /// longitude; height/elevation/altitude/alt; tz/time zone/timezone; notes/note/description, with or without units
    /// such as "_deg" or "(m)"); without one, the order of <see cref="CsvColumns"/> is assumed. Commas or semicolons.
    /// </summary>
    public static SiteImport ParseCsv(string text)
    {
        var sites = new List<SavedSite>();
        var problems = new List<string>();
        var rows = CsvRows(text);
        if (rows.Count == 0) return new SiteImport(sites, new[] { "The file is empty." });

        int iName = 0, iLat = 1, iLon = 2, iH = 3, iTz = 4, iNotes = 5;
        int first = 0;
        var head = rows[0].Select(Key).ToList();
        if (!double.TryParse(rows[0].ElementAtOrDefault(1), NumberStyles.Float, Inv, out _))
        {
            first = 1;
            iName = Find(head, "name", "site", "sitename", "placename", "label", "title");
            iLat = Find(head, "latitude", "lat", "latitudedeg", "latdeg", "y");
            iLon = Find(head, "longitude", "lon", "lng", "long", "longitudedeg", "londeg", "x");
            iH = Find(head, "heightm", "height", "elevation", "elevationm", "altitude", "altitudem", "alt", "ele", "elev");
            iTz = Find(head, "timezone", "tz", "zone", "timezoneid");
            iNotes = Find(head, "notes", "note", "description", "desc", "comment", "comments");
            if (iLat < 0 || iLon < 0) return new SiteImport(sites, new[] { "No latitude and longitude columns found in the header: " + string.Join(", ", rows[0]) });
        }
        for (int r = first; r < rows.Count; r++)
        {
            var row = rows[r];
            if (row.All(string.IsNullOrWhiteSpace)) continue;
            string Cell(int i) => i >= 0 && i < row.Count ? row[i].Trim() : "";
            int line = r + 1;
            if (!TryNum(Cell(iLat), out var lat) || !TryNum(Cell(iLon), out var lon))
            {
                problems.Add($"Row {line}: no number for latitude or longitude; skipped.");
                continue;
            }
            double h = 0;
            if (Cell(iH).Length > 0 && !TryNum(Cell(iH), out h)) { problems.Add($"Row {line}: height \"{Cell(iH)}\" is not a number; skipped."); continue; }
            var s = new SavedSite
            {
                Name = CleanName(Cell(iName).Length > 0 ? Cell(iName) : $"Site {line}"), Latitude = lat, Longitude = lon, HeightM = h,
                TimeZoneId = Cell(iTz) is { Length: > 0 } tz ? tz : null,
                Notes = Cell(iNotes) is { Length: > 0 } n ? n : null,
            };
            if (Problem(s) is { } p) { problems.Add($"Row {line} ({s.Name}): {p}; skipped."); continue; }
            sites.Add(s);
        }
        return new SiteImport(sites, problems);
    }

    private static bool TryNum(string s, out double v) =>
        double.TryParse(s.Replace('−', '-'), NumberStyles.Float, Inv, out v) && double.IsFinite(v);

    // Lower case, letters and digits only: "Height (m)" -> "heightm", "latitude_deg" -> "latitudedeg".
    private static string Key(string s) => new(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

    private static int Find(List<string> head, params string[] names)
    {
        foreach (var n in names) { int i = head.IndexOf(n); if (i >= 0) return i; }
        return -1;
    }

    /// <summary>RFC 4180 rows (quoted fields may hold commas, quotes and line breaks); the delimiter is a comma unless
    /// the first line has semicolons and no commas.</summary>
    internal static List<List<string>> CsvRows(string text)
    {
        text = text.TrimStart('\uFEFF');
        int nl = text.IndexOf('\n');
        string firstLine = nl < 0 ? text : text[..nl];
        char sep = firstLine.Contains(';') && !firstLine.Contains(',') ? ';' : ',';
        var rows = new List<List<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        bool quoted = false, any = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (quoted)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                    else quoted = false;
                }
                else cell.Append(c);
                continue;
            }
            if (c == '"') { quoted = true; any = true; }
            else if (c == sep) { row.Add(cell.ToString()); cell.Clear(); any = true; }
            else if (c == '\r') { }
            else if (c == '\n') { row.Add(cell.ToString()); cell.Clear(); if (any || row.Count > 1 || row[0].Length > 0) rows.Add(row); row = new(); any = false; }
            else { cell.Append(c); any = true; }
        }
        if (any || cell.Length > 0) { row.Add(cell.ToString()); rows.Add(row); }
        return rows;
    }

    // ---------------------------------------------------------------- KML

    /// <summary>
    /// A KML Document with one Point Placemark per site: name, an HTML description for Google Earth, and ExtendedData
    /// (latitudeDeg, longitudeDeg, heightM, timeZone, notes, horizonProfile, horizonSource) so a file read back here keeps
    /// every value, the horizon included. The point is written with altitudeMode absolute at the site's height.
    /// </summary>
    public static string ToKml(IEnumerable<SavedSite> sites, string title = "AstroTool saved sites")
    {
        var list = sites.ToList();
        var ms = new MemoryStream();
        var settings = new XmlWriterSettings { Indent = true, Encoding = new UTF8Encoding(false), NewLineChars = "\n" };
        using (var w = XmlWriter.Create(ms, settings))
        {
            w.WriteStartDocument();
            w.WriteStartElement("kml", KmlNamespace);
            w.WriteStartElement("Document");
            w.WriteElementString("name", title);
            w.WriteElementString("description", $"Exported by AstroTool: {list.Count} site{(list.Count == 1 ? "" : "s")}. Heights are metres above sea level; a saved horizon is in ExtendedData \"horizonProfile\" (azimuth, apparent altitude in degrees; lines starting with # list its sources by azimuth range).");
            foreach (var s in list)
            {
                w.WriteStartElement("Placemark");
                w.WriteElementString("name", s.Name);
                var d = new List<string> { $"{s.Latitude.ToString("0.######", Inv)}°, {s.Longitude.ToString("0.######", Inv)}°, {s.HeightM.ToString("0.#", Inv)} m" };
                if (s.TimeZoneId is { } tz) d.Add("Time zone: " + tz);
                if (s.Notes is { } n) d.Add(n);
                if (s.Horizon != null) d.Add("Horizon: " + (s.HorizonSource ?? "source not recorded"));
                w.WriteStartElement("description");
                w.WriteCData(string.Join("<br/>", d.Select(l => Html(l).Replace("\n", "<br/>"))));
                w.WriteEndElement();
                w.WriteStartElement("ExtendedData");
                Data(w, "latitudeDeg", s.Latitude.ToString("R", Inv));
                Data(w, "longitudeDeg", s.Longitude.ToString("R", Inv));
                Data(w, "heightM", s.HeightM.ToString("R", Inv));
                if (s.TimeZoneId != null) Data(w, "timeZone", s.TimeZoneId);
                if (s.Notes != null) Data(w, "notes", s.Notes);
                if (s.Horizon != null) Data(w, "horizonProfile", s.Horizon);
                if (s.Horizon != null && s.HorizonSource != null) Data(w, "horizonSource", s.HorizonSource);
                w.WriteEndElement();
                w.WriteStartElement("Point");
                w.WriteElementString("altitudeMode", "absolute");
                w.WriteElementString("coordinates", s.Longitude.ToString("0.#######", Inv) + "," + s.Latitude.ToString("0.#######", Inv) + "," + s.HeightM.ToString("0.#", Inv));
                w.WriteEndElement();
                w.WriteEndElement(); // Placemark
            }
            w.WriteEndElement();
            w.WriteEndElement();
            w.WriteEndDocument();
        }
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    private static void Data(XmlWriter w, string name, string value)
    {
        w.WriteStartElement("Data"); w.WriteAttributeString("name", name);
        w.WriteElementString("value", value);
        w.WriteEndElement();
    }

    private static string Html(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

    /// <summary>
    /// Read every Placemark with a Point from a KML file (any namespace version, nested Folders included; lines and
    /// polygons are skipped). Position from ExtendedData latitudeDeg/longitudeDeg when present (full precision), else from
    /// the Point's coordinates (lon,lat[,alt]); height from ExtendedData heightM, else the coordinate's altitude, else 0.
    /// Notes from ExtendedData notes, else the description as plain text. DTDs are refused.
    /// </summary>
    public static SiteImport ParseKml(string text)
    {
        var sites = new List<SavedSite>();
        var problems = new List<string>();
        var doc = new XmlDocument { XmlResolver = null };
        try
        {
            using var reader = XmlReader.Create(new StringReader(text), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            doc.Load(reader);
        }
        catch (XmlException ex) { return new SiteImport(sites, new[] { "Not a readable KML file: " + ex.Message }); }

        int n = 0, lines = 0;
        foreach (XmlElement pm in doc.GetElementsByTagName("*").OfType<XmlElement>().Where(e => e.LocalName == "Placemark").ToList())
        {
            n++;
            string name = Child(pm, "name")?.InnerText.Trim() ?? "";
            var point = pm.GetElementsByTagName("*").OfType<XmlElement>().FirstOrDefault(e => e.LocalName == "Point");
            if (point == null) { lines++; continue; }
            var data = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in pm.GetElementsByTagName("*").OfType<XmlElement>().Where(e => e.LocalName is "Data" or "SimpleData"))
            {
                var key = d.GetAttribute("name");
                if (key.Length == 0) continue;
                var v = d.LocalName == "Data" ? Child(d, "value")?.InnerText : d.InnerText;
                if (v != null) data[key] = v;
            }
            var coords = point.GetElementsByTagName("*").OfType<XmlElement>().FirstOrDefault(e => e.LocalName == "coordinates")?.InnerText.Trim() ?? "";
            var parts = coords.Split(new[] { ',', ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            string label = name.Length > 0 ? name : $"Placemark {n}";
            double lat, lon, h = 0;
            bool okData = data.TryGetValue("latitudeDeg", out var la) & data.TryGetValue("longitudeDeg", out var lo);
            if (okData && TryNum(la!, out lat) && TryNum(lo!, out lon)) { }
            else if (parts.Length >= 2 && TryNum(parts[0], out lon) && TryNum(parts[1], out lat)) { }
            else { problems.Add($"{label}: no readable coordinates; skipped."); continue; }
            if (data.TryGetValue("heightM", out var hs) && TryNum(hs, out var hv)) h = hv;
            else if (parts.Length >= 3 && TryNum(parts[2], out var ha)) h = ha;

            string? notes = data.TryGetValue("notes", out var nt) ? nt : null;
            if (notes == null && Child(pm, "description")?.InnerText is { } desc && !data.ContainsKey("latitudeDeg"))
                notes = PlainText(desc);
            string? horizon = null, horizonSource = null;
            if (data.TryGetValue("horizonProfile", out var hp) && !string.IsNullOrWhiteSpace(hp))
            {
                try
                {
                    horizon = HorizonProfile.Parse(hp).ToText();
                    horizonSource = data.TryGetValue("horizonSource", out var hsrc) && !string.IsNullOrWhiteSpace(hsrc) ? hsrc.Trim() : null;
                }
                catch (ArgumentException) { problems.Add($"{label}: its horizon profile could not be read; the site is kept without it."); }
            }
            var s = new SavedSite
            {
                Name = CleanName(label), Latitude = lat, Longitude = lon, HeightM = h,
                TimeZoneId = data.TryGetValue("timeZone", out var tz) && !string.IsNullOrWhiteSpace(tz) ? tz.Trim() : null,
                Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
                Horizon = horizon, HorizonSource = horizonSource,
            };
            if (Problem(s) is { } p) { problems.Add($"{label}: {p}; skipped."); continue; }
            sites.Add(s);
        }
        if (n == 0) problems.Add("No Placemarks in the file.");
        else if (lines > 0) problems.Add($"{lines} placemark{(lines == 1 ? " is a line or shape" : "s are lines or shapes")}, not a point; not sites.");
        return new SiteImport(sites, problems);
    }

    private static XmlElement? Child(XmlElement e, string localName) =>
        e.ChildNodes.OfType<XmlElement>().FirstOrDefault(c => c.LocalName == localName);

    // A description written as HTML: tags become line breaks or nothing, the four entities are decoded.
    private static string PlainText(string html)
    {
        var s = System.Text.RegularExpressions.Regex.Replace(html, @"<\s*br\s*/?\s*>", "\n", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        s = System.Text.RegularExpressions.Regex.Replace(s, "<[^>]*>", "");
        return System.Net.WebUtility.HtmlDecode(s).Trim();
    }

    /// <summary>Read a site file by its content: KML (starts with '&lt;') or CSV.</summary>
    public static SiteImport Parse(string text)
    {
        var t = text.TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
        return t.StartsWith('<') ? ParseKml(t) : ParseCsv(t);
    }

    // ---------------------------------------------------------------- migration from the single saved site

    /// <summary>The Preferences key the single saved site was kept under before the list (JSON of an ObserverLocation).</summary>
    public const string LegacyLocationKey = "observer.location.v1";

    /// <summary>The Preferences key of the horizon saved for a position (rounded to 0.001°, about 100 m); used before the
    /// list and still written for places that are not saved sites (tours, places opened from tools).</summary>
    public static string LegacyHorizonKey(double lat, double lon) => FormattableString.Invariant($"horizon.v1.{lat:F3},{lon:F3}");

    /// <summary>Where that horizon came from (since 2026-12-17; absent for older profiles).</summary>
    public static string LegacyHorizonSourceKey(double lat, double lon) => "horizonsrc." + LegacyHorizonKey(lat, lon);

    /// <summary>
    /// The site list made from what the app kept before the list existed: the single saved site (<see cref="LegacyLocationKey"/>)
    /// and the horizon saved for its position, with its source. An empty list when nothing was saved. Reads only; the old
    /// keys are left as they are.
    /// </summary>
    public static SiteBook FromLegacy(Func<string, string?> get)
    {
        var book = new SiteBook();
        var json = get(LegacyLocationKey);
        if (string.IsNullOrWhiteSpace(json)) return book;
        var loc = System.Text.Json.JsonSerializer.Deserialize<ObserverLocation>(json, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
        if (loc == null) return book;
        var site = SavedSite.FromLocation(loc) with { Name = string.IsNullOrWhiteSpace(loc.Name) ? "My site" : CleanName(loc.Name) };
        site = WithLegacyHorizon(site, get) ?? site;
        book.Sites.Add(site);
        book.CurrentId = site.Id;
        return book;
    }

    /// <summary>The site with the horizon kept for its position under the old key, or null when there is none (or it no
    /// longer parses: it is then left where it is, not copied).</summary>
    public static SavedSite? WithLegacyHorizon(SavedSite site, Func<string, string?> get)
    {
        var text = get(LegacyHorizonKey(site.Latitude, site.Longitude));
        if (string.IsNullOrWhiteSpace(text)) return null;
        try
        {
            var p = HorizonProfile.Parse(text);
            var src = get(LegacyHorizonSourceKey(site.Latitude, site.Longitude));
            return site with { Horizon = p.ToStorageText(), HorizonSource = string.IsNullOrWhiteSpace(src) ? null : src };
        }
        catch (ArgumentException) { return null; }
    }
}
