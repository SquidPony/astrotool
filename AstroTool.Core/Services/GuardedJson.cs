using System.Text.Json;

namespace AstroTool.Core.Services;

/// <summary>
/// One JSON value of the owner's data kept in the app's settings (the field log, survey sets, kept photos), guarded the
/// way <see cref="SiteStore"/> guards the site file (review 2026-12-18 #6):
/// <list type="bullet">
/// <item>A stored value that cannot be read is never overwritten unseen: its raw text is first copied to a new file in
/// the set-aside folder (<see cref="SetAside"/>), and the previous good copy (<see cref="PrevKey"/>) is used if it reads.
/// If the copy cannot be written, saving is refused (<see cref="Blocked"/>) so the value stays as it is.</item>
/// <item>Each save first keeps the value it replaces under <see cref="PrevKey"/> (when it was readable).</item>
/// <item>A failed save is reported (<see cref="Save"/> returns why, <see cref="LastError"/> keeps it), not only logged.</item>
/// </list>
/// The settings store is reached through <c>get</c> and <c>set</c> (MAUI Preferences in the app), so this is testable.
/// </summary>
public sealed class GuardedJson<T> where T : class
{
    public const string PrevSuffix = ".prev";

    private readonly Func<string, string?> _get;
    private readonly Action<string, string> _set;
    private readonly string _setAsideDir;
    private readonly JsonSerializerOptions _json;
    private readonly Func<DateTime> _utcNow;
    private readonly List<string> _notes = new();
    private string? _lastGood; // the raw text now under Key, when it is known to read

    public GuardedJson(string key, string what, Func<string, string?> get, Action<string, string> set, string setAsideDir,
        JsonSerializerOptions json, Func<DateTime>? utcNow = null)
    {
        Key = key; What = what; _get = get; _set = set; _setAsideDir = setAsideDir; _json = json;
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
    }

    public string Key { get; }

    /// <summary>The previous good copy's key.</summary>
    public string PrevKey => Key + PrevSuffix;

    /// <summary>What the value is, for the notes ("The field log").</summary>
    public string What { get; }

    /// <summary>What happened on loading (set aside, restored from the previous copy), for the screen and the log.</summary>
    public IReadOnlyList<string> Notes => _notes;

    /// <summary>The stored value could not be read and could not be set aside: saving is refused so it is not lost.</summary>
    public bool Blocked { get; private set; }

    /// <summary>Why the last save failed; null after a save that worked.</summary>
    public string? LastError { get; private set; }

    /// <summary>The stored value; null when there is none (or nothing readable, after setting the unreadable one aside).</summary>
    public T? Load()
    {
        string? raw;
        try { raw = _get(Key); }
        catch (Exception ex) { Blocked = true; _notes.Add($"{What} could not be read from the app's settings ({ex.Message}); nothing will be saved over it."); return null; }
        if (raw == null) return null;
        if (TryParse(raw, out var value, out var error)) { _lastGood = raw; return value; }

        // Unreadable: keep the raw text before anything can replace it.
        try
        {
            string path = SetAside.Write(_setAsideDir, Stem(Key) + "-unreadable", "json", raw, _utcNow());
            _notes.Add($"{What} could not be read ({error}); it was kept as {Path.GetFileName(path)} in the app's set-aside folder.");
        }
        catch (Exception ex)
        {
            Blocked = true;
            _notes.Add($"{What} could not be read ({error}) and could not be kept aside ({ex.Message}); nothing will be saved over it until this is resolved.");
        }
        string? prev = null;
        try { prev = _get(PrevKey); } catch (Exception) { }
        if (prev != null && TryParse(prev, out var older, out _))
        {
            _notes.Add($"{What} was restored from its previous saved copy (it may lack the last change made before the problem).");
            _lastGood = prev;
            return older;
        }
        if (!Blocked) _notes.Add($"No readable earlier copy of {What.ToLowerInvariant()} was found; it starts empty, and the unreadable one stays in the set-aside folder.");
        return null;
    }

    /// <summary>Save the value (keeping the one it replaces under <see cref="PrevKey"/>). Null when saved, else why not.</summary>
    public string? Save(T value)
    {
        if (Blocked)
            return LastError = $"Not saved: {What.ToLowerInvariant()} on this device could not be read or kept aside, so it is not overwritten.";
        try
        {
            string json = JsonSerializer.Serialize(value, _json);
            if (_lastGood != null && _lastGood != json) _set(PrevKey, _lastGood);
            _set(Key, json);
            _lastGood = json;
            LastError = null;
            return null;
        }
        catch (Exception ex)
        {
            return LastError = $"Not saved: {What.ToLowerInvariant()} could not be written ({ex.Message}). It is still on screen; export it before closing the app.";
        }
    }

    private bool TryParse(string raw, out T? value, out string? error)
    {
        value = null; error = null;
        try
        {
            value = JsonSerializer.Deserialize<T>(raw, _json);
            if (value == null) { error = "empty"; return false; }
            return true;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException or InvalidOperationException)
        {
            error = ex.Message;
            return false;
        }
    }

    private static string Stem(string key) => new(key.Select(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_').ToArray());
}
