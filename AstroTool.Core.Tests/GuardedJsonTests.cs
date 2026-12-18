using System.Text.Json;
using AstroTool.Core.Services;
using AstroTool.Core.Sky;
using Xunit;

namespace AstroTool.Core.Tests;

/// <summary>
/// Review 2026-12-18 #6: the field log, survey sets and kept-photo list are never replaced by an empty list because
/// they could not be read. The unreadable text is copied aside first, the previous good copy is used, and a failed save
/// is reported. The settings store is a dictionary here (MAUI Preferences in the app).
/// </summary>
public sealed class GuardedJsonTests : IDisposable
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly DateTime T0 = new(2026, 12, 18, 21, 30, 0, DateTimeKind.Utc);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "astrotool-guarded-" + Guid.NewGuid().ToString("N"));
    private readonly Dictionary<string, string> _prefs = new();

    public void Dispose() { try { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); } catch (IOException) { } }

    private const string Key = "measurements.v1";

    // As the app saved it (SkySettings.Store: Web defaults).
    private const string GoodLog = """
        [{"ut":9473.25,"latitudeDeg":58.197,"longitudeDeg":-6.745,"heightM":40,"site":"Callanish","azimuthDeg":180.5,
          "apparentAltitudeDeg":0.62,"azimuthErrDeg":1,"altitudeErrDeg":0.5,"declinationDeg":-31.25,"declinationMinDeg":-31.5,
          "declinationMaxDeg":-31,"source":"phone sensor","note":"east stone"}]
        """;

    // Corrupt samples: cut off mid-write, a field of the wrong type (a schema change), and a bare null.
    public static TheoryData<string> Corrupt => new()
    {
        """[{"ut":9473.25,"latitudeDeg":58.19""",
        """[{"ut":"yesterday","latitudeDeg":58.197}]""",
        "null",
        "{\"not\":\"a list\"}",
    };

    private GuardedJson<List<Measurement>> Store(string? dir = null) =>
        new(Key, "The field log", k => _prefs.TryGetValue(k, out var v) ? v : null, (k, v) => _prefs[k] = v, dir ?? _dir, Web, () => T0);

    private static Measurement Another() =>
        Measurements.Reduce(new SkyTime(9480.5), new GeoLocation(58.197, -6.745, 40), "Callanish", 49.7, 0.5, 0.2, 0.05, "manual", "");

    [Theory]
    [MemberData(nameof(Corrupt))]
    public void An_unreadable_log_is_set_aside_before_anything_is_saved_over_it(string bad)
    {
        _prefs[Key] = bad;
        var g = Store();
        Assert.Null(g.Load());
        Assert.False(g.Blocked);
        var file = Assert.Single(Directory.GetFiles(_dir));
        Assert.Equal("measurements.v1-unreadable-20261218-213000.json", Path.GetFileName(file));
        Assert.Equal(bad, File.ReadAllText(file));
        Assert.Contains(g.Notes, n => n.StartsWith("The field log could not be read") && n.Contains(Path.GetFileName(file)));

        // The first sightline after the problem is saved, and the old text is still in the file (not in .prev: it was unreadable).
        Assert.Null(g.Save(new List<Measurement> { Another() }));
        Assert.Single(JsonSerializer.Deserialize<List<Measurement>>(_prefs[Key], Web)!);
        Assert.False(_prefs.ContainsKey(g.PrevKey));
        Assert.Equal(bad, File.ReadAllText(file));
    }

    [Fact]
    public void An_unreadable_log_falls_back_to_the_previous_good_copy()
    {
        _prefs[Key] = GoodLog;
        var g = Store();
        var list = g.Load()!;
        list.Add(Another());
        Assert.Null(g.Save(list));
        Assert.Equal(GoodLog, _prefs[g.PrevKey]); // each save keeps the value it replaces

        _prefs[Key] = """[{"ut":94""";
        var again = Store();
        var restored = again.Load()!;
        Assert.Equal("east stone", Assert.Single(restored).Note);
        Assert.Contains(again.Notes, n => n.Contains("restored from its previous saved copy"));
        Assert.Single(Directory.GetFiles(_dir));
    }

    [Fact]
    public void When_it_cannot_be_set_aside_nothing_is_saved_over_it()
    {
        string notADir = Path.Combine(Path.GetTempPath(), "astrotool-guarded-file-" + Guid.NewGuid().ToString("N"));
        File.WriteAllText(notADir, "a file where the folder should be");
        try
        {
            const string bad = """[{"ut":"cut""";
            _prefs[Key] = bad;
            var g = Store(notADir);
            Assert.Null(g.Load());
            Assert.True(g.Blocked);
            var why = g.Save(new List<Measurement> { Another() });
            Assert.NotNull(why);
            Assert.StartsWith("Not saved", why);
            Assert.Equal(why, g.LastError);
            Assert.Equal(bad, _prefs[Key]);
        }
        finally { File.Delete(notADir); }
    }

    [Fact]
    public void A_failed_save_is_reported_and_a_good_one_clears_it()
    {
        bool fail = true;
        var g = new GuardedJson<List<Measurement>>(Key, "The field log", k => null,
            (k, v) => { if (fail) throw new InvalidOperationException("value too large"); _prefs[k] = v; }, _dir, Web, () => T0);
        Assert.Null(g.Load());
        Assert.Empty(g.Notes);
        var why = g.Save(new List<Measurement> { Another() });
        Assert.Contains("value too large", why);
        Assert.Equal(why, g.LastError);
        fail = false;
        Assert.Null(g.Save(new List<Measurement> { Another() }));
        Assert.Null(g.LastError);
    }

    [Fact]
    public void A_readable_log_loads_with_no_notes_and_no_files()
    {
        _prefs[Key] = GoodLog;
        var g = Store();
        Assert.Equal("Callanish", Assert.Single(g.Load()!).Site);
        Assert.Empty(g.Notes);
        Assert.False(Directory.Exists(_dir));
    }

    [Fact]
    public void Survey_sets_and_kept_photos_are_guarded_the_same_way()
    {
        _prefs["surveysets.v1"] = """{"sets":[{"id":"x","name":""";
        var sets = new GuardedJson<SurveyBook>("surveysets.v1", "The survey sets", k => _prefs.TryGetValue(k, out var v) ? v : null,
            (k, v) => _prefs[k] = v, _dir, Web, () => T0);
        Assert.Null(sets.Load());
        Assert.Contains(Directory.GetFiles(_dir), f => Path.GetFileName(f).StartsWith("surveysets.v1-unreadable-"));

        _prefs["photoorphans.v1"] = "[{\"photo\":";
        var orphans = new GuardedJson<List<OrphanPhoto>>("photoorphans.v1", "The list of photos kept from deleted sightlines",
            k => _prefs.TryGetValue(k, out var v) ? v : null, (k, v) => _prefs[k] = v, _dir, Web, () => T0);
        Assert.Null(orphans.Load());
        Assert.Contains(Directory.GetFiles(_dir), f => Path.GetFileName(f).StartsWith("photoorphans.v1-unreadable-"));
    }
}

