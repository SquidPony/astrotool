using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Xunit;
using AstroTool.Core.Services;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// The full backup (2026-12-18): a round trip of everything the app keeps, refusal of damaged, incomplete or altered
/// files, Add never overwriting, Replace writing and checking a safety copy first, every change undone when a step
/// fails, and data saved before survey sets and photos existed. The app's data is an in-memory store here
/// (<see cref="MemStore"/>), the photo folder a temporary one.
/// </summary>
public sealed class BackupTests : IDisposable
{
    private static readonly GeoLocation Where = new(51.1789, -1.8262, 100);
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 14, 3, 12, TimeSpan.Zero);
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private const string TestDevice = "i-testphone0000000001";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "astrotool-backuptest-" + Guid.NewGuid().ToString("N"));

    public BackupTests() => Directory.CreateDirectory(_root);
    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    // ------------------------------------------------------------------------------------------ fixtures

    /// <summary>The app's settings, site list and photo folder, in memory. <see cref="FailOnWrite"/> makes the n-th
    /// write (1-based) throw, to test the undo.</summary>
    private sealed class MemStore(string photoFolder) : IBackupStore
    {
        public readonly Dictionary<string, PrefValue> Prefs = new(StringComparer.Ordinal);
        public SiteBook Book = new();
        public int FailOnWrite = -1;
        public int Writes;
        public string PhotoFolder { get; } = photoFolder;
        /// <summary>The folders of kept copies (review 2 #5): none unless a test sets them.</summary>
        public Dictionary<string, string> Kept { get; } = new(StringComparer.Ordinal);
        public IReadOnlyDictionary<string, string> KeptFolders => Kept;
        /// <summary>The device the backups in these tests are made on, unless a test says otherwise.</summary>
        public string DeviceId { get; set; } = TestDevice;

        /// <summary>The device-bound settings' own file (DeviceBoundSettings), when a test keeps them apart as the app
        /// does; null: everything in <see cref="Prefs"/>.</summary>
        public Dictionary<string, PrefValue>? Own;
        private Dictionary<string, PrefValue> FileOf(string key) => Own != null && DeviceBoundSettings.IsDeviceBound(key) ? Own : Prefs;

        public PrefValue? Get(string key, PrefKind kind) =>
            FileOf(key).TryGetValue(key, out var v) ? v.Kind == kind ? v : throw new InvalidCastException(key) : null;
        public void Set(PrefValue value) { Tick(); FileOf(value.Key)[value.Key] = value; }
        public void Remove(string key) { Tick(); FileOf(key).Remove(key); }
        public IReadOnlyCollection<string> DynamicKeys() => Prefs.Keys.Where(BackupKeys.IsDynamic).ToList();
        public SiteBook ReadSites() => new() { Format = Book.Format, CurrentId = Book.CurrentId, Sites = Book.Sites.ToList() };
        public void WriteSites(SiteBook book) { Tick(); Book = new SiteBook { Format = book.Format, CurrentId = book.CurrentId, Sites = book.Sites.ToList() }; }
        private void Tick() { if (++Writes == FailOnWrite) throw new IOException("disk full (test)"); }

        /// <summary>What the app holds in memory for a field-log key, when it differs from the stored text (review 2 #1).</summary>
        public readonly Dictionary<string, string?> Held = new(StringComparer.Ordinal);
        public string? HeldText(string key) => Held.TryGetValue(key, out var h) ? h : Text(key);

        public void Put(string key, string json) => Prefs[key] = PrefValue.Of(key, json);
        public string? Text(string key) => Prefs.TryGetValue(key, out var v) ? v.Value : null;
        public List<Measurement> Log() => JsonSerializer.Deserialize<List<Measurement>>(Text(BackupKeys.Measurements) ?? "[]", Web)!;
        public SurveyBook Sets() => JsonSerializer.Deserialize<SurveyBook>(Text(BackupKeys.SurveySets) ?? "{}", Web)!;
        public List<OrphanPhoto> Orphans() => JsonSerializer.Deserialize<List<OrphanPhoto>>(Text(BackupKeys.Orphans) ?? "[]", Web)!;

        /// <summary>Everything, as text, for "nothing changed" checks (without the field log's previous copies, which a
        /// restore sets: review 2 #3, when <paramref name="withPrev"/> is false).</summary>
        public string Fingerprint(bool withPrev = true)
        {
            var sb = new StringBuilder();
            foreach (var (k, v) in Prefs.Where(p => withPrev || !p.Key.EndsWith(".prev", StringComparison.Ordinal)).OrderBy(p => p.Key, StringComparer.Ordinal)) sb.Append(k).Append('=').Append(v.Kind).Append(':').Append(v.Value).Append('\n');
            sb.Append(JsonSerializer.Serialize(Book, Web)).Append('\n');
            if (Directory.Exists(PhotoFolder))
                foreach (var f in Directory.EnumerateFiles(PhotoFolder).OrderBy(f => f, StringComparer.Ordinal))
                    sb.Append(Path.GetFileName(f)).Append(':').Append(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(f)))).Append('\n');
            return sb.ToString();
        }
    }

    private MemStore NewStore(string name) => new(Path.Combine(_root, name, "photos"));

    private static Measurement M(double az, double ut = 9473.25, string note = "") =>
        Measurements.Reduce(new SkyTime(ut), Where, "Stonehenge", az, 0.5, 1.0, 0.25, "manual", note);

    private static string PhotoName(Measurement m, int n = 1) => SightlinePhotos.Key(m) + "-" + n + ".jpg";

    private static SightlinePhoto Photo(string file, string label = "looking along the line") =>
        new() { File = file, Label = label, AddedUtc = Now, Bytes = 100, Origin = SightlinePhotos.Camera };

    private static void WritePhoto(MemStore s, string name, string content)
    {
        Directory.CreateDirectory(s.PhotoFolder);
        File.WriteAllBytes(Path.Combine(s.PhotoFolder, name), Encoding.UTF8.GetBytes("\xFF\xD8 fake jpeg " + content));
    }

    private const string SkyJson = """{"ecliptic":true,"limitMag":6.5,"userLines":[{"kind":"dec","label":"Summer solstice 2500 BCE","color":"#4fe0b6","valueDeg":23.97,"latDeg":0,"lonDeg":0,"shown":true}],"instruments":[{"name":"Theodolite","kind":"binoculars","trueFieldDeg":1.5}],"futureOption":42}""";

    /// <summary>A phone with everything the app keeps: sightlines in an open and a closed survey set, photos, a kept
    /// photo of a deleted sightline, two sites with a horizon, my lines and instruments, settings of every kind, a
    /// per-place horizon.</summary>
    private MemStore FullStore(string name = "full")
    {
        var s = NewStore(name);
        var open = SurveySets.Create("Ring cairns", new SurveyRules { Area = "Strathnairn", StructureType = "ring cairn" }, Now, "set-open");
        var closed = SurveySets.Create("Roundhouses", new SurveyRules { Area = "Arran" }, Now, "set-closed") with { ClosedUtc = Now.AddDays(1) };
        var a = M(123.456);
        var b = M(201.5, 9474.5, "entrance axis");
        var c = M(88.25, 9475.1);
        a = SightlinePhotos.Attach(a, Photo(PhotoName(a)));
        a = SightlinePhotos.Attach(a, Photo(PhotoName(a, 2), "looking back"));
        a = a with { Survey = new SurveyMembership { SetId = open.Id, JoinedUtc = Now } };
        b = b with { Survey = new SurveyMembership { SetId = closed.Id, JoinedUtc = Now, Excluded = new SurveyExclusion("collapsed wall", Now) } };
        var gone = M(10, 9400);
        var orphan = new OrphanPhoto(Photo(PhotoName(gone)), "deleted sightline", Now);
        WritePhoto(s, PhotoName(a), "a1");
        WritePhoto(s, PhotoName(a, 2), "a2");
        WritePhoto(s, PhotoName(gone), "orphan");
        s.Put(BackupKeys.Measurements, JsonSerializer.Serialize(new List<Measurement> { a, b, c }, Web));
        s.Put(BackupKeys.SurveySets, JsonSerializer.Serialize(new SurveyBook { Sets = new[] { open, closed }, ActiveId = open.Id }, Web));
        s.Put(BackupKeys.Orphans, JsonSerializer.Serialize(new List<OrphanPhoto> { orphan }, Web));
        s.Put(BackupKeys.SkyOptions, SkyJson);
        s.Prefs["sky.defaults.v2"] = PrefValue.Of("sky.defaults.v2", true);
        s.Prefs["camera.scale"] = PrefValue.Of("camera.scale", 1.0375);
        s.Prefs["sightline.utmZone"] = PrefValue.Of("sightline.utmZone", 30);
        s.Prefs["sensor.headingCorrection"] = PrefValue.Of("sensor.headingCorrection", -2.125);
        s.Put("sightline.instrument", "Leica TS06 #2");
        s.Put("alerts.v1", """{"enabled":["sun.rise"],"leadMinutes":15}""");
        s.Put(SavedSites.LegacyHorizonKey(36.06, -107.961), "0,1.5\n90,2.25\n180,0.5\n270,3");
        s.Put(SavedSites.LegacyHorizonSourceKey(36.06, -107.961), "measured with a clinometer");
        var home = new SavedSite { Id = "site-home", Name = "Stonehenge", Latitude = 51.1789, Longitude = -1.8262, HeightM = 101, Horizon = "0,0.5\n180,1.2", HorizonSource = "HeyWhatsThat" };
        var other = new SavedSite { Id = "site-other", Name = "Newgrange", Latitude = 53.6947, Longitude = -6.4755, HeightM = 60, Notes = "passage tomb" };
        s.Book = new SiteBook { CurrentId = home.Id, Sites = new() { home, other } };
        return s;
    }

    private string Backup(MemStore s, string file = "backup.zip")
    {
        string path = Path.Combine(_root, file);
        using var f = File.Create(path);
        BackupWriter.Write(f, BackupSnapshot.Take(s), new BackupWriter.Info("1.24.0", "Test phone (Android 15)", Now, new FieldSite("Stonehenge", 51.1789, -1.8262, 101), DeviceId: s.DeviceId));
        return path;
    }

    private BackupContent Open(string zip) => BackupReader.Open(zip, Path.Combine(_root, "staging"));

    /// <summary>A safety-copy writer that records the phone's data as it was when called.</summary>
    private Func<bool, string> Safety(MemStore s, List<string> seen) => withPhotos =>
    {
        seen.Add(s.Fingerprint());
        var snap = BackupSnapshot.Take(s);
        if (!withPhotos) snap = snap.WithoutPhotos();
        string path = Path.Combine(_root, "safety-" + seen.Count + ".zip");
        using var f = File.Create(path);
        BackupWriter.Write(f, snap, new BackupWriter.Info("1.24.0", "Test phone", Now));
        return path;
    };

    /// <summary>Copy a ZIP, changing entries: <paramref name="change"/> gets each name and content and returns the new
    /// content, or null to leave the entry out.</summary>
    private string Tamper(string zip, Func<string, byte[], byte[]?> change, string name = "tampered.zip")
    {
        string path = Path.Combine(_root, Guid.NewGuid().ToString("N")[..8] + "-" + name);
        using var src = ZipFile.OpenRead(zip);
        using var dst = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var e in src.Entries)
        {
            using var r = e.Open();
            var ms = new MemoryStream();
            r.CopyTo(ms);
            if (change(e.FullName, ms.ToArray()) is not { } bytes) continue;
            using var w = dst.CreateEntry(e.FullName).Open();
            w.Write(bytes);
        }
        return path;
    }

    private static byte[] Utf8(string s) => new UTF8Encoding(false).GetBytes(s);

    /// <summary>Rewrite the manifest's entry for a member to match new content (so only the data check can catch it).</summary>
    private string TamperConsistently(string zip, string member, Func<string, string> edit)
    {
        byte[]? changed = null;
        string step = Tamper(zip, (n, b) => n == member ? (changed = Utf8(edit(Encoding.UTF8.GetString(b)))) : b, "step.zip");
        return Tamper(step, (n, b) =>
        {
            if (n != BackupWriter.ManifestPath) return b;
            var m = JsonNode.Parse(b)!.AsObject();
            foreach (var x in m["members"]!.AsArray())
                if ((string?)x!["path"] == member)
                {
                    x["bytes"] = changed!.Length;
                    x["sha256"] = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(changed));
                }
            return Utf8(m.ToJsonString());
        });
    }

    // ------------------------------------------------------------------------------------------ writing

    [Fact]
    public void Manifest_ListsEveryMemberWithItsHash_AndCounts()
    {
        var s = FullStore();
        string zip = Backup(s);
        using var z = ZipFile.OpenRead(zip);
        var manifest = JsonSerializer.Deserialize<BackupManifest>(z.GetEntry("manifest.json")!.Open(), Web)!;
        Assert.Equal("astrotool-backup", manifest.Format);
        Assert.Equal("1.24.0", manifest.AppVersion);
        Assert.Equal(Now, manifest.CreatedUtc);
        Assert.Equal(3, manifest.Counts.Sightlines);
        Assert.Equal(2, manifest.Counts.SurveySets);
        Assert.Equal(3, manifest.Counts.Photos);
        Assert.Equal(1, manifest.Counts.OrphanPhotos);
        Assert.Equal(2, manifest.Counts.Sites);
        Assert.Equal(1, manifest.Counts.MyLines);
        Assert.Equal(1, manifest.Counts.Instruments);
        Assert.Equal(1, manifest.Counts.PlaceHorizons);
        Assert.Empty(manifest.MissingPhotos);
        var names = z.Entries.Select(e => e.FullName).Where(n => n != "manifest.json").OrderBy(n => n).ToList();
        Assert.Equal(names, manifest.Members.Select(m => m.Path).OrderBy(n => n).ToList());
        foreach (var m in manifest.Members)
        {
            using var r = z.GetEntry(m.Path)!.Open();
            var ms = new MemoryStream();
            r.CopyTo(ms);
            Assert.Equal(m.Bytes, ms.Length);
            Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(ms.ToArray())), m.Sha256);
        }
        // The stored field log is byte for byte what the phone keeps; readable copies are there for use without the app.
        using (var r = new StreamReader(z.GetEntry(BackupWriter.MeasurementsPath)!.Open())) Assert.Equal(s.Text(BackupKeys.Measurements), r.ReadToEnd());
        using (var r = new StreamReader(z.GetEntry(BackupWriter.CsvPath)!.Open())) Assert.Contains("photo_files", r.ReadToEnd());
        using (var r = new StreamReader(z.GetEntry(BackupWriter.GeoJsonPath)!.Open())) Assert.Contains("FeatureCollection", r.ReadToEnd());
        Assert.NotNull(z.GetEntry(BackupWriter.ReadmePath));
        // This phone's own note of its last backup is never in a backup.
        Assert.DoesNotContain(BackupKeys.LastBackup, new StreamReader(z.GetEntry(BackupWriter.SettingsPath)!.Open()).ReadToEnd());
    }

    [Fact]
    public void Writer_NamesMissingPhotos_AndSizeCheckRefusesLargeBackups()
    {
        var s = FullStore();
        File.Delete(Path.Combine(s.PhotoFolder, PhotoName(M(123.456), 2)));
        using var ms = new MemoryStream();
        var m = BackupWriter.Write(ms, BackupSnapshot.Take(s), new BackupWriter.Info("1", "x", Now));
        Assert.Equal(new[] { PhotoName(M(123.456), 2) }, m.MissingPhotos);
        Assert.Null(BackupWriter.Check(BackupWriter.Estimate(BackupSnapshot.Take(s))));
        Assert.Contains("more than the 1024 MB", BackupWriter.Check(BackupWriter.MaxBytes + 1));
        Assert.True(BackupWriter.Estimate(BackupSnapshot.Take(s)) >= ms.Length / 2);
    }

    // ------------------------------------------------------------------------------------------ round trip

    [Fact]
    public void RoundTrip_ReplaceIntoEmptyPhone_GivesBackEverythingExactly()
    {
        var phone = FullStore();
        string zip = Backup(phone);
        var fresh = NewStore("fresh");
        using var content = Open(zip);
        var seen = new List<string>();
        var r = BackupRestore.Commit(content, fresh, RestoreMode.Replace, Now, Safety(fresh, seen));
        Assert.Single(seen);
        Assert.NotNull(r.SafetyCopy);
        Assert.Equal(phone.Fingerprint(), fresh.Fingerprint(withPrev: false));
        foreach (var k in BackupKeys.FieldLog) Assert.Equal(fresh.Text(k), fresh.Text(k + ".prev"));
    }

    [Fact]
    public void RoundTrip_AddIntoEmptyPhone_GivesBackAllData()
    {
        var phone = FullStore();
        string zip = Backup(phone);
        var fresh = NewStore("fresh");
        using var content = Open(zip);
        var r = BackupRestore.Commit(content, fresh, RestoreMode.Add, Now, null);
        Assert.Equal(3, r.Plan.SightlinesAdded);
        Assert.Equal(2, r.Plan.SetsAdded);
        Assert.Equal(2, r.Plan.SitesAdded);
        Assert.Equal(3, r.Plan.PhotosToAdd.Count);
        Assert.Equal(1, r.Plan.OrphansAdded);
        // Same data (the phone keeps sightlines as records; Add writes them back the way the app saves them).
        Assert.Equal(JsonSerializer.Serialize(phone.Log(), Web), JsonSerializer.Serialize(fresh.Log(), Web));
        Assert.Equal(JsonSerializer.Serialize(phone.Sets(), Web), JsonSerializer.Serialize(fresh.Sets(), Web));
        Assert.Equal(JsonSerializer.Serialize(phone.Orphans(), Web), JsonSerializer.Serialize(fresh.Orphans(), Web));
        Assert.Equal(JsonSerializer.Serialize(phone.Book, Web), JsonSerializer.Serialize(fresh.Book, Web));
        foreach (var (k, v) in phone.Prefs.Where(p => !BackupKeys.FieldLog.Contains(p.Key))) Assert.Equal(v, fresh.Prefs[k]);
        foreach (var f in Directory.EnumerateFiles(phone.PhotoFolder))
            Assert.Equal(File.ReadAllBytes(f), File.ReadAllBytes(Path.Combine(fresh.PhotoFolder, Path.GetFileName(f))));
        // Restoring the same backup again adds nothing.
        using var again = Open(zip);
        var before = fresh.Fingerprint();
        var r2 = BackupRestore.Commit(again, fresh, RestoreMode.Add, Now, null);
        Assert.False(r2.Plan.HasChanges);
        Assert.Equal(before, fresh.Fingerprint());
        Assert.Equal(3, r2.Plan.SightlinesHere);
        Assert.Equal(3, r2.Plan.PhotosHere);
    }

    [Fact]
    public void StagingFolder_IsEmptiedWhenDone()
    {
        string zip = Backup(FullStore());
        string staging;
        using (var c = Open(zip))
        {
            staging = c.StagingFolder;
            Assert.Equal(3, Directory.EnumerateFiles(staging).Count());
        }
        Assert.False(Directory.Exists(staging));
    }

    // ------------------------------------------------------------------------------------------ refusals

    [Fact]
    public void HashMismatch_IsRefused_AndNothingStaged()
    {
        string zip = Backup(FullStore());
        string photo = BackupWriter.PhotoDir + PhotoName(M(123.456));
        // One byte changed: the same size, another checksum.
        string bad = Tamper(zip, (n, b) => n == photo ? b.Select((v, i) => i == 5 ? (byte)(v ^ 1) : v).ToArray() : b);
        var ex = Assert.Throws<BackupException>(() => Open(bad));
        Assert.Contains("checksum", ex.Message);
        Assert.Empty(Directory.Exists(Path.Combine(_root, "staging")) ? Directory.EnumerateFileSystemEntries(Path.Combine(_root, "staging")) : Array.Empty<string>());
        Assert.Throws<BackupException>(() => BackupReader.Verify(bad));
    }

    [Fact]
    public void ChangedData_IsRefused_EvenWhenOnlyItsSizeDiffers()
    {
        string zip = Backup(FullStore());
        string bad = Tamper(zip, (n, b) => n == BackupWriter.MeasurementsPath ? b.Concat(Utf8(" ")).ToArray() : b);
        Assert.Contains("larger than stated", Assert.Throws<BackupException>(() => Open(bad)).Message);
    }

    [Theory]
    [InlineData(BackupWriter.MeasurementsPath)]
    [InlineData(BackupWriter.SitesPath)]
    [InlineData(BackupWriter.SettingsPath)]
    [InlineData("photos/")]
    public void MissingMember_IsRefused(string member)
    {
        string zip = Backup(FullStore());
        string bad = Tamper(zip, (n, b) => n.StartsWith(member, StringComparison.Ordinal) ? null : b);
        Assert.Contains("missing", Assert.Throws<BackupException>(() => Open(bad)).Message);
    }

    [Fact]
    public void CorruptData_WithMatchingHash_IsRefused()
    {
        string zip = Backup(FullStore());
        string bad = TamperConsistently(zip, BackupWriter.MeasurementsPath, t => t[..(t.Length / 2)]);
        Assert.Contains("field log", Assert.Throws<BackupException>(() => Open(bad)).Message);
        string bad2 = TamperConsistently(zip, BackupWriter.SitesPath, _ => "{\"sites\":[{\"name\":\"x\",\"id\":\"\"}]}");
        Assert.Contains("site", Assert.Throws<BackupException>(() => Open(bad2)).Message);
    }

    [Fact]
    public void Verify_ParsesTheData_NotOnlyTheHashes()
    {
        // Review 2 #1: the check after writing must refuse whatever a restore would refuse.
        string zip = Backup(FullStore());
        Assert.Equal(3, BackupReader.Verify(zip).Counts.Sightlines);
        string bad = TamperConsistently(zip, BackupWriter.SitesPath, _ => "{\"sites\":[{\"name\":\"x\",\"id\":\"\"}]}");
        Assert.Contains("site", Assert.Throws<BackupException>(() => BackupReader.Verify(bad)).Message);
        string bad2 = TamperConsistently(zip, BackupWriter.MeasurementsPath, t => t[..(t.Length / 2)]);
        Assert.Throws<BackupException>(() => BackupReader.Verify(bad2));
        using var c = BackupReader.Check(zip);
        Assert.Equal(3, c.Measurements.Count);
        Assert.Empty(c.Photos);
    }

    // ------------------------------------------------------------------------------------------ an unreadable stored log (review 2 #1)

    [Fact]
    public void Backup_WhileTheStoredLogDoesNotRead_HoldsWhatTheAppShows_AndTheStoredTextApart()
    {
        var phone = FullStore("unreadable");
        var shown = phone.Log();                      // the app fell back to its previous copy: these are on screen
        const string broken = "[{\"ut\": 9473.25, \"azimuthDeg\": 12";
        phone.Held[BackupKeys.Measurements] = JsonSerializer.Serialize(shown, Web);
        phone.Put(BackupKeys.Measurements, broken);

        string zip = Backup(phone);
        var manifest = BackupReader.Verify(zip);      // what "Back up everything" checks: it must read as a restore reads it
        Assert.Equal(3, manifest.Counts.Sightlines);
        var member = Assert.Single(manifest.Members, m => m.Kind == BackupWriter.KindUnreadable);
        Assert.Equal(BackupWriter.UnreadablePath(BackupKeys.Measurements), member.Path);
        Assert.Contains(manifest.Notes, n => n.Contains("could not be read") && n.Contains("3 sightlines"));

        using var c = Open(zip);
        Assert.Equal(3, c.Measurements.Count);
        Assert.Equal(broken, c.UnreadableText[BackupKeys.Measurements]);
        Assert.False(c.DataUnreadable(BackupKeys.Measurements));

        var fresh = NewStore("fresh");
        var r = BackupRestore.Commit(c, fresh, RestoreMode.Replace, Now, Safety(fresh, new List<string>()));
        Assert.Equal(shown.Select(SightlinePhotos.Key), fresh.Log().Select(SightlinePhotos.Key));
        Assert.Equal(2, fresh.Book.Sites.Count);
        Assert.Contains(r.Plan.Notes, n => n.Contains("could not be read") && n.Contains(BackupWriter.UnreadablePath(BackupKeys.Measurements)));
        Assert.DoesNotContain(fresh.Prefs.Values, v => v.Value == broken);
    }

    [Fact]
    public void Backup_FromABlockedStore_HoldsTheSightlinesOnlyInMemory()
    {
        // A save failed (or the store was blocked): the sightlines exist only on screen. The backup must hold them.
        var phone = FullStore("blocked");
        var onScreen = phone.Log().Append(M(300.5, 9480)).ToList();
        phone.Held[BackupKeys.Measurements] = JsonSerializer.Serialize(onScreen, Web);
        string zip = Backup(phone);
        using var c = Open(zip);
        Assert.Equal(4, c.Measurements.Count);
        Assert.Empty(c.UnreadableText);                // the stored text reads: it is older, not unreadable
    }

    [Fact]
    public void OldBackup_WhoseFieldLogIsTheUnreadableText_RestoresEverythingElse()
    {
        // A backup written before review 2 #1 kept the unreadable stored text as the field log itself, with a note.
        var phone = FullStore("old-unreadable");
        phone.Put(BackupKeys.Measurements, "[{\"ut\": 9473.25, \"azimuthDeg\": 12");
        string zip = Backup(phone);                    // the default HeldText is the stored text: as the old app wrote it
        Assert.Contains(BackupWriter.UnreadableNotes[BackupKeys.Measurements], BackupReader.Verify(zip).Notes);

        using var c = Open(zip);
        Assert.Empty(c.Measurements);
        Assert.True(c.DataUnreadable(BackupKeys.Measurements));
        Assert.Equal(2, c.Sites.Sites.Count);
        Assert.Equal(3, c.Photos.Count);

        // Replace keeps the phone's own field log (the backup has none that reads) and restores the rest.
        var other = FullStore("other");
        other.Book = new SiteBook();
        string before = other.Text(BackupKeys.Measurements)!;
        var r = BackupRestore.Commit(c, other, RestoreMode.Replace, Now, Safety(other, new List<string>()));
        Assert.Equal(before, other.Text(BackupKeys.Measurements));
        Assert.Equal(2, other.Book.Sites.Count);
        Assert.Contains(r.Plan.Notes, n => n.Contains("left out") && n.Contains("this phone's own is kept"));
    }

    [Fact]
    public void NotABackup_IsRefused()
    {
        string junk = Path.Combine(_root, "junk.zip");
        File.WriteAllBytes(junk, Utf8("this is not a zip file at all"));
        Assert.Contains("not an AstroTool backup", Assert.Throws<BackupException>(() => Open(junk)).Message);

        string zip = Backup(FullStore());
        string truncated = Path.Combine(_root, "truncated.zip");
        var bytes = File.ReadAllBytes(zip);
        File.WriteAllBytes(truncated, bytes[..(bytes.Length / 2)]);
        Assert.Throws<BackupException>(() => Open(truncated));

        string noManifest = Tamper(zip, (n, b) => n == "manifest.json" ? null : b, "nomanifest.zip");
        Assert.Contains("no manifest", Assert.Throws<BackupException>(() => Open(noManifest)).Message);

        string newer = Tamper(zip, (n, b) => n == "manifest.json" ? Utf8(Encoding.UTF8.GetString(b).Replace("\"formatVersion\": 1", "\"formatVersion\": 2")) : b, "newer.zip");
        Assert.Contains("newer AstroTool", Assert.Throws<BackupException>(() => Open(newer)).Message);

        string other = Tamper(zip, (n, b) => n == "manifest.json" ? Utf8(Encoding.UTF8.GetString(b).Replace("\"photos/sl-", "\"../sl-")) : b, "escape.zip");
        Assert.Contains("not a file this app writes", Assert.Throws<BackupException>(() => Open(other)).Message);
    }

    [Fact]
    public void ExtraFiles_AreListedAndNeverRead()
    {
        string zip = Backup(FullStore());
        string extra = Path.Combine(_root, "extra.zip");
        File.Copy(zip, extra);
        using (var z = ZipFile.Open(extra, ZipArchiveMode.Update))
        using (var w = z.CreateEntry("photos/evil.jpg").Open()) w.Write(Utf8("x"));
        using var c = Open(extra);
        Assert.Equal(new[] { "photos/evil.jpg" }, c.Extras);
        Assert.DoesNotContain("evil.jpg", c.Photos.Keys);
    }

    [Fact]
    public void UnknownOrMistypedSettings_AreLeftOut()
    {
        string zip = Backup(FullStore());
        string bad = TamperConsistently(zip, BackupWriter.SettingsPath, t =>
        {
            var o = JsonNode.Parse(t)!.AsObject();
            var list = o["settings"]!.AsArray();
            list.Add(new JsonObject { ["key"] = "some.future.v9", ["kind"] = "String", ["value"] = "x" });
            list.Add(new JsonObject { ["key"] = "camera.scale", ["kind"] = "String", ["value"] = "big" });
            list.Add(new JsonObject { ["key"] = BackupKeys.Measurements, ["kind"] = "String", ["value"] = "[]" });
            return o.ToJsonString();
        });
        using var c = Open(bad);
        Assert.Contains("some.future.v9", c.SkippedSettings);
        Assert.Contains(BackupKeys.Measurements, c.SkippedSettings);
        Assert.Equal(PrefValue.Of("camera.scale", 1.0375), c.Settings.Single(p => p.Key == "camera.scale"));
    }

    // ------------------------------------------------------------------------------------------ Add never overwrites

    [Fact]
    public void Add_NeverOverwrites_AndReportsWhatItSkipped()
    {
        var old = FullStore("old");
        string zip = Backup(old);

        // The phone now: the same first sightline with a new note and no photos; a later sightline; the open set
        // renamed; the closed set; its own sky options; Stonehenge renamed; a photo of the same name but other content.
        var phone = NewStore("phone");
        var oldLog = old.Log();
        var mine = oldLog[0] with { Note = "edited on the phone", Photos = null, Survey = oldLog[0].Survey };
        var later = M(300, 9500);
        var sets = old.Sets();
        var renamed = sets.Sets[0] with { Name = "Ring cairns (renamed)" };
        phone.Put(BackupKeys.Measurements, JsonSerializer.Serialize(new List<Measurement> { mine, later }, Web));
        phone.Put(BackupKeys.SurveySets, JsonSerializer.Serialize(new SurveyBook { Sets = new[] { renamed, sets.Sets[1] } }, Web));
        phone.Put(BackupKeys.SkyOptions, """{"ecliptic":false,"userLines":[{"kind":"dec","label":"summer solstice 2500 bce","color":"#ffffff","valueDeg":23.97,"latDeg":0,"lonDeg":0,"shown":false}],"instruments":[]}""");
        phone.Prefs["camera.scale"] = PrefValue.Of("camera.scale", 0.98);
        phone.Book = new SiteBook { CurrentId = "site-home", Sites = new() { old.Book.Sites[0] with { Name = "Stonehenge (car park)" } } };
        WritePhoto(phone, PhotoName(oldLog[0]), "different picture");

        using var c = Open(zip);
        var plan = BackupRestore.Plan(c, phone, RestoreMode.Add, Now);
        var r = BackupRestore.Commit(c, phone, RestoreMode.Add, Now, null);
        Assert.Equal(plan.Describe(), r.Plan.Describe());

        var log = phone.Log();
        Assert.Equal(4, log.Count);                                   // 2 here + 2 added from the backup
        Assert.Equal("edited on the phone", log[0].Note);             // the phone's copy, unchanged...
        Assert.Equal(2, log[0].Photos!.Count);                        // ...except that it gains the backup's photo records
        Assert.Equal(later, log[1]);
        Assert.Equal(1, r.Plan.SightlinesHere);
        Assert.Equal(2, r.Plan.SightlinesAdded);
        Assert.Equal(2, r.Plan.PhotoRecordsAttached);
        // The sightline of the closed set joins no set here (the set is closed on the phone), and that is reported.
        Assert.Null(log.Single(m => m.Note == "entrance axis").Survey);
        Assert.Contains(r.Plan.Conflicts, x => x.Contains("closed on this phone"));
        // Sets: the phone's renamed one kept; none added.
        Assert.Equal("Ring cairns (renamed)", phone.Sets().Sets[0].Name);
        Assert.Equal(2, r.Plan.SetsHere);
        // Sites: Stonehenge (same id) kept with the phone's name; Newgrange added with its own id; current unchanged.
        Assert.Equal("Stonehenge (car park)", phone.Book.Sites[0].Name);
        Assert.Equal("site-other", phone.Book.Sites[1].Id);
        Assert.Equal("site-home", phone.Book.CurrentId);
        // Photos: the phone's file of the same name kept; the other two added.
        Assert.Contains("different picture", File.ReadAllText(Path.Combine(phone.PhotoFolder, PhotoName(oldLog[0]))));
        Assert.True(File.Exists(Path.Combine(phone.PhotoFolder, PhotoName(oldLog[0], 2))));
        Assert.Contains(r.Plan.Conflicts, x => x.Contains("the phone's is kept"));
        // Settings: the phone's camera scale kept; ones it lacked added; sky options keep the phone's choices and gain
        // the instrument (the line is the same line: same kind, value, place and label).
        Assert.Equal(0.98, phone.Prefs["camera.scale"].AsDouble());
        Assert.Equal(30, phone.Prefs["sightline.utmZone"].AsInt());
        var sky = JsonNode.Parse(phone.Text(BackupKeys.SkyOptions)!)!.AsObject();
        Assert.False((bool)sky["ecliptic"]!);
        Assert.Single(sky["userLines"]!.AsArray());
        Assert.Equal("Theodolite", (string?)sky["instruments"]![0]!["name"]);
        Assert.Equal(1, r.Plan.LinesHere);
        Assert.Equal(1, r.Plan.InstrumentsAdded);
    }

    [Fact]
    public void Restore_SetsTheFieldLogsPreviousCopyWithIt_SoAFallbackCannotUndoTheRestore()
    {
        // Review 2 #3: the phone's .prev held the log from before the restore; if the restored key later failed to
        // read, the app would "restore from the previous copy" and silently undo the restore.
        string zip = Backup(FullStore("old"));
        var phone = NewStore("phone");
        var before = new List<Measurement> { M(300, 9500) };
        phone.Put(BackupKeys.Measurements, JsonSerializer.Serialize(before, Web));
        phone.Put(BackupKeys.Measurements + ".prev", JsonSerializer.Serialize(new List<Measurement>(), Web));
        phone.Put(BackupKeys.Orphans + ".prev", "[]");
        using var c = Open(zip);
        BackupRestore.Commit(c, phone, RestoreMode.Replace, Now, Safety(phone, new List<string>()));
        Assert.Equal(phone.Text(BackupKeys.Measurements), phone.Text(BackupKeys.Measurements + ".prev"));
        Assert.Equal(phone.Text(BackupKeys.SurveySets), phone.Text(BackupKeys.SurveySets + ".prev"));
        Assert.Equal(phone.Text(BackupKeys.Orphans), phone.Text(BackupKeys.Orphans + ".prev"));

        // The restored key is then damaged: the fallback gives the restored sightlines, not the phone's old one.
        phone.Put(BackupKeys.Measurements, "[{\"ut\": 1, broken");
        var g = new GuardedJson<List<Measurement>>(BackupKeys.Measurements, "The field log", phone.Text, (k, v) => phone.Put(k, v),
            Path.Combine(_root, "set-aside"), Web);
        Assert.Equal(3, g.Load()!.Count);

        // A Replace from a backup without survey sets removes the key and its previous copy together.
        var noSets = NewStore("no-sets");
        noSets.Put(BackupKeys.Measurements, "[]");
        string zip2 = Backup(noSets, "nosets.zip");
        var phone2 = FullStore("phone2");
        phone2.Put(BackupKeys.SurveySets + ".prev", phone2.Text(BackupKeys.SurveySets)!);
        using var c2 = Open(zip2);
        BackupRestore.Commit(c2, phone2, RestoreMode.Replace, Now, Safety(phone2, new List<string>()));
        Assert.Null(phone2.Text(BackupKeys.SurveySets));
        Assert.Null(phone2.Text(BackupKeys.SurveySets + ".prev"));
    }

    [Fact]
    public void SkyOptionsOrASessionThatAreNotJsonObjects_AreLeftOut_AndTheirPrevMovesWithThem()
    {
        // Review 2 #6: the reader took any string for these, which the app would then replace by its defaults.
        var old = FullStore("old");
        old.Put(BackupKeys.InstrumentSession, "garbage");
        using (var c = Open(Backup(old)))
        {
            Assert.Contains(BackupKeys.InstrumentSession, c.SkippedSettings);
            Assert.Contains(c.Settings, p => p.Key == BackupKeys.SkyOptions);
        }
        old.Put(BackupKeys.InstrumentSession, """{"sights":[]}""");
        var phone = NewStore("phone");
        phone.Put(BackupKeys.SkyOptions + ".prev", "{}");
        using var c2 = Open(Backup(old, "good.zip"));
        BackupRestore.Commit(c2, phone, RestoreMode.Replace, Now, Safety(phone, new List<string>()));
        Assert.Equal(phone.Text(BackupKeys.SkyOptions), phone.Text(BackupKeys.SkyOptions + ".prev"));
        Assert.Equal(phone.Text(BackupKeys.InstrumentSession), phone.Text(BackupKeys.InstrumentSession + ".prev"));
    }

    // ------------------------------------------------------------------------------------------ kept copies (review 2 #5)

    private MemStore WithKeptFolders(MemStore s)
    {
        string root = Path.GetDirectoryName(s.PhotoFolder)!;
        s.Kept[KeptCopies.SetAside] = Path.Combine(root, "set-aside");
        s.Kept[KeptCopies.Sites] = Path.Combine(root, "data");
        return s;
    }

    [Fact]
    public void KeptCopies_AreBackedUp_AndPutBackOnlyWhereMissing()
    {
        var old = WithKeptFolders(FullStore("old"));
        Directory.CreateDirectory(old.Kept[KeptCopies.SetAside]);
        Directory.CreateDirectory(old.Kept[KeptCopies.Sites]);
        File.WriteAllText(Path.Combine(old.Kept[KeptCopies.SetAside], "horizon-callanish-20261218-101500.txt"), "# replaced survey\n90,1.5\n");
        File.WriteAllText(Path.Combine(old.Kept[KeptCopies.SetAside], "measurements.v1-unreadable-20261218-213000.json"), "[{\"ut\": 1, broken");
        File.WriteAllText(Path.Combine(old.Kept[KeptCopies.Sites], "sites.v1.json.unreadable-20261218-090000"), "{not json");
        File.WriteAllText(Path.Combine(old.Kept[KeptCopies.Sites], "sites.v1.json"), "{}");       // the live site file: not a kept copy
        File.WriteAllText(Path.Combine(old.Kept[KeptCopies.Sites], "notes.txt"), "someone else's");  // not the app's
        string zip = Backup(old);

        var manifest = BackupReader.Verify(zip);
        Assert.Equal(3, manifest.Counts.KeptCopies);
        Assert.Equal(3, manifest.Members.Count(m => m.Kind == BackupWriter.KindKept));
        Assert.Contains(manifest.Members, m => m.Path == "kept/sites/sites.v1.json.unreadable-20261218-090000");
        Assert.DoesNotContain(manifest.Members, m => m.Path.EndsWith("notes.txt") || m.Path == "kept/sites/sites.v1.json");

        // The new phone already has one of them with other content: kept as it is; the other two are put back.
        var phone = WithKeptFolders(NewStore("phone"));
        Directory.CreateDirectory(phone.Kept[KeptCopies.SetAside]);
        string mine = Path.Combine(phone.Kept[KeptCopies.SetAside], "horizon-callanish-20261218-101500.txt");
        File.WriteAllText(mine, "the phone's own");
        using var c = Open(zip);
        Assert.Equal(3, c.Kept.Count);
        var r = BackupRestore.Commit(c, phone, RestoreMode.Add, Now, null);
        Assert.Equal(2, r.Plan.KeptToAdd.Count);
        Assert.Equal("the phone's own", File.ReadAllText(mine));
        Assert.Equal("[{\"ut\": 1, broken", File.ReadAllText(Path.Combine(phone.Kept[KeptCopies.SetAside], "measurements.v1-unreadable-20261218-213000.json")));
        Assert.Equal("{not json", File.ReadAllText(Path.Combine(phone.Kept[KeptCopies.Sites], "sites.v1.json.unreadable-20261218-090000")));
        Assert.Contains(r.Plan.Conflicts, x => x.Contains("horizon-callanish") && x.Contains("the phone's is kept"));
        Assert.Contains(r.Plan.Describe(), l => l.StartsWith("Kept copies") && l.Contains("2 put back"));
    }

    [Theory]
    [InlineData("kept/set-aside/../sites.v1.json")]
    [InlineData("kept/sites/sites.v1.json")]
    [InlineData("kept/other/x.txt")]
    [InlineData("kept/set-aside/.hidden")]
    public void KeptCopyPaths_AreRecognisedStrictly(string path) => Assert.False(KeptCopies.TryParseZipPath(path, out _, out _));

    [Fact]
    public void KeptCopy_ShareNames_AreExportNames()
    {
        Assert.Equal("astrotool-export-kept-measurements-v1-unreadable-20261218-213000-json.json",
            ExportFiles.FileName(KeptCopies.ShareStem("measurements.v1-unreadable-20261218-213000.json"), KeptCopies.ShareExtension("measurements.v1-unreadable-20261218-213000.json")));
        Assert.Equal("txt", KeptCopies.ShareExtension("sites.v1.json.unreadable-20261218-090000"));
        Assert.True(KeptCopies.ShareStem(new string('a', 200)).Length <= 80);
    }

    // ------------------------------------------------------------------------------------------ calibration of one device (review 2 #2)

    [Theory]
    [InlineData(RestoreMode.Add)]
    [InlineData(RestoreMode.Replace)]
    public void AnotherDevicesCalibration_IsNotRestored_AndThePreviewSaysSo(RestoreMode mode)
    {
        var old = FullStore("old");
        old.Prefs["sensor.altitudeCorrection"] = PrefValue.Of("sensor.altitudeCorrection", 0.75);
        old.Put("sensor.calibration", """{"unixMs":1,"method":"Sun sight"}""");
        old.Put("sensor.headingCorrectionOrigin", "Sun sight, 2026-06-21 05:00 UT");
        string zip = Backup(old);

        var phone = NewStore("new-phone");
        phone.DeviceId = "a-0123456789abcdef0123";      // another phone, maybe of the same model
        phone.Prefs["camera.scale"] = PrefValue.Of("camera.scale", 0.98);
        using var c = Open(zip);
        var r = BackupRestore.Commit(c, phone, mode, Now, Safety(phone, new List<string>()));
        foreach (var k in new[] { "sensor.headingCorrection", "sensor.altitudeCorrection", "sensor.calibration", "sensor.headingCorrectionOrigin" })
            Assert.False(phone.Prefs.ContainsKey(k), k + " was restored onto another device");
        Assert.Equal(0.98, phone.Prefs["camera.scale"].AsDouble());   // this phone's own, kept by Replace too
        Assert.Equal(30, phone.Prefs["sightline.utmZone"].AsInt());   // settings that are not calibration still come back
        Assert.Equal(5, r.Plan.DeviceBoundLeftOut);
        Assert.Contains(r.Plan.Describe(), l => l.StartsWith("Sensor calibration") && l.Contains("another device"));
    }

    [Fact]
    public void ABackupThatDoesNotNameItsDevice_LeavesCalibrationOut_TheSameDeviceRestoresIt()
    {
        var old = FullStore("old");
        old.DeviceId = "";                              // a backup made before the device was named
        string unnamed = Backup(old, "unnamed.zip");
        var phone = NewStore("same");
        using (var c = Open(unnamed))
        {
            var r = BackupRestore.Commit(c, phone, RestoreMode.Add, Now, null);
            Assert.False(phone.Prefs.ContainsKey("sensor.headingCorrection"));
            Assert.Contains(r.Plan.Describe(), l => l.Contains("does not say which device"));
        }

        old.DeviceId = phone.DeviceId;                  // the same device: its calibration comes back
        string named = Backup(old, "named.zip");
        var again = NewStore("same-again");
        using var c2 = Open(named);
        var r2 = BackupRestore.Commit(c2, again, RestoreMode.Add, Now, null);
        Assert.Equal(-2.125, again.Prefs["sensor.headingCorrection"].AsDouble());
        Assert.Equal(1.0375, again.Prefs["camera.scale"].AsDouble());
        Assert.Equal(0, r2.Plan.DeviceBoundLeftOut);
        Assert.Null(r2.Plan.DeviceBoundWhy);
    }

    [Fact]
    public void CalibrationInItsOwnFile_IsBackedUp_AndRestoredIntoThatFileOnlyOnTheSameDevice()
    {
        // The app keeps calibration in its own file, which Android's backup leaves out (DECISIONS.md 2026-12-18
        // "Device-bound settings stay on the device"); the app's own backup still holds it.
        var old = FullStore("old");
        old.Own = new(StringComparer.Ordinal);
        Assert.Equal(2, DeviceBoundSettings.Migrate(new DictPrefFile(old.Prefs), new DictPrefFile(old.Own))); // as on the first start of this version
        Assert.DoesNotContain(old.Prefs.Keys, DeviceBoundSettings.IsDeviceBound);
        string zip = Backup(old);

        var same = NewStore("same");
        same.Own = new(StringComparer.Ordinal);
        using (var c = Open(zip))
        {
            var r = BackupRestore.Commit(c, same, RestoreMode.Replace, Now, Safety(same, new List<string>()));
            Assert.Equal(0, r.Plan.DeviceBoundLeftOut);
        }
        Assert.Equal(-2.125, same.Own["sensor.headingCorrection"].AsDouble());
        Assert.Equal(1.0375, same.Own["camera.scale"].AsDouble());
        Assert.DoesNotContain(same.Prefs.Keys, DeviceBoundSettings.IsDeviceBound);
        Assert.Equal(30, same.Prefs["sightline.utmZone"].AsInt());

        var other = NewStore("other");
        other.DeviceId = "a-0123456789abcdef0123";
        other.Own = new(StringComparer.Ordinal) { ["camera.scale"] = PrefValue.Of("camera.scale", 0.98) };
        using (var c = Open(zip))
        {
            var r = BackupRestore.Commit(c, other, RestoreMode.Replace, Now, Safety(other, new List<string>()));
            Assert.Equal(2, r.Plan.DeviceBoundLeftOut);
        }
        Assert.Equal(0.98, Assert.Single(other.Own).Value.AsDouble());       // its own, untouched
        Assert.DoesNotContain(other.Prefs.Keys, DeviceBoundSettings.IsDeviceBound);
        Assert.Equal(30, other.Prefs["sightline.utmZone"].AsInt());
    }

    [Fact]
    public void DeviceBoundKeys_AreAllBackedUpSettings()
    {
        foreach (var k in BackupKeys.DeviceBound) Assert.True(BackupKeys.Settings.ContainsKey(k), k);
        Assert.Contains("sensor.headingCorrection", BackupKeys.DeviceBound);
        Assert.DoesNotContain("sensor.liveMode", BackupKeys.DeviceBound); // a choice, not a calibration
    }

    [Fact]
    public void Add_RefusesWhenThePhonesFieldLogDoesNotRead()
    {
        string zip = Backup(FullStore("old"));
        var phone = NewStore("phone");
        phone.Put(BackupKeys.Measurements, "[{\"ut\": 1, broken");
        var before = phone.Fingerprint();
        using var c = Open(zip);
        Assert.Contains("could not be read", Assert.Throws<BackupException>(() => BackupRestore.Commit(c, phone, RestoreMode.Add, Now, null)).Message);
        Assert.Equal(before, phone.Fingerprint());
    }

    // ------------------------------------------------------------------------------------------ Replace

    [Fact]
    public void Replace_WritesACheckedSafetyCopyFirst_ThatGivesThePhoneBack()
    {
        var phone = NewStore("phone");
        phone.Put(BackupKeys.Measurements, JsonSerializer.Serialize(new List<Measurement> { M(45), M(46, 9480) }, Web));
        phone.Prefs["ui.night"] = PrefValue.Of("ui.night", true);
        phone.Put(SavedSites.LegacyHorizonKey(10, 20), "0,1\n180,2");
        phone.Book = new SiteBook { Sites = new() { new SavedSite { Id = "p1", Name = "Callanish", Latitude = 58.1975, Longitude = -6.7453, HeightM = 20 } }, CurrentId = "p1" };
        WritePhoto(phone, PhotoName(M(45)), "phone only");
        string original = phone.Fingerprint();

        string zip = Backup(FullStore("old"));
        using var c = Open(zip);
        var seen = new List<string>();
        var r = BackupRestore.Commit(c, phone, RestoreMode.Replace, Now, Safety(phone, seen));

        Assert.Equal(original, Assert.Single(seen));                 // written before anything changed
        Assert.True(File.Exists(r.SafetyCopy));
        // The phone now holds the backup: its settings (night mode and the per-place horizon removed: not in it).
        Assert.Equal(3, phone.Log().Count);
        Assert.False(phone.Prefs.ContainsKey("ui.night"));
        Assert.False(phone.Prefs.ContainsKey(SavedSites.LegacyHorizonKey(10, 20)));
        Assert.Equal("site-home", phone.Book.CurrentId);
        // The phone's own photo is kept, listed as a kept photo.
        Assert.True(File.Exists(Path.Combine(phone.PhotoFolder, PhotoName(M(45)))));
        Assert.Contains(phone.Orphans(), o => o.Photo.File == PhotoName(M(45)));
        Assert.Equal(1, r.Plan.PhotosKeptAsOrphans);

        // Restoring the safety copy with Replace gives back the phone's data (its photo is still in the folder).
        using var back = Open(r.SafetyCopy!);
        BackupRestore.Commit(back, phone, RestoreMode.Replace, Now, Safety(phone, seen));
        Assert.Equal(JsonSerializer.Serialize(new List<Measurement> { M(45), M(46, 9480) }, Web), phone.Text(BackupKeys.Measurements));
        Assert.True(phone.Prefs["ui.night"].AsBool());
        Assert.Equal("p1", phone.Book.CurrentId);
    }

    [Fact]
    public void Replace_WithoutASafetyCopy_OrWhenItFails_ChangesNothing()
    {
        var phone = FullStore("phone");
        phone.Put(BackupKeys.Measurements, JsonSerializer.Serialize(new List<Measurement> { M(1) }, Web));
        string before = phone.Fingerprint();
        string zip = Backup(FullStore("old"));
        using var c = Open(zip);

        Assert.Throws<BackupException>(() => BackupRestore.Commit(c, phone, RestoreMode.Replace, Now, null));
        Assert.Equal(before, phone.Fingerprint());

        var ex = Assert.Throws<BackupException>(() => BackupRestore.Commit(c, phone, RestoreMode.Replace, Now, _ => throw new IOException("no space")));
        Assert.Contains("Nothing was changed", ex.Message);
        Assert.Equal(before, phone.Fingerprint());

        // A safety copy that does not check out (a damaged file) stops it too.
        string junk = Path.Combine(_root, "junk-safety.zip");
        Assert.Throws<BackupException>(() => BackupRestore.Commit(c, phone, RestoreMode.Replace, Now, _ => { File.WriteAllText(junk, "x"); return junk; }));
        Assert.Equal(before, phone.Fingerprint());
    }

    [Fact]
    public void Replace_PhotoOfTheSameNameButOtherContent_IsReplacedAndPutBackOnFailure()
    {
        var phone = FullStore("phone");
        File.WriteAllText(Path.Combine(phone.PhotoFolder, PhotoName(M(123.456))), "the phone's own, different picture");
        string zip = Backup(FullStore("old"));
        using var c = Open(zip);

        // A failure after the photo was swapped puts the phone's own back.
        phone.Writes = 0;
        phone.FailOnWrite = 2;
        string before = phone.Fingerprint();
        Assert.Throws<BackupException>(() => BackupRestore.Commit(c, phone, RestoreMode.Replace, Now, Safety(phone, new())));
        Assert.Equal(before, phone.Fingerprint());

        phone.FailOnWrite = -1;
        var r = BackupRestore.Commit(c, phone, RestoreMode.Replace, Now, Safety(phone, new()));
        Assert.Equal(new[] { PhotoName(M(123.456)) }, r.Plan.PhotosToReplace);
        Assert.Contains("fake jpeg a1", File.ReadAllText(Path.Combine(phone.PhotoFolder, PhotoName(M(123.456)))));
    }

    // ------------------------------------------------------------------------------------------ never partly applied

    [Theory]
    [InlineData(RestoreMode.Add, 1)]
    [InlineData(RestoreMode.Add, 3)]
    [InlineData(RestoreMode.Add, 6)]
    [InlineData(RestoreMode.Replace, 1)]
    [InlineData(RestoreMode.Replace, 4)]
    [InlineData(RestoreMode.Replace, 12)]
    public void AFailedStep_UndoesEveryStepBefore(RestoreMode mode, int failOn)
    {
        var phone = NewStore("phone");
        phone.Put(BackupKeys.Measurements, JsonSerializer.Serialize(new List<Measurement> { M(5) }, Web));
        phone.Prefs["screen.tapsky"] = PrefValue.Of("screen.tapsky", false);
        phone.Book = new SiteBook { Sites = new() { new SavedSite { Id = "p1", Name = "Callanish", Latitude = 58.1975, Longitude = -6.7453, HeightM = 20 } }, CurrentId = "p1" };
        string before = phone.Fingerprint();
        string zip = Backup(FullStore("old"));
        using var c = Open(zip);
        phone.Writes = 0;
        phone.FailOnWrite = failOn;
        var ex = Assert.Throws<BackupException>(() => BackupRestore.Commit(c, phone, mode, Now, Safety(phone, new())));
        Assert.Contains("put back as it was", ex.Message);
        Assert.Equal(before, phone.Fingerprint());
        Assert.Empty(Directory.EnumerateFiles(phone.PhotoFolder, "*.tmp"));
    }

    // ------------------------------------------------------------------------------------------ old data

    [Fact]
    public void OldFormatData_NoSurveySetsNoPhotos_BacksUpAndRestores()
    {
        // A log saved before survey sets and photos (2026-12-17): only measurements.v1, no photo folder.
        var old = NewStore("old");
        const string savedLog = """[{"ut":9473.25,"latitudeDeg":51.1789,"longitudeDeg":-1.8262,"heightM":100,"site":"Stonehenge","azimuthDeg":49.9,"apparentAltitudeDeg":0.6,"azimuthErrDeg":1,"altitudeErrDeg":0.25,"declinationDeg":24.1,"declinationMinDeg":23.4,"declinationMaxDeg":24.8,"source":"manual","note":"","pressureHPa":1010,"temperatureC":10}]""";
        old.Put(BackupKeys.Measurements, savedLog);
        old.Put(SavedSites.LegacyLocationKey, """{"latitude":51.1789,"longitude":-1.8262,"name":"Stonehenge"}""");
        string zip = Backup(old);
        using (var z = ZipFile.OpenRead(zip))
        {
            Assert.Null(z.GetEntry(BackupWriter.SurveySetsPath));
            Assert.Null(z.GetEntry(BackupWriter.OrphansPath));
            Assert.DoesNotContain(z.Entries, e => e.FullName.StartsWith("photos/"));
        }

        using var c = Open(zip);
        Assert.Single(c.Measurements);
        Assert.Empty(c.SurveyBook.Sets);
        Assert.Empty(c.Photos);

        var fresh = NewStore("fresh");
        BackupRestore.Commit(c, fresh, RestoreMode.Add, Now, null);
        Assert.Single(fresh.Log());
        Assert.False(fresh.Prefs.ContainsKey(BackupKeys.SurveySets));

        // Replace onto a phone with survey sets and photos: the sets go (they are in the safety copy), photos are kept.
        var phone = FullStore("phone");
        BackupRestore.Commit(c, phone, RestoreMode.Replace, Now, Safety(phone, new()));
        Assert.Equal(savedLog, phone.Text(BackupKeys.Measurements));
        Assert.False(phone.Prefs.ContainsKey(BackupKeys.SurveySets));
        Assert.Equal(3, phone.Orphans().Count);
        Assert.Equal(3, Directory.EnumerateFiles(phone.PhotoFolder).Count());
    }

    // ------------------------------------------------------------------------------------------ the key list

    [Fact]
    public void EverySavedKeyInTheSource_IsBackedUpOrKnowinglyLeftOut()
    {
        string dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "AstroTool.slnx"))) dir = Path.GetDirectoryName(dir) ?? throw new InvalidOperationException("repo root not found");
        var notBackedUp = new HashSet<string>
        {
            "alerts.scheduledCount", "alerts.pending.v1", // Android's alarm list, made again from alerts.v1
            BackupKeys.LastBackup,                         // this phone's own note
            BackupKeys.DeviceIdKey,                        // this installation's identity
        };
        var call = new Regex("""\.(?:Get|Set|Remove|ContainsKey)(?:<[^>]*>)?\(\s*"([a-z][A-Za-z0-9]*\.[A-Za-z0-9.]+)"\s*[,)]""");
        var constant = new Regex("""const string \w*Key\w*\s*=\s*"([a-z][A-Za-z0-9]*\.[A-Za-z0-9.]+)"\s*;""");
        var found = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var f in Directory.EnumerateFiles(Path.Combine(dir, "AstroTool"), "*.*", SearchOption.AllDirectories)
                     .Concat(Directory.EnumerateFiles(Path.Combine(dir, "AstroTool.Core"), "*.cs", SearchOption.AllDirectories))
                     .Where(f => (f.EndsWith(".cs") || f.EndsWith(".razor")) && !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                                 && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar)))
        {
            string text = File.ReadAllText(f);
            if (!text.Contains("Preferences") && !text.Contains("SkySettings") && !text.Contains("LegacyLocationKey")) continue;
            foreach (Match m in call.Matches(text)) found.Add(m.Groups[1].Value);
            foreach (Match m in constant.Matches(text)) found.Add(m.Groups[1].Value);
        }
        Assert.Contains("sky.options.v1", found);
        Assert.Contains("sightline.readingDate", found);
        var missing = found.Where(k => BackupKeys.KindOf(k) == null && !notBackedUp.Contains(k)).ToList();
        Assert.True(missing.Count == 0, "Saved keys the backup does not cover (add them to BackupKeys.Settings): " + string.Join(", ", missing));
    }

    [Fact]
    public void PlaceHorizonKeys_AreRecognisedStrictly()
    {
        Assert.True(BackupKeys.IsDynamic(SavedSites.LegacyHorizonKey(36.06, -107.961)));
        Assert.True(BackupKeys.IsDynamic(SavedSites.LegacyHorizonSourceKey(-33.5, 151.25)));
        Assert.False(BackupKeys.IsDynamic("horizon.v1.36.06,-107.961"));
        Assert.False(BackupKeys.IsDynamic("horizon.v1.1.000,2.000.evil"));
        Assert.False(BackupKeys.IsDynamic("sky.options.v1"));
    }

    [Fact]
    public void BackupNote_CountsSightlinesNotInTheLastBackup()
    {
        var log = new List<Measurement> { M(1), M(2), M(3) };
        var note = new BackupNote { WrittenUtc = Now, Sightlines = 2, Keys = log.Take(2).Select(SightlinePhotos.Key).ToList() };
        Assert.Equal(1, note.NotIn(log));
        Assert.Equal(0, note.NotIn(log.Take(2)));
    }
}

