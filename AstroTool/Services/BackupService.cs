using System.Text.Json;
using AstroTool.Core.Services;
using AstroTool.Core.Sky;

namespace AstroTool.Services;

/// <summary>
/// The app's data as the backup sees it (Core <see cref="IBackupStore"/>): MAUI Preferences, the saved-site list of
/// <see cref="LocationService"/> and the photo folder. Per-place horizon keys are found by listing the platform's
/// settings (Android's default shared preferences, which MAUI uses; on Windows MAUI's preferences.dat), plus the
/// positions of the saved sites and the current place, in case listing fails.
/// </summary>
public sealed class DeviceBackupStore(LocationService places, AstronomyService astro, MeasurementStore log) : IBackupStore
{
    /// <summary>The field log as the app holds it (review 2 #1), read on the main thread, where it changes.</summary>
    public string? HeldText(string key) => MainThread.IsMainThread
        ? log.HeldJson(key)
        : MainThread.InvokeOnMainThreadAsync(() => log.HeldJson(key)).GetAwaiter().GetResult();

    public PrefValue? Get(string key, PrefKind kind)
    {
        var p = Preferences.Default;
        if (!p.ContainsKey(key)) return null;
        return kind switch
        {
            PrefKind.Bool => PrefValue.Of(key, p.Get(key, false)),
            PrefKind.Int => PrefValue.Of(key, p.Get(key, 0)),
            PrefKind.Double => PrefValue.Of(key, p.Get(key, 0.0)),
            _ => p.Get<string?>(key, null) is { } s ? PrefValue.Of(key, s) : null,
        };
    }

    public void Set(PrefValue v)
    {
        var p = Preferences.Default;
        switch (v.Kind)
        {
            case PrefKind.Bool: p.Set(v.Key, v.AsBool()); break;
            case PrefKind.Int: p.Set(v.Key, v.AsInt()); break;
            case PrefKind.Double: p.Set(v.Key, v.AsDouble()); break;
            default: p.Set(v.Key, v.Value); break;
        }
    }

    public void Remove(string key) => Preferences.Default.Remove(key);

    public IReadOnlyCollection<string> DynamicKeys()
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        try
        {
#if ANDROID
#pragma warning disable CS0618, CA1422 // the default shared preferences are where MAUI keeps Preferences.Default
            var all = Android.Preferences.PreferenceManager.GetDefaultSharedPreferences(Android.App.Application.Context)?.All;
#pragma warning restore CS0618, CA1422
            if (all != null) foreach (var k in all.Keys) keys.Add(k);
#elif WINDOWS
            // Unpackaged MAUI keeps Preferences as JSON, { "": { key: value } }, beside the app's data folder.
            string file = Path.GetFullPath(Path.Combine(FileSystem.AppDataDirectory, "..", "Settings", "preferences.dat"));
            if (File.Exists(file))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(file));
                foreach (var shared in doc.RootElement.EnumerateObject())
                    if (shared.Value.ValueKind == JsonValueKind.Object)
                        foreach (var k in shared.Value.EnumerateObject()) keys.Add(k.Name);
            }
#endif
        }
        catch (Exception ex) { AppLog.Error("Backup.ListSettings", ex); }

        // Whatever the listing found, the saved sites' positions and the current place are always looked at.
        var spots = places.Sites.Select(s => (s.Latitude, s.Longitude)).Append((astro.Location.Latitude, astro.Location.Longitude));
        foreach (var (lat, lon) in spots)
            foreach (var k in new[] { SavedSites.LegacyHorizonKey(lat, lon), SavedSites.LegacyHorizonSourceKey(lat, lon) })
                if (Preferences.Default.ContainsKey(k)) keys.Add(k);
        return keys.Where(BackupKeys.IsDynamic).ToList();
    }

    public SiteBook ReadSites() => places.Store?.Snapshot() ?? new SiteBook();

    public void WriteSites(SiteBook book) =>
        (places.Store ?? throw new InvalidOperationException("The saved-site list cannot be used on this device.")).ReplaceAll(book);

    public string PhotoFolder => SightlinePhotoService.Folder;

    public string DeviceId => BackupService.DeviceId();

    /// <summary>The set-aside folder (replaced horizon surveys, unreadable field-log values) and the folder of the
    /// saved-site file (its unreadable copies), review 2 #5.</summary>
    public IReadOnlyDictionary<string, string> KeptFolders => BackupService.KeptFolders;
}

