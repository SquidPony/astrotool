using AstroTool.Core.Sky;

namespace AstroTool.Services;

/// <summary>
/// The field log of recorded sightlines and its survey sets, persisted on the device. The sets are saved under their
/// own key, so a log saved before them loads unchanged (no sets, nothing active). Photos: each sightline's records
/// (<see cref="Measurement.Photos"/>) and the list of kept photos whose sightline was deleted (<see cref="Orphans"/>);
/// the files themselves are handled by SightlinePhotoService, never here.
/// </summary>
public sealed class MeasurementStore
{
    private const string Key = "measurements.v1";
    private const string SetsKey = "surveysets.v1";
    private const string OrphansKey = "photoorphans.v1";
    private readonly List<Measurement> _items;
    private SurveyBook _book;
    private List<OrphanPhoto> _orphans;

    public MeasurementStore()
    {
        _items = SkySettings.Load<List<Measurement>>(Key) ?? new();
        _book = SkySettings.Load<SurveyBook>(SetsKey) ?? new SurveyBook();
        _orphans = SkySettings.Load<List<OrphanPhoto>>(OrphansKey) ?? new();
    }

    /// <summary>Read the log, its survey sets and the kept-photo list again from storage, as a new store would (after a
    /// restore from backup wrote them: BackupService). Nothing is saved.</summary>
    public void Reload()
    {
        var fresh = new MeasurementStore();
        _items.Clear();
        _items.AddRange(fresh._items);
        _book = fresh._book;
        _orphans = fresh._orphans;
        Changed?.Invoke();
    }

    /// <summary>Wall clock for survey-set times (a test can set it).</summary>
    public Func<DateTimeOffset> Clock { get; set; } = () => DateTimeOffset.UtcNow;

    public IReadOnlyList<Measurement> Items => _items;
    public event Action? Changed;

    /// <summary>Add a new sightline; while a survey set is active it joins that set.</summary>
    public void Add(Measurement m) { _items.Add(SurveySets.Join(m, Active, Clock())); Save(); }

    /// <summary>Delete a sightline. A member of a survey set is never deleted (exclude it with a reason instead): false.
    /// Its photos are kept, moved to <see cref="Orphans"/> (the caller may then delete them, after asking).</summary>
    public bool Remove(Measurement m)
    {
        if (SetOf(m) != null) return false;
        if (!_items.Remove(m)) return false;
        KeepOrphans(new[] { m });
        Save();
        return true;
    }

    /// <summary>Put <paramref name="edited"/> in the place of <paramref name="original"/> (the same instance from
    /// <see cref="Items"/>), keeping the log's order and its survey-set membership. False, and nothing saved, when the
    /// original is no longer there or belongs to a closed set (read-only).</summary>
    public bool Replace(Measurement original, Measurement edited)
    {
        int i = _items.FindIndex(x => ReferenceEquals(x, original));
        if (i < 0 || SetOf(original) is { IsClosed: true }) return false;
        // Photos change only through AddPhoto and RemovePhoto, so an edit begun before a photo was added keeps it.
        _items[i] = edited with { Survey = original.Survey, Photos = original.Photos };
        Save();
        return true;
    }

    /// <summary>Delete every sightline that is in no survey set; members stay. Their photos are kept in
    /// <see cref="Orphans"/>. The number deleted.</summary>
    public int Clear()
    {
        var gone = _items.Where(m => SetOf(m) == null).ToList();
        int n = _items.RemoveAll(m => SetOf(m) == null);
        KeepOrphans(gone);
        Save();
        return n;
    }

    // ------------------------------------------------------------ photos (records only; the files: SightlinePhotoService)

    /// <summary>The sightline in the log now: the same instance, else the same sighting (time within 1 s, azimuth within
    /// 0.0005°), as it may have been edited while the camera was open. -1 when gone.</summary>
    public int IndexOf(Measurement m)
    {
        int i = _items.FindIndex(x => ReferenceEquals(x, m));
        return i >= 0 ? i : _items.FindIndex(x => FieldData.SameSighting(x, m));
    }

    /// <summary>Attach a photo record to a sightline (also in a closed survey set: a photo changes no number). The
    /// sightline as saved, or null when it is no longer in the log.</summary>
    public Measurement? AddPhoto(Measurement m, SightlinePhoto photo)
    {
        int i = IndexOf(m);
        if (i < 0) return null;
        _items[i] = SightlinePhotos.Attach(_items[i], photo);
        Save();
        return _items[i];
    }

    /// <summary>Take a photo record off a sightline (the caller then deletes the app's copy). Refused in a closed survey
    /// set, whose records stay as they were closed. Null when done (<paramref name="saved"/> is the sightline as saved),
    /// else why not.</summary>
    public string? RemovePhoto(Measurement m, string file, out Measurement? saved)
    {
        saved = null;
        int i = IndexOf(m);
        if (i < 0) return "That sightline is no longer in the log.";
        if (SetOf(_items[i]) is { IsClosed: true } cs) return $"It is in the closed survey set \"{cs.Name}\": its photos stay as they are.";
        if (_items[i].Photos?.Any(p => p.File == file) != true) return "That photo is no longer on the sightline.";
        _items[i] = SightlinePhotos.Detach(_items[i], file);
        Save();
        saved = _items[i];
        return null;
    }

    /// <summary>Kept photos of deleted sightlines, oldest first.</summary>
    public IReadOnlyList<OrphanPhoto> Orphans => _orphans;

