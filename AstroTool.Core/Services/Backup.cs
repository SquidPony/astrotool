using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Services;

/// <summary>How a saved setting is kept by the platform (MAUI Preferences are typed).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PrefKind>))]
public enum PrefKind { String, Bool, Int, Double }

/// <summary>One saved setting: its key, its kind and its value as invariant text ("true", "0.25", "12", or the
/// string itself, often JSON).</summary>
public sealed record PrefValue(string Key, PrefKind Kind, string Value)
{
    public static PrefValue Of(string key, bool v) => new(key, PrefKind.Bool, v ? "true" : "false");
    public static PrefValue Of(string key, int v) => new(key, PrefKind.Int, v.ToString(CultureInfo.InvariantCulture));
    public static PrefValue Of(string key, double v) => new(key, PrefKind.Double, v.ToString("R", CultureInfo.InvariantCulture));
    public static PrefValue Of(string key, string v) => new(key, PrefKind.String, v);

    /// <summary>True when <see cref="Value"/> reads as its <see cref="Kind"/>.</summary>
    [JsonIgnore]
    public bool IsValid => Kind switch
    {
        PrefKind.Bool => Value is "true" or "false",
        PrefKind.Int => int.TryParse(Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _),
        PrefKind.Double => double.TryParse(Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && double.IsFinite(d),
        _ => Value != null,
    };

    public bool AsBool() => Value == "true";
    public int AsInt() => int.Parse(Value, NumberStyles.Integer, CultureInfo.InvariantCulture);
    public double AsDouble() => double.Parse(Value, NumberStyles.Float, CultureInfo.InvariantCulture);
}

/// <summary>
/// Every place the app keeps the user's data and settings, for the full backup (DECISIONS.md 2026-12-18 "Full backup").
/// MAUI Preferences cannot list their keys on every platform, so the keys are named here: when a feature adds a saved
/// setting, add its key to <see cref="Settings"/> (BackupTests checks the list against the source). Not backed up:
/// caches (survey and deep-look pictures, terrain tiles), logs (perf.log, the app log), the alarms scheduled for
/// alerts (made again from <c>alerts.v1</c>), the web view's copy of night mode, this device's own backup note
/// (<see cref="LastBackup"/>) and its identity for the backup (<see cref="DeviceIdKey"/>). Settings that calibrate one
/// device's sensors (<see cref="DeviceBound"/>) are backed up but restored only onto the same device.
/// </summary>
public static class BackupKeys
{
    // The field log: kept in the backup as their own members, as stored.
    public const string Measurements = "measurements.v1";
    public const string SurveySets = "surveysets.v1";
    public const string Orphans = "photoorphans.v1";
    public static readonly IReadOnlyList<string> FieldLog = new[] { Measurements, SurveySets, Orphans };

    /// <summary>Sky options (layers, display, my lines, instruments), JSON.</summary>
    public const string SkyOptions = "sky.options.v1";

    /// <summary>The instrument-reduction session in progress (typed Sun sights and targets), JSON.</summary>
    public const string InstrumentSession = "instrument.session";

    /// <summary>JSON values the app keeps through <see cref="GuardedJson{T}"/>, with a previous copy under
    /// <c>&lt;key&gt;.prev</c>: a restore sets or removes that copy with the value (review 2 #3, #6), and the reader
    /// leaves out a setting among them that is not a JSON object.</summary>
    public static readonly IReadOnlySet<string> Guarded = new HashSet<string>(StringComparer.Ordinal)
    {
        Measurements, SurveySets, Orphans, SkyOptions, InstrumentSession,
    };

    /// <summary>When this device last wrote a backup, and what it held (<see cref="BackupNote"/>); never backed up.</summary>
    public const string LastBackup = "backup.last.v1";

    /// <summary>Where a device without a platform identity keeps a random one for <see cref="BackupManifest.DeviceId"/>;
    /// never backed up (it names this installation).</summary>
    public const string DeviceIdKey = "device.id.v1";

    /// <summary>
    /// Calibrations of one device's magnetometer, tilt sensor and camera (review 2 #2): the Sun-sight / horizon-match
    /// corrections, their origins, the last compass calibration record, the camera field-of-view scale and the heading
    /// source (compass or gyro, a choice made for that phone's sensors). A restore sets them only when the backup was
    /// made on this device (<see cref="BackupManifest.DeviceId"/>); otherwise this device keeps its own and the preview
    /// says so. Applied to another phone they would bias every live azimuth and mislabel each sightline as calibrated.
    /// The app keeps them in their own file (<see cref="DeviceBoundSettings"/>), which Android's own backup leaves out.
    /// </summary>
    public static readonly IReadOnlySet<string> DeviceBound = new HashSet<string>(StringComparer.Ordinal)
    {
        "camera.scale",
        "sensor.headingCorrection", "sensor.altitudeCorrection", "sensor.rollCorrection",
        "sensor.headingCorrectionOrigin", "sensor.tiltCorrectionOrigin",
        "sensor.calibration", "sensor.headingSource",
    };

