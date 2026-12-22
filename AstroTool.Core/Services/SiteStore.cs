using System.Text;
using System.Text.Json;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Services;

/// <summary>
/// The observer's saved sites on the device: one JSON file (<see cref="FileName"/>) in the app's own data directory,
/// written to a temporary file and moved over the old one, with the previous version kept as <c>.bak</c>. On first run
/// the single site saved by earlier versions, and the horizon saved for its position, are copied into the list
/// (<see cref="SavedSites.FromLegacy"/>); the old settings are never removed. An unreadable file is moved aside (never
/// deleted) and the backup used. Thread-safe; every change is saved before it returns.
/// <para>Persistence audit 2026-12-21: the new file is flushed to disk before it is moved into place; the backup is
/// rotated only from a file known to read (an unreadable file left in place is never copied over a good backup); an
/// unreadable backup is set aside too before a save could replace it; and an unreadable file that can be neither moved
/// nor copied aside is never written over (saving is refused, <see cref="SaveRefusal"/>).</para>
/// </summary>
public sealed class SiteStore
{
    public const string FileName = "sites.v1.json";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly string _path;
    private readonly object _gate = new();
    private SiteBook _book;
    private bool _mainReads;     // the file at _path is known to read (loaded, or written by this store)
    private bool _keepBak;       // the .bak did not read and could not be set aside: never rotate over it
    private string? _refusal;    // the file did not read and could not be set aside: never write over it

    /// <summary>What happened while loading (migration, a backup used, a file set aside), for the log and Settings.</summary>
    public IReadOnlyList<string> LoadNotes { get; }

    /// <summary>The notes of <see cref="LoadNotes"/> that are problems (a file set aside, the backup used): Settings shows
    /// these as warnings (review 2026-12-18 #7). Empty after a normal load or a migration.</summary>
    public IReadOnlyList<string> LoadProblems { get; private set; } = Array.Empty<string>();

    private SiteStore(string path, SiteBook book, List<string> notes) { _path = path; _book = book; LoadNotes = notes; }