/// <summary>Review 2026-12-18 #6 on the app's real MeasurementStore (over the in-memory Preferences stand-in): a corrupt
/// field log shows a notice, is set aside, and the next sightline does not silently replace it.</summary>
[Collection(FieldLogStoreCollection.Name)]
public class FieldLogStoreGuardTests
{
    [Fact]
    public void A_corrupt_field_log_is_set_aside_and_noticed_and_the_next_save_keeps_a_previous_copy()
    {
        var prefs = AstroTool.Services.Preferences.Default;
        string dir = Path.Combine(Path.GetTempPath(), "astrotool-storeguard-" + Guid.NewGuid().ToString("N"));
        string before = AstroTool.Services.FileSystem.AppDataDirectory;
        lock (prefs)
        {
            try
            {
                AstroTool.Services.FileSystem.AppDataDirectory = dir;
                const string bad = """[{"ut":9473.25,"latitudeDeg":58.19""";
                prefs.Set<string?>("measurements.v1", bad);
                prefs.Set<string?>("measurements.v1.prev", null);
                prefs.Set<string?>("surveysets.v1", null);
                prefs.Set<string?>("photoorphans.v1", null);
                var store = new AstroTool.Services.MeasurementStore();
                Assert.Empty(store.Items);
                Assert.Contains(store.Notices, n => n.StartsWith("The field log could not be read"));
                var file = Assert.Single(Directory.GetFiles(Path.Combine(dir, "set-aside")));
                Assert.Equal(bad, File.ReadAllText(file));

                var m = Measurements.Reduce(new SkyTime(9480.5), new GeoLocation(58.197, -6.745, 40), "Callanish", 49.7, 0.5, 0.2, 0.05, "manual", "");
                store.Add(m);
                store.Add(m with { AzimuthDeg = 50 });
                Assert.Null(store.SaveError);
                Assert.Equal(2, JsonSerializer.Deserialize<List<Measurement>>(prefs.Get<string?>("measurements.v1", null)!, new JsonSerializerOptions(JsonSerializerDefaults.Web))!.Count);
                Assert.Single(JsonSerializer.Deserialize<List<Measurement>>(prefs.Get<string?>("measurements.v1.prev", null)!, new JsonSerializerOptions(JsonSerializerDefaults.Web))!);
                Assert.Equal(bad, File.ReadAllText(file));
            }
            finally
            {
                AstroTool.Services.FileSystem.AppDataDirectory = before;
                prefs.Set<string?>("measurements.v1", null);
                prefs.Set<string?>("measurements.v1.prev", null);
                try { Directory.Delete(dir, true); } catch (IOException) { }
            }
        }
    }
}