    /// <summary>Saved settings other than the field log, with their kinds.</summary>
    public static readonly IReadOnlyDictionary<string, PrefKind> Settings = new Dictionary<string, PrefKind>(StringComparer.Ordinal)
    {
        // Sky view and engine
        [SkyOptions] = PrefKind.String,
        ["sky.defaults.v2"] = PrefKind.Bool,
        ["deltat.model.v1"] = PrefKind.String,
        // Observer (the single saved site of earlier versions, still kept in step with the current site)
        [SavedSites.LegacyLocationKey] = PrefKind.String,
        // Alerts
        ["alerts.v1"] = PrefKind.String,
        // Instrument reductions (theodolite / total station session)
        [InstrumentSession] = PrefKind.String,
        // Sightline panel memory
        ["sightline.methodKind"] = PrefKind.String,
        ["sightline.instrument"] = PrefKind.String,
        ["sightline.northType"] = PrefKind.String,
        ["sightline.readingDate"] = PrefKind.String,
        ["sightline.declSource"] = PrefKind.String,
        ["sightline.statedDecl"] = PrefKind.Double,
        ["sightline.statedDeclErr"] = PrefKind.Double,
        ["sightline.utmZone"] = PrefKind.Int,
        // Live sky and sensor corrections
        ["camera.scale"] = PrefKind.Double,
        ["sensor.headingCorrection"] = PrefKind.Double,
        ["sensor.altitudeCorrection"] = PrefKind.Double,
        ["sensor.rollCorrection"] = PrefKind.Double,
        ["sensor.headingCorrectionOrigin"] = PrefKind.String,
        ["sensor.tiltCorrectionOrigin"] = PrefKind.String,
        ["sensor.liveMode"] = PrefKind.String,
        ["guide.toleranceDeg"] = PrefKind.Double, // on-target cue (W33)
        ["guide.voice"] = PrefKind.Bool,
        ["sensor.startLive"] = PrefKind.Bool,
        ["sensor.cameraOn"] = PrefKind.Bool,
        ["sensor.calibration"] = PrefKind.String,
        ["sensor.headingSource"] = PrefKind.String,
        ["sensor.steadiness"] = PrefKind.String,
        // Screen
        ["screen.orientation"] = PrefKind.String,
        ["screen.fullscreen"] = PrefKind.Bool,
        ["screen.tapsky"] = PrefKind.Bool,
        ["screen.dim"] = PrefKind.Double,
        ["ui.night"] = PrefKind.Bool,
        // Display comfort (Settings › Display)
        ["ui.textSize"] = PrefKind.String,
        ["ui.colorSafe"] = PrefKind.Bool,
    };

    /// <summary>Horizons saved per position for places that are not saved sites (<see cref="SavedSites.LegacyHorizonKey"/>)
    /// and their sources: keys made from a position, found by listing the platform's settings.</summary>
    private static readonly Regex Dynamic = new(@"^(horizonsrc\.)?horizon\.v1\.-?[0-9]{1,3}\.[0-9]{3},-?[0-9]{1,3}\.[0-9]{3}$", RegexOptions.CultureInvariant);

    public static bool IsDynamic(string? key) => key != null && key.Length <= 64 && Dynamic.IsMatch(key);

    /// <summary>The kind a key is kept as, or null when it is not one the backup handles.</summary>
    public static PrefKind? KindOf(string key) =>
        Settings.TryGetValue(key, out var k) ? k : FieldLog.Contains(key) || IsDynamic(key) ? PrefKind.String : null;
}

/// <summary>What a backup held, kept on the device so Settings can say when the last backup was and what is newer.</summary>
public sealed record BackupNote
{
    public DateTimeOffset WrittenUtc { get; init; }
    public int Sightlines { get; init; }
    public int Photos { get; init; }
    public string File { get; init; } = "";
    /// <summary>The sightlines' keys (<see cref="SightlinePhotos.Key"/>) at the time.</summary>
    public IReadOnlyList<string> Keys { get; init; } = Array.Empty<string>();

