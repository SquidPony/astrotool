using Xunit;
using AstroTool.Core.Services;

namespace AstroTool.Core.Tests;

/// <summary>A settings file in memory. <see cref="FailOn"/> makes writing that key throw; <see cref="Drop"/> makes every
/// write silently not stick (a full or read-only store).</summary>
internal sealed class DictPrefFile(Dictionary<string, PrefValue>? values = null) : IPrefFile
{
    public readonly Dictionary<string, PrefValue> Values = values ?? new(StringComparer.Ordinal);
    public string? FailOn;
    public bool Drop;

    public PrefValue? Get(string key, PrefKind kind) =>
        Values.TryGetValue(key, out var v) ? v.Kind == kind ? v : throw new InvalidCastException(key) : null;

    public void Set(PrefValue value)
    {
        if (value.Key == FailOn) throw new IOException("disk full (test)");
        if (!Drop) Values[value.Key] = value;
    }

    public void Remove(string key) => Values.Remove(key);

    public string Dump() => string.Join("\n", Values.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key}={p.Value.Kind}:{p.Value.Value}"));
}

/// <summary>
/// The settings that calibrate one device kept in their own file, which Android's backup leaves out (DECISIONS.md
/// 2026-12-18 "Device-bound settings stay on the device"): the move out of the default file, where earlier versions
/// kept them, happens once and never loses a value.
/// </summary>
public sealed class DeviceBoundSettingsTests
{
    /// <summary>Every device-bound setting with a value of its kind, as an earlier version left them in the default file,
    /// plus settings that are not calibration.</summary>
    private static DictPrefFile OldDefaultFile()
    {
        var main = new DictPrefFile();
        foreach (var key in BackupKeys.DeviceBound)
            main.Values[key] = BackupKeys.Settings[key] switch
            {
                PrefKind.Double => PrefValue.Of(key, key.Length * 0.125 - 2),
                PrefKind.Bool => PrefValue.Of(key, true),
                PrefKind.Int => PrefValue.Of(key, key.Length),
                _ => PrefValue.Of(key, "value of " + key),
            };
        main.Values["sensor.liveMode"] = PrefValue.Of("sensor.liveMode", "table");
        main.Values[BackupKeys.Measurements] = PrefValue.Of(BackupKeys.Measurements, "[]");
        return main;
    }

