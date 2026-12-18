using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Services;

/// <summary>Add (the default): only what is not on the phone is added; nothing there is changed or removed.
/// Replace: the phone's data becomes the backup's, after a checked safety copy of the phone's data.</summary>
public enum RestoreMode { Add, Replace }

/// <summary>What a restore would do (worked out against the phone's data as it is now; nothing written).</summary>
public sealed class RestorePlan
{
    public RestoreMode Mode { get; init; }

    /// <summary>Settings to write (value) or remove (null), in the order they are written.</summary>
    public List<(string Key, PrefValue? Value)> Changes { get; } = new();
    /// <summary>The new site list, or null when it stays as it is.</summary>
    public SiteBook? Sites { get; set; }
    /// <summary>Photos from the backup to copy into the photo folder (not there yet).</summary>
    public List<string> PhotosToAdd { get; } = new();
    /// <summary>Replace only: photos on the phone of the same name but other content, replaced by the backup's.</summary>
    public List<string> PhotosToReplace { get; } = new();
    /// <summary>Kept copies from the backup to put back (no file of that name here), in Add and Replace alike (review 2 #5).</summary>
    public List<StagedKept> KeptToAdd { get; } = new();
    public int KeptInBackup, KeptHere;

    public int SightlinesInBackup, SightlinesAdded, SightlinesHere, PhotoRecordsAttached;
    public int SetsInBackup, SetsAdded, SetsHere;
    public int SitesInBackup, SitesAdded, SitesHere;
    public int PhotosInBackup, PhotosHere, OrphansAdded;
    public int LinesAdded, LinesHere, InstrumentsAdded, InstrumentsHere;
    public int SettingsSet, SettingsKept, SettingsRemoved, PhotosKeptAsOrphans;
    /// <summary>Calibration settings of the backup's device left out because this is another device (review 2 #2).</summary>
    public int DeviceBoundLeftOut;
    /// <summary>Why they were left out ("made on another device, …"), or null.</summary>
    public string? DeviceBoundWhy;

    /// <summary>Things the user should know: what was not added and why.</summary>
    public List<string> Conflicts { get; } = new();
    public List<string> Notes { get; } = new();

    public bool HasChanges => Changes.Count > 0 || Sites != null || PhotosToAdd.Count > 0 || PhotosToReplace.Count > 0 || KeptToAdd.Count > 0;

    /// <summary>Plain-English lines for the preview.</summary>
    public IReadOnlyList<string> Describe()
    {
        static string N(int n, string one, string many) => n.ToString(CultureInfo.InvariantCulture) + " " + (n == 1 ? one : many);
        var l = new List<string>();
        if (Mode == RestoreMode.Add)
        {
            l.Add($"Sightlines: {N(SightlinesAdded, "added", "added")}, {SightlinesHere} already here (kept as they are)" +
                  (PhotoRecordsAttached > 0 ? $"; {N(PhotoRecordsAttached, "photo", "photos")} attached to sightlines already here" : "") + ".");
            l.Add($"Survey sets: {SetsAdded} added, {SetsHere} already here.");
            l.Add($"Saved sites: {SitesAdded} added, {SitesHere} already here.");
            l.Add($"Photos: {PhotosToAdd.Count} added, {PhotosHere} already here" + (OrphansAdded > 0 ? $"; {N(OrphansAdded, "kept photo", "kept photos")} of deleted sightlines listed again" : "") + ".");
            l.Add($"My lines: {LinesAdded} added, {LinesHere} already here. Instruments: {InstrumentsAdded} added, {InstrumentsHere} already here.");
            l.Add($"Settings: {SettingsSet} this phone did not have are set; {SettingsKept} it already has are kept as they are.");
        }
        else
        {
            l.Add($"Sightlines: {SightlinesInBackup}, survey sets: {SetsInBackup}, saved sites: {SitesInBackup}, photos: {PhotosInBackup} (as in the backup).");
            l.Add($"Settings: {SettingsSet} set from the backup, {SettingsRemoved} reset to the default (not in the backup).");
            if (PhotosKeptAsOrphans > 0)
                l.Add($"{N(PhotosKeptAsOrphans, "photo", "photos")} on this phone but not in the backup {(PhotosKeptAsOrphans == 1 ? "is" : "are")} kept, listed under Kept photos of deleted sightlines.");
        }
        if (KeptInBackup > 0)
            l.Add($"Kept copies (replaced horizon surveys, unreadable stored values or site files): {KeptToAdd.Count} put back, {KeptHere} already here (never overwritten).");
        if (DeviceBoundWhy != null)
            l.Add($"Sensor calibration (compass and tilt corrections, the Sun-sight record, camera scale, heading source): left out, because {DeviceBoundWhy}. " +
                  "This phone keeps its own; calibrate it here (Sun sight or horizon match) before measuring.");
        return l;
    }
}