/// <summary>
/// "Back up everything" and "Restore from backup" (DECISIONS.md 2026-12-18 "Full backup"; Core
/// <see cref="BackupWriter"/>, <see cref="BackupReader"/>, <see cref="BackupRestore"/>). A backup is written into the
/// app's cache as <c>astrotool-export-backup-{date}.zip</c>, read back and checked, then offered through the share sheet.
/// A restore copies the picked file into the cache, checks it, previews, and after the user's choice commits; a safety
/// copy of the phone's data goes into the app's own <c>backups</c> folder first. Afterwards the services that hold
/// data in memory read it again.
/// </summary>
public sealed class BackupService(MeasurementStore log, SkySettings sky, LocationService places, AstronomyService astro, AlertService alerts, SensorService sensors)
{
    public const string SafetyFolderName = "backups";

    private readonly DeviceBackupStore _store = new(places, astro, log);

    public IBackupStore Store => _store;

    /// <summary>The app's own folder for safety copies written before a restore.</summary>
    public static string SafetyFolder => Path.Combine(FileSystem.AppDataDirectory, SafetyFolderName);

    private static string StagingRoot => Path.Combine(FileSystem.AppDataDirectory, "restore-staging");

    /// <summary>What the last backup on this device held, or null.</summary>
    public BackupNote? LastNote => SkySettings.Load<BackupNote>(BackupKeys.LastBackup);

    public static string DeviceName()
    {
        try
        {
            var d = DeviceInfo.Current;
            return $"{d.Manufacturer} {d.Model} ({d.Platform} {d.VersionString})".Trim();
        }
        catch (Exception) { return "unknown device"; }
    }

