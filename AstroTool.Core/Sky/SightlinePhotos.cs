using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace AstroTool.Core.Sky;

/// <summary>
/// A photo kept with a sightline (field guides ask for one looking each way along the line). The picture itself is a
/// file in the app's own photo folder, named <see cref="File"/>; this record is what the field log saves. Times and
/// positions say where they came from: the photo's own EXIF data, or the phone's clock and the sightline's site.
/// </summary>
public sealed record SightlinePhoto
{
    /// <summary>The file name in the app's photo folder (<see cref="SightlinePhotos.IsOwnFileName"/>), never a path.</summary>
    public string File { get; init; } = "";
    /// <summary>"looking along the line", "looking back", "the feature" or the user's own words.</summary>
    public string Label { get; init; } = "";
    /// <summary>When it was added to the sightline.</summary>
    public DateTimeOffset AddedUtc { get; init; }
    /// <summary>When the picture was taken, in UTC, if known (<see cref="TimeSource"/> says how).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public DateTimeOffset? TakenUtc { get; init; }
    /// <summary>The camera's local clock from EXIF, kept as written when no offset from UTC was stored with it.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public DateTime? TakenLocal { get; init; }
    /// <summary><see cref="SightlinePhotos.TimeExif"/>, <see cref="SightlinePhotos.TimeExifLocal"/>,
    /// <see cref="SightlinePhotos.TimeCapture"/> or <see cref="SightlinePhotos.TimeUnknown"/>.</summary>
    public string TimeSource { get; init; } = SightlinePhotos.TimeUnknown;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? LatitudeDeg { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? LongitudeDeg { get; init; }
    /// <summary><see cref="SightlinePhotos.PositionExif"/>, <see cref="SightlinePhotos.PositionSite"/> or
    /// <see cref="SightlinePhotos.PositionUnknown"/>.</summary>
    public string PositionSource { get; init; } = SightlinePhotos.PositionUnknown;
    /// <summary>"camera" (taken from the app) or "picked" (an image already on the device).</summary>
    public string Origin { get; init; } = SightlinePhotos.Picked;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Width { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Height { get; init; }
    public long Bytes { get; init; }
}

/// <summary>A photo whose sightline was deleted while the photo was kept: listed until the user clears it.</summary>
public sealed record OrphanPhoto(SightlinePhoto Photo, string FromSightline, DateTimeOffset OrphanedUtc);

/// <summary>Names, records, export columns and the safe file handling for <see cref="SightlinePhoto"/>.</summary>
public static class SightlinePhotos
{
    public const string Camera = "camera", Picked = "picked";
    public const string TimeExif = "photo EXIF (with its UTC offset)";
    public const string TimeExifLocal = "photo EXIF (camera's local clock, offset not recorded)";
    public const string TimeCapture = "phone clock when taken in the app";
    public const string TimeUnknown = "not recorded";
    public const string PositionExif = "photo EXIF GPS";
    public const string PositionSite = "the sightline's site";
    public const string PositionUnknown = "not recorded";

    /// <summary>The photo folder's name inside the app's data folder, and inside an export bundle.</summary>
    public const string Folder = "photos";

    /// <summary>The largest picture kept (bytes); the camera's picture is scaled to <see cref="MaxSidePx"/> first.</summary>
    public const long MaxBytes = 25L * 1024 * 1024;
    public const int MaxSidePx = 2048;
    public const int JpegQuality = 85;

    /// <summary>Labels offered first; the user may write their own.</summary>
    public static readonly IReadOnlyList<string> Labels = new[] { "looking along the line", "looking back", "the feature" };

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly DateTime J2000 = new(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// A sightline's key for its photo names, from its time and azimuth (what <see cref="FieldData.SameSighting"/> calls
    /// the same sighting): "sl-20261218t140312-a123456" (UT to the second, azimuth in thousandths of a degree). Times
    /// outside years 1–9999 use the Julian date in seconds: "sl-jd211234567890-a123456".
    /// </summary>
    public static string Key(Measurement m)
    {
        string when;
        double days = m.Ut;
        if (double.IsFinite(days) && days > -730000 && days < 2900000)
            when = J2000.AddSeconds(Math.Round(days * 86400)).ToString("yyyyMMdd'T'HHmmss", Inv).ToLowerInvariant();
        else
            when = "jd" + Math.Round((days + AstroCalendar.J2000) * 86400).ToString("0", Inv).Replace("-", "m");
        long az = double.IsFinite(m.AzimuthDeg) ? (long)Math.Round(((m.AzimuthDeg % 360) + 360) % 360 * 1000) % 360000 : 0;
        return "sl-" + when + "-a" + az.ToString("000000", Inv);
    }

    private static readonly Regex OwnName = new(@"^sl-[a-z0-9]{1,24}-a[0-9]{6}-[0-9]{1,4}\.(jpg|png|webp)$", RegexOptions.CultureInvariant);

    /// <summary>True only for a name this app gives its photos (no folders, no dots but the extension's): the only
    /// names ever read or deleted in the photo folder.</summary>
    public static bool IsOwnFileName(string? name) => name is { Length: <= 64 } && OwnName.IsMatch(name);

    /// <summary>"{key}-{n}.{ext}" with n one more than any number already used with that key, in the photo folder or
    /// on the sightline, so a name is never reused (a kept photo of a deleted sightline keeps its file).</summary>
    public static string NewFileName(Measurement m, string extension, IEnumerable<string> namesInFolder)
    {
        if (!ImageFactsReader.Kinds.ContainsKey(extension)) throw new ArgumentException("Not a photo kind: " + extension, nameof(extension));
        string key = Key(m);
        int max = 0;
        foreach (var n in namesInFolder.Concat(m.Photos?.Select(p => p.File) ?? Enumerable.Empty<string>()))
        {
            if (!n.StartsWith(key + "-", StringComparison.Ordinal)) continue;
            var rest = n[(key.Length + 1)..];
            int dot = rest.IndexOf('.');
            if (dot > 0 && int.TryParse(rest.AsSpan(0, dot), NumberStyles.None, Inv, out int k)) max = Math.Max(max, k);
        }
        return key + "-" + (max + 1).ToString("00", Inv) + "." + extension;
    }

    /// <summary>The record for a new photo: EXIF time and GPS when the picture has them; otherwise, for a picture taken
    /// in the app, the phone's clock then and the sightline's site. A picked picture without EXIF says "not recorded".</summary>
    public static SightlinePhoto Describe(string file, string label, ImageFacts facts, long bytes, bool fromCamera,
        DateTimeOffset nowUtc, Measurement m)
    {
        var p = new SightlinePhoto
        {
            File = file, Label = CleanLabel(label), AddedUtc = nowUtc.ToUniversalTime(), Origin = fromCamera ? Camera : Picked,
            Width = facts.Width, Height = facts.Height, Bytes = bytes,
        };
        if (facts.TakenUtc is { } utc) p = p with { TakenUtc = utc, TimeSource = TimeExif };
        else if (fromCamera) p = p with { TakenUtc = nowUtc.ToUniversalTime(), TakenLocal = facts.TakenLocal, TimeSource = TimeCapture };
        else if (facts.TakenLocal is { } local) p = p with { TakenLocal = local, TimeSource = TimeExifLocal };

        if (facts.LatitudeDeg is { } lat && facts.LongitudeDeg is { } lon) p = p with { LatitudeDeg = lat, LongitudeDeg = lon, PositionSource = PositionExif };
        else if (fromCamera) p = p with { LatitudeDeg = m.LatitudeDeg, LongitudeDeg = m.LongitudeDeg, PositionSource = PositionSite };
        return p;
    }

    /// <summary>A label on one line, at most 80 characters; empty becomes "photo".</summary>
    public static string CleanLabel(string? label)
    {
        var s = string.Join(" ", (label ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (s.Length > 80) s = s[..80].TrimEnd();
        return s.Length == 0 ? "photo" : s;
    }

    /// <summary>The sightline with one more photo (one with the same file name is replaced, not doubled).</summary>
    public static Measurement Attach(Measurement m, SightlinePhoto p) =>
        m with { Photos = (m.Photos ?? Array.Empty<SightlinePhoto>()).Where(x => x.File != p.File).Append(p).ToList() };

    /// <summary>The sightline without the photo of that file name; with no photos left, none recorded (null), as before.</summary>
    public static Measurement Detach(Measurement m, string file)
    {
        var left = (m.Photos ?? Array.Empty<SightlinePhoto>()).Where(x => x.File != file).ToList();
        return m with { Photos = left.Count == 0 ? null : left };
    }

    /// <summary>The kept photos of a deleted sightline, for the orphaned list.</summary>
    public static IEnumerable<OrphanPhoto> Orphans(Measurement m, DateTimeOffset nowUtc) =>
        (m.Photos ?? Array.Empty<SightlinePhoto>()).Select(p => new OrphanPhoto(p, FieldData.Title(m) + " · " + new SkyTime(m.Ut) + " UT", nowUtc.ToUniversalTime()));

    /// <summary>Every photo of the sightlines, once each, in log order.</summary>
    public static IReadOnlyList<SightlinePhoto> All(IEnumerable<Measurement> list)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var all = new List<SightlinePhoto>();
        foreach (var m in list)
            foreach (var p in m.Photos ?? Array.Empty<SightlinePhoto>())
                if (IsOwnFileName(p.File) && seen.Add(p.File)) all.Add(p);
        return all;
    }

    // ---------------------------------------------------------------- export columns

    /// <summary>Path of a photo inside an export bundle: "photos/{file}".</summary>
    public static string BundlePath(SightlinePhoto p) => Folder + "/" + p.File;

    /// <summary>CSV columns added after all the others in a bundle's CSV.</summary>
    public static readonly string[] CsvColumns = { "photo_files", "photo_labels" };

    /// <summary>The bundle paths and labels, each list joined with "; " (a ";" inside a label becomes ",").</summary>
    public static string[] CsvCells(Measurement m)
    {
        var ps = m.Photos ?? Array.Empty<SightlinePhoto>();
        return new[]
        {
            string.Join("; ", ps.Select(BundlePath)),
            string.Join("; ", ps.Select(p => p.Label.Replace(';', ','))),
        };
    }

    private static readonly JsonSerializerOptions Out = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>
    /// A field-data GeoJSON (<see cref="FieldData.ToGeoJson"/>, sightline features in the order of <paramref name="list"/>)
    /// with <c>photoFiles</c> ("photos/a.jpg; photos/b.jpg") and <c>photos</c> (file, label, takenUtc, timeSource, latitude,
    /// longitude, positionSource) added after each sightline's other properties.
    /// </summary>
    public static string AddToGeoJson(string geoJson, IReadOnlyList<Measurement> list)
    {
        var root = JsonNode.Parse(geoJson)!.AsObject();
        int k = 0;
        foreach (var f in root["features"]!.AsArray())
        {
            var props = f!["properties"]!.AsObject();
            if ((string?)props["kind"] != "sightline") continue;
            var ps = list[k++].Photos ?? Array.Empty<SightlinePhoto>();
            props["photoFiles"] = string.Join("; ", ps.Select(BundlePath));
            var arr = new JsonArray();
            foreach (var p in ps)
                arr.Add(new JsonObject
                {
                    ["file"] = BundlePath(p),
                    ["label"] = p.Label,
                    ["takenUtc"] = p.TakenUtc is { } t ? t.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", Inv) : null,
                    ["takenLocal"] = p.TakenUtc is null && p.TakenLocal is { } l ? l.ToString("yyyy-MM-dd'T'HH:mm:ss", Inv) : null,
                    ["timeSource"] = p.TimeSource,
                    ["latitudeDeg"] = p.LatitudeDeg,
                    ["longitudeDeg"] = p.LongitudeDeg,
                    ["positionSource"] = p.PositionSource,
                });
            props["photos"] = arr;
        }
        return root.ToJsonString(Out);
    }

    // ---------------------------------------------------------------- the app's own photo folder

    /// <summary>
    /// The full path of an own photo in <paramref name="folder"/> (a full path), or null when the name is not one this
    /// app gives (<see cref="IsOwnFileName"/>) or would resolve outside the folder.
    /// </summary>
    public static string? OwnPath(string folder, string name)
    {
        if (!IsOwnFileName(name) || string.IsNullOrWhiteSpace(folder) || !Path.IsPathRooted(folder)) return null;
        string dir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        string full = Path.GetFullPath(Path.Combine(dir, name));
        var cmp = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return string.Equals(Path.GetDirectoryName(full), dir, cmp) ? full : null;
    }

    /// <summary>Save a new photo's bytes under its own name; never overwrites (an existing file of that name, a
    /// directory or a link is refused). Written to a temporary name first, then moved into place. Returns the path.</summary>
    public static string SaveNew(string folder, string name, byte[] bytes)
    {
        string path = OwnPath(folder, name) ?? throw new ArgumentException("Not a photo name of this app: " + name, nameof(name));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (System.IO.File.Exists(path) || Directory.Exists(path)) throw new IOException("A file of that name is already there: " + name);
        string temp = path + ".tmp";
        if (Directory.Exists(temp) || (System.IO.File.Exists(temp) && new FileInfo(temp).Attributes.HasFlag(FileAttributes.ReparsePoint)))
            throw new IOException("The temporary name is taken: " + temp);
        AstroTool.Core.Services.DurableFile.WriteAllBytes(temp, bytes); // flushed: never an empty photo after a power cut
        System.IO.File.Move(temp, path, overwrite: false);
        return path;
    }

    /// <summary>
    /// Delete the app's own copy of a photo: only a regular file with an own name directly inside
    /// <paramref name="folder"/>; a link or a directory is left alone. True when it was deleted, false when it was not
    /// there or not ours to delete.
    /// </summary>
    public static bool DeleteOwnCopy(string folder, string name)
    {
        if (OwnPath(folder, name) is not { } path) return false;
        if (!System.IO.File.Exists(path)) return false;
        var info = new FileInfo(path);
        if (info.Attributes.HasFlag(FileAttributes.ReparsePoint) || info.Attributes.HasFlag(FileAttributes.Directory)) return false;
        System.IO.File.Delete(path);
        return true;
    }
}