/// <summary>What a restore did: the plan applied and the safety copy written first (null: none).</summary>
public sealed record RestoreResult(RestorePlan Plan, string? SafetyCopy);

/// <summary>
/// Restoring a backup (DECISIONS.md 2026-12-18 "Full backup"). <see cref="Plan"/> works out what would change;
/// <see cref="Commit"/> works it out again against the phone's data as it is then, writes a safety copy (required for
/// Replace, checked by reading it back), and applies every change; if any step fails, every step already done is undone
/// in reverse order and the phone's data is as it was.
/// <para>Add matches sightlines by <see cref="FieldData.SameSighting"/> (they have no id), survey sets and sites by
/// id (sites also by name and place, <see cref="SavedSites.Same"/>), photos by file name (with their SHA-256 compared),
/// my lines by kind, value, place and label, instruments by name, settings by key. Nothing on the phone is changed,
/// except that a sightline already here gains photo records it lacks, the site list and survey sets gain entries, and
/// sky options gain lines and instruments.</para>
/// </summary>
public static class BackupRestore
{
    private static readonly JsonSerializerOptions Json = BackupSnapshot.Json;

    public static RestorePlan Plan(BackupContent b, IBackupStore store, RestoreMode mode, DateTimeOffset nowUtc)
    {
        var plan = mode == RestoreMode.Add ? PlanAdd(b, store) : PlanReplace(b, store, nowUtc);
        PlanKept(plan, b, store);
        return plan;
    }

    /// <summary>True when the backup was made on this device, so its calibration settings apply here (review 2 #2).</summary>
    public static bool SameDevice(BackupManifest m, IBackupStore store) =>
        !string.IsNullOrEmpty(m.DeviceId) && string.Equals(m.DeviceId, store.DeviceId, StringComparison.Ordinal);

    /// <summary>Whether a backup setting is left out as another device's calibration; counts it and says why once.</summary>
    private static bool LeaveOut(string key, BackupContent b, IBackupStore store, RestorePlan plan)
    {
        if (!BackupKeys.DeviceBound.Contains(key) || SameDevice(b.Manifest, store)) return false;
        plan.DeviceBoundLeftOut++;
        plan.DeviceBoundWhy ??= string.IsNullOrEmpty(b.Manifest.DeviceId)
            ? $"the backup does not say which device it was made on ({(b.Manifest.Device is { Length: > 0 } d ? d : "unknown")}), so it may be another"
            : $"the backup was made on another device ({(b.Manifest.Device is { Length: > 0 } d2 ? d2 : "unknown")})";
        return true;
    }

    // ------------------------------------------------------------------------------------------------ Add

    private static RestorePlan PlanAdd(BackupContent b, IBackupStore store)
    {
        var plan = Counted(new RestorePlan { Mode = RestoreMode.Add }, b);
        var devLog = BackupSnapshot.Parse<List<Measurement>>(store.Get(BackupKeys.Measurements, PrefKind.String)?.Value, new());
        var devBook = BackupSnapshot.Parse(store.Get(BackupKeys.SurveySets, PrefKind.String)?.Value, new SurveyBook());
        var devOrphans = BackupSnapshot.Parse<List<OrphanPhoto>>(store.Get(BackupKeys.Orphans, PrefKind.String)?.Value, new());
        if (devLog == null || devBook == null || devOrphans == null)
            throw new BackupException("This phone's field log, survey sets or kept-photo list could not be read, so adding to them could lose them. " +
                                      "Nothing was changed. Replace everything first saves a copy of the phone's data as it is.");

        // Survey sets, by id.
        var sets = devBook.Sets.ToList();
        var addedSetIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var s in b.SurveyBook.Sets)
        {
            if (s == null) continue;
            if (sets.Any(x => x.Id == s.Id)) { plan.SetsHere++; continue; }
            sets.Add(s);
            addedSetIds.Add(s.Id);
            plan.SetsAdded++;
        }
        string? active = devBook.ActiveId;
        if (active == null && b.SurveyBook.ActiveId is { } ba && addedSetIds.Contains(ba) && sets.First(s => s.Id == ba) is { IsClosed: false }) active = ba;
        var closedHere = devBook.Sets.Where(s => s.IsClosed).Select(s => s.Id).ToHashSet(StringComparer.Ordinal);