    /// <summary>Sightlines in <paramref name="log"/> that were not in this backup.</summary>
    public int NotIn(IEnumerable<Measurement> log)
    {
        var have = Keys.ToHashSet(StringComparer.Ordinal);
        return log.Count(m => !have.Contains(SightlinePhotos.Key(m)));
    }
}

/// <summary>
/// Where the backup reads the app's data and a restore writes it: the saved settings (MAUI Preferences on the device,
/// a dictionary in tests), the saved-site list and the photo folder.
/// </summary>
public interface IBackupStore
{
    /// <summary>The setting, read as <paramref name="kind"/>, or null when it is not saved.</summary>
    PrefValue? Get(string key, PrefKind kind);
    void Set(PrefValue value);
    void Remove(string key);
    /// <summary>The saved keys that are per-position horizons (<see cref="BackupKeys.IsDynamic"/>).</summary>
    IReadOnlyCollection<string> DynamicKeys();
    SiteBook ReadSites();
    void WriteSites(SiteBook book);
    /// <summary>The app's photo folder (a full path; it may not exist yet).</summary>
    string PhotoFolder { get; }

    /// <summary>This device's identity for <see cref="BackupManifest.DeviceId"/> ("" when unknown: then no backup's
    /// <see cref="BackupKeys.DeviceBound"/> settings are restored).</summary>
    string DeviceId { get; }

    /// <summary>
    /// A field-log value (<see cref="BackupKeys.FieldLog"/>) as the app holds it now, serialized as it is saved, or null
    /// when there is none. In the app this is the in-memory list (what is on screen), which differs from the stored text
    /// when that did not read (the app then shows its previous copy) or a save failed (review 2 #1). By default the stored
    /// text.
    /// </summary>
    string? HeldText(string key) => Get(key, PrefKind.String)?.Value;

    /// <summary>The folders of copies the app keeps aside (<see cref="KeptCopies.Folders"/> → full path), backed up and
    /// put back when missing (review 2 #5). By default none.</summary>
    IReadOnlyDictionary<string, string> KeptFolders => new Dictionary<string, string>();
}

/// <summary>A backup or restore that cannot go ahead; <see cref="Exception.Message"/> is for the user.</summary>
public sealed class BackupException : Exception
{
    public BackupException(string message, Exception? inner = null) : base(message, inner) { }
}

/// <summary>The app's data as read for a backup.</summary>
public sealed class BackupSnapshot
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    internal static readonly JsonSerializerOptions JsonIndented = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    /// <summary>The field log keys as the app holds them (<see cref="IBackupStore.HeldText"/>; null when there is none).</summary>
    public string? MeasurementsJson { get; init; }
    public string? SurveySetsJson { get; init; }
    public string? OrphansJson { get; init; }
    /// <summary>Every other setting saved, in key order.</summary>
    public IReadOnlyList<PrefValue> Settings { get; init; } = Array.Empty<PrefValue>();
    public SiteBook Sites { get; init; } = new();
    /// <summary>Photo files in the photo folder (own names only), sorted.</summary>
    public IReadOnlyList<string> PhotoFiles { get; init; } = Array.Empty<string>();
    /// <summary>The folder they are in (a full path).</summary>
    public string PhotoFolder { get; init; } = "";
    /// <summary>Settings that could not be read (left out, named in the manifest).</summary>
    public IReadOnlyList<string> Unreadable { get; init; } = Array.Empty<string>();
    /// <summary>Field-log keys whose stored text does not read (the app shows its previous copy, or nothing): that text
    /// as stored, kept in the backup as its own member beside what the app holds (review 2 #1).</summary>
    public IReadOnlyDictionary<string, string> UnreadableStored { get; init; } = new Dictionary<string, string>();
    /// <summary>What the backup should say about how the snapshot was taken.</summary>
    public IReadOnlyList<string> Notes { get; init; } = Array.Empty<string>();
    /// <summary>Copies the app kept aside (set-aside files, unreadable site files), review 2 #5.</summary>
    public IReadOnlyList<KeptFile> Kept { get; init; } = Array.Empty<KeptFile>();

    /// <summary>The same, without the photos (the safety copy before an Add, which changes no photo).</summary>
    public BackupSnapshot WithoutPhotos() => new()
    {
        MeasurementsJson = MeasurementsJson, SurveySetsJson = SurveySetsJson, OrphansJson = OrphansJson,
        Settings = Settings, Sites = Sites, PhotoFolder = PhotoFolder, Unreadable = Unreadable,
        UnreadableStored = UnreadableStored, Notes = Notes, Kept = Kept,
    };

