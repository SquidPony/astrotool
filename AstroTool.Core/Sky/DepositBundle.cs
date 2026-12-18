using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AstroTool.Core.Sky;

/// <summary>A site the sightlines of a deposit bundle were measured at: a saved site within 15 m of them, or, when there
/// is none, the position of the first sightline taken there (<see cref="Saved"/> null, no horizon).</summary>
public sealed record DepositSite(string Folder, string Name, double LatitudeDeg, double LongitudeDeg, double HeightM,
    string? TimeZoneId, string? Notes, double? PositionAccuracyM, SavedSite? Saved, IReadOnlyList<Measurement> Sightlines)
{
    /// <summary>The saved horizon, or null (no saved site, a level horizon, or a saved text that no longer parses).</summary>
    public HorizonProfile? Horizon => Saved?.Profile();
}

/// <summary>
/// The field-data ZIP made ready to deposit (Zenodo and the like; feature-gaps 2026-12 item 10, archaeo-tools §3 #17):
/// the bundle of <see cref="FieldBundle"/> (data files, photos) plus
/// <list type="bullet">
/// <item><c>sites/</c>: <c>sites.csv</c> (every site the sightlines were measured at, matched by position within
/// <see cref="SavedSites.GpsAtSiteM"/>; it reads back as AstroTool saved sites) and, for each site with a saved horizon,
/// a folder with the Stellarium polygonal landscape (landscape.ini + horizon.txt), a skyscapeR-ready az,alt CSV and
/// horizon-sources.csv (which source is in force over which azimuths, with its ±);</item>
/// <item><c>methods.txt</c>: the methods paragraph for exactly these sightlines (or the survey set's);</item>
/// <item><c>metadata.json</c> and <c>README.md</c>: app and version, export time, ephemeris, ΔT model with its values at
/// the sightlines' dates, refraction, coordinate conventions, a dictionary of every CSV column (from the header rows
/// written, <see cref="CsvDictionary"/>), the files, the personal data it holds, a licence left for the author and a
/// citation stub;</item>
/// <item><c>checksums.sha256</c> over every other file, last.</item>
/// </list>
/// Pure: the caller gives the sightlines, data files, saved sites and a way to open photos; the ZIP is streamed.
/// </summary>
public static class DepositBundle
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public const string Format = "AstroTool deposit bundle 1";
    public const string ChecksumFile = "checksums.sha256", MethodsFile = "methods.txt", MetadataFile = "metadata.json", ReadmeFile = "README.md";
    public const string SitesFolder = "sites", SitesCsv = "sites/sites.csv";
    public const string LandscapeIni = "landscape.ini", HorizonList = "horizon.txt", SkyscapeRCsv = "horizon-skyscaper.csv", SourcesCsv = "horizon-sources.csv";
    public const string Licence = "LICENCE: to be chosen by the author";
    public const string Ephemeris = "Astronomy Engine v2.1.19 (D. Cross), with AstroTool's long-term corrections fitted to JPL DE441";
    public const string Refraction = "Bennett (1982), J. Navigation 35, 255 (Meeus, Astronomical Algorithms, 16.3), for 1010 hPa and 10 °C, scaled by (P/1010)·(283/(273+T)) for the pressure P and temperature T recorded with each sightline";

    /// <summary>The columns of <c>sites/sites.csv</c>: <see cref="SavedSites.CsvColumns"/> first (so the app's site
    /// import reads it back), then what the deposit adds.</summary>
    public static readonly string[] SitesCsvColumns = SavedSites.CsvColumns
        .Concat(new[] { "datum", "position_accuracy_m", "saved_site", "site_folder", "sightlines", "horizon", "horizon_source_text" }).ToArray();

    /// <summary>The columns of each site's <c>horizon-sources.csv</c>.</summary>
    public static readonly string[] HorizonSourcesCsvColumns =
        { "from_az_deg", "to_az_deg", "source_kind", "instrument_or_model", "err_min_deg", "err_max_deg", "err_text", "dem_vertical_error_m", "points" };

    /// <summary>What to bundle. <see cref="Data"/> are the data files at the top level (CSV, GeoJSON, KML; photo columns
    /// naming photos/…); <see cref="Methods"/> the paragraph for exactly <see cref="Sightlines"/>.</summary>
    public sealed record Input(
        string Title, string Kind, IReadOnlyList<Measurement> Sightlines, IReadOnlyList<FieldBundle.DataFile> Data, string Methods,
        IReadOnlyList<SavedSite> SavedSites, string? AppVersion, DeltaTModel DeltaT, DateTimeOffset ExportedUtc, string? SurveySet = null);

    // ---------------------------------------------------------------- sites

    /// <summary>
    /// The sites of <paramref name="list"/>: each sightline goes to the nearest saved site within
    /// <see cref="SavedSites.GpsAtSiteM"/> (15 m, the rule that makes a GPS fix "at" a site); sightlines with none are
    /// grouped by the same distance from the first of them, and that sightline's position and site name stand for the
    /// group. Ordered by first sightline; folders are unique slugs of the names.
    /// </summary>
    public static IReadOnlyList<DepositSite> MatchSites(IReadOnlyList<Measurement> list, IEnumerable<SavedSite> saved)
    {
        var sites = saved.ToList();
        var groups = new List<(SavedSite? Saved, Measurement First, List<Measurement> Members)>();
        foreach (var m in list)
        {
            var at = sites.Select(s => (Site: s, D: SavedSites.DistanceM(s.Latitude, s.Longitude, m.LatitudeDeg, m.LongitudeDeg)))
                .Where(x => x.D <= SavedSites.GpsAtSiteM).OrderBy(x => x.D).Select(x => x.Site).FirstOrDefault();
            var g = at != null
                ? groups.FindIndex(x => x.Saved?.Id == at.Id)
                : groups.FindIndex(x => x.Saved == null && SavedSites.DistanceM(x.First.LatitudeDeg, x.First.LongitudeDeg, m.LatitudeDeg, m.LongitudeDeg) <= SavedSites.GpsAtSiteM);
            if (g >= 0) groups[g].Members.Add(m);
            else groups.Add((at, m, new List<Measurement> { m }));
        }
        var used = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<DepositSite>();
        foreach (var (s, first, members) in groups)
        {
            string name = s != null ? s.Name
                : members.Select(x => x.Site?.Trim()).Where(x => !string.IsNullOrEmpty(x)).GroupBy(x => x).OrderByDescending(x => x.Count()).Select(x => x.Key).FirstOrDefault()
                  ?? "Unnamed site";
            string slug = HorizonFiles.Slug(name), folder = slug;
            for (int k = 2; !used.Add(folder); k++) folder = slug + "-" + k.ToString(Inv);
            result.Add(s != null
                ? new DepositSite(SitesFolder + "/" + folder, s.Name, s.Latitude, s.Longitude, s.HeightM, s.TimeZoneId, s.Notes, s.HorizontalAccuracyM, s, members)
                : new DepositSite(SitesFolder + "/" + folder, name, first.LatitudeDeg, first.LongitudeDeg, first.HeightM, null, null,
                    first.Method?.GpsAccuracyM, null, members));
        }
        return result;
    }

    /// <summary>What a site's folder holds, or why it holds nothing.</summary>
    public static string HorizonText(DepositSite s) =>
        s.Saved == null ? "none: no saved site within 15 m"
        : string.IsNullOrWhiteSpace(s.Saved.Horizon) ? "none: the saved site has no horizon profile (a level horizon at 0°)"
        : s.Horizon == null ? "none: the saved horizon could not be read"
        : $"{LandscapeIni} + {HorizonList} (Stellarium), {SkyscapeRCsv} (skyscapeR), {SourcesCsv}";

    /// <summary>sites/sites.csv and each horizon's files.</summary>
    public static IReadOnlyList<FieldBundle.DataFile> SiteFiles(IReadOnlyList<DepositSite> sites)
    {
        var files = new List<FieldBundle.DataFile>();
        var sb = new StringBuilder(string.Join(",", SitesCsvColumns)).Append('\n');
        foreach (var s in sites)
        {
            var h = s.Horizon;
            sb.Append(string.Join(",", Q(s.Name), s.LatitudeDeg.ToString("0.######", Inv), s.LongitudeDeg.ToString("0.######", Inv),
                s.HeightM.ToString("0.#", Inv), Q(s.TimeZoneId ?? ""), Q(s.Notes ?? ""), SightlineMethods.Wgs84,
                s.PositionAccuracyM is { } a ? a.ToString("0.#", Inv) : "", s.Saved != null ? "yes" : "no", Q(s.Folder),
                s.Sightlines.Count.ToString(Inv), Q(HorizonText(s)), Q(h?.Source ?? ""))).Append('\n');
            if (h == null) continue;
            files.Add(new(s.Folder + "/" + LandscapeIni, HorizonFiles.ToStellariumIni(h, s.Name, s.LatitudeDeg, s.LongitudeDeg, s.HeightM, s.TimeZoneId, HorizonList)));
            files.Add(new(s.Folder + "/" + HorizonList, HorizonFiles.ToStellariumList(h, s.Name)));
            files.Add(new(s.Folder + "/" + SkyscapeRCsv, HorizonFiles.ToSkyscapeRCsv(h)));
            files.Add(new(s.Folder + "/" + SourcesCsv, HorizonSourcesCsv(h)));
        }
        files.Insert(0, new(SitesCsv, sb.ToString()));
        return files;
    }

    /// <summary>One row per azimuth range and the source in force there (<see cref="HorizonProfile.Spans"/>; a range
    /// may pass north, from &gt; to), with the source's kind, label and ±.</summary>
    public static string HorizonSourcesCsv(HorizonProfile p)
    {
        var sb = new StringBuilder(string.Join(",", HorizonSourcesCsvColumns)).Append('\n');
        foreach (var span in p.Spans())
        {
            var l = p.Layers[span.Layer];
            var r = l.ErrRange();
            sb.Append(string.Join(",", span.FromAz.ToString("0.####", Inv), span.ToAz.ToString("0.####", Inv), Q(HorizonLayer.KindName(l.Kind)),
                Q(l.Label ?? ""), r is { } e ? e.Min.ToString("0.#####", Inv) : "", r is { } e2 ? e2.Max.ToString("0.#####", Inv) : "",
                Q(HorizonSources.ErrText(l)), l.DemErrorM is { } d ? d.ToString("0.###", Inv) : "", l.Points.Count.ToString(Inv))).Append('\n');
        }
        return sb.ToString();
    }

    private static string Q(string s) => s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 || s != s.Trim() ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;

    // ---------------------------------------------------------------- the bundle

    /// <summary>The text files written before the photos: the data files, methods.txt and the sites.</summary>
    public static IReadOnlyList<FieldBundle.DataFile> Files(Input input, IReadOnlyList<DepositSite> sites) =>
        input.Data.Append(new FieldBundle.DataFile(MethodsFile, input.Methods.TrimEnd() + "\n")).Concat(SiteFiles(sites)).ToList();

    /// <summary>The bundle's size at most, as <see cref="FieldBundle.Estimate"/> (README, metadata and checksums
    /// included, written as if every photo were found).</summary>
    public static long Estimate(Input input, IReadOnlyList<SightlinePhoto> photos, IEnumerable<long> photoBytes)
    {
        var sites = MatchSites(input.Sightlines, input.SavedSites);
        var files = Files(input, sites);
        var all = files.Concat(Closing(input, sites, files, photos.Count, Array.Empty<string>())).ToList();
        long sums = (all.Count + photos.Count + 1) * 120L;
        return FieldBundle.Estimate(all, photoBytes, photos.Count) + sums;
    }

    /// <summary>
    /// Write the bundle to <paramref name="output"/> (streamed; photos read once each through <paramref name="open"/>,
    /// as <see cref="FieldBundle.Write"/>). The caller checks the size first (<see cref="Estimate"/>,
    /// <see cref="FieldBundle.Check"/>).
    /// </summary>
    public static FieldBundle.Result Write(Stream output, Input input, IReadOnlyList<SightlinePhoto> photos, Func<string, Stream?> open)
    {
        var sites = MatchSites(input.Sightlines, input.SavedSites);
        var files = Files(input, sites);
        return FieldBundle.WriteZip(output, files, photos, open, (packed, missing) => Closing(input, sites, files, packed, missing), ChecksumFile);
    }

    private static IReadOnlyList<FieldBundle.DataFile> Closing(Input input, IReadOnlyList<DepositSite> sites,
        IReadOnlyList<FieldBundle.DataFile> files, int packed, IReadOnlyList<string> missing)
    {
        var tail = new List<FieldBundle.DataFile>();
        if (missing.Count > 0) tail.Add(FieldBundle.MissingList(missing));
        var described = Describe(input, files, packed, missing);
        tail.Add(new(MetadataFile, Metadata(input, sites, files, described, packed, missing)));
        tail.Add(new(ReadmeFile, Readme(input, sites, files, described, packed, missing)));
        return tail;
    }

    // ---------------------------------------------------------------- what is where

    /// <summary>Every file of the bundle (photos as one line) with what it is, in the order written.</summary>
    private static List<(string Path, string What)> Describe(Input input, IReadOnlyList<FieldBundle.DataFile> files, int packed, IReadOnlyList<string> missing)
    {
        var list = new List<(string, string)>();
        foreach (var f in files) list.Add((f.Name, What(f.Name, input)));
        if (packed > 0) list.Add((SightlinePhotos.Folder + "/", $"{packed.ToString(Inv)} photo{(packed == 1 ? "" : "s")}, unchanged as the app kept them (EXIF included), named sl-<UT date and time>-a<azimuth in thousandths of a degree>-<number>, as the data files refer to them"));
        if (missing.Count > 0) list.Add(("photos-missing.txt", $"{missing.Count.ToString(Inv)} photo(s) the data names whose files were not on the device"));
        list.Add((MetadataFile, "machine-readable description of this bundle (the same facts as this README)"));
        list.Add((ReadmeFile, "this file"));
        list.Add((ChecksumFile, "SHA-256 of every other file; check with: sha256sum -c " + ChecksumFile));
        return list;
    }

    private static string What(string path, Input input)
    {
        string name = path.Contains('/') ? path[(path.LastIndexOf('/') + 1)..] : path;
        if (path == MethodsFile) return input.SurveySet != null ? "methods paragraph for the survey set (its rules, then how its sightlines were measured)" : "methods paragraph for exactly these sightlines";
        if (path == SitesCsv) return "every site the sightlines were measured at (reads back into AstroTool as saved sites)";
        if (path.StartsWith(SitesFolder + "/", StringComparison.Ordinal))
            return name switch
            {
                LandscapeIni => "Stellarium polygonal landscape: copy this folder into Stellarium's landscapes folder (or zip it and use Add/remove landscapes)",
                HorizonList => "the horizon as Stellarium's list: azimuth and apparent altitude in degrees",
                SkyscapeRCsv => "the horizon for skyscapeR: h <- read.csv(\"" + name + "\"); createHor(h$az, h$alt, alt.unc = …, loc = c(lat, lon, elevation))",
                SourcesCsv => "which horizon source is in force over which azimuths, with its instrument or model and ±",
                _ => "site file",
            };
        return Path.GetExtension(path) switch
        {
            ".csv" => "the sightlines, one row each (spreadsheet, R, skyscapeR); photo_files and photo_labels name each sightline's photos",
            ".geojson" => "the sightlines as GIS features (QGIS; imports back into AstroTool), with the site; photoFiles and photos name each sightline's photos",
            ".kml" => "the sightlines for Google Earth",
            _ => "data",
        };
    }

    /// <summary>The column dictionary for every CSV written: files in site folders share one entry ("sites/*/name").</summary>
    public static IReadOnlyList<(string File, IReadOnlyList<CsvDictionary.Entry> Columns)> Columns(IReadOnlyList<FieldBundle.DataFile> files)
    {
        var result = new List<(string, IReadOnlyList<CsvDictionary.Entry>)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var f in files.Where(f => f.Name.EndsWith(".csv", StringComparison.Ordinal)))
        {
            string key = f.Name.StartsWith(SitesFolder + "/", StringComparison.Ordinal) && f.Name != SitesCsv
                ? SitesFolder + "/*/" + f.Name[(f.Name.LastIndexOf('/') + 1)..] : f.Name;
            if (seen.Add(key)) result.Add((key, CsvDictionary.For(f.Text)));
        }
        return result;
    }

    // ---------------------------------------------------------------- reduction facts

    private static string Iso(DateTimeOffset t) => t.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", Inv);

    private const string DeltaTUse = "ΔT (TT − UT) does not enter the reduction of a sightline to declination, which is geometric (azimuth, " +
        "apparent altitude, refraction, latitude). It enters wherever a body's place was computed for a time: a Sun sight that corrected a " +
        "heading or oriented an instrument, and any comparison with the Sun, Moon or stars. The model in force when a Sun sight was taken " +
        "is not stored with the sightline; the values below show how far the models differ at the sightlines' dates.";

    private const string PersonalData = "This bundle holds only what was recorded in the app: the sightlines (times, positions, readings, notes), " +
        "the sites (names, positions, notes, horizons) and the photos, unchanged, with whatever EXIF data the camera wrote (time, and position when " +
        "it recorded one). For readings taken with the phone's sensors the method record names the phone's maker and model (the instrument " +
        "column). Nothing else about the observer or the device (no account, no device identifier) is added. Check the notes and photos before " +
        "publishing.";

    private static IEnumerable<(string Model, double First, double Last, double Sigma)> DeltaTValues(Input input)
    {
        if (input.Sightlines.Count == 0) yield break;
        double first = input.Sightlines.Min(m => m.Ut), last = input.Sightlines.Max(m => m.Ut);
        foreach (var model in new[] { input.DeltaT }.Concat(Enum.GetValues<DeltaTModel>().Where(x => x != input.DeltaT)))
            yield return (DeltaT.Name(model), DeltaT.Seconds(model, first), DeltaT.Seconds(model, last), DeltaT.SigmaSeconds(model, last));
    }

    private static IEnumerable<(double P, double T, int Count)> Atmospheres(Input input) =>
        input.Sightlines.GroupBy(m => (P: Math.Round(m.PressureHPa), T: Math.Round(m.TemperatureC)))
            .OrderByDescending(g => g.Count()).Select(g => (g.Key.P, g.Key.T, g.Count()));

    private static readonly (string Key, string Text)[] Conventions =
    {
        ("azimuth", "degrees from true (geographic) north, clockwise: east 90°, south 180°"),
        ("altitude", "apparent altitude in degrees: as seen, with refraction, of the horizon point"),
        ("declination", "of date: relative to the equator at the time of the sightline (no precession applied), of the horizon point with refraction removed and no parallax"),
        ("positions", "latitude and longitude in decimal degrees, WGS84 (+ north, + east); the app takes typed positions to be WGS84 too"),
        ("heights", "metres above sea level (EGM2008 geoid when a phone converted a GPS height, Android 14 and later; an older phone's GPS height may be ellipsoidal)"),
        ("times", "UT; dates before 15 Oct 1582 are Julian calendar dates; astronomical year numbering (year 0 = 1 BCE)"),
        ("numbers", "decimal point, no thousands separator, ASCII minus; text in UTF-8 without a byte-order mark"),
    };

    private static string Citation(Input input) =>
        $"AstroTool{(input.AppVersion is { Length: > 0 } v ? " " + v : "")} [software]. Author(s), year and URL or DOI: to be completed by the author.";

    // ---------------------------------------------------------------- metadata.json

    private static readonly JsonSerializerOptions Out = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static string Metadata(Input input, IReadOnlyList<DepositSite> sites, IReadOnlyList<FieldBundle.DataFile> files,
        List<(string Path, string What)> described, int packed, IReadOnlyList<string> missing)
    {
        var list = input.Sightlines;
        var dt = new JsonArray();
        foreach (var (model, first, last, sigma) in DeltaTValues(input))
            dt.Add(new JsonObject { ["model"] = model, ["atFirstSightlineSeconds"] = Math.Round(first, 2), ["atLastSightlineSeconds"] = Math.Round(last, 2), ["sigmaSeconds"] = Math.Round(sigma, 2) });
        var atm = new JsonArray();
        foreach (var (p, t, n) in Atmospheres(input)) atm.Add(new JsonObject { ["pressureHPa"] = p, ["temperatureC"] = t, ["sightlines"] = n });
        var conv = new JsonObject();
        foreach (var (k, t) in Conventions) conv[k] = t;
        var fileArr = new JsonArray();
        foreach (var (path, what) in described) fileArr.Add(new JsonObject { ["path"] = path, ["description"] = what });
        var cols = new JsonObject();
        foreach (var (file, entries) in Columns(files))
        {
            var arr = new JsonArray();
            foreach (var e in entries) arr.Add(new JsonObject { ["name"] = e.Column, ["unit"] = e.Unit, ["meaning"] = e.Meaning });
            cols[file] = arr;
        }
        var siteArr = new JsonArray();
        foreach (var s in sites)
            siteArr.Add(new JsonObject
            {
                ["name"] = s.Name, ["latitudeDeg"] = s.LatitudeDeg, ["longitudeDeg"] = s.LongitudeDeg, ["heightM"] = s.HeightM,
                ["datum"] = SightlineMethods.Wgs84, ["timeZone"] = s.TimeZoneId, ["notes"] = s.Notes, ["positionAccuracyM"] = s.PositionAccuracyM,
                ["savedSite"] = s.Saved != null, ["folder"] = s.Folder, ["sightlines"] = s.Sightlines.Count,
                ["horizon"] = HorizonText(s), ["horizonSource"] = s.Horizon?.Source,
            });
        var root = new JsonObject
        {
            ["format"] = Format,
            ["title"] = input.Title,
            ["kind"] = input.Kind,
            ["surveySet"] = input.SurveySet,
            ["app"] = new JsonObject { ["name"] = "AstroTool", ["version"] = input.AppVersion ?? "not known" },
            ["exportedUtc"] = Iso(input.ExportedUtc),
            ["sightlines"] = new JsonObject
            {
                ["count"] = list.Count,
                ["firstUt"] = list.Count > 0 ? new SkyTime(list.Min(m => m.Ut)).ToString() : null,
                ["lastUt"] = list.Count > 0 ? new SkyTime(list.Max(m => m.Ut)).ToString() : null,
                ["recordedWithVersions"] = new JsonArray(list.Select(m => m.Method?.AppVersion).Where(v => v != null).Distinct().OrderBy(v => v, StringComparer.Ordinal).Select(v => (JsonNode?)JsonValue.Create(v)).ToArray()),
            },
            ["conventions"] = conv,
            ["ephemeris"] = Ephemeris,
            ["deltaT"] = new JsonObject { ["modelInForceAtExport"] = DeltaT.Name(input.DeltaT), ["use"] = DeltaTUse, ["values"] = dt },
            ["refraction"] = new JsonObject { ["model"] = Refraction, ["atmospheres"] = atm },
            ["sites"] = siteArr,
            ["photos"] = new JsonObject { ["packed"] = packed, ["missing"] = missing.Count },
            ["files"] = fileArr,
            ["csvColumns"] = cols,
            ["personalData"] = PersonalData,
            ["licence"] = Licence,
            ["citation"] = Citation(input),
            ["checksums"] = ChecksumFile + ": SHA-256 of every other file (sha256sum -c " + ChecksumFile + ")",
        };
        return root.ToJsonString(Out) + "\n";
    }

    // ---------------------------------------------------------------- README.md

    private static string Readme(Input input, IReadOnlyList<DepositSite> sites, IReadOnlyList<FieldBundle.DataFile> files,
        List<(string Path, string What)> described, int packed, IReadOnlyList<string> missing)
    {
        var list = input.Sightlines;
        var sb = new StringBuilder();
        sb.Append("# ").Append(Md(input.Title)).Append("\n\n");
        sb.Append("Exported from AstroTool ").Append(input.AppVersion ?? "(version not known)").Append(" on ")
          .Append(input.ExportedUtc.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", Inv)).Append(" UTC: ")
          .Append(input.SurveySet != null ? $"survey set \"{Md(input.SurveySet)}\", " : "")
          .Append(list.Count.ToString(Inv)).Append(list.Count == 1 ? " sightline" : " sightlines").Append(" at ")
          .Append(sites.Count.ToString(Inv)).Append(sites.Count == 1 ? " site" : " sites");
        if (list.Count > 0)
        {
            string first = new SkyTime(list.Min(m => m.Ut)).ToString(), last = new SkyTime(list.Max(m => m.Ut)).ToString();
            sb.Append(", ").Append(first == last ? first : first + " to " + last).Append(" (UT)");
        }
        sb.Append(".\n\n");

        sb.Append("## Files\n\n");
        foreach (var (path, what) in described) sb.Append("- `").Append(path).Append("`: ").Append(Md(what)).Append('\n');

        sb.Append("\n## Conventions\n\n");
        foreach (var (k, t) in Conventions) sb.Append("- ").Append(char.ToUpperInvariant(k[0])).Append(k[1..]).Append(": ").Append(Md(t)).Append(".\n");

        sb.Append("\n## Reduction\n\n");
        sb.Append("- Ephemeris: ").Append(Md(Ephemeris)).Append(".\n");
        sb.Append("- ΔT model in force at export: ").Append(Md(DeltaT.Name(input.DeltaT))).Append(". ").Append(Md(DeltaTUse)).Append('\n');
        foreach (var (model, first, last, sigma) in DeltaTValues(input))
            sb.Append("  - ").Append(Md(model)).Append(": ΔT = ").Append(first.ToString("0.0", Inv)).Append(" s at the first sightline, ")
              .Append(last.ToString("0.0", Inv)).Append(" s at the last (± ").Append(sigma.ToString("0.0", Inv)).Append(" s).\n");
        sb.Append("- Refraction: ").Append(Md(Refraction)).Append(". Atmospheres used: ")
          .Append(string.Join("; ", Atmospheres(input).Select(a => $"{a.P.ToString("0", Inv)} hPa, {a.T.ToString("0", Inv)} °C ({a.Count.ToString(Inv)} sightline{(a.Count == 1 ? "" : "s")})")))
          .Append(list.Count == 0 ? "none" : "").Append(".\n");
        sb.Append("- Declination range: the extremes of the nine combinations of azimuth and apparent altitude at their value and at ± their stated uncertainty.\n");
        sb.Append("- How each sightline was measured (instrument, magnetic declination and its source, datum, horizon loaded, version) is in its method columns; `")
          .Append(MethodsFile).Append("` says it in prose.\n");

        sb.Append("\n## Sites and horizons\n\n");
        sb.Append("Each sightline belongs to the saved site within 15 m of it; sightlines with none are grouped within 15 m of the first of them, and that sightline's position stands for the group (no horizon). ")
          .Append("The horizon files are the site's horizon as saved in the app at export; the `horizon_source` column of each sightline says what was loaded when it was measured.\n\n");
        foreach (var s in sites)
        {
            sb.Append("- ").Append(Md(s.Name)).Append(" (").Append(s.LatitudeDeg.ToString("0.######", Inv)).Append(", ")
              .Append(s.LongitudeDeg.ToString("0.######", Inv)).Append(", ").Append(s.HeightM.ToString("0.#", Inv)).Append(" m; ")
              .Append(s.Sightlines.Count.ToString(Inv)).Append(s.Sightlines.Count == 1 ? " sightline" : " sightlines").Append("): ")
              .Append(Md(HorizonText(s))).Append(s.Horizon != null ? " in `" + s.Folder + "/`" : "").Append('\n');
            if (s.Horizon?.Source is { } src) sb.Append("  - Horizon source: ").Append(Md(src)).Append('\n');
        }

        sb.Append("\n## Columns\n");
        foreach (var (file, entries) in Columns(files))
        {
            sb.Append("\n### `").Append(file).Append("`\n\n| column | unit | meaning |\n|---|---|---|\n");
            foreach (var e in entries) sb.Append("| `").Append(e.Column).Append("` | ").Append(Md(e.Unit)).Append(" | ").Append(Md(e.Meaning)).Append(" |\n");
        }

        sb.Append("\n## Personal data\n\n").Append(Md(PersonalData)).Append('\n');
        if (missing.Count > 0) sb.Append("\n").Append(missing.Count.ToString(Inv)).Append(" photo file(s) named in the data were not on the device: see photos-missing.txt.\n");
        sb.Append("\n## Licence\n\n").Append(Licence).Append("\n\n");
        sb.Append("## Citation\n\nSoftware: ").Append(Md(Citation(input))).Append("\n\n");
        sb.Append("## Checking the files\n\n`").Append(ChecksumFile).Append("` holds the SHA-256 of every other file. After unzipping: `sha256sum -c ")
          .Append(ChecksumFile).Append("` (Linux, macOS with coreutils) or `shasum -a 256 -c ").Append(ChecksumFile).Append("` (macOS).\n");
        return sb.ToString();
    }

    // Markdown: a "|" would break a table row, a line break the list item.
    private static string Md(string s) => s.Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
}
