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
    /// <summary>Copies the app kept aside (set-aside files, unreadable site files).</summary>
    public int KeptCopies { get; init; }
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
    /// <summary>An opaque identity of the device it was made on (a hash, not the hardware id), so a restore can tell the
    /// same device from another of the same model (review 2 #2); "" in backups made before it was kept.</summary>
    public string DeviceId { get; init; } = "";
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

    /// <summary>Where the stored text of a field-log key that did not read on the phone is kept (review 2 #1): its own
    /// member, which a restore never parses and leaves out (it stays in the backup file).</summary>
    public const string UnreadableDir = "unreadable/";
    public static string UnreadablePath(string key) => UnreadableDir + key + ".txt";

    /// <summary>Member kinds in the manifest.</summary>
    public const string KindData = "data", KindPhoto = "photo", KindReadable = "readable", KindReadme = "readme", KindUnreadable = "unreadable", KindKept = "kept";

    /// <summary>The notes a backup made before review 2 #1 carries when a field-log member is the unreadable text as stored
    /// (the reader then restores everything else).</summary>
    public static readonly IReadOnlyDictionary<string, string> UnreadableNotes = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [BackupKeys.Measurements] = "The field log as saved could not be read as sightlines: it is kept exactly as saved, without readable copies.",
        [BackupKeys.SurveySets] = "The survey sets as saved could not be read: they are kept exactly as saved.",
        [BackupKeys.Orphans] = "The list of kept photos of deleted sightlines could not be read: it is kept exactly as saved.",
    };

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Who wrote the backup: app version, a short device description, the time, and the observer's site for
    /// the readable GeoJSON (null: none).</summary>
    public sealed record Info(string AppVersion, string Device, DateTimeOffset CreatedUtc, FieldSite? Site = null, double LineLengthM = 5000, string DeviceId = "");

    /// <summary>The settings file inside the backup.</summary>
    public sealed record SettingsFile(int Format, IReadOnlyList<PrefValue> Settings);

    /// <summary>The backup's size at most: photos stored as they are, text uncompressed, plus ZIP headers.</summary>
    public static long Estimate(BackupSnapshot s)
    {
        long text = new[] { s.MeasurementsJson, s.SurveySetsJson, s.OrphansJson }.Concat(s.UnreadableStored.Values).Sum(t => t == null ? 0 : 3L * t.Length)
            + s.Settings.Sum(p => 3L * p.Value.Length + 200) + 64L * 1024;
        long photos = s.PhotoFiles.Sum(f => SightlinePhotos.OwnPath(s.PhotoFolder, f) is { } p && File.Exists(p) ? new FileInfo(p).Length + 300 : 0)
            + s.Kept.Sum(k => k.Bytes + 300);
        // The readable copies are about as large as the stored log again, twice over.
        long readable = 4L * (s.MeasurementsJson?.Length ?? 0);
        return text + photos + readable + 64L * 1024;
    }

    /// <summary>Null when a backup of that size may be written, else the reason it is refused.</summary>
    public static string? Check(long estimatedBytes, long maxBytes = MaxBytes) => estimatedBytes <= maxBytes ? null
        : $"The backup would be about {Mb(estimatedBytes)} MB, more than the {Mb(maxBytes)} MB a backup file may be. " +
          "Export the field log with its photos in parts (by survey set) from Tools › Field log, and tell the developer.";

    public static string Mb(long b) => (b / (1024.0 * 1024.0)).ToString(b < 10L * 1024 * 1024 ? "0.0" : "0", Inv);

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
            KeptCopies = s.Kept.Count,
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
        var notes = new List<string>(snap.Notes);
        var log = snap.Measurements();
        var orphans = snap.OrphanList();
        if (log == null) notes.Add(UnreadableNotes[BackupKeys.Measurements]);
        if (snap.SurveySetsJson != null && snap.SurveyBook() == null) notes.Add(UnreadableNotes[BackupKeys.SurveySets]);
        if (snap.OrphansJson != null && orphans == null) notes.Add(UnreadableNotes[BackupKeys.Orphans]);
        foreach (var key in snap.UnreadableStored.Keys)
        {
            string held = key switch
            {
                BackupKeys.Measurements => $"the {(log?.Count ?? 0).ToString(Inv)} sightlines the app showed",
                BackupKeys.SurveySets => $"the {(snap.SurveyBook()?.Sets.Count ?? 0).ToString(Inv)} survey sets the app showed",
                _ => $"the {(orphans?.Count ?? 0).ToString(Inv)} kept photos the app listed",
            };
            notes.Add($"{BackupSnapshot.What(key)} as stored on the phone could not be read. The backup holds {held} (its previous saved copy, " +
                      $"or nothing if there was none) and, apart, the stored text as it was ({UnreadablePath(key)}); a restore leaves that text out.");
        }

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
            foreach (var (key, raw) in snap.UnreadableStored) Text(UnreadablePath(key), KindUnreadable, raw);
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

            // Copies the app kept aside, byte for byte (review 2 #5).
            int keptWritten = 0;
            foreach (var k in snap.Kept)
            {
                FileStream src;
                try { src = new FileStream(k.Path, FileMode.Open, FileAccess.Read, FileShare.Read); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    notes.Add($"The kept copy {k.Name} could not be read ({e.Message}) and is not in the backup.");
                    continue;
                }
                using (src)
                {
                    var when = File.GetLastWriteTimeUtc(k.Path);
                    members.Add(Entry(zip, KeptCopies.ZipPath(k.Folder, k.Name), KindKept, CompressionLevel.Optimal,
                        when.Year is > 1980 and < 2107 ? new DateTimeOffset(when) : null, s => src.CopyTo(s)));
                }
                keptWritten++;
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
                DeviceId = info.DeviceId,
                Counts = Count(snap) with { KeptCopies = keptWritten },
                MissingPhotos = missing.Distinct(StringComparer.Ordinal).ToList(),
                UnreadableSettings = snap.Unreadable,
                Notes = notes,
            };
            Text(ReadmePath, KindReadme, Readme(manifest with { Members = members.ToList() }));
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
        foreach (var mem in m.Members.Where(x => x.Kind == KindUnreadable))
            sb.Append("  ").Append(mem.Path).Append(": stored text that could not be read on the phone (not restored; see the note below)\n");
        if (c.KeptCopies > 0)
            sb.Append("  ").Append(KeptCopies.ZipDir).Append(": ").Append(c.KeptCopies.ToString(Inv))
              .Append(" copies the app kept aside (replaced horizon surveys, stored values or site files that could not be read), as they were\n");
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
