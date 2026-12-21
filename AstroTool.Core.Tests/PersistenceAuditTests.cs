using Xunit;
using AstroTool.Core.Models;
using AstroTool.Core.Services;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// Persistence audit 2026-12-21 (docs/research/persistence-audit-2026-12-21.md): a damaged file on read falls back to the
/// backup and the damaged one is kept; a write cut off between the temporary file and the move leaves the old file as
/// it was; a truncated cache file is treated as missing.
/// </summary>
public sealed class PersistenceAuditTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "astrotool-persist-" + Guid.NewGuid().ToString("N"));
    public PersistenceAuditTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    private string SitePath => Path.Combine(_dir, SiteStore.FileName);

    // Two saves: the file holds "Kept" and "Second", the .bak holds "Kept".
    private void TwoSites()
    {
        var store = SiteStore.Open(_dir, _ => null);
        store.Add(new SavedSite { Name = "Kept", Latitude = 1, Longitude = 1 }, makeCurrent: true);
        store.Add(new SavedSite { Name = "Second", Latitude = 2, Longitude = 2 }, makeCurrent: false);
    }

    // ---------------------------------------------------------------- saved sites

    [Fact]
    public void A_truncated_site_file_falls_back_to_the_backup_and_is_kept()
    {
        TwoSites();
        string full = File.ReadAllText(SitePath);
        string cut = full[..(full.Length / 2)]; // what a write cut off half way leaves
        File.WriteAllText(SitePath, cut);

        var back = SiteStore.Open(_dir, _ => throw new InvalidOperationException("must not migrate over a damaged list"));
        Assert.Equal("Kept", Assert.Single(back.Sites).Name);
        Assert.Null(back.SaveRefusal);
        Assert.Equal(cut, File.ReadAllText(Assert.Single(Directory.GetFiles(_dir, SiteStore.FileName + ".unreadable-*"))));

        // Two more saves: the kept copy stays, and the backup is only ever a file that reads.
        back.Add(new SavedSite { Name = "Third", Latitude = 3, Longitude = 3 }, makeCurrent: false);
        back.Add(new SavedSite { Name = "Fourth", Latitude = 4, Longitude = 4 }, makeCurrent: false);
        Assert.Equal(cut, File.ReadAllText(Assert.Single(Directory.GetFiles(_dir, SiteStore.FileName + ".unreadable-*"))));
        Assert.Equal(3, SiteStore.Open(_dir, _ => null).Sites.Count); // the backup now: Kept, Third
    }

    [Fact]
    public void An_unreadable_backup_used_as_the_fallback_is_kept_before_it_could_be_rotated_away()
    {
        TwoSites();
        File.WriteAllText(SitePath, "{ not json");
        File.WriteAllText(SitePath + ".bak", "\0\0\0");

        // Neither reads: as before, the single site of older versions would be taken over (none here).
        var back = SiteStore.Open(_dir, _ => null);
        Assert.Empty(back.Sites);
        Assert.Contains(back.LoadProblems, n => n.Contains("backup copy") && n.Contains(".bak.unreadable-"));
        back.Add(new SavedSite { Name = "New", Latitude = 5, Longitude = 5 }, makeCurrent: true);
        back.Add(new SavedSite { Name = "Newer", Latitude = 6, Longitude = 6 }, makeCurrent: false); // rotates a .bak
        Assert.Equal("{ not json", File.ReadAllText(Assert.Single(Directory.GetFiles(_dir, SiteStore.FileName + ".unreadable-*"))));
        Assert.Equal("\0\0\0", File.ReadAllText(Assert.Single(Directory.GetFiles(_dir, SiteStore.FileName + ".bak.unreadable-*"))));
    }

    [Fact]
    public void An_unreadable_file_that_cannot_be_moved_aside_is_copied_aside_and_never_becomes_the_backup()
    {
        if (!OperatingSystem.IsWindows()) return; // an open handle without delete sharing blocks a move only on Windows
        TwoSites();
        File.WriteAllText(SitePath, "{ not json");
        SiteStore back;
        using (new FileStream(SitePath, FileMode.Open, FileAccess.Read, FileShare.Read)) // readable, not movable
            back = SiteStore.Open(_dir, _ => throw new InvalidOperationException("no migration"));
        Assert.Equal("Kept", Assert.Single(back.Sites).Name);
        Assert.Null(back.SaveRefusal);
        Assert.Equal("{ not json", File.ReadAllText(Assert.Single(Directory.GetFiles(_dir, SiteStore.FileName + ".unreadable-*"))));

        back.Add(new SavedSite { Name = "Third", Latitude = 3, Longitude = 3 }, makeCurrent: false);
        // Before the audit the save copied the unreadable file over the good backup; the backup still reads now.
        Assert.Contains("Kept", File.ReadAllText(SitePath + ".bak"));
        File.Delete(SitePath);
        Assert.Equal("Kept", Assert.Single(SiteStore.Open(_dir, _ => null).Sites).Name);
    }

    [Fact]
    public void An_unreadable_file_that_cannot_be_kept_aside_is_never_written_over()
    {
        if (!OperatingSystem.IsWindows()) return; // an exclusive handle blocks reading and copying only on Windows
        TwoSites();
        File.WriteAllText(SitePath, "{ not json");
        SiteStore back;
        using (new FileStream(SitePath, FileMode.Open, FileAccess.Read, FileShare.None))
            back = SiteStore.Open(_dir, _ => throw new InvalidOperationException("no migration"));
        Assert.NotNull(back.SaveRefusal);
        Assert.Contains(back.LoadProblems, n => n == back.SaveRefusal);
        Assert.Equal("Kept", Assert.Single(back.Sites).Name); // the backup is shown

        Assert.Throws<IOException>(() => back.Add(new SavedSite { Name = "Third", Latitude = 3, Longitude = 3 }, makeCurrent: false));
        Assert.Equal("{ not json", File.ReadAllText(SitePath));
        Assert.Contains("Kept", File.ReadAllText(SitePath + ".bak"));
    }

    [Fact]
    public void A_save_cut_off_between_the_temporary_file_and_the_move_leaves_the_old_file_intact()
    {
        if (!OperatingSystem.IsWindows()) return; // an open handle without delete sharing blocks the move only on Windows
        TwoSites();
        string before = File.ReadAllText(SitePath);
        var store = SiteStore.Open(_dir, _ => null);
        using (new FileStream(SitePath, FileMode.Open, FileAccess.Read, FileShare.Read)) // the move over it fails
            Assert.ThrowsAny<Exception>(() => store.Add(new SavedSite { Name = "Third", Latitude = 3, Longitude = 3 }, makeCurrent: false));
        Assert.Equal(before, File.ReadAllText(SitePath));
        Assert.True(File.Exists(SitePath + ".tmp")); // the new list got as far as the temporary file
        Assert.Equal(2, SiteStore.Open(_dir, _ => null).Sites.Count);
    }

    [Fact]
    public void A_temporary_file_left_by_a_killed_save_is_ignored_and_replaced()
    {
        TwoSites();
        File.WriteAllText(SitePath + ".tmp", "{\"sites\":[{\"na"); // killed while writing the temporary file
        var store = SiteStore.Open(_dir, _ => throw new InvalidOperationException("no migration"));
        Assert.Equal(2, store.Sites.Count);
        Assert.Empty(store.LoadProblems);
        store.Add(new SavedSite { Name = "Third", Latitude = 3, Longitude = 3 }, makeCurrent: false);
        Assert.False(File.Exists(SitePath + ".tmp"));
        Assert.Equal(3, SiteStore.Open(_dir, _ => null).Sites.Count);
    }

    // ---------------------------------------------------------------- caches

    private sealed class TileHandler(byte[] tile) : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls);
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new ByteArrayContent(tile) });
        }
    }

    [Fact]
    public async Task A_truncated_terrain_tile_in_the_cache_is_treated_as_missing_and_fetched_again()
    {
        var tile = TerrainHorizonTests.EncodePng(256, 256, new byte[256 * 256 * 3]);
        var handler = new TileHandler(tile);
        using var http = new HttpClient(handler);
        var source = new TerrariumHttpTileSource(http, Path.Combine(_dir, "tiles"));
        string path = source.CachePath(10, 1, 2)!;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, tile[..(tile.Length / 2)]); // the PNG signature, but cut off

        source.OfflineOnly = true;
        Assert.Null(await source.GetTileAsync(10, 1, 2)); // not used: offline, so missing
        Assert.Equal(0, handler.Calls);

        source.OfflineOnly = false;
        var got = await source.GetTileAsync(10, 1, 2);
        Assert.Equal(tile, got);
        Assert.Equal(1, handler.Calls);
        Assert.Equal(tile, File.ReadAllBytes(path)); // the whole tile replaced the cut one
        Assert.Equal(256, TerrariumTile.Decode(got!).Width);

        Assert.Equal(tile, await source.GetTileAsync(10, 1, 2)); // and is used from the cache now
        Assert.Equal(1, handler.Calls);
        Assert.Equal(1, source.FromCache);
    }

    // ---------------------------------------------------------------- Windows preferences.dat

    private string PrefsPath => Path.Combine(_dir, "Settings", "preferences.dat");
    private static readonly DateTime When = new(2026, 12, 21, 9, 30, 0, DateTimeKind.Utc);
    // MAUI's layout: share name -> key -> string value ("" is the default file).
    private const string GoodPrefs = """{"":{"measurements.v1":"[{\"az\":101.5}]","ui.night":"True"},"devicebound":{"sensor.calibration":null}}""";

    private void WritePrefs(string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PrefsPath)!);
        File.WriteAllText(PrefsPath, text);
    }

    [Fact]
    public void A_settings_file_that_reads_is_copied_as_the_good_copy_and_nothing_is_reported()
    {
        WritePrefs(GoodPrefs);
        var r = PreferencesFileGuard.Check(PrefsPath, When);
        Assert.Empty(r.Problems);
        Assert.Equal(GoodPrefs, File.ReadAllText(PrefsPath));
        Assert.Equal(GoodPrefs, File.ReadAllText(PrefsPath + PreferencesFileGuard.GoodSuffix));
        Assert.False(File.Exists(PrefsPath + PreferencesFileGuard.GoodSuffix + ".tmp"));
    }

    [Theory]
    [InlineData("""{"":{"measurements.v1":"[{\"az\":1""")]   // cut off mid-write
    [InlineData("")]                                             // created, killed before anything was written
    [InlineData("\0\0\0\0")]
    [InlineData("""{"":{"ui.night":true}}""")]                   // not MAUI's layout
    public void A_damaged_settings_file_is_kept_aside_and_the_good_copy_put_back(string damaged)
    {
        WritePrefs(GoodPrefs);
        PreferencesFileGuard.Check(PrefsPath, When.AddDays(-1)); // last good start-up
        File.WriteAllText(PrefsPath, damaged);

        var r = PreferencesFileGuard.Check(PrefsPath, When);
        var problem = Assert.Single(r.Problems);
        Assert.Contains("preferences.dat.bad-20261221-093000", problem);
        Assert.Contains("put back from the copy", problem);
        Assert.Equal(GoodPrefs, File.ReadAllText(PrefsPath));
        Assert.Equal(damaged, File.ReadAllText(PrefsPath + ".bad-20261221-093000"));

        // A second damage the same second gets its own name; the first kept file is untouched.
        File.WriteAllText(PrefsPath, "{");
        PreferencesFileGuard.Check(PrefsPath, When);
        Assert.Equal(damaged, File.ReadAllText(PrefsPath + ".bad-20261221-093000"));
        Assert.Equal("{", File.ReadAllText(PrefsPath + ".bad-20261221-093000-1"));
    }

    [Fact]
    public void A_damaged_settings_file_with_no_good_copy_is_kept_aside_and_the_app_starts_empty()
    {
        WritePrefs("{\"\":{\"measurements.v1\":\"[");
        var r = PreferencesFileGuard.Check(PrefsPath, When);
        Assert.Contains("No earlier copy", Assert.Single(r.Problems));
        Assert.False(File.Exists(PrefsPath)); // MAUI starts empty; its first save cannot touch the kept file
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(PrefsPath)!, "preferences.dat.bad-*"));
    }

    [Fact]
    public void A_missing_settings_file_is_put_back_from_the_good_copy_and_a_first_run_is_quiet()
    {
        Assert.Empty(PreferencesFileGuard.Check(PrefsPath, When).Problems); // first run: no folder, nothing to do
        Assert.False(File.Exists(PrefsPath));

        WritePrefs(GoodPrefs);
        PreferencesFileGuard.Check(PrefsPath, When);
        File.Delete(PrefsPath);
        var r = PreferencesFileGuard.Check(PrefsPath, When);
        Assert.Contains("missing", Assert.Single(r.Problems));
        Assert.Equal(GoodPrefs, File.ReadAllText(PrefsPath));
    }

    [Fact]
    public void A_damaged_good_copy_is_never_put_in_place()
    {
        WritePrefs("{ cut");
        Directory.CreateDirectory(Path.GetDirectoryName(PrefsPath)!);
        File.WriteAllText(PrefsPath + PreferencesFileGuard.GoodSuffix, "{ also cut");
        var r = PreferencesFileGuard.Check(PrefsPath, When);
        Assert.Contains("No earlier copy", Assert.Single(r.Problems));
        Assert.Equal("{ also cut", File.ReadAllText(PrefsPath + PreferencesFileGuard.GoodSuffix));
        Assert.False(File.Exists(PrefsPath));
    }
}

/// <summary>The settings-file check's notices reach the field-log card (MeasurementStore.Notices), first.</summary>
[Collection(FieldLogStoreCollection.Name)]
public sealed class SettingsFileNoticeTests
{
    [Fact]
    public void The_settings_file_check_is_shown_on_the_field_log_card()
    {
        AstroTool.Services.MeasurementStore.SettingsFileNotices.Add("The app's settings file was put back.");
        try { Assert.Equal("The app's settings file was put back.", new AstroTool.Services.MeasurementStore().Notices[0]); }
        finally { AstroTool.Services.MeasurementStore.SettingsFileNotices.Clear(); }
    }
}
