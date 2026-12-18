using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Services;

/// <summary>One file in a backup: where it is in the ZIP, what it is, its size and SHA-256 (lower-case hex).</summary>
public sealed record BackupMember(string Path, string Kind, long Bytes, string Sha256);

/// <summary>What a backup holds, counted when it was written.</summary>
public sealed record BackupCounts
{
    public int Sightlines { get; init; }
    public int SurveySets { get; init; }
    public int Photos { get; init; }
    public int OrphanPhotos { get; init; }
    public int Sites { get; init; }
    public int MyLines { get; init; }
    public int Instruments { get; init; }
    public int Settings { get; init; }
    /// <summary>Horizons saved per position for places that are not saved sites.</summary>
    public int PlaceHorizons { get; init; }
}

/// <summary>The backup's <c>manifest.json</c>: written last, it lists every other member with its SHA-256.</summary>
public sealed record BackupManifest
{
    public const string FormatName = "astrotool-backup";
    public const int CurrentVersion = 1;

    public string Format { get; init; } = FormatName;
    public int FormatVersion { get; init; } = CurrentVersion;
    public string AppVersion { get; init; } = "";
    public DateTimeOffset CreatedUtc { get; init; }
    public string Device { get; init; } = "";
    public BackupCounts Counts { get; init; } = new();
    public IReadOnlyList<BackupMember> Members { get; init; } = Array.Empty<BackupMember>();
    /// <summary>Photos the data names whose files were not on the device.</summary>
    public IReadOnlyList<string> MissingPhotos { get; init; } = Array.Empty<string>();
    /// <summary>Settings that could not be read and are not in the backup.</summary>
    public IReadOnlyList<string> UnreadableSettings { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Notes { get; init; } = Array.Empty<string>();
}

/// <summary>
/// Writes the full backup ZIP (DECISIONS.md 2026-12-18 "Full backup"): the field log, survey sets and orphaned-photo
/// list as stored, the saved sites, every other setting, the photos, readable CSV and GeoJSON copies of the field log,
/// a README, and <c>manifest.json</c> last with the SHA-256 of every member. Streamed: each photo is read once, straight
/// into the ZIP.
/// </summary>
public static class BackupWriter
{
    /// <summary>The largest backup written (bytes): about the most a phone's share sheet, a cloud drive app or a USB copy
    /// handles without trouble, and far above a field season's photos at 2048 px.</summary>
    public const long MaxBytes = 1024L * 1024 * 1024;

    public const string ManifestPath = "manifest.json", ReadmePath = "README.txt";
    public const string MeasurementsPath = "data/measurements.v1.json", SurveySetsPath = "data/surveysets.v1.json",
        OrphansPath = "data/photoorphans.v1.json", SitesPath = "data/sites.v1.json", SettingsPath = "data/settings.json",
        CsvPath = "readable/field-data.csv", GeoJsonPath = "readable/field-data.geojson";
    public const string PhotoDir = SightlinePhotos.Folder + "/";

    /// <summary>Member kinds in the manifest.</summary>
    public const string KindData = "data", KindPhoto = "photo", KindReadable = "readable", KindReadme = "readme";

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Who wrote the backup: app version, a short device description, the time, and the observer's site for
    /// the readable GeoJSON (null: none).</summary>
    public sealed record Info(string AppVersion, string Device, DateTimeOffset CreatedUtc, FieldSite? Site = null, double LineLengthM = 5000);

    /// <summary>The settings file inside the backup.</summary>
    public sealed record SettingsFile(int Format, IReadOnlyList<PrefValue> Settings);

    /// <summary>The backup's size at most: photos stored as they are, text uncompressed, plus ZIP headers.</summary>
    public static long Estimate(BackupSnapshot s)
    {
        long text = new[] { s.MeasurementsJson, s.SurveySetsJson, s.OrphansJson }.Sum(t => t == null ? 0 : 3L * t.Length)
            + s.Settings.Sum(p => 3L * p.Value.Length + 200) + 64L * 1024;
        long photos = s.PhotoFiles.Sum(f => SightlinePhotos.OwnPath(s.PhotoFolder, f) is { } p && File.Exists(p) ? new FileInfo(p).Length + 300 : 0);
        // The readable copies are about as large as the stored log again, twice over.
        long readable = 4L * (s.MeasurementsJson?.Length ?? 0);
        return text + photos + readable + 64L * 1024;
    }