    /// <summary>
    /// An opaque identity of this device for <see cref="BackupManifest.DeviceId"/> (review 2 #2): on Android a hash of the
    /// app's ANDROID_ID (kept across reinstalls, different on another phone even of the same model, and not carried by
    /// Android's own app-data backup, which would copy a stored id along with the calibrations); elsewhere a random id
    /// kept under <see cref="BackupKeys.DeviceIdKey"/> (never backed up). "" when neither can be had.
    /// </summary>
    public static string DeviceId()
    {
        try
        {
#if ANDROID
            string? id = Android.Provider.Settings.Secure.GetString(Android.App.Application.Context.ContentResolver, Android.Provider.Settings.Secure.AndroidId);
            if (!string.IsNullOrEmpty(id))
                return "a-" + Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("astrotool-backup-device:" + id)))[..20];
#endif
            string? kept = Preferences.Default.Get<string?>(BackupKeys.DeviceIdKey, null);
            if (string.IsNullOrEmpty(kept))
            {
                kept = "i-" + Guid.NewGuid().ToString("N")[..20];
                Preferences.Default.Set(BackupKeys.DeviceIdKey, kept);
            }
            return kept;
        }
        catch (Exception ex) { AppLog.Error("Backup.DeviceId", ex); return ""; }
    }

    private BackupWriter.Info Info(DateTimeOffset now)
    {
        var s = places.OwnSite;
        var site = new FieldSite(s.Name is { Length: > 0 } n ? n : "Observer's site", s.Latitude, s.Longitude, s.AltitudeMeters, places.OwnHorizon?.ToText());
        return new BackupWriter.Info(AppInfo.Current.VersionString, DeviceName(), now, site, DeviceId: DeviceId());
    }

    /// <summary>Write a backup of everything into <paramref name="directory"/> under <c>astrotool-export-{stem}.zip</c>,
    /// refusing above <paramref name="maxBytes"/>, and check it by reading it back as a restore would (every member's hash
    /// and all its data parsed, review 2 #1). Returns the path, the manifest and the keys of the sightlines it holds.</summary>
    private (string Path, BackupManifest Manifest, IReadOnlyList<string> Keys) WriteChecked(string directory, string stem, bool withPhotos, long maxBytes)
    {
        var snap = BackupSnapshot.Take(_store);
        if (!withPhotos) snap = snap.WithoutPhotos();
        if (BackupWriter.Check(BackupWriter.Estimate(snap), maxBytes) is { } why) throw new BackupException(why);
        Directory.CreateDirectory(directory);
        BackupManifest? manifest = null;
        var now = DateTimeOffset.UtcNow;
        string path = ExportFiles.WriteStream(directory, stem, "zip", s => manifest = BackupWriter.Write(s, snap, Info(now)));
        using var back = BackupReader.Check(path);
        if (back.Measurements.Count != manifest!.Counts.Sightlines)
            throw new BackupException($"The backup was written but read back {back.Measurements.Count} sightlines instead of {manifest.Counts.Sightlines}: do not rely on it; tell the developer.");
        return (path, manifest, back.Measurements.Select(SightlinePhotos.Key).ToList());
    }

    /// <summary>Back up everything, check the file, note it, and share it (Windows: the caller says where it is).</summary>
    public async Task<(string Path, BackupManifest Manifest)> BackupAsync()
    {
        string stem = "backup-" + DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var (path, manifest, keys) = await Task.Run(() => WriteChecked(FileSystem.CacheDirectory, stem, withPhotos: true, BackupWriter.MaxBytes));
        // The note is made from what the file holds (read back), not from the screen.
        SkySettings.Store(BackupKeys.LastBackup, new BackupNote
        {
            WrittenUtc = manifest.CreatedUtc, Sightlines = manifest.Counts.Sightlines, Photos = manifest.Counts.Photos,
            File = Path.GetFileName(path), Keys = keys,
        });
        await FileTransfer.ShareAsync($"AstroTool backup · {manifest.Counts.Sightlines} sightlines, {manifest.Counts.Photos} photos", new[] { path });
        return (path, manifest);
    }

    /// <summary>Let the user pick a backup, copy it into the cache (up to <see cref="BackupWriter.MaxBytes"/>) and read
    /// and check it. Null when nothing was picked; throws <see cref="BackupException"/> when it does not check out.</summary>
    public async Task<BackupContent?> PickAsync()
    {
        var picked = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "Choose an AstroTool backup (.zip)" });
        if (picked == null) return null;
        string incoming = Path.Combine(FileSystem.CacheDirectory, "restore-incoming.zip");
        try
        {
            await using (var src = await picked.OpenReadAsync())
            await using (var dst = new FileStream(incoming, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var buf = new byte[81920];
                long total = 0;
                int n;
                while ((n = await src.ReadAsync(buf)) > 0)
                {
                    total += n;
                    if (total > BackupWriter.MaxBytes) throw new BackupException($"{picked.FileName} is larger than any backup this app writes.");
                    await dst.WriteAsync(buf.AsMemory(0, n));
                }
            }
            Directory.CreateDirectory(StagingRoot);
            CleanStaging();
            return await Task.Run(() => BackupReader.Open(incoming, StagingRoot));
        }
        finally
        {
            try { if (File.Exists(incoming)) File.Delete(incoming); } catch (IOException) { }
        }
    }

    /// <summary>Remove staging folders left by a restore the app did not finish (it was closed or crashed). One holding a
    /// photo moved aside by an interrupted Replace is kept (that photo is also in the safety copy).</summary>
    private static void CleanStaging()
    {
        try
        {
            foreach (var d in Directory.EnumerateDirectories(StagingRoot, "restore-*"))
            {
                string aside = Path.Combine(d, "displaced");
                if (Directory.Exists(aside) && Directory.EnumerateFileSystemEntries(aside).Any()) continue;
                Directory.Delete(d, recursive: true);
            }
        }
        catch (Exception ex) { AppLog.Error("Backup.CleanStaging", ex); }
    }

    public Task<RestorePlan> PlanAsync(BackupContent content, RestoreMode mode)
    {
        RefuseWhileUnsaved();
        return Task.Run(() => BackupRestore.Plan(content, _store, mode, DateTimeOffset.UtcNow));
    }

    /// <summary>A restore reloads the field log from storage, which would drop sightlines that are only on screen (a
    /// failed save, or a store that refuses to save): refused meanwhile, saying what to do (review 2 #3).</summary>
    private void RefuseWhileUnsaved()
    {
        if (log.UnsavedReason is not { } why) return;
        throw new BackupException($"Not restored: {why}. Some of what is on screen may exist only in memory, and a restore would " +
            "drop it. First tap Back up everything (the backup holds what is on screen) and keep that file. Then free some storage " +
            "space and make any change in the field log so it saves again, or restart the app; then restore (Add, from that backup too " +
            "if anything is missing).");
    }

    /// <summary>Restore, then have every service read its data again. The safety copy goes into <see cref="SafetyFolder"/>
    /// (with photos for Replace; without for Add, which changes no photo).</summary>
    public async Task<RestoreResult> RestoreAsync(BackupContent content, RestoreMode mode)
    {
        RefuseWhileUnsaved();
        string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        var result = await Task.Run(() => BackupRestore.Commit(content, _store, mode, DateTimeOffset.UtcNow,
            withPhotos => WriteChecked(SafetyFolder, "before-restore-" + stamp, withPhotos, long.MaxValue).Path));
        await MainThread.InvokeOnMainThreadAsync(() => Reload(mode));
        return result;
    }

    private void Reload(RestoreMode mode)
    {
        try { log.Reload(); } catch (Exception ex) { AppLog.Error("Backup.Reload.Log", ex); }
        try
        {
            if (SkySettings.Load<SkyOptions>(BackupKeys.SkyOptions) is { } fresh)
                foreach (var p in typeof(SkyOptions).GetProperties().Where(p => p.CanRead && p.CanWrite && p.GetIndexParameters().Length == 0))
                    p.SetValue(sky.Options, p.GetValue(fresh));
        }
        catch (Exception ex) { AppLog.Error("Backup.Reload.Sky", ex); }
        try { places.Restore(); } catch (Exception ex) { AppLog.Error("Backup.Reload.Places", ex); }
        // The live sky applies the restored corrections now, not at the next start (review 2 #2).
        try { sensors.ReloadCorrections(); } catch (Exception ex) { AppLog.Error("Backup.Reload.Sensors", ex); }
        try
        {
            var a = SkySettings.Load<AlertSettings>("alerts.v1") ?? new AlertSettings();
            alerts.Settings.Enabled = a.Enabled;
            alerts.Settings.LeadMinutes = a.LeadMinutes;
            alerts.Reschedule();
        }
        catch (Exception ex) { AppLog.Error("Backup.Reload.Alerts", ex); }
        if (mode == RestoreMode.Replace)
        {
            try
            {
                SkySettings.RestoreDeltaTModel();
                NightVision.Set(Preferences.Default.Get("ui.night", false));
                ScreenDimmer.Set(Preferences.Default.Get("screen.dim", 0.0));
                ScreenSettings.Apply();
            }
            catch (Exception ex) { AppLog.Error("Backup.Reload.Screen", ex); }
        }
    }

    /// <summary>Where the app keeps copies aside (<see cref="KeptCopies"/>); the set-aside folder is the same one
    /// MeasurementStore and LocationService write to.</summary>
    public static IReadOnlyDictionary<string, string> KeptFolders => new Dictionary<string, string>
    {
        [KeptCopies.SetAside] = LocationService.SetAsideFolder,
        [KeptCopies.Sites] = FileSystem.AppDataDirectory,
    };

    /// <summary>One copy kept on this device, for Settings › Backup › Kept copies: what it is and where.</summary>
    public sealed record KeptEntry(string What, string Name, string Path, long Bytes, DateTime WrittenUtc, bool SafetyCopy = false);

    /// <summary>Every copy the app keeps on this device, newest first: set-aside files, unreadable site files, and the
    /// safety copies written before a restore (review 2 #5).</summary>
    public static List<KeptEntry> KeptList()
    {
        var list = KeptCopies.List(KeptFolders).Select(k => new KeptEntry(
            k.Folder == KeptCopies.Sites ? "saved-site file that could not be read"
                : k.Name.StartsWith("horizon-", StringComparison.Ordinal) ? "replaced horizon survey"
                : "stored value that could not be read", k.Name, k.Path, k.Bytes, k.WrittenUtc)).ToList();
        try
        {
            if (Directory.Exists(SafetyFolder))
                foreach (var f in Directory.EnumerateFiles(SafetyFolder, ExportFiles.Prefix + "*.zip"))
                {
                    var info = new FileInfo(f);
                    if (info.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;
                    list.Add(new KeptEntry("safety copy before a restore", info.Name, f, info.Length, info.LastWriteTimeUtc, SafetyCopy: true));
                }
        }
        catch (Exception ex) { AppLog.Error("Backup.KeptList", ex); }
        return list.OrderByDescending(k => k.WrittenUtc).ToList();
    }

    /// <summary>Offer a kept copy through the share sheet (Windows: copied to the export folder): copied into the cache
    /// first, as only the cache is shared. Returns the copy's path.</summary>
    public async Task<string> ShareKeptAsync(KeptEntry k)
    {
        if (k.SafetyCopy) return await ShareSafetyCopyAsync(k.Path);
        string shared = await Task.Run(() => ExportFiles.WriteStream(FileSystem.CacheDirectory, KeptCopies.ShareStem(k.Name), KeptCopies.ShareExtension(k.Name), s =>
        {
            using var f = File.OpenRead(k.Path);
            f.CopyTo(s);
        }));
        await FileTransfer.ShareAsync("AstroTool kept copy: " + k.Name, new[] { shared });
        return shared;
    }

    /// <summary>Offer a safety copy through the share sheet: copied into the cache first (only the cache is shared).</summary>
    public async Task<string> ShareSafetyCopyAsync(string path)
    {
        string stem = Path.GetFileNameWithoutExtension(path)[ExportFiles.Prefix.Length..];
        string shared = await Task.Run(() => ExportFiles.WriteStream(FileSystem.CacheDirectory, stem, "zip", s =>
        {
            using var f = File.OpenRead(path);
            f.CopyTo(s);
        }));
        await FileTransfer.ShareAsync("AstroTool safety copy (before a restore)", new[] { shared });
        return shared;
    }
}