        // Sightlines, by the same sighting.
        var log = devLog.ToList();
        bool logChanged = false;
        foreach (var bm in b.Measurements)
        {
            if (bm == null) continue;
            int i = log.FindIndex(x => FieldData.SameSighting(x, bm));
            if (i >= 0)
            {
                plan.SightlinesHere++;
                foreach (var p in bm.Photos ?? Array.Empty<SightlinePhoto>())
                {
                    if (log[i].Photos?.Any(q => q.File == p.File) == true) continue;
                    log[i] = SightlinePhotos.Attach(log[i], p);
                    plan.PhotoRecordsAttached++;
                    logChanged = true;
                }
                continue;
            }
            var m = bm;
            if (m.Survey is { } sv && closedHere.Contains(sv.SetId))
            {
                plan.Conflicts.Add($"{FieldData.Title(m)}: its survey set \"{devBook.Sets.First(s => s.Id == sv.SetId).Name}\" is closed on this phone, so it is added outside the set.");
                m = m with { Survey = null };
            }
            log.Add(m);
            plan.SightlinesAdded++;
            logChanged = true;
        }

        // Kept photos of deleted sightlines: those not listed and not on a sightline.
        var orphans = devOrphans.ToList();
        var onSightlines = log.SelectMany(m => m.Photos ?? Array.Empty<SightlinePhoto>()).Select(p => p.File).ToHashSet(StringComparer.Ordinal);
        foreach (var o in b.Orphans)
        {
            if (o?.Photo == null || onSightlines.Contains(o.Photo.File) || orphans.Any(x => x.Photo.File == o.Photo.File)) continue;
            orphans.Add(o);
            plan.OrphansAdded++;
        }

        // Photo files, by name and content.
        foreach (var (name, staged) in b.Photos.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            string? here = SightlinePhotos.OwnPath(store.PhotoFolder, name);
            if (here == null) continue;
            if (!File.Exists(here)) { plan.PhotosToAdd.Add(name); continue; }
            if (Sha256(here) == staged.Sha256.ToLowerInvariant()) { plan.PhotosHere++; continue; }
            plan.Conflicts.Add($"Photo {name} differs from the one of that name on this phone: the phone's is kept (the backup's stays in the backup file).");
        }

        // Saved sites, by id or by name and place.
        var devSites = store.ReadSites();
        var siteList = devSites.Sites.ToList();
        foreach (var s in b.Sites.Sites)
        {
            if (siteList.Any(x => x.Id == s.Id || SavedSites.Same(x, s))) { plan.SitesHere++; continue; }
            if (SavedSites.Problem(s) is { } why) { plan.Conflicts.Add($"Saved site \"{s.Name}\" was not added: {why}"); continue; }
            siteList.Add(s);
            plan.SitesAdded++;
        }
        if (plan.SitesAdded > 0)
        {
            string? current = devSites.CurrentId ?? (b.Sites.CurrentId is { } bc && siteList.Any(s => s.Id == bc) ? bc : null);
            plan.Sites = new SiteBook { Format = devSites.Format, CurrentId = current, Sites = siteList };
        }

        // Settings: only those the phone does not have; sky options gain my lines and instruments.
        foreach (var p in b.Settings)
        {
            if (LeaveOut(p.Key, b, store, plan)) continue;
            var mine = store.Get(p.Key, p.Kind);
            if (mine == null) { plan.Changes.Add((p.Key, p)); plan.SettingsSet++; continue; }
            if (p.Key == BackupKeys.SkyOptions && MergeSky(mine.Value, p.Value, plan) is { } merged)
                plan.Changes.Add((p.Key, PrefValue.Of(p.Key, merged)));
            else plan.SettingsKept++;
        }