/// <summary>After a restore writes the field log, the app's store reads it again (MeasurementStore.Reload).</summary>
[Collection(FieldLogStoreCollection.Name)]
public sealed class BackupStoreReloadTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 14, 3, 12, TimeSpan.Zero);

    [Fact]
    public void Reload_ReadsTheRestoredLogSetsAndKeptPhotos_AndSaysSo()
    {
        var prefs = AstroTool.Services.Preferences.Default;
        lock (prefs)
        {
            prefs.Set<string?>(BackupKeys.Measurements, null);
            prefs.Set<string?>(BackupKeys.SurveySets, null);
            prefs.Set<string?>(BackupKeys.Orphans, null);
            var store = new AstroTool.Services.MeasurementStore();
            Assert.Empty(store.Items);
            int changed = 0;
            store.Changed += () => changed++;

            var m = Measurements.Reduce(new SkyTime(9473.25), new GeoLocation(51.18, -1.83, 100), "Stonehenge", 49.9, 0.6, 1, 0.25, "manual")
                with { Survey = new SurveyMembership { SetId = "s1", JoinedUtc = Now } };
            var set = SurveySets.Create("Stones", new SurveyRules { Area = "Avebury" }, Now, "s1");
            var orphan = new OrphanPhoto(new SightlinePhoto { File = "sl-20261218t140312-a123456-1.jpg", Label = "the feature", AddedUtc = Now }, "deleted", Now);
            prefs.Set<string?>(BackupKeys.Measurements, JsonSerializer.Serialize(new List<Measurement> { m }, Web));
            prefs.Set<string?>(BackupKeys.SurveySets, JsonSerializer.Serialize(new SurveyBook { Sets = new[] { set }, ActiveId = "s1" }, Web));
            prefs.Set<string?>(BackupKeys.Orphans, JsonSerializer.Serialize(new List<OrphanPhoto> { orphan }, Web));

            store.Reload();
            Assert.Single(store.Items);
            Assert.Equal("s1", store.Active?.Id);
            Assert.Single(store.View(store.Sets[0]).Members);
            Assert.Equal(orphan.Photo.File, Assert.Single(store.Orphans).Photo.File);
            Assert.Equal(1, changed);

            prefs.Set<string?>(BackupKeys.Measurements, null);
            prefs.Set<string?>(BackupKeys.SurveySets, null);
            prefs.Set<string?>(BackupKeys.Orphans, null);
        }
    }

    [Fact]
    public void Reload_StartsWithFreshGuards_ClearingABlockedStoreAndItsNotices()
    {
        // Review 2 #3: Reload kept the old guards, so a store blocked before the restore went on refusing every save.
        var prefs = AstroTool.Services.Preferences.Default;
        string dir = Path.Combine(Path.GetTempPath(), "astrotool-reload-" + Guid.NewGuid().ToString("N"));
        string before = AstroTool.Services.FileSystem.AppDataDirectory;
        lock (prefs)
        {
            try
            {
                // The app data folder is a file, so the unreadable log cannot be set aside: the store is blocked.
                Directory.CreateDirectory(dir);
                string notAFolder = Path.Combine(dir, "file");
                File.WriteAllText(notAFolder, "x");
                AstroTool.Services.FileSystem.AppDataDirectory = notAFolder;
                prefs.Set<string?>(BackupKeys.Measurements, "[{\"ut\": 1, broken");
                prefs.Set<string?>(BackupKeys.Measurements + ".prev", null);
                prefs.Set<string?>(BackupKeys.SurveySets, null);
                prefs.Set<string?>(BackupKeys.Orphans, null);
                var store = new AstroTool.Services.MeasurementStore();
                Assert.NotEmpty(store.Notices);
                Assert.Contains("could not be read or kept aside", store.UnsavedReason);
                var m = Measurements.Reduce(new SkyTime(9473.25), new GeoLocation(51.18, -1.83, 100), "Stonehenge", 49.9, 0.6, 1, 0.25, "manual");
                store.Add(m);
                Assert.NotNull(store.SaveError);              // refused: the unreadable text is not overwritten

                // A restore writes a good log; Reload starts afresh.
                AstroTool.Services.FileSystem.AppDataDirectory = dir;
                prefs.Set<string?>(BackupKeys.Measurements, JsonSerializer.Serialize(new List<Measurement> { m, m with { AzimuthDeg = 50 } }, Web));
                store.Reload();
                Assert.Equal(2, store.Items.Count);
                Assert.Empty(store.Notices);
                Assert.Null(store.SaveError);
                Assert.Null(store.UnsavedReason);
                store.Add(m with { AzimuthDeg = 51 });
                Assert.Null(store.SaveError);
                Assert.Equal(3, JsonSerializer.Deserialize<List<Measurement>>(prefs.Get<string?>(BackupKeys.Measurements, null)!, Web)!.Count);
                // The previous copy is the restored log, not the text from before the restore.
                Assert.Equal(2, JsonSerializer.Deserialize<List<Measurement>>(prefs.Get<string?>(BackupKeys.Measurements + ".prev", null)!, Web)!.Count);
            }
            finally
            {
                AstroTool.Services.FileSystem.AppDataDirectory = before;
                prefs.Set<string?>(BackupKeys.Measurements, null);
                prefs.Set<string?>(BackupKeys.Measurements + ".prev", null);
                try { Directory.Delete(dir, true); } catch (IOException) { }
            }
        }
    }

    [Fact]
    public void HeldJson_IsWhatTheStoreShows_WhenTheStoredLogDoesNotRead()
    {
        // Review 2 #1: the backup takes the field log from here, not from the unreadable stored text.
        var prefs = AstroTool.Services.Preferences.Default;
        string dir = Path.Combine(Path.GetTempPath(), "astrotool-held-" + Guid.NewGuid().ToString("N"));
        string before = AstroTool.Services.FileSystem.AppDataDirectory;
        lock (prefs)
        {
            try
            {
                AstroTool.Services.FileSystem.AppDataDirectory = dir;
                var m = Measurements.Reduce(new SkyTime(9473.25), new GeoLocation(51.18, -1.83, 100), "Stonehenge", 49.9, 0.6, 1, 0.25, "manual");
                prefs.Set<string?>(BackupKeys.Measurements, "[{\"ut\": 1, broken");
                prefs.Set<string?>(BackupKeys.Measurements + ".prev", JsonSerializer.Serialize(new List<Measurement> { m }, Web));
                prefs.Set<string?>(BackupKeys.SurveySets, null);
                prefs.Set<string?>(BackupKeys.Orphans, null);
                var store = new AstroTool.Services.MeasurementStore();
                Assert.Single(store.Items);
                var held = JsonSerializer.Deserialize<List<Measurement>>(store.HeldJson(BackupKeys.Measurements)!, Web)!;
                Assert.Equal(SightlinePhotos.Key(m), SightlinePhotos.Key(Assert.Single(held)));
                Assert.Null(store.HeldJson(BackupKeys.SurveySets));
                Assert.Null(store.HeldJson(BackupKeys.Orphans));
            }
            finally
            {
                AstroTool.Services.FileSystem.AppDataDirectory = before;
                prefs.Set<string?>(BackupKeys.Measurements, null);
                prefs.Set<string?>(BackupKeys.Measurements + ".prev", null);
                try { Directory.Delete(dir, true); } catch (IOException) { }
            }
        }
    }
}