    /// <summary>
    /// Open the list in <paramref name="directory"/> (which must exist). <paramref name="legacy"/> reads the app's old
    /// settings by key (MAUI Preferences); it is used only when there is no list file and no backup yet.
    /// </summary>
    public static SiteStore Open(string directory, Func<string, string?> legacy)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Path.IsPathRooted(directory)) throw new ArgumentException("The site directory must be a full path", nameof(directory));
        if (!Directory.Exists(directory)) throw new DirectoryNotFoundException("No such directory: " + directory);
        string path = Path.Combine(directory, FileName);
        var notes = new List<string>();

        SiteBook? book = null;
        bool mainReads = false, keepBak = false;
        string? refusal = null;
        if (File.Exists(path))
        {
            book = TryRead(path, out var error);
            mainReads = book != null;
            if (book == null)
            {
                if (KeepAside(path, out var aside, out var why)) notes.Add($"The saved-site file could not be read ({error}); it was kept as {Path.GetFileName(aside)}.");
                else notes.Add(refusal = $"The saved-site file could not be read ({error}) or kept aside ({why}), so nothing is saved over it.");
            }
        }
        if (book == null && File.Exists(path + ".bak"))
        {
            book = TryRead(path + ".bak", out var bakError);
            if (book != null) notes.Add("The saved sites were restored from the backup copy.");
            else if (KeepAside(path + ".bak", out var aside, out var why)) notes.Add($"The backup copy of the saved sites could not be read ({bakError}) either; it was kept as {Path.GetFileName(aside)}.");
            else { keepBak = true; notes.Add($"The backup copy of the saved sites could not be read ({bakError}) or kept aside ({why}); it is left as it is."); }
        }
        var problems = notes.ToList(); // so far only set-aside and backup notes
        var store = new SiteStore(path, book ?? new SiteBook(), notes) { LoadProblems = problems, _mainReads = mainReads, _keepBak = keepBak, _refusal = refusal };
        if (book == null && !File.Exists(path))
        {
            var migrated = SavedSites.FromLegacy(legacy);
            if (migrated.Sites.Count > 0)
            {
                store._book = migrated;
                store.SaveLocked();
                var s = migrated.Sites[0];
                notes.Add($"Your saved site \"{s.Name}\"{(s.Horizon != null ? " and its horizon" : "")} moved into the list of sites.");
            }
        }
        return store;
    }

    // Keep an unreadable file: moved to "<name>.unreadable-<time>", else copied there (then the original stays in place,
    // and is not trusted). False when neither worked.
    private static bool KeepAside(string file, out string aside, out string? why)
    {
        string stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        aside = file + ".unreadable-" + stamp;
        for (int n = 1; File.Exists(aside) || Directory.Exists(aside); n++) aside = file + ".unreadable-" + stamp + "-" + n;
        try { File.Move(file, aside); why = null; return true; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { why = ex.Message; }
        try { File.Copy(file, aside); why = null; return true; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { why += "; " + ex.Message; }
        return false;
    }

    /// <summary>Why nothing can be saved (the file did not read and could not be kept aside), or null.</summary>
    public string? SaveRefusal => _refusal;

    /// <summary>
    /// The current site as saved in <paramref name="directory"/>, read without changing anything (no migration, no file
    /// moved aside): for readers outside the app's screens, such as the home-screen widget. The backup copy is read when
    /// the file does not read. Null when neither reads or the list has no current site.
    /// </summary>
    public static SavedSite? ReadCurrent(string directory)
    {
        string path = Path.Combine(directory, FileName);
        foreach (var p in new[] { path, path + ".bak" })
            if (File.Exists(p) && TryRead(p, out _) is { } book) return book.Current;
        return null;
    }

    private static SiteBook? TryRead(string path, out string? error)
    {
        error = null;
        try
        {
            var book = JsonSerializer.Deserialize<SiteBook>(File.ReadAllText(path, Encoding.UTF8), Json);
            if (book == null) { error = "empty"; return null; }
            book.Sites ??= new();
            book.Sites.RemoveAll(s => s == null);
            // Sites written by hand or by a later build without an id still get one, so they can be switched and edited.
            for (int i = 0; i < book.Sites.Count; i++)
                if (string.IsNullOrWhiteSpace(book.Sites[i].Id)) book.Sites[i] = book.Sites[i] with { Id = SavedSite.NewId() };
            return book;
        }
        catch (Exception ex) when (ex is JsonException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            error = ex.Message;
            return null;
        }
    }

    public string FilePath => _path;

    /// <summary>A copy of the list as it is now.</summary>
    public IReadOnlyList<SavedSite> Sites { get { lock (_gate) return _book.Sites.ToList(); } }

    public SavedSite? Current { get { lock (_gate) return _book.Current; } }

    public SavedSite? Find(string id) { lock (_gate) return _book.Sites.Find(s => s.Id == id); }

    /// <summary>The site in the list that is the same as <paramref name="site"/> (<see cref="SavedSites.Same"/>), or null.</summary>
    public SavedSite? FindSame(SavedSite site) { lock (_gate) return _book.Sites.Find(s => SavedSites.Same(s, site)); }

    /// <summary>Add a site (with a fresh id), optionally making it current. Returns the stored site.</summary>
    public SavedSite Add(SavedSite site, bool makeCurrent)
    {
        if (SavedSites.Problem(site) is { } p) throw new ArgumentException(p);
        lock (_gate)
        {
            var s = site with { Id = SavedSite.NewId(), Name = SavedSites.CleanName(site.Name), Added = site.Added ?? DateTimeOffset.UtcNow };
            _book.Sites.Add(s);
            if (makeCurrent) _book.CurrentId = s.Id;
            SaveLocked();
            return s;
        }
    }

    /// <summary>Make the site current. False when there is no such site.</summary>
    public bool SetCurrent(string id)
    {
        lock (_gate)
        {
            if (_book.Sites.All(s => s.Id != id)) return false;
            if (_book.CurrentId == id) return true;
            _book.CurrentId = id;
            SaveLocked();
            return true;
        }
    }

    /// <summary>Change a site (its id is kept whatever <paramref name="change"/> returns). False when there is no such site.</summary>
    public bool Update(string id, Func<SavedSite, SavedSite> change)
    {
        lock (_gate)
        {
            int i = _book.Sites.FindIndex(s => s.Id == id);
            if (i < 0) return false;
            var s = change(_book.Sites[i]) with { Id = id };
            if (SavedSites.Problem(s) is { } p) throw new ArgumentException(p);
            _book.Sites[i] = s with { Name = SavedSites.CleanName(s.Name) };
            SaveLocked();
            return true;
        }
    }

    /// <summary>Remove a site from the list. The current site cannot be removed (switch first); nothing else (the field
    /// log, the old per-position horizon settings) is touched. False when it was not removed.</summary>
    public bool Remove(string id)
    {
        lock (_gate)
        {
            if (_book.CurrentId == id) return false;
            if (_book.Sites.RemoveAll(s => s.Id == id) == 0) return false;
            SaveLocked();
            return true;
        }
    }

    /// <summary>Work out an import against the list as it is now (nothing saved).</summary>
    public SiteMerge PlanImport(IEnumerable<SavedSite> incoming) { lock (_gate) return SavedSites.PlanMerge(_book.Sites, incoming); }

    /// <summary>Add the sites of an import that are not already in the list (planned again against the list as it is
    /// now). Never changes or removes a saved site; saves once, and only when something was added.</summary>
    public SiteMerge Import(IEnumerable<SavedSite> incoming)
    {
        lock (_gate)
        {
            var plan = SavedSites.PlanMerge(_book.Sites, incoming.Where(s => SavedSites.Problem(s) == null));
            if (plan.ToAdd.Count == 0) return plan;
            var now = DateTimeOffset.UtcNow;
            var added = plan.ToAdd.Select(s => s with { Id = SavedSite.NewId(), Name = SavedSites.CleanName(s.Name), Added = s.Added ?? now }).ToList();
            _book.Sites.AddRange(added);
            SaveLocked();
            return new SiteMerge(added, plan.Duplicates);
        }
    }

    /// <summary>A copy of the whole list as kept (sites and which is current), for a backup.</summary>
    public SiteBook Snapshot()
    {
        lock (_gate) return new SiteBook { Format = _book.Format, CurrentId = _book.CurrentId, Sites = _book.Sites.ToList() };
    }

    /// <summary>Put a whole list in place of this one (a restore from backup; the caller keeps the old list to put back).
    /// Sites without an id get one; a current id that names no site is dropped. Saved before it returns.</summary>
    public void ReplaceAll(SiteBook book)
    {
        ArgumentNullException.ThrowIfNull(book);
        lock (_gate)
        {
            var sites = (book.Sites ?? new()).Where(s => s != null).Select(s => string.IsNullOrWhiteSpace(s.Id) ? s with { Id = SavedSite.NewId() } : s).ToList();
            var previous = _book;
            _book = new SiteBook { Format = book.Format, CurrentId = sites.Any(s => s.Id == book.CurrentId) ? book.CurrentId : null, Sites = sites };
            try { SaveLocked(); }
            catch { _book = previous; throw; }
        }
    }

    private void SaveLocked()
    {
        if (_refusal != null) throw new IOException(_refusal);
        string json = JsonSerializer.Serialize(_book, Json);
        string temp = _path + ".tmp", bak = _path + ".bak";
        RefuseNonFile(_path); RefuseNonFile(temp); RefuseNonFile(bak);
        DurableFile.WriteAllText(temp, json);
        // Only a file known to read becomes the backup (never an unreadable one over a good backup).
        if (File.Exists(_path) && _mainReads && !_keepBak) File.Copy(_path, bak, overwrite: true);
        File.Move(temp, _path, overwrite: true);
        _mainReads = true;
    }

    private static void RefuseNonFile(string path)
    {
        if (Directory.Exists(path)) throw new IOException("A directory has the site file's name: " + path);
        if (File.Exists(path) && new FileInfo(path).Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("The site file's name is a link; not following it: " + path);
    }
}