    /// <summary>Null when a backup of that size may be written, else the reason it is refused.</summary>
    public static string? Check(long estimatedBytes, long maxBytes = MaxBytes) => estimatedBytes <= maxBytes ? null
        : $"The backup would be about {Mb(estimatedBytes)} MB, more than the {Mb(maxBytes)} MB a backup file may be. " +
          "Export the field log with its photos in parts (by survey set) from Tools › Field log, and tell the developer.";

    internal static string Mb(long b) => (b / (1024.0 * 1024.0)).ToString(b < 10L * 1024 * 1024 ? "0.0" : "0", Inv);

    /// <summary>Count what a snapshot holds (also used for the restore preview).</summary>
    public static BackupCounts Count(BackupSnapshot s)
    {
        var sky = s.Settings.FirstOrDefault(p => p.Key == BackupKeys.SkyOptions);
        var (lines, instruments) = SkyLists(sky?.Value);
        return new BackupCounts
        {
            Sightlines = s.Measurements()?.Count ?? 0,
            SurveySets = s.SurveyBook()?.Sets.Count ?? 0,
            Photos = s.PhotoFiles.Count,
            OrphanPhotos = s.OrphanList()?.Count ?? 0,
            Sites = s.Sites.Sites.Count,
            MyLines = lines,
            Instruments = instruments,
            Settings = s.Settings.Count,
            PlaceHorizons = s.Settings.Count(p => p.Key.StartsWith("horizon.v1.", StringComparison.Ordinal)),
        };
    }

    internal static (int Lines, int Instruments) SkyLists(string? skyJson)
    {
        try
        {
            if (skyJson != null && JsonNode.Parse(skyJson) is JsonObject o)
                return ((o["userLines"] as JsonArray)?.Count ?? 0, (o["instruments"] as JsonArray)?.Count ?? 0);
        }
        catch (JsonException) { }
        return (0, 0);
    }

