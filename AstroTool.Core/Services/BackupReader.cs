using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Services;

/// <summary>A photo taken out of a backup into the staging folder, its size and SHA-256 checked.</summary>
public sealed record StagedPhoto(string File, string Path, long Bytes, string Sha256);

/// <summary>A kept copy (<see cref="KeptCopies"/>) taken out of a backup into the staging folder, checked.</summary>
public sealed record StagedKept(string Folder, string Name, string Path, long Bytes, string Sha256);

/// <summary>
/// A backup read and checked: every member the manifest names was there with its size and SHA-256, the data read as
/// the app's own types, and the photos copied into a staging folder (deleted again by <see cref="Dispose"/>).
/// </summary>
public sealed class BackupContent : IDisposable
{
    public BackupManifest Manifest { get; init; } = new();
    public string? MeasurementsJson { get; init; }
    public string? SurveySetsJson { get; init; }
    public string? OrphansJson { get; init; }
    public List<Measurement> Measurements { get; init; } = new();
    public SurveyBook SurveyBook { get; init; } = new();
    public List<OrphanPhoto> Orphans { get; init; } = new();
    public SiteBook Sites { get; init; } = new();
    /// <summary>Settings this version of the app knows, with values that read as their kinds.</summary>
    public IReadOnlyList<PrefValue> Settings { get; init; } = Array.Empty<PrefValue>();
    /// <summary>Settings in the backup that are left out: unknown keys (from another version) or values that do not read.</summary>
    public IReadOnlyList<string> SkippedSettings { get; init; } = Array.Empty<string>();
    public IReadOnlyDictionary<string, StagedPhoto> Photos { get; init; } = new Dictionary<string, StagedPhoto>();
    /// <summary>Copies the phone kept aside (review 2 #5); empty from <see cref="BackupReader.Check"/>, which extracts nothing.</summary>
    public IReadOnlyList<StagedKept> Kept { get; init; } = Array.Empty<StagedKept>();
    /// <summary>Files in the ZIP the manifest does not name: never read.</summary>
    public IReadOnlyList<string> Extras { get; init; } = Array.Empty<string>();
    /// <summary>Field-log keys whose text could not be read on the phone the backup was made on: that text, never parsed
    /// and never restored (review 2 #1). Either its own member (<see cref="BackupWriter.UnreadableDir"/>, beside what the
    /// app held), or, in a backup made before that, the data member itself (then <see cref="MeasurementsJson"/> and so on
    /// are null for that key and a Replace keeps the phone's own).</summary>
    public IReadOnlyDictionary<string, string> UnreadableText { get; init; } = new Dictionary<string, string>();

    /// <summary>The backup's own text of a field-log key, or null.</summary>
    public string? FieldLogJson(string key) => key switch
    {
        BackupKeys.Measurements => MeasurementsJson,
        BackupKeys.SurveySets => SurveySetsJson,
        BackupKeys.Orphans => OrphansJson,
        _ => null,
    };

    /// <summary>The backup's data for that key did not read (a backup made before review 2 #1): restore leaves it out.</summary>
    public bool DataUnreadable(string key) => FieldLogJson(key) == null && UnreadableText.ContainsKey(key);
    public string StagingFolder { get; init; } = "";

