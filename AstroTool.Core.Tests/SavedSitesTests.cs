using System.Text.Json;
using Xunit;
using AstroTool.Core.Models;
using AstroTool.Core.Services;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// Saved sites: migration of the single site (and its horizon) that versions before the list kept in Preferences, the
/// list file's round trip and safety (atomic write, backup, an unreadable file set aside), and site files (KML, CSV)
/// both ways with the import rules (only adds; same name and place skipped and reported).
/// </summary>
[Collection(FieldLogStoreCollection.Name)] // one test clears the shared in-memory Preferences
public sealed class SavedSitesTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "astrotool-sitetest-" + Guid.NewGuid().ToString("N"));
    public SavedSitesTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    // Exactly what LocationService saved before the list (SkySettings.Store: System.Text.Json, Web defaults) for a GPS
    // site, and the horizon it kept for that position (HorizonProfile.ToText under "horizon.v1.{lat:F3},{lon:F3}") with
    // its source (since 2026-12-17, "horizonsrc." + that key).
    private const string OldSite = """{"latitude":51.178844,"longitude":-1.826215,"altitudeMeters":101.5,"name":"Stonehenge (my fix)","timeZoneId":"Europe/London","horizontalAccuracyM":4.2}""";
    private const string OldHorizon = "0,0.5\n90,1.25\n180,0.75\n270,2";
    private const string OldSource = "terrain model: AWS Terrain Tiles (Terrarium mosaic of SRTM, EU-DEM, GMTED and others by region), traced to 100 km, refraction k = 0.13, eye 1.6 m, no trees or buildings, computed 2026-12-10";

    private static Dictionary<string, string> OldPrefs(bool withSource = true)
    {
        var d = new Dictionary<string, string>
        {
            ["observer.location.v1"] = OldSite,
            ["horizon.v1.51.179,-1.826"] = OldHorizon,
            ["sky.options.v1"] = "{}",
        };
        if (withSource) d["horizonsrc.horizon.v1.51.179,-1.826"] = OldSource;
        return d;
    }

    private static Func<string, string?> Get(Dictionary<string, string> d) => k => d.TryGetValue(k, out var v) ? v : null;

    // Review 2026-12-18 #5: a GPS fix 20 m from a saved stone is not that stone; only a fix within 15 m (or its accuracy,
    // if smaller) switches silently, and a site a little further off is offered rather than taken.
    [Fact]
    public void Gps_switches_only_to_a_site_it_is_at_and_asks_about_one_nearby()
    {
        var a = new SavedSite { Id = "a", Name = "Stone A", Latitude = 51.178900, Longitude = -1.826200 };
        var b = new SavedSite { Id = "b", Name = "Far stone", Latitude = 51.200000, Longitude = -1.826200 };
        var sites = new[] { a, b };
        double north20m = 20 / 111_195.0, north10m = 10 / 111_195.0;

        var m = SavedSites.MatchGps(sites, a.Latitude + north10m, a.Longitude, 5);
        Assert.Null(m.At); // within 15 m, but the fix says ±5 m: ask
        Assert.Same(a, m.Near);
        Assert.Same(a, SavedSites.MatchGps(sites, a.Latitude + north10m, a.Longitude, 30).At); // 10 m, fix ±30 m: at it (15 m rule)
        Assert.Same(a, SavedSites.MatchGps(sites, a.Latitude + north10m, a.Longitude, null).At);

        m = SavedSites.MatchGps(sites, a.Latitude + north20m, a.Longitude, 4);
        Assert.Null(m.At);
        Assert.Same(a, m.Near);
        Assert.Equal(20, m.DistanceM, 0.1);
        // A network fix (±500 m) never switches silently to a site 20 m away, as the old max(30 m, accuracy) did.
        m = SavedSites.MatchGps(sites, a.Latitude + north20m, a.Longitude, 500);
        Assert.Null(m.At);
        Assert.Same(a, m.Near);
        // Far from everything: a new site, no question.
        m = SavedSites.MatchGps(sites, a.Latitude - 0.01, a.Longitude, 4);
        Assert.Null(m.At);
        Assert.Null(m.Near);
        Assert.Null(SavedSites.MatchGps(Array.Empty<SavedSite>(), 0, 0, 4).Near);
    }

    [Fact]
    public void Legacy_keys_are_the_ones_LocationService_wrote()
    {
        Assert.Equal("observer.location.v1", SavedSites.LegacyLocationKey);
        Assert.Equal("horizon.v1.51.179,-1.826", SavedSites.LegacyHorizonKey(51.178844, -1.826215));
        Assert.Equal("horizonsrc.horizon.v1.51.179,-1.826", SavedSites.LegacyHorizonSourceKey(51.178844, -1.826215));
        // The invariant culture whatever the machine's (a comma decimal mark would make another key).
        var saved = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            Assert.Equal("horizon.v1.51.179,-1.826", SavedSites.LegacyHorizonKey(51.178844, -1.826215));
        }
        finally { System.Globalization.CultureInfo.CurrentCulture = saved; }
    }

    [Fact]
    public void Old_single_site_and_its_horizon_migrate_into_the_list_once_and_the_old_keys_stay()
    {
        var prefs = OldPrefs();
        var before = new Dictionary<string, string>(prefs);
        var store = SiteStore.Open(_dir, Get(prefs));

        var s = Assert.Single(store.Sites);
        Assert.Equal("Stonehenge (my fix)", s.Name);
        Assert.Equal(51.178844, s.Latitude);
        Assert.Equal(-1.826215, s.Longitude);
        Assert.Equal(101.5, s.HeightM);
        Assert.Equal("Europe/London", s.TimeZoneId);
        Assert.Equal(4.2, s.HorizontalAccuracyM);
        Assert.Equal(s.Id, store.Current!.Id);
        var p = s.Profile()!;
        Assert.Equal(4, p.Points.Count);
        Assert.Equal(1.25, p.AltitudeAt(90), 9);
        Assert.Equal(OldSource, p.Source);
        Assert.Contains(store.LoadNotes, n => n.Contains("Stonehenge (my fix)") && n.Contains("horizon"));
        Assert.Empty(store.LoadProblems); // a migration is news, not a problem
        Assert.True(File.Exists(Path.Combine(_dir, SiteStore.FileName)));
        Assert.Equal(before, prefs); // nothing in the old settings was changed or removed

        // The next start reads the list; a later change to the old keys does not migrate again or overwrite it.
        prefs["observer.location.v1"] = """{"latitude":10,"longitude":10,"altitudeMeters":0,"name":"Other"}""";
        var again = SiteStore.Open(_dir, Get(prefs));
        Assert.Equal("Stonehenge (my fix)", Assert.Single(again.Sites).Name);
        Assert.Empty(again.LoadNotes);
    }

    [Fact]
    public void Migration_through_the_real_SkySettings_store_keeps_the_site()
    {
        // The app's own writer (AstroTool/Services/SkySettings.cs, linked) with the in-memory Preferences stand-in.
        var prefs = AstroTool.Services.Preferences.Default;
        prefs.Clear();
        var loc = new ObserverLocation { Latitude = -33.8568, Longitude = 151.2153, AltitudeMeters = 5, Name = "Opera House", TimeZoneId = "Australia/Sydney" };
        AstroTool.Services.SkySettings.Store("observer.location.v1", loc);
        prefs.Set(SavedSites.LegacyHorizonKey(loc.Latitude, loc.Longitude), "0,1\n180,2");
        var store = SiteStore.Open(_dir, k => prefs.Get<string?>(k, null));
        var s = Assert.Single(store.Sites);
        Assert.Equal("Opera House", s.Name);
        Assert.Equal(-33.8568, s.Latitude);
        Assert.Equal(151.2153, s.Longitude);
        Assert.Null(s.HorizonSource); // profiles saved before sources were kept have none
        Assert.Equal(1.5, s.Profile()!.AltitudeAt(90), 9);
        prefs.Clear();
    }

    [Fact]
    public void A_site_without_a_horizon_or_with_no_name_migrates_and_nothing_saved_means_an_empty_list()
    {
        var store = SiteStore.Open(_dir, Get(new() { ["observer.location.v1"] = """{"latitude":1.5,"longitude":2.5,"altitudeMeters":0}""" }));
        var s = Assert.Single(store.Sites);
        Assert.Equal("My site", s.Name);
        Assert.Null(s.Horizon);

        var empty = Path.Combine(_dir, "fresh");
        Directory.CreateDirectory(empty);
        var none = SiteStore.Open(empty, _ => null);
        Assert.Empty(none.Sites);
        Assert.Null(none.Current);
        Assert.False(File.Exists(Path.Combine(empty, SiteStore.FileName))); // nothing written until there is something to keep
    }

    [Fact]
    public void A_horizon_text_that_no_longer_parses_is_left_behind_not_lost_or_copied()
    {
        var prefs = OldPrefs();
        prefs["horizon.v1.51.179,-1.826"] = "garbage";
        var store = SiteStore.Open(_dir, Get(prefs));
        Assert.Null(Assert.Single(store.Sites).Horizon);
        Assert.Equal("garbage", prefs["horizon.v1.51.179,-1.826"]);
    }

    [Fact]
    public void The_list_round_trips_and_every_change_is_saved()
    {
        var store = SiteStore.Open(_dir, _ => null);
        var a = store.Add(new SavedSite { Name = " Newgrange ", Latitude = 53.694722, Longitude = -6.475278, HeightM = 61, TimeZoneId = "Europe/Dublin", Notes = "Roof box,\n\"winter\" solstice", Horizon = "0,1\n180,0.5", HorizonSource = "typed or pasted profile" }, makeCurrent: true);
        var b = store.Add(new SavedSite { Name = "Callanish", Latitude = 58.1975, Longitude = -6.745, HeightM = 20 }, makeCurrent: false);
        Assert.Equal("Newgrange", a.Name);
        Assert.NotNull(a.Added);
        Assert.True(store.Update(b.Id, s => s with { Name = "Calanais I", Notes = "stone circle", Id = "ignored" }));
        Assert.True(store.SetCurrent(b.Id));

        var back = SiteStore.Open(_dir, _ => throw new InvalidOperationException("no migration once the file exists"));
        Assert.Equal(2, back.Sites.Count);
        Assert.Equal(b.Id, back.Current!.Id);
        Assert.Equal("Calanais I", back.Current.Name);
        Assert.Equal("stone circle", back.Current.Notes);
        var n = back.Find(a.Id)!;
        Assert.Equal(a, n);
        Assert.Equal("Roof box,\n\"winter\" solstice", n.Notes);
        Assert.Equal("typed or pasted profile", n.Profile()!.Source);
        Assert.True(File.Exists(Path.Combine(_dir, SiteStore.FileName + ".bak")));
        Assert.False(File.Exists(Path.Combine(_dir, SiteStore.FileName + ".tmp")));
    }

    [Fact]
    public void The_current_site_cannot_be_removed_and_removing_another_touches_nothing_else()
    {
        var store = SiteStore.Open(_dir, _ => null);
        var a = store.Add(new SavedSite { Name = "A", Latitude = 1, Longitude = 1 }, makeCurrent: true);
        var b = store.Add(new SavedSite { Name = "B", Latitude = 2, Longitude = 2 }, makeCurrent: false);
        File.WriteAllText(Path.Combine(_dir, "field-log-elsewhere.json"), "keep me");
        Assert.False(store.Remove(a.Id));
        Assert.True(store.Remove(b.Id));
        Assert.False(store.Remove(b.Id));
        Assert.Equal(a.Id, Assert.Single(store.Sites).Id);
        Assert.Equal("keep me", File.ReadAllText(Path.Combine(_dir, "field-log-elsewhere.json")));
    }

    [Fact]
    public void An_unreadable_list_is_set_aside_and_the_backup_used()
    {
        var store = SiteStore.Open(_dir, _ => null);
        store.Add(new SavedSite { Name = "Kept", Latitude = 1, Longitude = 1 }, makeCurrent: true);
        store.Add(new SavedSite { Name = "Second", Latitude = 2, Longitude = 2 }, makeCurrent: false); // the .bak now holds "Kept"
        string path = Path.Combine(_dir, SiteStore.FileName);
        File.WriteAllText(path, "{ not json");

        var back = SiteStore.Open(_dir, _ => throw new InvalidOperationException("must not migrate over a damaged list"));
        Assert.Equal("Kept", Assert.Single(back.Sites).Name);
        Assert.Contains(back.LoadNotes, n => n.Contains("backup"));
        // Review 2026-12-18 #7: both the set-aside file and the backup are problems for Settings to show.
        Assert.Equal(2, back.LoadProblems.Count);
        Assert.Contains(back.LoadProblems, n => n.Contains("could not be read") && n.Contains(".unreadable-"));
        Assert.Contains(back.LoadProblems, n => n.Contains("backup"));
        var aside = Directory.GetFiles(_dir, SiteStore.FileName + ".unreadable-*");
        Assert.Equal("{ not json", File.ReadAllText(Assert.Single(aside)));
    }

    [Fact]
    public void Bad_positions_are_refused()
    {
        var store = SiteStore.Open(_dir, _ => null);
        Assert.Throws<ArgumentException>(() => store.Add(new SavedSite { Name = "X", Latitude = 91, Longitude = 0 }, true));
        Assert.Throws<ArgumentException>(() => store.Add(new SavedSite { Name = "X", Latitude = 0, Longitude = double.NaN }, true));
        Assert.Empty(store.Sites);
    }

    // ---------------------------------------------------------------- files

    private static readonly SavedSite[] Two =
    {
        new() { Name = "Newgrange, Brú na Bóinne", Latitude = 53.694722, Longitude = -6.475278, HeightM = 61, TimeZoneId = "Europe/Dublin", Notes = "Roof box \"window\"\nsecond line", Horizon = "0,1.5\n90,0.25\n180,0.5\n270,2", HorizonSource = "HeyWhatsThat horizon.csv, imported from x.csv 2026-12-17" },
        new() { Name = "Chaco <Pueblo> & Fajada", Latitude = 36.06, Longitude = -107.96, HeightM = 1880.4 },
    };

    [Fact]
    public void Kml_round_trips_every_value_the_horizon_included()
    {
        var kml = SavedSites.ToKml(Two);
        Assert.False(kml.Contains('\uFEFF')); // no byte-order mark (char search: ordinal)
        var r = SavedSites.ParseKml(kml);
        Assert.Empty(r.Problems);
        Assert.Equal(2, r.Sites.Count);
        for (int i = 0; i < 2; i++)
        {
            var (a, b) = (Two[i], r.Sites[i]);
            Assert.Equal(a.Name, b.Name);
            Assert.Equal(a.Latitude, b.Latitude);
            Assert.Equal(a.Longitude, b.Longitude);
            Assert.Equal(a.HeightM, b.HeightM);
            Assert.Equal(a.TimeZoneId, b.TimeZoneId);
            Assert.Equal(a.Notes, b.Notes);
            Assert.Equal(a.Horizon, b.Horizon);
            Assert.Equal(a.HorizonSource, b.HorizonSource);
        }
    }

    [Fact]
    public void Csv_round_trips_name_position_height_zone_and_notes()
    {
        var csv = SavedSites.ToCsv(Two);
        Assert.StartsWith("name,latitude_deg,longitude_deg,height_m,time_zone,notes\r\n", csv);
        var r = SavedSites.ParseCsv(csv);
        Assert.Empty(r.Problems);
        Assert.Equal(2, r.Sites.Count);
        Assert.Equal(Two[0].Name, r.Sites[0].Name);
        Assert.Equal(Two[0].Notes, r.Sites[0].Notes);
        Assert.Equal("Europe/Dublin", r.Sites[0].TimeZoneId);
        Assert.Equal(Two[1].HeightM, r.Sites[1].HeightM);
        Assert.Equal(Two[1].Latitude, r.Sites[1].Latitude, 6);
        Assert.Null(r.Sites[1].TimeZoneId);
        Assert.Null(r.Sites[0].Horizon); // the CSV carries no horizon
        // Exported and read back, every site counts as already there.
        var plan = SavedSites.PlanMerge(Two, r.Sites);
        Assert.Empty(plan.ToAdd);
        Assert.Equal(2, plan.Duplicates.Count);
    }

    [Fact]
    public void Csv_from_a_spreadsheet_with_other_headers_semicolons_and_no_header()
    {
        var r = SavedSites.ParseCsv("Site;Lat;Lon;Elevation (m);Notes\nA;10,5;20;5;x\nB;-10.25;-20.5;;\n;;;;\nC;95;0;0;bad\n");
        // "10,5" with semicolons is not a dot number: that row is reported, not guessed.
        Assert.Equal(new[] { "B" }, r.Sites.Select(s => s.Name));
        Assert.Equal(0, r.Sites[0].HeightM);
        Assert.Equal(2, r.Problems.Count);
        Assert.Contains(r.Problems, p => p.Contains("Row 2"));
        Assert.Contains(r.Problems, p => p.Contains("C") && p.Contains("latitude"));

        var plain = SavedSites.ParseCsv("Hill,51.5,-0.1,100,Europe/London,a note\n");
        Assert.Equal("Hill", Assert.Single(plain.Sites).Name);
        Assert.Equal("a note", plain.Sites[0].Notes);

        Assert.NotEmpty(SavedSites.ParseCsv("foo,bar\n1,2\n").Problems);
    }

    [Fact]
    public void Google_Earth_kml_gives_its_points_and_says_what_it_skipped()
    {
        var r = SavedSites.ParseKml(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "horizons", "sites-google-earth.kml")));
        Assert.Equal(new[] { "North circle", "Cairn" }, r.Sites.Select(s => s.Name));
        Assert.Equal(57.123456, r.Sites[0].Latitude);
        Assert.Equal(-2.512345, r.Sites[0].Longitude);
        Assert.Equal(210, r.Sites[0].HeightM);
        Assert.Equal("Recumbent stone\non the & ridge", r.Sites[0].Notes);
        Assert.Equal(0, r.Sites[1].HeightM);
        Assert.Contains(r.Problems, p => p.Contains("1 placemark is a line"));
    }

    [Fact]
    public void Kml_with_a_dtd_is_refused()
    {
        var r = SavedSites.ParseKml("<?xml version=\"1.0\"?><!DOCTYPE kml [<!ENTITY x SYSTEM \"file:///etc/passwd\">]><kml><Placemark><name>&x;</name><Point><coordinates>1,2</coordinates></Point></Placemark></kml>");
        Assert.Empty(r.Sites);
        Assert.NotEmpty(r.Problems);
    }

    [Fact]
    public void The_field_log_export_site_imports_with_its_horizon()
    {
        var kml = FieldData.ToKml(new FieldSite("Field site", 52.5, -1.5, 120, "0,1\n180,3"), new List<Measurement>(), 1000);
        var s = Assert.Single(SavedSites.ParseKml(kml).Sites);
        Assert.Equal("Field site", s.Name);
        Assert.Equal(120, s.HeightM);
        Assert.Equal(2, s.Profile()!.AltitudeAt(90), 9);
    }

    [Fact]
    public void Import_only_adds_and_reports_duplicates_by_name_and_place()
    {
        var store = SiteStore.Open(_dir, _ => null);
        var home = store.Add(new SavedSite { Name = "Home", Latitude = 50, Longitude = 5, HeightM = 10, Notes = "mine" }, true);
        var incoming = new[]
        {
            new SavedSite { Name = "home ", Latitude = 50.00005, Longitude = 5, HeightM = 999, Notes = "theirs" }, // same name, 5.6 m away: duplicate
            new SavedSite { Name = "Home", Latitude = 50.01, Longitude = 5 },   // same name, 1.1 km away: a new site
            new SavedSite { Name = "Other", Latitude = 50, Longitude = 5 },     // same place, other name: a new site
            new SavedSite { Name = "Other", Latitude = 50, Longitude = 5 },     // repeated in the file
        };
        var plan = store.PlanImport(incoming);
        Assert.Equal(2, plan.ToAdd.Count);
        Assert.Equal(2, plan.Duplicates.Count);
        var done = store.Import(incoming);
        Assert.Equal(2, done.ToAdd.Count);
        Assert.Equal(3, store.Sites.Count);
        var kept = store.Find(home.Id)!;
        Assert.Equal("mine", kept.Notes);           // never overwritten
        Assert.Equal(10, kept.HeightM);
        Assert.Equal(home.Id, store.Current!.Id);   // the current site stays
        Assert.Empty(store.Import(incoming).ToAdd); // a second import adds nothing
        Assert.Equal(3, SiteStore.Open(_dir, _ => null).Sites.Count);
    }

    [Fact]
    public void Saved_json_reads_in_an_older_shape_without_optional_fields()
    {
        File.WriteAllText(Path.Combine(_dir, SiteStore.FileName), """{"format":1,"currentId":"abc","sites":[{"id":"abc","name":"X","latitude":1,"longitude":2,"heightM":3},{"name":"No id","latitude":4,"longitude":5,"heightM":6}]}""");
        var store = SiteStore.Open(_dir, _ => null);
        Assert.Equal("X", store.Current!.Name);
        Assert.Equal(2, store.Sites.Count);
        Assert.False(string.IsNullOrEmpty(store.Sites[1].Id));
        var json = JsonSerializer.Serialize(store.Sites[0], new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.DoesNotContain("horizon", json); // empty optional fields are left out
    }
}