/// <summary>Review 2 #6 on the app's real SkySettings (over the in-memory Preferences stand-in): sky options that do not
/// read are set aside, not overwritten by the defaults at the next toggle; after a restore the options in memory are
/// replaced by the restored ones (or the defaults), never kept to be saved over them.</summary>
[Collection(FieldLogStoreCollection.Name)]
public class SkyOptionsGuardTests
{
    private const string Key = "sky.options.v1";
    private const string Mine = """{"myLines":true,"userLines":[{"kind":"dec","label":"Midwinter moonrise","valueDeg":-28.7,"shown":true}],"limitMag":5.5}""";

    private static void Run(Action<string> test)
    {
        var prefs = AstroTool.Services.Preferences.Default;
        string dir = Path.Combine(Path.GetTempPath(), "astrotool-skyguard-" + Guid.NewGuid().ToString("N"));
        string before = AstroTool.Services.FileSystem.AppDataDirectory;
        lock (prefs)
        {
            try
            {
                prefs.Clear();
                prefs.Set("sky.defaults.v2", true);
                AstroTool.Services.FileSystem.AppDataDirectory = dir;
                test(dir);
            }
            finally
            {
                AstroTool.Services.FileSystem.AppDataDirectory = before;
                prefs.Clear();
                try { Directory.Delete(dir, true); } catch (IOException) { }
            }
        }
    }

    [Fact]
    public void Unreadable_sky_options_are_set_aside_and_the_previous_copy_is_used() => Run(dir =>
    {
        var prefs = AstroTool.Services.Preferences.Default;
        const string bad = """{"myLines":true,"userLines":[{"kind":"dec","valueDeg":"high"}]}""";
        prefs.Set<string?>(Key, bad);
        prefs.Set<string?>(Key + ".prev", Mine);
        var sky = new AstroTool.Services.SkySettings();
        Assert.Equal("Midwinter moonrise", Assert.Single(sky.Options.UserLines).Label);
        Assert.Contains(sky.Notices, n => n.Contains("could not be read"));
        var file = Assert.Single(Directory.GetFiles(Path.Combine(dir, "set-aside")));
        Assert.Equal(bad, File.ReadAllText(file));
        sky.Options.Ecliptic = false;
        sky.Save();
        Assert.Contains("Midwinter moonrise", prefs.Get<string?>(Key, null));
        Assert.Equal(bad, File.ReadAllText(file));
    });

    [Fact]
    public void Reload_takes_the_restored_options_or_the_defaults_never_the_stale_ones() => Run(_ =>
    {
        var prefs = AstroTool.Services.Preferences.Default;
        var sky = new AstroTool.Services.SkySettings();
        var options = sky.Options;
        options.LimitMag = 4;
        sky.Save();

        prefs.Set<string?>(Key, Mine);                    // a restore wrote these
        sky.Reload();
        Assert.Same(options, sky.Options);                // updated in place: the views hold this object
        Assert.Equal(5.5, sky.Options.LimitMag);
        Assert.Single(sky.Options.UserLines);
        sky.Options.Ecliptic = false;
        sky.Save();
        Assert.Contains("Midwinter moonrise", prefs.Get<string?>(Key, null));

        // Then unreadable: set aside, and its previous copy (the restored options, as saved since) is used, not the old 4.
        prefs.Set<string?>(Key, "{\"limitMag\": \"bright\"}");
        sky.Reload();
        Assert.Equal(5.5, sky.Options.LimitMag);
        Assert.Contains(sky.Notices, n => n.Contains("previous saved copy"));

        // A Replace from a backup without sky options removes them (and their previous copy): the defaults.
        prefs.Set<string?>(Key, null);
        prefs.Set<string?>(Key + ".prev", null);
        sky.Reload();
        Assert.Equal(new AstroTool.Services.SkyOptions().LimitMag, sky.Options.LimitMag);
        Assert.Empty(sky.Options.UserLines);
        Assert.Empty(sky.Notices);
    });

    [Fact]
    public void A_guarded_instrument_session_that_does_not_read_is_set_aside() => Run(dir =>
    {
        var prefs = AstroTool.Services.Preferences.Default;
        prefs.Set<string?>("instrument.session", """{"sights":[{"time":"10:01:02","circle":"123.4""");
        var g = AstroTool.Services.SkySettings.Guard<Dictionary<string, object>>("instrument.session", "The instrument session");
        Assert.Null(g.Load());
        Assert.Single(Directory.GetFiles(Path.Combine(dir, "set-aside")));
        Assert.Null(g.Save(new Dictionary<string, object>()));
    });
}