    /// <summary>Take photos off the orphaned list (after their files were deleted). The number taken off.</summary>
    public int ForgetOrphans(IEnumerable<string> files)
    {
        var set = files.ToHashSet(StringComparer.Ordinal);
        int n = _orphans.RemoveAll(o => set.Contains(o.Photo.File));
        if (n > 0) SaveOrphans();
        return n;
    }

    private void KeepOrphans(IEnumerable<Measurement> deleted)
    {
        var add = deleted.SelectMany(m => SightlinePhotos.Orphans(m, Clock())).Where(o => _orphans.All(x => x.Photo.File != o.Photo.File)).ToList();
        if (add.Count == 0) return;
        _orphans.AddRange(add);
        // Saved before the log, so a photo is never left in neither list.
        SkySettings.Store(OrphansKey, _orphans);
    }

    private void SaveOrphans() { SkySettings.Store(OrphansKey, _orphans); Changed?.Invoke(); }

    /// <summary>
    /// Append the sightlines of an import that are not already in the log (same time within 1 s and azimuth within
    /// 0.0005°: <see cref="FieldData.SameSighting"/>), worked out against the log as it is now. Never removes or
    /// changes a saved sightline; saves once, and only when something was added. Imported sightlines join no survey
    /// set (<see cref="SurveySets.ForImport"/>) and bring no photo records (their files are not on this device).
    /// </summary>
    public FieldMerge Merge(IEnumerable<Measurement> incoming)
    {
        var plan = FieldData.PlanMerge(_items, incoming.Select(m => SurveySets.ForImport(m) with { Photos = null }));
        if (plan.ToAdd.Count == 0) return plan;
        _items.AddRange(plan.ToAdd);
        Save();
        return plan;
    }

    private void Save() { SkySettings.Store(Key, _items); Changed?.Invoke(); }

    public string Csv() => Measurements.ToCsv(_items);

    // ------------------------------------------------------------ survey sets

    /// <summary>Every survey set, oldest first.</summary>
    public IReadOnlyList<SurveySet> Sets => _book.Sets;

    /// <summary>The open set new sightlines join, or null.</summary>
    public SurveySet? Active => _book.ActiveId is { } id ? _book.Sets.FirstOrDefault(s => s.Id == id && !s.IsClosed) : null;

    public SurveySet? Set(string? id) => id == null ? null : _book.Sets.FirstOrDefault(s => s.Id == id);

    /// <summary>The set a sightline is in (null: none, or a set no longer known).</summary>
    public SurveySet? SetOf(Measurement m) => Set(m.Survey?.SetId);

    public SurveySetView View(SurveySet set) => SurveySets.View(set, _items);

    /// <summary>A new set, active at once: sightlines recorded from now on join it.</summary>
    public SurveySet CreateSet(string name, SurveyRules rules)
    {
        var set = SurveySets.Create(name, rules, Clock());
        _book = _book with { Sets = _book.Sets.Append(set).ToList(), ActiveId = set.Id };
        SaveSets();
        return set;
    }

    /// <summary>Make an open set the one new sightlines join (null: none). False for a closed or unknown set.</summary>
    public bool SetActive(string? id)
    {
        if (id != null && Set(id) is not { IsClosed: false }) return false;
        _book = _book with { ActiveId = id };
        SaveSets();
        return true;
    }

    public string? RenameSet(string id, string name) => Update(id, s => (SurveySets.Rename(s, name, Clock(), out var why), why));

    public string? AmendRules(string id, SurveyRules rules) =>
        Update(id, s => (SurveySets.Amend(s, rules, View(s).Members.Count, Clock(), out var why), why));

    /// <summary>Close a set (read-only from now on); it stops being active.</summary>
    public string? CloseSet(string id)
    {
        var why = Update(id, s => (SurveySets.Close(s, Clock()), null));
        if (why == null && _book.ActiveId == id) { _book = _book with { ActiveId = null }; SaveSets(); }
        return why;
    }

    /// <summary>Exclude a member of its set from the analysis, with a reason. Null when done, else why not.</summary>
    public string? Exclude(Measurement m, string reason) =>
        Change(m, s => SurveySets.Exclude(s, m, reason, Clock(), out var why) is { } r ? (r, null) : (null, why));

    /// <summary>Take an exclusion back. Null when done, else why not.</summary>
    public string? Include(Measurement m) =>
        Change(m, s => SurveySets.Include(s, m, Clock(), out var why) is { } r ? (r, null) : (null, why));

    private string? Change(Measurement m, Func<SurveySet, ((SurveySet Set, Measurement Measurement)? Result, string? Why)> f)
    {
        int i = _items.FindIndex(x => ReferenceEquals(x, m));
        if (i < 0) return "That sightline is no longer in the log.";
        if (SetOf(m) is not { } set) return "That sightline is not in a survey set.";
        var (r, why) = f(set);
        if (r is not { } done) return why;
        _items[i] = done.Measurement;
        _book = _book with { Sets = _book.Sets.Select(s => s.Id == set.Id ? done.Set : s).ToList() };
        SkySettings.Store(SetsKey, _book);
        Save();
        return null;
    }

    private string? Update(string id, Func<SurveySet, (SurveySet? Set, string? Why)> f)
    {
        if (Set(id) is not { } set) return "No such survey set.";
        var (changed, why) = f(set);
        if (changed is null) return why;
        if (!ReferenceEquals(changed, set))
        {
            _book = _book with { Sets = _book.Sets.Select(s => s.Id == id ? changed : s).ToList() };
            SaveSets();
        }
        return null;
    }

    private void SaveSets() { SkySettings.Store(SetsKey, _book); Changed?.Invoke(); }
}
