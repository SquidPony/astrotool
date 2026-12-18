using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace AstroTool.Core.Sky;

/// <summary>The site a horizon file names (Stellarium's [location], HeyWhatsThat's skyline points do not), when it does.</summary>
public sealed record HorizonFileSite(string? Name, double? LatitudeDeg, double? LongitudeDeg, double? HeightM, string? TimeZoneId);

/// <summary>A horizon read from a file: the profile (with <see cref="HorizonProfile.Source"/> set), what kind of file it
/// was, the site it names, and anything the reader should know.</summary>
public sealed record HorizonImport(HorizonProfile Profile, string Format, HorizonFileSite? Site, IReadOnlyList<string> Warnings);

/// <summary>
/// Horizon exchange with desktop tools.
/// <para>Read: Stellarium polygonal landscapes (a ZIP with landscape.ini and its horizon list, as Stellarium, HeyWhatsThat,
/// PeakFinder, Horizon and skyscapeR write them, or a bare horizon list), and HeyWhatsThat's horizon CSV
/// (<c>api/horizon.csv</c>, as skyscapeR's <c>downloadHWT</c> reads it).</para>
/// <para>Write: a Stellarium polygonal landscape (landscape.ini + horizon.txt, zipped in a folder as Stellarium's
/// "install landscape from ZIP" expects) and a CSV with <c>az,alt</c> columns for skyscapeR's <c>createHor(az, alt, …)</c>.</para>
/// <para>Format sources: Stellarium User Guide, chapter "Landscapes" (guide/ch_landscapes_gz.tex: polygonal type,
/// [location] section, polygonal_horizon_list_mode, polygonal_angle_rotatez) and Stellarium's own reader,
/// <c>Landscape::createPolygonalHorizon</c> (src/core/modules/Landscape.cpp), which skips lines starting with '#',
/// splits on white space, uses the first two numbers, and places a point at compass azimuth (list azimuth +
/// polygonal_angle_rotatez). skyscapeR 2.0.0 (R/horizon.R <c>exportHor</c>, <c>downloadHWT</c>, <c>createHor</c>;
/// R/peakfinder.R <c>importPeakFinder</c>: PeakFinder's export is "Horizon for Stellarium", a ZIP of landscape.ini and
/// horizon.txt). All altitudes are apparent altitudes of the skyline, as <see cref="HorizonProfile"/> keeps them.</para>
/// </summary>
public static class HorizonFiles
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Largest file read (a 0.01° profile is about 0.5 MB; ZIPs with panorama pictures are larger, but only the
    /// two text entries are read, each at most <see cref="MaxEntryBytes"/>).</summary>
    public const int MaxFileBytes = 64 * 1024 * 1024, MaxEntryBytes = 8 * 1024 * 1024;

    /// <summary>The list modes Stellarium documents for <c>polygonal_horizon_list_mode</c>.</summary>
    public static readonly string[] ListModes = { "azDeg_altDeg", "azDeg_zdDeg", "azRad_altRad", "azRad_zdRad", "azGrad_altGrad", "azGrad_zdGrad" };

    // ---------------------------------------------------------------- reading

    /// <summary>
    /// Read a horizon file by its content: a ZIP (Stellarium landscape), a landscape.ini on its own (refused with the name
    /// of the list it needs), a HeyWhatsThat CSV, or a list of azimuth/altitude pairs (a Stellarium horizon list, or any
    /// text <see cref="HorizonProfile.Parse"/> reads). <paramref name="fileName"/> is only for the source text.
    /// </summary>
    public static HorizonImport Read(string fileName, byte[] bytes, DateTime? importedUtc = null)
    {
        if (bytes.Length > MaxFileBytes) throw new InvalidDataException($"{fileName} is larger than {MaxFileBytes / 1024 / 1024} MB: not a horizon file.");
        if (bytes.Length >= 4 && bytes[0] == 'P' && bytes[1] == 'K' && bytes[2] == 3 && bytes[3] == 4)
        {
            using var ms = new MemoryStream(bytes, writable: false);
            return ReadZip(fileName, ms, importedUtc);
        }
        return ReadText(fileName, DecodeText(bytes), importedUtc);
    }

    /// <summary>Read pasted or opened text (no ZIP): see <see cref="Read"/>.</summary>
    public static HorizonImport ReadText(string fileName, string text, DateTime? importedUtc = null)
    {
        string t = text.TrimStart('\uFEFF');
        if (LooksLikeIni(t))
        {
            var ini = Ini.Parse(t);
            string list = ini.Get("landscape", "polygonal_horizon_list") ?? "(none)";
            throw new InvalidDataException($"This is a Stellarium landscape.ini; its skyline is in \"{list}\". Choose the landscape's ZIP, or that file.");
        }
        if (LooksLikeHeyWhatsThat(t)) return ParseHeyWhatsThatCsv(t, fileName, importedUtc);
        return ParseBareList(t, fileName, importedUtc);
    }

    private static string DecodeText(byte[] bytes)
    {
        // UTF-8 (Stellarium writes it); a file that is not valid UTF-8 is read as Latin-1 rather than refused.
        try { return new UTF8Encoding(false, true).GetString(bytes); }
        catch (DecoderFallbackException) { return Encoding.Latin1.GetString(bytes); }
    }

    private static bool LooksLikeIni(string t) => Regex.IsMatch(t, @"^\s*\[landscape\]\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);

    /// <summary>True for text whose first line is HeyWhatsThat's horizon CSV header ("bin bottom", …, altitude).</summary>
    public static bool LooksLikeHeyWhatsThat(string t)
    {
        int nl = t.IndexOf('\n');
        string first = (nl < 0 ? t : t[..nl]).ToLowerInvariant();
        return first.Contains("bin bottom") && first.Contains("altitude");
    }

    /// <summary>
    /// A Stellarium landscape ZIP (from Stellarium, HeyWhatsThat, PeakFinder, Horizon, skyscapeR or this app). Reads
    /// landscape.ini (one, at the root or in one folder) and the horizon list it names from the same folder; nothing is
    /// extracted to disk and other entries (panorama pictures) are not opened.
    /// </summary>
    public static HorizonImport ReadZip(string fileName, Stream zip, DateTime? importedUtc = null)
    {
        ZipArchive archive;
        try { archive = new ZipArchive(zip, ZipArchiveMode.Read, leaveOpen: true); }
        catch (InvalidDataException ex) { throw new InvalidDataException("Not a readable ZIP file: " + ex.Message); }
        using (archive)
        {
            var inis = archive.Entries.Where(e => string.Equals(e.Name, "landscape.ini", StringComparison.OrdinalIgnoreCase)).ToList();
            if (inis.Count == 0) throw new InvalidDataException("The ZIP has no landscape.ini: not a Stellarium landscape.");
            if (inis.Count > 1) throw new InvalidDataException("The ZIP holds more than one landscape.ini; open one landscape at a time.");
            var iniEntry = inis[0];
            string folder = iniEntry.FullName[..^iniEntry.Name.Length];
            var ini = Ini.Parse(ReadEntry(iniEntry));
            string? listName = ini.Get("landscape", "polygonal_horizon_list");
            if (string.IsNullOrWhiteSpace(listName))
                throw new InvalidDataException($"This landscape (type {ini.Get("landscape", "type") ?? "not given"}) has no polygonal_horizon_list: its skyline is only in pictures, which the app cannot measure.");
            listName = listName.Trim().Replace('\\', '/');
            if (listName.Contains("..") || listName.StartsWith('/')) throw new InvalidDataException("The landscape names its horizon list outside its folder: " + listName);
            var listEntry = archive.Entries.FirstOrDefault(e => string.Equals(e.FullName, folder + listName, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidDataException($"The ZIP has no \"{listName}\" beside landscape.ini.");
            return FromLandscape(ini, ReadEntry(listEntry), fileName, listName, importedUtc);
        }
    }

    private static string ReadEntry(ZipArchiveEntry e)
    {
        if (e.Length > MaxEntryBytes) throw new InvalidDataException($"{e.FullName} is larger than {MaxEntryBytes / 1024 / 1024} MB.");
        using var s = e.Open();
        var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int n;
        while ((n = s.Read(chunk, 0, chunk.Length)) > 0)
        {
            if (buffer.Length + n > MaxEntryBytes) throw new InvalidDataException($"{e.FullName} is larger than {MaxEntryBytes / 1024 / 1024} MB.");
            buffer.Write(chunk, 0, n);
        }
        return DecodeText(buffer.ToArray()).TrimStart('\uFEFF');
    }

    /// <summary>A polygonal landscape from the text of its landscape.ini and of its horizon list.</summary>
    public static HorizonImport FromLandscape(string iniText, string listText, string fileName = "landscape", DateTime? importedUtc = null) =>
        FromLandscape(Ini.Parse(iniText.TrimStart('\uFEFF')), listText, fileName, Ini.Parse(iniText).Get("landscape", "polygonal_horizon_list") ?? "horizon list", importedUtc);

    private static HorizonImport FromLandscape(Ini ini, string listText, string fileName, string listName, DateTime? importedUtc)
    {
        var warnings = new List<string>();
        string mode = ini.Get("landscape", "polygonal_horizon_list_mode")?.Trim() ?? "azDeg_altDeg";
        double rotZ = 0;
        if (ini.Get("landscape", "polygonal_angle_rotatez") is { } rz && !double.TryParse(rz.Trim(), NumberStyles.Float, Inv, out rotZ))
            throw new InvalidDataException($"polygonal_angle_rotatez \"{rz}\" is not a number.");
        var pts = ParseList(listText, mode, rotZ, warnings);
        string name = ini.Get("landscape", "name")?.Trim() ?? "";
        string author = ini.Get("landscape", "author")?.Trim() ?? "";
        string all = (name + " " + author + " " + (ini.Get("landscape", "description") ?? "") + " " + listText[..Math.Min(listText.Length, 4000)]).ToLowerInvariant();
        string maker = all.Contains("peakfinder") ? "PeakFinder" : all.Contains("heywhatsthat") ? "HeyWhatsThat"
            : all.Contains("skyscaper") ? "skyscapeR" : all.Contains("astrotool") ? "AstroTool" : "";
        string? planet = ini.Get("location", "planet")?.Trim();
        if (planet is { Length: > 0 } && !planet.Equals("Earth", StringComparison.OrdinalIgnoreCase))
            warnings.Add($"The landscape is for {planet}, not Earth.");

        var site = new HorizonFileSite(
            ini.Get("location", "name")?.Trim() is { Length: > 0 } ln ? ln : name.Length > 0 ? name : null,
            ParseAngle(ini.Get("location", "latitude")), ParseAngle(ini.Get("location", "longitude")),
            ParseMetres(ini.Get("location", "altitude")), ini.Get("location", "timezone")?.Trim() is { Length: > 0 } tz ? tz : null);
        if (site.LatitudeDeg == null || site.LongitudeDeg == null)
            warnings.Add("The landscape gives no site coordinates: check that it is for this site.");
        if (maker == "PeakFinder" && site.HeightM is 0)
            warnings.Add("PeakFinder gives the site height as 0 m: its skyline may be for ground level plus eye height at sea level; check the site height.");
        if (rotZ != 0 && Math.Abs(rotZ) > 0.001)
            warnings.Add(string.Create(Inv, $"Azimuths turned by polygonal_angle_rotatez = {rotZ}° (Stellarium adds it to each azimuth, e.g. for grid north)."));

        string source = string.Create(Inv, $"{(maker.Length > 0 ? maker + " horizon, " : "")}Stellarium polygonal landscape")
            + (name.Length > 0 ? $" \"{name}\"" : "")
            + (author.Length > 0 && maker != author ? $" by {author}" : "")
            + string.Create(Inv, $" ({listName}, {mode}{(rotZ != 0 ? $", rotatez {rotZ}°" : "")})")
            + Imported(fileName, importedUtc);
        var profile = new HorizonProfile(pts).WithSource(source);
        return new HorizonImport(profile, maker == "PeakFinder" ? "PeakFinder (Stellarium landscape)" : "Stellarium landscape", site, warnings);
    }

    private static HorizonImport ParseBareList(string text, string fileName, DateTime? importedUtc)
    {
        var warnings = new List<string>();
        var pts = ParseList(text, "azDeg_altDeg", 0, warnings);
        var profile = new HorizonProfile(pts).WithSource("horizon list (azimuth, altitude in degrees)" + Imported(fileName, importedUtc));
        return new HorizonImport(profile, "Horizon list", null, warnings);
    }

    private static string Imported(string fileName, DateTime? utc) =>
        ", imported from " + (string.IsNullOrWhiteSpace(fileName) ? "a file" : Path.GetFileName(fileName.Replace('\\', '/')))
        + (utc is { } t ? " " + t.ToUniversalTime().ToString("yyyy-MM-dd", Inv) : "");

    /// <summary>
    /// A Stellarium horizon list: '#' starts a comment line, blank lines are skipped, the first two numbers of a line are
    /// azimuth and altitude (or zenith distance) in the <paramref name="mode"/>'s units, and the result is (compass
    /// azimuth = list azimuth + <paramref name="rotateZDeg"/>, altitude) in degrees, as Landscape.cpp places them.
    /// Stellarium splits on white space only; commas, semicolons and tabs are accepted here too.
    /// </summary>
    public static List<(double Az, double Alt)> ParseList(string text, string mode, double rotateZDeg, List<string>? warnings = null)
    {
        int m = Array.FindIndex(ListModes, x => x.Equals(mode, StringComparison.OrdinalIgnoreCase));
        if (m < 0) throw new InvalidDataException($"Unknown polygonal_horizon_list_mode \"{mode}\" (Stellarium knows {string.Join(", ", ListModes)}).");
        double azUnit = m switch { 0 or 1 => 1, 2 or 3 => 180 / Math.PI, _ => 0.9 };
        bool zenith = m % 2 == 1;
        double right = m switch { 0 or 1 => 90, 2 or 3 => Math.PI / 2, _ => 100 };
        var pts = new List<(double, double)>();
        int bad = 0, line = 0;
        foreach (var raw in text.Split('\n'))
        {
            line++;
            var s = raw.Trim();
            if (s.Length == 0 || s[0] == '#') continue;
            var parts = s.Split(new[] { ' ', '\t', ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2 || !double.TryParse(parts[0], NumberStyles.Float, Inv, out var a) || !double.TryParse(parts[1], NumberStyles.Float, Inv, out var b)
                || !double.IsFinite(a) || !double.IsFinite(b))
            {
                if (++bad <= 3) warnings?.Add($"Line {line} skipped: \"{(s.Length > 40 ? s[..40] + "…" : s)}\".");
                continue;
            }
            double alt = (zenith ? right - b : b) * azUnit;
            if (Math.Abs(alt) > 90) { if (++bad <= 3) warnings?.Add($"Line {line} skipped: altitude {alt.ToString("0.###", Inv)}° is impossible."); continue; }
            pts.Add((a * azUnit + rotateZDeg, alt));
        }
        if (bad > 3) warnings?.Add($"{bad} lines skipped in all.");
        if (pts.Count < 2) throw new InvalidDataException("Fewer than two azimuth/altitude pairs found: not a horizon list.");
        return pts;
    }

    /// <summary>
    /// HeyWhatsThat's horizon CSV (<c>https://www.heywhatsthat.com/api/horizon.csv?id=…&amp;resolution=…</c>, the file
    /// skyscapeR's downloadHWT reads): header <c>"bin bottom",azimuth,altitude,"distance (m)",latitude,longitude,"elevation
    /// (m amsl)"</c>, one row per azimuth bin with the highest skyline point in it. The point's own azimuth is used (the bin
    /// bottom when there is no azimuth column); the skyline points' positions are kept out. HeyWhatsThat's altitudes come
    /// from SRTM with Earth curvature and a refraction allowance (its FAQ).
    /// </summary>
    public static HorizonImport ParseHeyWhatsThatCsv(string text, string fileName = "horizon.csv", DateTime? importedUtc = null)
    {
        var rows = SavedSites.CsvRows(text.TrimStart('\uFEFF'));
        if (rows.Count < 3) throw new InvalidDataException("The HeyWhatsThat file has no skyline rows.");
        var head = rows[0].Select(h => h.Trim().ToLowerInvariant()).ToList();
        int iBin = head.IndexOf("bin bottom"), iAz = head.IndexOf("azimuth"), iAlt = head.IndexOf("altitude"), iDist = head.FindIndex(h => h.StartsWith("distance"));
        if (iAlt < 0 || (iAz < 0 && iBin < 0)) throw new InvalidDataException("Not a HeyWhatsThat horizon CSV: no azimuth and altitude columns.");
        int col = iAz >= 0 ? iAz : iBin;
        var pts = new List<(double, double)>();
        var warnings = new List<string>();
        double maxDist = 0, step = double.NaN, lastBin = double.NaN;
        int bad = 0;
        for (int r = 1; r < rows.Count; r++)
        {
            var row = rows[r];
            if (row.Count <= Math.Max(col, iAlt)) { bad++; continue; }
            if (!double.TryParse(row[col], NumberStyles.Float, Inv, out var az) || !double.TryParse(row[iAlt], NumberStyles.Float, Inv, out var alt)
                || !double.IsFinite(az) || !double.IsFinite(alt) || Math.Abs(alt) > 90) { bad++; continue; }
            pts.Add((az, alt));
            if (iDist >= 0 && iDist < row.Count && double.TryParse(row[iDist], NumberStyles.Float, Inv, out var d)) maxDist = Math.Max(maxDist, d);
            if (iBin >= 0 && iBin < row.Count && double.TryParse(row[iBin], NumberStyles.Float, Inv, out var bin))
            {
                if (double.IsNaN(step) && !double.IsNaN(lastBin)) step = bin - lastBin;
                lastBin = bin;
            }
        }
        if (bad > 0) warnings.Add($"{bad} row{(bad == 1 ? "" : "s")} without numbers skipped.");
        if (pts.Count < 2) throw new InvalidDataException("Fewer than two skyline rows read from the HeyWhatsThat file.");
        string source = "HeyWhatsThat horizon.csv (SRTM terrain model with curvature and refraction"
            + (double.IsFinite(step) && step > 0 ? string.Create(Inv, $", {step:0.###}° bins") : "")
            + (maxDist > 0 ? string.Create(Inv, $", skyline to {maxDist / 1000:0} km") : "")
            + ", no trees or buildings)" + Imported(fileName, importedUtc);
        return new HorizonImport(new HorizonProfile(pts).WithSource(source), "HeyWhatsThat CSV", null, warnings);
    }

    /// <summary>
    /// An angle as Stellarium writes it in [location]: <c>+48d38'3.3"</c>, <c>-1d49'34"</c>, <c>48°38'3.3"N</c>,
    /// <c>15.634E</c> or plain decimal degrees. S and W make it negative. Null when it cannot be read.
    /// </summary>
    public static double? ParseAngle(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var t = s.Trim().Replace('−', '-').Replace("″", "\"").Replace("′", "'").Replace("°", "d");
        int sign = 1;
        char last = char.ToUpperInvariant(t[^1]);
        if (last is 'N' or 'S' or 'E' or 'W') { if (last is 'S' or 'W') sign = -1; t = t[..^1].Trim(); }
        if (t.StartsWith('-')) { sign = -sign; t = t[1..]; }
        else if (t.StartsWith('+')) t = t[1..];
        if (double.TryParse(t, NumberStyles.Float, Inv, out var plain)) return sign * plain;
        var m = Regex.Match(t, @"^\s*(\d+(?:\.\d+)?)\s*d\s*(?:(\d+(?:\.\d+)?)\s*'\s*)?(?:(\d+(?:\.\d+)?)\s*""?\s*)?$", RegexOptions.IgnoreCase);
        if (!m.Success) return null;
        double deg = double.Parse(m.Groups[1].Value, Inv);
        double min = m.Groups[2].Success ? double.Parse(m.Groups[2].Value, Inv) : 0;
        double sec = m.Groups[3].Success ? double.Parse(m.Groups[3].Value, Inv) : 0;
        if (min >= 60 || sec >= 60) return null;
        return sign * (deg + min / 60 + sec / 3600);
    }

    private static double? ParseMetres(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var t = s.Trim();
        if (t.EndsWith("m", StringComparison.OrdinalIgnoreCase)) t = t[..^1].Trim();
        return double.TryParse(t, NumberStyles.Float, Inv, out var v) && double.IsFinite(v) ? v : null;
    }

    // ---------------------------------------------------------------- writing

    /// <summary>A Stellarium horizon list: comment lines with the site and source, then "azimuth altitude" in degrees,
    /// one pair per line, sorted by azimuth (Stellarium splits on white space).</summary>
    public static string ToStellariumList(HorizonProfile p, string siteName)
    {
        var sb = new StringBuilder();
        sb.Append("# Horizon of ").Append(OneLine(siteName)).Append(", exported by AstroTool\n");
        sb.Append("# Source: ").Append(OneLine(p.Source ?? "not recorded")).Append('\n');
        sb.Append("# azimuth (degrees from true north, clockwise)  apparent altitude (degrees)\n");
        foreach (var (az, alt) in p.Points) sb.Append(az.ToString("0.####", Inv)).Append(' ').Append(alt.ToString("0.####", Inv)).Append('\n');
        return sb.ToString();
    }

    /// <summary>
    /// landscape.ini for a polygonal landscape with [location] (decimal degrees with a 'd', as skyscapeR's exportHor
    /// writes them; Stellarium reads either). <c>polygonal_angle_rotatez</c> is a tiny 0.00001°, the guide's fix for a
    /// polygon with a vertex at exactly 0, 90, 180 or 270°, also used by skyscapeR.
    /// </summary>
    public static string ToStellariumIni(HorizonProfile p, string siteName, double latDeg, double lonDeg, double heightM, string? timeZoneId, string listFileName = "horizon.txt")
    {
        var sb = new StringBuilder();
        sb.Append("[landscape]\n");
        sb.Append("name = ").Append(OneLine(siteName)).Append('\n');
        sb.Append("type = polygonal\n");
        sb.Append("author = AstroTool\n");
        sb.Append("description = Horizon of ").Append(OneLine(siteName)).Append(". Source: ").Append(OneLine(p.Source ?? "not recorded")).Append(". Exported by AstroTool.\n");
        sb.Append("polygonal_horizon_list = ").Append(listFileName).Append('\n');
        sb.Append("polygonal_horizon_list_mode = azDeg_altDeg\n");
        sb.Append("polygonal_angle_rotatez = 0.00001\n");
        sb.Append("ground_color = .15,.45,.15\n");
        sb.Append("minimal_altitude = ").Append(Math.Min(-2, Math.Floor(p.Points.Min(x => x.Alt)) - 1).ToString("0", Inv)).Append('\n');
        sb.Append('\n');
        sb.Append("[location]\n");
        sb.Append("planet = Earth\n");
        sb.Append("name = ").Append(OneLine(siteName)).Append('\n');
        sb.Append("latitude = ").Append(Signed(latDeg)).Append("d\n");
        sb.Append("longitude = ").Append(Signed(lonDeg)).Append("d\n");
        sb.Append("altitude = ").Append(Math.Round(heightM).ToString("0", Inv)).Append('\n');
        if (!string.IsNullOrWhiteSpace(timeZoneId)) sb.Append("timezone = ").Append(OneLine(timeZoneId)).Append('\n');
        return sb.ToString();
    }

    private static string Signed(double d) => (d < 0 ? "-" : "+") + Math.Abs(d).ToString("0.0######", Inv);

    /// <summary>A ZIP with one folder (<paramref name="folder"/>) holding landscape.ini and horizon.txt: Stellarium's
    /// Settings › Landscape › "Add/remove landscapes" installs it as it is.</summary>
    public static byte[] ToStellariumZip(HorizonProfile p, string siteName, double latDeg, double lonDeg, double heightM, string? timeZoneId, string folder)
    {
        folder = Slug(folder);
        var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            Add(zip, folder + "/landscape.ini", ToStellariumIni(p, siteName, latDeg, lonDeg, heightM, timeZoneId));
            Add(zip, folder + "/horizon.txt", ToStellariumList(p, siteName));
        }
        return ms.ToArray();
    }

    private static void Add(ZipArchive zip, string name, string text)
    {
        var e = zip.CreateEntry(name, CompressionLevel.Optimal);
        e.LastWriteTime = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero); // fixed, so the same horizon gives the same bytes
        using var s = e.Open();
        var b = new UTF8Encoding(false).GetBytes(text);
        s.Write(b, 0, b.Length);
    }

    /// <summary>
    /// A CSV for skyscapeR: header <c>az,alt</c>, then degrees (true azimuth, apparent altitude) with a dot as the decimal
    /// mark and no comment lines (R's read.csv does not skip them). In R:
    /// <c>h &lt;- read.csv("file.csv"); hor &lt;- createHor(h$az, h$alt, alt.unc = 0.5, loc = c(lat, lon, elevation), name = "…")</c>
    /// (createHor interpolates linearly between the points, as this app does; alt.unc is the user's choice).
    /// </summary>
    public static string ToSkyscapeRCsv(HorizonProfile p)
    {
        var sb = new StringBuilder("az,alt\n");
        foreach (var (az, alt) in p.Points) sb.Append(az.ToString("0.####", Inv)).Append(',').Append(alt.ToString("0.####", Inv)).Append('\n');
        return sb.ToString();
    }

    /// <summary>Lower-case letters, digits and hyphens (1–40), for file and folder names; "site" when nothing is left.</summary>
    public static string Slug(string? s)
    {
        var sb = new StringBuilder();
        foreach (char c in (s ?? "").Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            char l = char.ToLowerInvariant(c);
            if (l is >= 'a' and <= 'z' or >= '0' and <= '9') sb.Append(l);
            else if (sb.Length > 0 && sb[^1] != '-') sb.Append('-');
            if (sb.Length >= 40) break;
        }
        var r = sb.ToString().Trim('-');
        return r.Length == 0 ? "site" : r;
    }

    private static string OneLine(string s) => s.Replace('\r', ' ').Replace('\n', ' ').Trim();

    // ---------------------------------------------------------------- a small INI reader (Qt QSettings style)

    private sealed class Ini
    {
        private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);

        public string? Get(string section, string key) => _values.TryGetValue(section + "/" + key, out var v) ? v : null;

        /// <summary>[section] headers, key = value lines, ';' and '#' comments; an indented line continues the value
        /// before it (Stellarium's guide wraps descriptions that way); surrounding double quotes are removed.</summary>
        public static Ini Parse(string text)
        {
            var ini = new Ini();
            string section = "", lastKey = "";
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                var t = line.Trim();
                if (t.Length == 0 || t[0] == ';' || t[0] == '#') continue;
                if (t[0] == '[' && t[^1] == ']') { section = t[1..^1].Trim(); lastKey = ""; continue; }
                int eq = t.IndexOf('=');
                if (eq < 0 || (char.IsWhiteSpace(line[0]) && lastKey.Length > 0 && !Regex.IsMatch(t, @"^[A-Za-z_][\w.]*\s*=")))
                {
                    if (lastKey.Length > 0) ini._values[lastKey] += " " + t;
                    continue;
                }
                string key = t[..eq].Trim(), value = t[(eq + 1)..].Trim();
                if (value.Length >= 2 && value[0] == '"' && value[^1] == '"') value = value[1..^1];
                lastKey = section + "/" + key;
                ini._values[lastKey] = value;
            }
            return ini;
        }
    }
}
