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
/// alerts (made again from <c>alerts.v1</c>), the web view's copy of night mode, and this device's own backup note
/// (<see cref="LastBackup"/>).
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

    /// <summary>When this device last wrote a backup, and what it held (<see cref="BackupNote"/>); never backed up.</summary>
    public const string LastBackup = "backup.last.v1";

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
        ["instrument.session"] = PrefKind.String,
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
        ["sensor.startLive"] = PrefKind.Bool,
        ["sensor.cameraOn"] = PrefKind.Bool,
        ["sensor.calibration"] = PrefKind.String,
        ["sensor.headingSource"] = PrefKind.String,
        // Screen
        ["screen.orientation"] = PrefKind.String,
        ["screen.fullscreen"] = PrefKind.Bool,
        ["screen.tapsky"] = PrefKind.Bool,
        ["screen.dim"] = PrefKind.Double,
        ["ui.night"] = PrefKind.Bool,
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

    /// <summary>The field log keys as stored (null when not saved).</summary>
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

        string? Text(string key)
        {
            try { return store.Get(key, PrefKind.String)?.Value; }
            catch (Exception ex) { throw new BackupException($"The saved {key} could not be read: {ex.Message}", ex); }
        }

        string folder = store.PhotoFolder;
        var photos = Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder).Select(Path.GetFileName).Where(SightlinePhotos.IsOwnFileName).Select(n => n!)
                .Where(n => SightlinePhotos.OwnPath(folder, n) is { } p && !new FileInfo(p).Attributes.HasFlag(FileAttributes.ReparsePoint))
                .OrderBy(n => n, StringComparer.Ordinal).ToList()
            : new List<string>();

        return new BackupSnapshot
        {
            MeasurementsJson = Text(BackupKeys.Measurements),
            SurveySetsJson = Text(BackupKeys.SurveySets),
            OrphansJson = Text(BackupKeys.Orphans),
            Settings = settings,
            Sites = store.ReadSites(),
            PhotoFiles = photos,
            PhotoFolder = folder,
            Unreadable = bad,
        };
    }
}