    public void Dispose()
    {
        foreach (var path in Photos.Values.Select(p => p.Path).Concat(Kept.Select(k => k.Path)))
            try { if (File.Exists(path)) File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        try { if (Directory.Exists(StagingFolder) && !Directory.EnumerateFileSystemEntries(StagingFolder).Any()) Directory.Delete(StagingFolder); }
        catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}

/// <summary>
/// Reads a backup written by <see cref="BackupWriter"/>. Refuses (with <see cref="BackupException"/>, nothing kept) a
/// file that is not a ZIP, has no manifest or one of another format or a newer version, names a member that is not
/// there, is there twice, has another size or SHA-256, has a path the format does not use, or whose data does not
/// read. Files the manifest does not name are listed and never read. The one exception (review 2 #1): field-log text
/// the backup itself says could not be read on the phone it was made on is set apart (<see cref="BackupContent.UnreadableText"/>)
/// and everything else is restored.
/// </summary>
public static class BackupReader
{
    public const long MaxManifestBytes = 16L * 1024 * 1024, MaxDataBytes = 64L * 1024 * 1024, MaxPhotoBytes = 64L * 1024 * 1024;

    private static readonly string[] DataPaths = new[]
    {
        BackupWriter.MeasurementsPath, BackupWriter.SurveySetsPath, BackupWriter.OrphansPath, BackupWriter.SitesPath,
        BackupWriter.SettingsPath, BackupWriter.CsvPath, BackupWriter.GeoJsonPath, BackupWriter.ReadmePath,
    }.Concat(BackupKeys.FieldLog.Select(BackupWriter.UnreadablePath)).ToArray();

    /// <summary>Check a backup as a restore reads it: every member's size and SHA-256, and all its data parsed (photos
    /// are hashed, not extracted). Returns the manifest; throws <see cref="BackupException"/> for a file
    /// <see cref="Open"/> would refuse.</summary>
    public static BackupManifest Verify(string zipPath)
    {
        using var c = Check(zipPath);
        return c.Manifest;
    }

    /// <summary>As <see cref="Verify"/>, returning what was read (its <see cref="BackupContent.Photos"/> empty: nothing is
    /// extracted).</summary>
    public static BackupContent Check(string zipPath) => Load(zipPath, null);

    /// <summary>Read and check a backup; photos are copied into a new folder under <paramref name="stagingRoot"/>.</summary>
    public static BackupContent Open(string zipPath, string stagingRoot)
    {
        if (string.IsNullOrWhiteSpace(stagingRoot) || !Path.IsPathRooted(stagingRoot)) throw new ArgumentException("The staging folder must be a full path", nameof(stagingRoot));
        return Load(zipPath, stagingRoot);
    }

    private static BackupContent Load(string zipPath, string? stagingRoot)
    {
        using var zip = OpenZip(zipPath);
        var manifest = ReadManifest(zip, out var entries);

        string staging = stagingRoot == null ? "" : Path.Combine(stagingRoot, "restore-" + Guid.NewGuid().ToString("N"));
        if (stagingRoot != null) Directory.CreateDirectory(staging);
        var photos = new Dictionary<string, StagedPhoto>(StringComparer.Ordinal);
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        var unreadable = new Dictionary<string, string>(StringComparer.Ordinal);
        var kept = new List<StagedKept>();
        try
        {
            foreach (var m in manifest.Members)
            {
                if (KeptCopies.TryParseZipPath(m.Path, out var keptFolder, out var keptName))
                {
                    if (stagingRoot == null) { Read(entries, m, Stream.Null); continue; }
                    // Flat in the staging folder: "kept-<folder>-<name>" never meets a photo's "sl-…" name.
                    string path = Path.Combine(staging, "kept-" + keptFolder + "-" + keptName);
                    kept.Add(new StagedKept(keptFolder, keptName, path, m.Bytes, m.Sha256));
                    using (var f = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None)) Read(entries, m, f);
                    continue;
                }
                if (m.Path.StartsWith(BackupWriter.PhotoDir, StringComparison.Ordinal))
                {
                    if (stagingRoot == null) { Read(entries, m, Stream.Null); continue; }
                    string name = m.Path[BackupWriter.PhotoDir.Length..];
                    string path = Path.Combine(staging, name);
                    using (var f = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None)) Read(entries, m, f);
                    photos[name] = new StagedPhoto(name, path, m.Bytes, m.Sha256);
                }
                else
                {
                    var ms = new MemoryStream();
                    Read(entries, m, ms);
                    if (m.Path.StartsWith(BackupWriter.UnreadableDir, StringComparison.Ordinal))
                    {
                        // Kept as it was stored, never parsed: any bytes are accepted (invalid UTF-8 shows as U+FFFD).
                        string key = m.Path[BackupWriter.UnreadableDir.Length..^".txt".Length];
                        unreadable[key] = new UTF8Encoding(false, throwOnInvalidBytes: false).GetString(ms.ToArray());
                        continue;
                    }
                    try { texts[m.Path] = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(ms.ToArray()); }
                    catch (DecoderFallbackException) { throw new BackupException($"{m.Path} in the backup is not text."); }
                }
            }

            if (!texts.ContainsKey(BackupWriter.SitesPath) || !texts.ContainsKey(BackupWriter.SettingsPath))
                throw new BackupException("The backup is incomplete: it has no saved sites or no settings file.");

            texts.TryGetValue(BackupWriter.MeasurementsPath, out var log);
            texts.TryGetValue(BackupWriter.SurveySetsPath, out var sets);
            texts.TryGetValue(BackupWriter.OrphansPath, out var orphans);
            // A field-log member the backup's own notes say could not be read on its phone is set apart, not refused.
            string? Flagged(string key, string? text)
            {
                if (text == null || manifest.Notes?.Contains(BackupWriter.UnreadableNotes[key]) != true || BackupSnapshot.Reads(key, text)) return text;
                unreadable.TryAdd(key, text);
                return null;
            }
            log = Flagged(BackupKeys.Measurements, log);
            sets = Flagged(BackupKeys.SurveySets, sets);
            orphans = Flagged(BackupKeys.Orphans, orphans);
            var measurements = Parse<List<Measurement>>(log, new(), "field log");
            var book = Parse(sets, new SurveyBook(), "survey sets");
            var orphanList = Parse<List<OrphanPhoto>>(orphans, new(), "list of photos kept from deleted sightlines");
            if (measurements.Any(m => m == null) || book.Sets == null || book.Sets.Any(x => x == null) || orphanList.Any(o => o?.Photo == null))
                throw new BackupException("The field log in the backup is damaged (an empty entry).");
            var sites = Parse(texts[BackupWriter.SitesPath], new SiteBook(), "saved sites");
            sites.Sites ??= new();
            if (sites.Sites.Any(s => s == null || string.IsNullOrWhiteSpace(s.Id)))
                throw new BackupException("The saved sites in the backup do not read (a site without an id).");
            var settingsFile = Parse<BackupWriter.SettingsFile>(texts[BackupWriter.SettingsPath], null!, "settings");
            if (settingsFile?.Settings == null) throw new BackupException("The settings in the backup do not read.");

            var good = new List<PrefValue>();
            var skipped = new List<string>();
            foreach (var p in settingsFile.Settings)
            {
                if (p?.Key == null) { skipped.Add("(unnamed)"); continue; }
                bool known = BackupKeys.KindOf(p.Key) is { } kind && kind == p.Kind && !BackupKeys.FieldLog.Contains(p.Key);
                // Sky options and the instrument session must at least be JSON objects (review 2 #6): anything else would
                // be set aside on the next start and replaced by the defaults.
                bool reads = p.Value != null && (!BackupKeys.Guarded.Contains(p.Key) || IsJsonObject(p.Value));
                if (known && reads && p.IsValid && good.All(g => g.Key != p.Key)) good.Add(p);
                else skipped.Add(p.Key);
            }

            return new BackupContent
            {
                Manifest = manifest,
                MeasurementsJson = log, SurveySetsJson = sets, OrphansJson = orphans,
                Measurements = measurements, SurveyBook = book, Orphans = orphanList, Sites = sites,
                Settings = good, SkippedSettings = skipped,
                Photos = photos,
                Extras = entries.Keys.Where(k => k != BackupWriter.ManifestPath && manifest.Members.All(m => m.Path != k)).OrderBy(k => k, StringComparer.Ordinal).ToList(),
                StagingFolder = staging,
                UnreadableText = unreadable,
                Kept = kept,
            };
        }
        catch
        {
            if (stagingRoot != null)
            {
                new BackupContent { Photos = photos, Kept = kept, StagingFolder = staging }.Dispose();
                foreach (var f in Directory.Exists(staging) ? Directory.EnumerateFiles(staging).ToList() : new List<string>())
                    try { File.Delete(f); } catch (IOException) { }
                try { if (Directory.Exists(staging)) Directory.Delete(staging); } catch (IOException) { }
            }
            throw;
        }
    }