        // The field log keys: orphans first, then sets, then the log (a photo is never in neither list).
        if (plan.OrphansAdded > 0) plan.Changes.Insert(0, (BackupKeys.Orphans, PrefValue.Of(BackupKeys.Orphans, JsonSerializer.Serialize(orphans, Json))));
        if (plan.SetsAdded > 0 || active != devBook.ActiveId)
            plan.Changes.Insert(plan.OrphansAdded > 0 ? 1 : 0, (BackupKeys.SurveySets, PrefValue.Of(BackupKeys.SurveySets, JsonSerializer.Serialize(devBook with { Sets = sets, ActiveId = active }, Json))));
        if (logChanged)
            plan.Changes.Insert(plan.Changes.TakeWhile(c => c.Key is BackupKeys.Orphans or BackupKeys.SurveySets).Count(),
                (BackupKeys.Measurements, PrefValue.Of(BackupKeys.Measurements, JsonSerializer.Serialize(log, Json))));
        return plan;
    }

    /// <summary>The phone's sky options with the backup's lines and instruments it lacks appended (every other option and
    /// any property this version does not know kept as it is), or null when there is nothing to add.</summary>
    internal static string? MergeSky(string mineJson, string theirsJson, RestorePlan plan)
    {
        JsonObject? mine, theirs;
        try { mine = JsonNode.Parse(mineJson) as JsonObject; theirs = JsonNode.Parse(theirsJson) as JsonObject; }
        catch (JsonException) { plan.Conflicts.Add("The sky options (my lines, instruments) could not be read: this phone's are kept."); return null; }
        if (mine == null || theirs == null) return null;

        static string LineKey(JsonNode? n) => n is JsonObject o
            ? string.Join("|", (string?)o["kind"] ?? "", Num(o["valueDeg"]), Num(o["latDeg"]), Num(o["lonDeg"]), ((string?)o["label"] ?? "").Trim().ToLowerInvariant())
            : n?.ToJsonString() ?? "";
        static string InstrumentKey(JsonNode? n) => n is JsonObject o ? ((string?)o["name"] ?? "").Trim().ToLowerInvariant() : n?.ToJsonString() ?? "";

        bool changed = false;
        changed |= Append(mine, theirs, "userLines", LineKey, ref plan.LinesAdded, ref plan.LinesHere);
        changed |= Append(mine, theirs, "instruments", InstrumentKey, ref plan.InstrumentsAdded, ref plan.InstrumentsHere);
        return changed ? mine.ToJsonString() : null;
    }

    private static string Num(JsonNode? n)
    {
        try { return n == null ? "0" : n.GetValue<double>().ToString("R", CultureInfo.InvariantCulture); }
        catch (Exception e) when (e is FormatException or InvalidOperationException) { return n!.ToJsonString(); }
    }

    private static bool Append(JsonObject mine, JsonObject theirs, string name, Func<JsonNode?, string> key, ref int added, ref int here)
    {
        if (theirs[name] is not JsonArray from || from.Count == 0) return false;
        if (mine[name] is not JsonArray to) { to = new JsonArray(); mine[name] = to; }
        var have = to.Select(key).ToHashSet(StringComparer.Ordinal);
        bool changed = false;
        foreach (var n in from)
        {
            if (!have.Add(key(n))) { here++; continue; }
            to.Add(n?.DeepClone());
            added++;
            changed = true;
        }
        return changed;
    }

    // ------------------------------------------------------------------------------------------------ Replace

    private static RestorePlan PlanReplace(BackupContent b, IBackupStore store, DateTimeOffset nowUtc)
    {
        var plan = Counted(new RestorePlan { Mode = RestoreMode.Replace }, b);

        // Photos on the phone the backup does not have: kept, and listed as kept photos (never deleted).
        var devLog = BackupSnapshot.Parse<List<Measurement>>(store.Get(BackupKeys.Measurements, PrefKind.String)?.Value, new()) ?? new();
        var devOrphans = BackupSnapshot.Parse<List<OrphanPhoto>>(store.Get(BackupKeys.Orphans, PrefKind.String)?.Value, new()) ?? new();
        // A field-log value the backup has none readable of stays as the phone has it (review 2 #1), with its photos.
        var keptLog = b.DataUnreadable(BackupKeys.Measurements) ? devLog : new List<Measurement>();
        var orphans = b.DataUnreadable(BackupKeys.Orphans) ? devOrphans.ToList() : b.Orphans.ToList();
        var backupNamed = b.Measurements.Concat(keptLog).SelectMany(m => m?.Photos ?? Array.Empty<SightlinePhoto>()).Select(p => p.File)
            .Concat(orphans.Select(o => o.Photo.File)).ToHashSet(StringComparer.Ordinal);
        string folder = store.PhotoFolder;
        var devFiles = Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder).Select(Path.GetFileName).Where(SightlinePhotos.IsOwnFileName).Select(n => n!).OrderBy(n => n, StringComparer.Ordinal).ToList()
            : new List<string>();
        string why = "kept when a backup replaced this phone's data, " + nowUtc.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC";
        foreach (var f in devFiles)
        {
            if (backupNamed.Contains(f)) continue;
            var rec = devLog.SelectMany(m => (m.Photos ?? Array.Empty<SightlinePhoto>()).Select(p => (p, Title: FieldData.Title(m)))).FirstOrDefault(x => x.p.File == f);
            var orphan = rec.p != null ? new OrphanPhoto(rec.p, rec.Title + " (" + why + ")", nowUtc.ToUniversalTime())
                : devOrphans.FirstOrDefault(o => o.Photo.File == f)
                  ?? new OrphanPhoto(new SightlinePhoto { File = f, Label = "photo", AddedUtc = nowUtc.ToUniversalTime(), Bytes = new FileInfo(Path.Combine(folder, f)).Length }, why, nowUtc.ToUniversalTime());
            orphans.Add(orphan);
            plan.PhotosKeptAsOrphans++;
        }

        // Settings: the field log as stored in the backup, then every other key as in the backup or removed.
        void Put(string key, string? text)
        {
            if (text != null) { plan.Changes.Add((key, PrefValue.Of(key, text))); }
            else if (b.DataUnreadable(key)) { /* the backup has none that reads: the phone's own is kept (Counted says so) */ }
            else if (store.Get(key, PrefKind.String) != null) plan.Changes.Add((key, null));
        }
        Put(BackupKeys.Orphans, plan.PhotosKeptAsOrphans > 0 ? JsonSerializer.Serialize(orphans, Json) : b.OrphansJson);
        Put(BackupKeys.SurveySets, b.SurveySetsJson);
        Put(BackupKeys.Measurements, b.MeasurementsJson);

        var theirs = b.Settings.ToDictionary(p => p.Key, StringComparer.Ordinal);
        var keys = BackupKeys.Settings.Keys.Concat(store.DynamicKeys().Where(BackupKeys.IsDynamic)).Concat(theirs.Keys)
            .Distinct(StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal);
        foreach (var key in keys)
        {
            // Another device's calibration is neither set nor removed: this device keeps its own (review 2 #2).
            if (BackupKeys.DeviceBound.Contains(key) && !SameDevice(b.Manifest, store))
            {
                if (theirs.ContainsKey(key)) LeaveOut(key, b, store, plan);
                continue;
            }
            var kind = BackupKeys.KindOf(key)!.Value;
            PrefValue? mine;
            try { mine = store.Get(key, kind); } catch (Exception) { mine = null; }
            if (theirs.TryGetValue(key, out var p))
            {
                if (mine != p) { plan.Changes.Add((key, p)); plan.SettingsSet++; }
            }
            else if (mine != null) { plan.Changes.Add((key, null)); plan.SettingsRemoved++; }
        }

        plan.Sites = new SiteBook { Format = b.Sites.Format, CurrentId = b.Sites.CurrentId, Sites = b.Sites.Sites.ToList() };

        foreach (var (name, staged) in b.Photos.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            string? here = SightlinePhotos.OwnPath(folder, name);
            if (here == null) continue;
            if (!File.Exists(here)) { plan.PhotosToAdd.Add(name); continue; }
            if (Sha256(here) == staged.Sha256.ToLowerInvariant()) { plan.PhotosHere++; continue; }
            plan.PhotosToReplace.Add(name);
            plan.Conflicts.Add($"Photo {name} differs from the one of that name on this phone: the backup's replaces it (the phone's is in the safety copy).");
        }
        return plan;
    }

    /// <summary>Kept copies: put back only where no file of that name is (a different one of that name stays as it is).</summary>
    private static void PlanKept(RestorePlan plan, BackupContent b, IBackupStore store)
    {
        var folders = store.KeptFolders;
        foreach (var k in b.Kept)
        {
            plan.KeptInBackup++;
            if (!folders.TryGetValue(k.Folder, out var dir) || string.IsNullOrEmpty(dir))
            {
                plan.Notes.Add($"Kept copy {k.Name}: this device has no {k.Folder} folder for it; it stays in the backup file.");
                continue;
            }
            string here = Path.Combine(dir, k.Name);
            if (!File.Exists(here) && !Directory.Exists(here)) { plan.KeptToAdd.Add(k); continue; }
            if (File.Exists(here) && Sha256(here) == k.Sha256.ToLowerInvariant()) { plan.KeptHere++; continue; }
            plan.KeptHere++;
            plan.Conflicts.Add($"Kept copy {k.Name} differs from the one of that name on this phone: the phone's is kept (the backup's stays in the backup file).");
        }
    }

    private static RestorePlan Counted(RestorePlan plan, BackupContent b)
    {
        plan.SightlinesInBackup = b.Measurements.Count;
        plan.SetsInBackup = b.SurveyBook.Sets.Count;
        plan.SitesInBackup = b.Sites.Sites.Count;
        plan.PhotosInBackup = b.Photos.Count;
        foreach (var k in b.SkippedSettings) plan.Notes.Add($"Setting {k} in the backup is not one this version of the app uses: left out.");
        if (b.Extras.Count > 0) plan.Notes.Add($"{b.Extras.Count} file(s) in the ZIP are not part of the backup and were not read.");
        if (b.Manifest.MissingPhotos.Count > 0)
            plan.Notes.Add($"{b.Manifest.MissingPhotos.Count} photo(s) named in the backup's data were already missing on the phone it was made on.");
        foreach (var key in b.UnreadableText.Keys.OrderBy(k => k, StringComparer.Ordinal))
            plan.Notes.Add(b.DataUnreadable(key)
                ? $"{BackupSnapshot.What(key)} in this backup could not be read (it could not be read on the phone it was made on either): it is left out" +
                  (plan.Mode == RestoreMode.Replace ? " and this phone's own is kept" : "") + "; everything else is restored. The text stays in the backup file."
                : $"{BackupSnapshot.What(key)} as stored on the phone the backup was made on could not be read there; the backup holds what that phone showed, " +
                  $"which is restored. The unreadable text is left out; it stays in the backup file ({BackupWriter.UnreadablePath(key)}).");
        return plan;
    }

    // ------------------------------------------------------------------------------------------------ commit

    /// <summary>
    /// Plan again against the phone's data as it is now, then apply. <paramref name="writeSafetyCopy"/> writes a backup of
    /// the phone's data as it is (with photos when its argument is true) and returns its path: for Replace it is required
    /// and checked by reading it back before anything is changed; for Add it is written without photos (Add never changes a
    /// photo) when given. On any failure everything already changed is put back and a <see cref="BackupException"/> says
    /// what happened.
    /// </summary>
    public static RestoreResult Commit(BackupContent b, IBackupStore store, RestoreMode mode, DateTimeOffset nowUtc, Func<bool, string>? writeSafetyCopy)
    {
        var plan = Plan(b, store, mode, nowUtc);
        if (!plan.HasChanges) return new RestoreResult(plan, null);

        string? safety = null;
        if (mode == RestoreMode.Replace && writeSafetyCopy == null)
            throw new BackupException("Replace everything needs a safety copy of this phone's data first. Nothing was changed.");
        if (writeSafetyCopy != null)
        {
            try
            {
                safety = writeSafetyCopy(mode == RestoreMode.Replace);
                BackupReader.Verify(safety);
            }
            catch (Exception ex)
            {
                throw new BackupException("The safety copy of this phone's data could not be written or did not check out (" + ex.Message + "). Nothing was changed.", ex);
            }
        }

        var undo = new Stack<(string What, Action Do)>();
        string folder = store.PhotoFolder;
        string displaced = Path.Combine(b.StagingFolder, "displaced");
        try
        {
            if (plan.PhotosToAdd.Count + plan.PhotosToReplace.Count > 0) Directory.CreateDirectory(folder);
            foreach (var name in plan.PhotosToReplace)
            {
                string here = SightlinePhotos.OwnPath(folder, name)!;
                Directory.CreateDirectory(displaced);
                string aside = Path.Combine(displaced, name);
                File.Move(here, aside);
                undo.Push(("put back photo " + name, () => { if (File.Exists(here)) File.Delete(here); File.Move(aside, here); }));
                CopyIn(b.Photos[name], here, undo);
            }
            foreach (var name in plan.PhotosToAdd) CopyIn(b.Photos[name], SightlinePhotos.OwnPath(folder, name)!, undo);
            foreach (var k in plan.KeptToAdd)
            {
                string dir = store.KeptFolders[k.Folder];
                if (!Directory.Exists(dir)) { Directory.CreateDirectory(dir); undo.Push(("remove the folder " + k.Folder, () => { if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir); })); }
                CopyIn(new StagedPhoto(k.Name, k.Path, k.Bytes, k.Sha256), Path.Combine(dir, k.Name), undo);
            }

            if (plan.Sites != null)
            {
                var old = store.ReadSites();
                store.WriteSites(plan.Sites);
                undo.Push(("put back the saved sites", () => store.WriteSites(old)));
            }

            void Apply(string key, PrefValue? value)
            {
                var kind = value?.Kind ?? BackupKeys.KindOf(key) ?? PrefKind.String;
                PrefValue? old;
                try { old = store.Get(key, kind); } catch (Exception) { old = null; }
                if (old == value) return;
                if (value == null) store.Remove(key); else store.Set(value);
                undo.Push(("put back setting " + key, () => { if (old == null) store.Remove(key); else store.Set(old); }));
            }
            foreach (var (key, value) in plan.Changes)
            {
                Apply(key, value);
                // A guarded value's previous copy goes with it (review 2 #3, #6): set to what was restored, or removed
                // with it, so a later fallback to the previous copy can never bring back the data from before the restore.
                if (BackupKeys.Guarded.Contains(key))
                {
                    string prev = key + GuardedJson<object>.PrevSuffix;
                    Apply(prev, value == null ? null : PrefValue.Of(prev, value.Value));
                }
            }
        }
        catch (Exception ex)
        {
            var failed = new List<string>();
            while (undo.Count > 0)
            {
                var (what, act) = undo.Pop();
                try { act(); } catch (Exception) { failed.Add(what); }
            }
            string where = safety != null ? " The safety copy is " + Path.GetFileName(safety) + "." : "";
            throw new BackupException(failed.Count == 0
                ? $"The restore failed ({ex.Message}); everything was put back as it was.{where}"
                : $"The restore failed ({ex.Message}) and these could not be put back: {string.Join("; ", failed)}.{where}", ex);
        }

        // The phone's own photos that were replaced are in the checked safety copy.
        foreach (var name in plan.PhotosToReplace)
            try { File.Delete(Path.Combine(displaced, name)); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        try { if (Directory.Exists(displaced) && !Directory.EnumerateFileSystemEntries(displaced).Any()) Directory.Delete(displaced); } catch (IOException) { }
        return new RestoreResult(plan, safety);
    }

    /// <summary>Copy a staged photo into place: to a temporary name, checked against its SHA-256, then moved (never over a file).</summary>
    private static void CopyIn(StagedPhoto p, string target, Stack<(string, Action)> undo)
    {
        string temp = target + ".restore.tmp";
        if (Directory.Exists(temp) || File.Exists(temp)) throw new IOException("The temporary name is taken: " + temp);
        File.Copy(p.Path, temp);
        try
        {
            if (Sha256(temp) != p.Sha256.ToLowerInvariant()) throw new IOException("The copy of " + p.File + " does not match its checksum.");
            File.Move(temp, target, overwrite: false);
        }
        catch
        {
            try { File.Delete(temp); } catch (IOException) { }
            throw;
        }
        undo.Push(("remove added photo " + p.File, () => { if (File.Exists(target)) File.Delete(target); }));
    }

    internal static string Sha256(string path)
    {
        using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Convert.ToHexStringLower(SHA256.HashData(f));
    }
}