    /// <summary>Write the backup to <paramref name="output"/> (left open). Returns the manifest written into it.</summary>
    public static BackupManifest Write(Stream output, BackupSnapshot snap, Info info)
    {
        var members = new List<BackupMember>();
        var notes = new List<string>();
        var log = snap.Measurements();
        var orphans = snap.OrphanList();
        if (log == null) notes.Add("The field log as saved could not be read as sightlines: it is kept exactly as saved, without readable copies.");
        if (snap.SurveySetsJson != null && snap.SurveyBook() == null) notes.Add("The survey sets as saved could not be read: they are kept exactly as saved.");
        if (snap.OrphansJson != null && orphans == null) notes.Add("The list of kept photos of deleted sightlines could not be read: it is kept exactly as saved.");

        var named = (log ?? new()).SelectMany(m => m.Photos ?? Array.Empty<SightlinePhoto>()).Select(p => p.File)
            .Concat((orphans ?? new()).Select(o => o.Photo.File)).Distinct(StringComparer.Ordinal);
        var have = snap.PhotoFiles.ToHashSet(StringComparer.Ordinal);
        var missing = named.Where(f => !have.Contains(f)).OrderBy(f => f, StringComparer.Ordinal).ToList();

        using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true, Encoding.UTF8))
        {
            void Text(string path, string kind, string text) =>
                members.Add(Entry(zip, path, kind, CompressionLevel.Optimal, null, s => { var b = new UTF8Encoding(false).GetBytes(text); s.Write(b, 0, b.Length); }));

            if (snap.MeasurementsJson != null) Text(MeasurementsPath, KindData, snap.MeasurementsJson);
            if (snap.SurveySetsJson != null) Text(SurveySetsPath, KindData, snap.SurveySetsJson);
            if (snap.OrphansJson != null) Text(OrphansPath, KindData, snap.OrphansJson);
            Text(SitesPath, KindData, JsonSerializer.Serialize(snap.Sites, BackupSnapshot.JsonIndented));
            Text(SettingsPath, KindData, JsonSerializer.Serialize(new SettingsFile(1, snap.Settings), BackupSnapshot.JsonIndented));

            foreach (var f in snap.PhotoFiles)
            {
                string? path = SightlinePhotos.OwnPath(snap.PhotoFolder, f);
                if (path == null || !File.Exists(path)) { missing.Add(f); continue; }
                using var src = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                var when = File.GetLastWriteTimeUtc(path);
                members.Add(Entry(zip, PhotoDir + f, KindPhoto, CompressionLevel.NoCompression,
                    when.Year is > 1980 and < 2107 ? new DateTimeOffset(when) : null, s => src.CopyTo(s)));
            }

            if (log != null)
            {
                Text(CsvPath, KindReadable, Measurements.ToCsv(log, SightlinePhotos.CsvColumns, SightlinePhotos.CsvCells));
                Text(GeoJsonPath, KindReadable, SightlinePhotos.AddToGeoJson(FieldData.ToGeoJson(info.Site, log, info.LineLengthM, info.CreatedUtc), log));
            }

            var manifest = new BackupManifest
            {
                AppVersion = info.AppVersion,
                CreatedUtc = info.CreatedUtc,
                Device = info.Device,
                Counts = Count(snap),
                MissingPhotos = missing.Distinct(StringComparer.Ordinal).ToList(),
                UnreadableSettings = snap.Unreadable,
                Notes = notes,
            };
            Text(ReadmePath, KindReadme, Readme(manifest));
            manifest = manifest with { Members = members };
            Entry(zip, ManifestPath, "manifest", CompressionLevel.Optimal, null,
                s => { var b = new UTF8Encoding(false).GetBytes(JsonSerializer.Serialize(manifest, BackupSnapshot.JsonIndented)); s.Write(b, 0, b.Length); });
            return manifest;
        }
    }

    private static BackupMember Entry(ZipArchive zip, string path, string kind, CompressionLevel level, DateTimeOffset? when, Action<Stream> fill)
    {
        var e = zip.CreateEntry(path, level);
        if (when is { } t) e.LastWriteTime = t;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long n;
        using (var w = e.Open())
        using (var h = new HashingStream(w, hash))
        {
            fill(h);
            n = h.Written;
        }
        return new BackupMember(path, kind, n, Convert.ToHexStringLower(hash.GetHashAndReset()));
    }

    private static string Readme(BackupManifest m)
    {
        var c = m.Counts;
        var sb = new StringBuilder();
        sb.Append("AstroTool backup\n");
        sb.Append("Written ").Append(m.CreatedUtc.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", Inv)).Append(" UTC by AstroTool ")
          .Append(m.AppVersion).Append(" on ").Append(m.Device).Append(".\n\n");
        sb.Append("To restore: AstroTool › Settings › Backup › Restore from backup. Restoring adds what is missing and never\n")
          .Append("changes what is already on the phone, unless you choose Replace everything (which first saves a copy of the\n")
          .Append("phone's data).\n\n");
        sb.Append("Without the app:\n");
        sb.Append("  ").Append(CsvPath).Append(": the field log as a spreadsheet (").Append(c.Sightlines.ToString(Inv)).Append(" sightlines; UT times; photo_files names each sightline's photos)\n");
        sb.Append("  ").Append(GeoJsonPath).Append(": the same for GIS (QGIS and others)\n");
        sb.Append("  ").Append(PhotoDir).Append(": ").Append(c.Photos.ToString(Inv)).Append(" photos, named sl-<UT date and time>-a<azimuth in thousandths of a degree>-<number>\n\n");
        sb.Append("As the app keeps them (for restoring):\n");
        sb.Append("  ").Append(MeasurementsPath).Append(": the field log\n");
        sb.Append("  ").Append(SurveySetsPath).Append(": survey sets (").Append(c.SurveySets.ToString(Inv)).Append(")\n");
        sb.Append("  ").Append(OrphansPath).Append(": photos kept from deleted sightlines (").Append(c.OrphanPhotos.ToString(Inv)).Append(")\n");
        sb.Append("  ").Append(SitesPath).Append(": saved sites with their horizons (").Append(c.Sites.ToString(Inv)).Append(")\n");
        sb.Append("  ").Append(SettingsPath).Append(": every other setting (").Append(c.Settings.ToString(Inv)).Append("), with my lines (")
          .Append(c.MyLines.ToString(Inv)).Append(") and instruments (").Append(c.Instruments.ToString(Inv)).Append(") inside sky.options.v1\n");
        sb.Append("  ").Append(ManifestPath).Append(": what is here, with the SHA-256 of every file\n");
        if (m.MissingPhotos.Count > 0)
            sb.Append("\n").Append(m.MissingPhotos.Count.ToString(Inv)).Append(" photo(s) named in the data were not on the device: listed in manifest.json (missingPhotos).\n");
        foreach (var n in m.Notes) sb.Append("\nNote: ").Append(n).Append('\n');
        return sb.ToString();
    }

    /// <summary>Passes writes through, hashing and counting them.</summary>
    private sealed class HashingStream(Stream inner, IncrementalHash hash) : Stream
    {
        public long Written { get; private set; }
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => Written; set => throw new NotSupportedException(); }
        public override void Flush() => inner.Flush();
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));
        public override void Write(ReadOnlySpan<byte> buffer)
        {
            hash.AppendData(buffer);
            inner.Write(buffer);
            Written += buffer.Length;
        }
    }
}