    private static ZipArchive OpenZip(string zipPath)
    {
        try { return ZipFile.OpenRead(zipPath); }
        catch (InvalidDataException ex) { throw new BackupException("That file is not an AstroTool backup (not a ZIP file, or a damaged one).", ex); }
        catch (IOException ex) { throw new BackupException("The backup file could not be read: " + ex.Message, ex); }
    }

    private static BackupManifest ReadManifest(ZipArchive zip, out Dictionary<string, ZipArchiveEntry> entries)
    {
        entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
        try
        {
            foreach (var e in zip.Entries)
                if (!entries.TryAdd(e.FullName, e)) throw new BackupException($"The backup holds {e.FullName} twice: it is not one this app wrote.");
        }
        catch (InvalidDataException ex) { throw new BackupException("The backup file is damaged (its list of contents does not read).", ex); }

        if (!entries.TryGetValue(BackupWriter.ManifestPath, out var me))
            throw new BackupException("That file is not an AstroTool backup: it has no manifest.json.");
        BackupManifest? manifest;
        try
        {
            using var s = me.Open();
            var ms = new MemoryStream();
            CopyLimited(s, ms, MaxManifestBytes, BackupWriter.ManifestPath);
            manifest = JsonSerializer.Deserialize<BackupManifest>(ms.ToArray(), BackupSnapshot.Json);
        }
        catch (JsonException ex) { throw new BackupException("The backup's manifest.json does not read: the file is damaged.", ex); }
        catch (InvalidDataException ex) { throw new BackupException("The backup's manifest.json is damaged.", ex); }
        if (manifest == null || manifest.Format != BackupManifest.FormatName)
            throw new BackupException("That file is not an AstroTool backup (its manifest is of another kind).");
        if (manifest.FormatVersion > BackupManifest.CurrentVersion || manifest.FormatVersion < 1)
            throw new BackupException($"The backup was written by a newer AstroTool (format {manifest.FormatVersion}): update the app, then restore it.");
        manifest = manifest with { Members = manifest.Members ?? Array.Empty<BackupMember>() };

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var m in manifest.Members)
        {
            if (m?.Path == null || m.Sha256 == null || m.Bytes < 0) throw new BackupException("The backup's manifest is damaged (a member without a name, size or hash).");
            bool photo = m.Path.StartsWith(BackupWriter.PhotoDir, StringComparison.Ordinal) && SightlinePhotos.IsOwnFileName(m.Path[BackupWriter.PhotoDir.Length..]);
            if (!photo && !DataPaths.Contains(m.Path) && !KeptCopies.TryParseZipPath(m.Path, out _, out _)) throw new BackupException($"The backup names {m.Path}, which is not a file this app writes: not restored.");
            if (!seen.Add(m.Path)) throw new BackupException($"The backup's manifest names {m.Path} twice.");
            if (m.Bytes > (photo ? MaxPhotoBytes : MaxDataBytes)) throw new BackupException($"{m.Path} in the backup is too large to be one this app wrote.");
            if (!entries.ContainsKey(m.Path)) throw new BackupException($"The backup is incomplete: {m.Path} is missing.");
        }
        return manifest;
    }

    /// <summary>Copy a member into <paramref name="to"/>, checking its size and SHA-256 against the manifest.</summary>
    private static void Read(Dictionary<string, ZipArchiveEntry> entries, BackupMember m, Stream to)
    {
        var e = entries[m.Path];
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long n;
        try
        {
            using var s = e.Open();
            n = CopyLimited(s, to, m.Bytes, m.Path, hash);
        }
        catch (InvalidDataException ex) { throw new BackupException($"{m.Path} in the backup is damaged.", ex); }
        if (n != m.Bytes) throw new BackupException($"{m.Path} in the backup has the wrong size: the file is damaged or was changed.");
        if (!string.Equals(Convert.ToHexStringLower(hash.GetHashAndReset()), m.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new BackupException($"{m.Path} in the backup does not match its checksum: the file is damaged or was changed.");
    }

    private static long CopyLimited(Stream from, Stream to, long limit, string name, IncrementalHash? hash = null)
    {
        var buf = new byte[81920];
        long total = 0;
        int k;
        while ((k = from.Read(buf, 0, buf.Length)) > 0)
        {
            total += k;
            if (total > limit) throw new BackupException($"{name} in the backup is larger than stated: the file is damaged or was changed.");
            hash?.AppendData(buf, 0, k);
            to.Write(buf, 0, k);
        }
        return total;
    }

    private static bool IsJsonObject(string text)
    {
        try { return System.Text.Json.Nodes.JsonNode.Parse(text) is System.Text.Json.Nodes.JsonObject; }
        catch (JsonException) { return false; }
    }

    private static T Parse<T>(string? json, T empty, string what) where T : class
    {
        if (json == null) return empty;
        try { return JsonSerializer.Deserialize<T>(json, BackupSnapshot.Json) ?? throw new BackupException($"The {what} in the backup are empty or damaged."); }
        catch (JsonException ex) { throw new BackupException($"The {what} in the backup do not read: {ex.Message}", ex); }
        catch (NotSupportedException ex) { throw new BackupException($"The {what} in the backup do not read: {ex.Message}", ex); }
    }
}
