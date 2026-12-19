namespace AstroTool.Core.Services;

/// <summary>One file of saved settings: MAUI Preferences under one shared name (on Android one SharedPreferences file),
/// a dictionary in tests.</summary>
public interface IPrefFile
{
    /// <summary>The setting, read as <paramref name="kind"/>, or null when it is not saved.</summary>
    PrefValue? Get(string key, PrefKind kind);
    void Set(PrefValue value);
    void Remove(string key);
}

/// <summary>
/// Where the settings that calibrate one device's sensors (<see cref="BackupKeys.DeviceBound"/>) are kept: their own
/// file, <see cref="SharedName"/>, which Android's Auto Backup and device-to-device transfer leave out
/// (Platforms/Android/Resources/xml/backup_rules.xml and data_extraction_rules.xml), so a new phone set up from the old
/// one does not take its compass and tilt corrections and label every azimuth as calibrated (DECISIONS.md 2026-12-18
/// "Device-bound settings stay on the device"). The app's own backup still holds them and restores them only onto the
/// same device. Versions before this one kept them in the default file: <see cref="Migrate"/> moves them, once.
/// </summary>
public static class DeviceBoundSettings
{
    /// <summary>The MAUI Preferences shared name; on Android the file shared_prefs/device_bound.xml.</summary>
    public const string SharedName = "device_bound";

    /// <summary>The file name the Android backup rules exclude (domain "sharedpref").</summary>
    public const string AndroidFileName = SharedName + ".xml";

    public static bool IsDeviceBound(string key) => BackupKeys.DeviceBound.Contains(key);

    /// <summary>The file <paramref name="key"/> is kept in: <paramref name="own"/> for a device-bound setting, else
    /// <paramref name="main"/>.</summary>
    public static IPrefFile FileFor(string key, IPrefFile main, IPrefFile own) => IsDeviceBound(key) ? own : main;

    /// <summary>
    /// Move one device-bound setting from <paramref name="main"/> (where earlier versions kept it) into
    /// <paramref name="own"/>. When <paramref name="own"/> has none, the value is copied and read back, and only when it
    /// reads back the same is it removed from <paramref name="main"/> (so a failed write never loses it: it stays where
    /// it was and is moved next time). When <paramref name="own"/> already has one, that is the value in use (written
    /// since the move) and the old copy is removed. Returns true when the key was in <paramref name="main"/> and now is
    /// only in <paramref name="own"/>.
    /// </summary>
    public static bool MoveOne(IPrefFile main, IPrefFile own, string key)
    {
        if (!IsDeviceBound(key)) return false;
        var kind = BackupKeys.Settings[key];
        var old = main.Get(key, kind);
        if (old == null) return false;
        if (own.Get(key, kind) == null)
        {
            own.Set(old);
            if (own.Get(key, kind) is not { } back || back.Value != old.Value) return false;
        }
        main.Remove(key);
        return true;
    }

    /// <summary>Move every device-bound setting out of <paramref name="main"/> (<see cref="MoveOne"/>). A key that cannot
    /// be read or written is left where it is (and reported through <paramref name="failed"/>); the rest still move.
    /// Returns how many moved. Running it again moves nothing.</summary>
    public static int Migrate(IPrefFile main, IPrefFile own, Action<string, Exception>? failed = null)
    {
        int moved = 0;
        foreach (var key in BackupKeys.DeviceBound.Order(StringComparer.Ordinal))
        {
            try { if (MoveOne(main, own, key)) moved++; }
            catch (Exception ex) when (failed != null) { failed(key, ex); }
        }
        return moved;
    }
}