    [Fact]
    public void TheMove_TakesEveryCalibrationValueExactlyOnce_AndNothingElse()
    {
        var main = OldDefaultFile();
        var before = main.Values.ToDictionary(p => p.Key, p => p.Value);
        var own = new DictPrefFile();

        Assert.Equal(BackupKeys.DeviceBound.Count, DeviceBoundSettings.Migrate(main, own));
        foreach (var key in BackupKeys.DeviceBound)
        {
            Assert.False(main.Values.ContainsKey(key), key + " is still in the default file");
            Assert.Equal(before[key], own.Values[key]);
        }
        Assert.Equal(new[] { BackupKeys.Measurements, "sensor.liveMode" }, main.Values.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(BackupKeys.DeviceBound.Count, own.Values.Count);

        // Again (every start of the app): nothing moves, nothing changes.
        string mainAfter = main.Dump(), ownAfter = own.Dump();
        Assert.Equal(0, DeviceBoundSettings.Migrate(main, own));
        Assert.Equal(mainAfter, main.Dump());
        Assert.Equal(ownAfter, own.Dump());
    }

    [Fact]
    public void AValueAlreadyInItsOwnFile_IsTheOneKept_TheOldCopyGoes()
    {
        var main = new DictPrefFile();
        main.Values["sensor.headingCorrection"] = PrefValue.Of("sensor.headingCorrection", -2.0);
        var own = new DictPrefFile();
        own.Values["sensor.headingCorrection"] = PrefValue.Of("sensor.headingCorrection", 1.5); // set since the move

        Assert.True(DeviceBoundSettings.MoveOne(main, own, "sensor.headingCorrection"));
        Assert.Equal(1.5, own.Values["sensor.headingCorrection"].AsDouble());
        Assert.Empty(main.Values);
    }

    [Fact]
    public void AWriteThatFails_LeavesTheValueWhereItWas_AndTheNextMoveTakesIt()
    {
        var main = OldDefaultFile();
        var own = new DictPrefFile { FailOn = "sensor.calibration" };
        var failed = new List<string>();

        int moved = DeviceBoundSettings.Migrate(main, own, (key, _) => failed.Add(key));
        Assert.Equal(BackupKeys.DeviceBound.Count - 1, moved);
        Assert.Equal(new[] { "sensor.calibration" }, failed);
        Assert.Equal("value of sensor.calibration", main.Values["sensor.calibration"].Value); // not lost
        Assert.False(own.Values.ContainsKey("sensor.calibration"));

        own.FailOn = null;
        Assert.Equal(1, DeviceBoundSettings.Migrate(main, own));
        Assert.Equal("value of sensor.calibration", own.Values["sensor.calibration"].Value);
        Assert.False(main.Values.ContainsKey("sensor.calibration"));
    }

    [Fact]
    public void AWriteThatDoesNotStick_LosesNothing()
    {
        var main = OldDefaultFile();
        string before = main.Dump();
        var own = new DictPrefFile { Drop = true };

        Assert.Equal(0, DeviceBoundSettings.Migrate(main, own));
        Assert.Equal(before, main.Dump());
        Assert.Empty(own.Values);
    }

    [Fact]
    public void WithoutAFailureHandler_AFailedWriteIsThrown_AfterNothingWasLost()
    {
        var main = OldDefaultFile();
        var own = new DictPrefFile { FailOn = "camera.scale" };
        Assert.Throws<IOException>(() => DeviceBoundSettings.Migrate(main, own));
        Assert.True(main.Values.ContainsKey("camera.scale"));
    }

    [Fact]
    public void OnlyCalibrationSettings_GoToTheirOwnFile()
    {
        var main = new DictPrefFile();
        var own = new DictPrefFile();
        main.Values["sensor.liveMode"] = PrefValue.Of("sensor.liveMode", "window");
        Assert.False(DeviceBoundSettings.MoveOne(main, own, "sensor.liveMode"));
        Assert.False(DeviceBoundSettings.MoveOne(main, own, "camera.scale")); // nothing to move
        Assert.Same(own, DeviceBoundSettings.FileFor("sensor.headingSource", main, own));
        Assert.Same(main, DeviceBoundSettings.FileFor("sensor.startLive", main, own));
        Assert.Same(main, DeviceBoundSettings.FileFor(BackupKeys.DeviceIdKey, main, own));
        Assert.Equal("device_bound.xml", DeviceBoundSettings.AndroidFileName);
    }

    [Fact]
    public void TheAndroidBackupRules_LeaveOutTheDeviceBoundFile_AndKeepTheFieldData()
    {
        string dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "AstroTool.slnx"))) dir = Path.GetDirectoryName(dir) ?? throw new InvalidOperationException("repo root not found");
        string android = Path.Combine(dir, "AstroTool", "Platforms", "Android");
        string manifest = File.ReadAllText(Path.Combine(android, "AndroidManifest.xml"));
        Assert.Contains("android:allowBackup=\"true\"", manifest);
        Assert.Contains("android:fullBackupContent=\"@xml/backup_rules\"", manifest);
        Assert.Contains("android:dataExtractionRules=\"@xml/data_extraction_rules\"", manifest);

        var full = System.Xml.Linq.XDocument.Load(Path.Combine(android, "Resources", "xml", "backup_rules.xml"));
        var extraction = System.Xml.Linq.XDocument.Load(Path.Combine(android, "Resources", "xml", "data_extraction_rules.xml"));
        var sections = new[] { full.Root! }.Concat(extraction.Root!.Elements()).ToList();
        Assert.Equal(new[] { "full-backup-content", "cloud-backup", "device-transfer" }, sections.Select(s => s.Name.LocalName));
        foreach (var section in sections)
        {
            var excluded = section.Elements("exclude").Select(e => (string)e.Attribute("domain")! + ":" + (string)e.Attribute("path")!).ToList();
            Assert.Contains("sharedpref:" + DeviceBoundSettings.AndroidFileName, excluded);
            Assert.Empty(section.Elements("include")); // an include would back up only what it names
            // The field log is in the default settings file and the saved sites in files/: never left out.
            Assert.DoesNotContain(excluded, e => e.StartsWith("sharedpref:", StringComparison.Ordinal) && e != "sharedpref:" + DeviceBoundSettings.AndroidFileName);
            Assert.DoesNotContain(excluded, e => e is "file:." or "file:" or "file:set-aside" or "file:sites.v1.json" or "root:shared_prefs");
        }
    }
}
