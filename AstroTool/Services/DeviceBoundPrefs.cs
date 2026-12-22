using AstroTool.Core.Services;

namespace AstroTool.Services;

/// <summary>One MAUI Preferences file (<paramref name="sharedName"/>, null for the default one) as Core's
/// <see cref="IPrefFile"/>.</summary>
public sealed class MauiPrefFile(string? sharedName) : IPrefFile
{
    public PrefValue? Get(string key, PrefKind kind)
    {
        var p = Preferences.Default;
        if (!p.ContainsKey(key, sharedName)) return null;
        return kind switch
        {
            PrefKind.Bool => PrefValue.Of(key, p.Get(key, false, sharedName)),
            PrefKind.Int => PrefValue.Of(key, p.Get(key, 0, sharedName)),
            PrefKind.Double => PrefValue.Of(key, p.Get(key, 0.0, sharedName)),
            _ => p.Get<string?>(key, null, sharedName) is { } s ? PrefValue.Of(key, s) : null,
        };
    }

    public void Set(PrefValue v)
    {
        var p = Preferences.Default;
        switch (v.Kind)
        {
            case PrefKind.Bool: p.Set(v.Key, v.AsBool(), sharedName); break;
            case PrefKind.Int: p.Set(v.Key, v.AsInt(), sharedName); break;
            case PrefKind.Double: p.Set(v.Key, v.AsDouble(), sharedName); break;
            default: p.Set(v.Key, v.Value, sharedName); break;
        }
    }

    public void Remove(string key) => Preferences.Default.Remove(key, sharedName);
}

/// <summary>
/// The settings that calibrate this device's sensors (<see cref="BackupKeys.DeviceBound"/>: compass and tilt
/// corrections, their origins, the calibration record, camera scale, heading source), kept in their own Preferences file
/// (<see cref="DeviceBoundSettings.SharedName"/>) that Android's own backup leaves out (DECISIONS.md 2026-12-18
/// "Device-bound settings stay on the device"). Read and write them only through here. The first use moves them out of
/// the default file, where earlier versions kept them; a key still found there later (a move that failed) is moved when
/// it is read.
/// </summary>
public static class DeviceBoundPrefs
{
    public static readonly IPrefFile Main = new MauiPrefFile(null);
    public static readonly IPrefFile Own = new MauiPrefFile(DeviceBoundSettings.SharedName);

    private static readonly object Gate = new();
    private static bool _migrated;

    /// <summary>Move the device-bound settings out of the default file, once per run (the first read or write does it).</summary>
    public static void EnsureMigrated()
    {
        if (Volatile.Read(ref _migrated)) return;
        lock (Gate)
        {
            if (_migrated) return;
            try
            {
                int moved = DeviceBoundSettings.Migrate(Main, Own, (key, ex) => AppLog.Error("DeviceBoundPrefs.Migrate " + key, ex));
                if (moved > 0) AppLog.Info($"Device-bound settings: {moved} moved to their own file ({DeviceBoundSettings.AndroidFileName}).");
            }
            catch (Exception ex) { AppLog.Error("DeviceBoundPrefs.Migrate", ex); }
            Volatile.Write(ref _migrated, true);
        }
    }

    /// <summary>True when the setting is in its own file. One the default file still holds (its move failed before) is
    /// moved now; false when that fails too, and then the old value is the one in use.</summary>
    private static bool Settle(string key)
    {
        EnsureMigrated();
        if (Preferences.Default.ContainsKey(key, DeviceBoundSettings.SharedName)) return true;
        if (!Preferences.Default.ContainsKey(key)) return true; // in neither: the own file is where it will be
        lock (Gate)
        {
            try { return DeviceBoundSettings.MoveOne(Main, Own, key); }
            catch (Exception ex) { AppLog.Error("DeviceBoundPrefs.Move " + key, ex); return false; }
        }
    }

    /// <summary>For the backup: the setting as kept (<see cref="IBackupStore.Get"/>).</summary>
    public static PrefValue? Read(string key, PrefKind kind)
    {
        Settle(key);
        return Own.Get(key, kind) ?? Main.Get(key, kind);
    }

    /// <summary>For a restore: set the setting in its own file (<see cref="IBackupStore.Set"/>).</summary>
    public static void Write(PrefValue value)
    {
        EnsureMigrated();
        Own.Set(value);
        Main.Remove(value.Key);
    }

    public static T Get<T>(string key, T defaultValue)
    {
        return Settle(key)
            ? Preferences.Default.Get(key, defaultValue, DeviceBoundSettings.SharedName)
            : Preferences.Default.Get(key, defaultValue); // not moved (see Settle): still read where it is
    }

    public static void Set<T>(string key, T value)
    {
        EnsureMigrated();
        Preferences.Default.Set(key, value, DeviceBoundSettings.SharedName);
        if (Preferences.Default.ContainsKey(key)) Preferences.Default.Remove(key); // never two values for one key
    }

    public static void Remove(string key)
    {
        EnsureMigrated();
        Preferences.Default.Remove(key, DeviceBoundSettings.SharedName);
        Preferences.Default.Remove(key);
    }
}