    /// <summary>The field log parsed (empty when there is none), or null when the saved text does not read.</summary>
    public List<Measurement>? Measurements() => Parse<List<Measurement>>(MeasurementsJson, new());
    public SurveyBook? SurveyBook() => Parse(SurveySetsJson, new SurveyBook());
    public List<OrphanPhoto>? OrphanList() => Parse<List<OrphanPhoto>>(OrphansJson, new());

    internal static T? Parse<T>(string? json, T empty) where T : class
    {
        if (json == null) return empty;
        try { return JsonSerializer.Deserialize<T>(json, Json) ?? empty; }
        catch (JsonException) { return null; }
        catch (NotSupportedException) { return null; }
    }

    /// <summary>True when stored text of a field-log key reads as the app reads it (<see cref="GuardedJson{T}"/>: a value,
    /// not null, without an error).</summary>
    internal static bool Reads(string key, string text)
    {
        try
        {
            return key switch
            {
                BackupKeys.Measurements => JsonSerializer.Deserialize<List<Measurement>>(text, Json) != null,
                BackupKeys.SurveySets => JsonSerializer.Deserialize<SurveyBook>(text, Json) != null,
                BackupKeys.Orphans => JsonSerializer.Deserialize<List<OrphanPhoto>>(text, Json) != null,
                _ => true,
            };
        }
        catch (Exception e) when (e is JsonException or NotSupportedException or ArgumentException or InvalidOperationException) { return false; }
    }

    /// <summary>"The field log", "The survey sets", "The list of kept photos of deleted sightlines".</summary>
    public static string What(string key) => key switch
    {
        BackupKeys.Measurements => "The field log",
        BackupKeys.SurveySets => "The survey sets",
        BackupKeys.Orphans => "The list of kept photos of deleted sightlines",
        _ => key,
    };

    /// <summary>Read everything the backup covers from <paramref name="store"/>.</summary>
    public static BackupSnapshot Take(IBackupStore store)
    {
        var settings = new List<PrefValue>();
        var bad = new List<string>();
        void Read(string key, PrefKind kind)
        {
            try { if (store.Get(key, kind) is { } v) settings.Add(v); }
            catch (Exception) { bad.Add(key); }
        }
        foreach (var (key, kind) in BackupKeys.Settings.OrderBy(k => k.Key, StringComparer.Ordinal)) Read(key, kind);
        foreach (var key in store.DynamicKeys().Where(BackupKeys.IsDynamic).Distinct().OrderBy(k => k, StringComparer.Ordinal)) Read(key, PrefKind.String);

        // The field log as the app holds it (what is on screen), and the stored text too when that does not read.
        var unreadableStored = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var notes = new List<string>();
        var held = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var key in BackupKeys.FieldLog)
        {
            try { held[key] = store.HeldText(key); }
            catch (Exception ex) { throw new BackupException($"{What(key)} could not be read for the backup: {ex.Message}", ex); }
            string? raw;
            try { raw = store.Get(key, PrefKind.String)?.Value; }
            catch (Exception ex)
            {
                notes.Add($"{What(key)} as stored on the phone could not be read from the app's settings ({ex.Message}); the backup holds what the app showed.");
                continue;
            }
            if (raw != null && raw != held[key] && !Reads(key, raw)) unreadableStored[key] = raw;
        }

        string folder = store.PhotoFolder;
        var photos = Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder).Select(Path.GetFileName).Where(SightlinePhotos.IsOwnFileName).Select(n => n!)
                .Where(n => SightlinePhotos.OwnPath(folder, n) is { } p && !new FileInfo(p).Attributes.HasFlag(FileAttributes.ReparsePoint))
                .OrderBy(n => n, StringComparer.Ordinal).ToList()
            : new List<string>();

        var kept = new List<KeptFile>();
        foreach (var k in KeptCopies.List(store.KeptFolders))
        {
            if (k.Bytes <= KeptCopies.MaxBytes) kept.Add(k);
            else notes.Add($"The kept copy {k.Name} is larger than {BackupWriter.Mb(KeptCopies.MaxBytes)} MB and is not in the backup; share it from Settings › Backup › Kept copies.");
        }

        return new BackupSnapshot
        {
            Kept = kept,
            MeasurementsJson = held[BackupKeys.Measurements],
            SurveySetsJson = held[BackupKeys.SurveySets],
            OrphansJson = held[BackupKeys.Orphans],
            Settings = settings,
            Sites = store.ReadSites(),
            PhotoFiles = photos,
            PhotoFolder = folder,
            Unreadable = bad,
            UnreadableStored = unreadableStored,
            Notes = notes,
        };
    }
}
