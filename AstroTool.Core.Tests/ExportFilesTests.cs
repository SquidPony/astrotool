using System.Text;
using Xunit;
using AstroTool.Core.Services;

namespace AstroTool.Core.Tests;

/// <summary>
/// The export file writer may write only into the directory it is given (the app's cache), only its own fixed
/// "astrotool-export-field-data.*" names, and must leave every other file (older CSV shares, other apps' files, a
/// look-alike name) byte for byte as it was.
/// </summary>
public sealed class ExportFilesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "astrotool-exporttest-" + Guid.NewGuid().ToString("N"));
    private readonly string _dir;

    public ExportFilesTests()
    {
        _dir = Path.Combine(_root, "cache");
        Directory.CreateDirectory(_dir);
    }

    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    private Dictionary<string, byte[]> Snapshot(string dir) =>
        Directory.GetFileSystemEntries(dir, "*", SearchOption.AllDirectories)
            .ToDictionary(p => Path.GetRelativePath(dir, p), p => File.Exists(p) ? File.ReadAllBytes(p) : Array.Empty<byte>());

    [Fact]
    public void Writes_only_its_own_file_and_overwrites_only_that()
    {
        // Things that must survive: the older timestamped CSV shares, another app's KML, a look-alike name, a folder.
        File.WriteAllText(Path.Combine(_dir, "astrotool-sightlines-20261211-0900.csv"), "old share");
        File.WriteAllText(Path.Combine(_dir, "field-data.kml"), "someone else's");
        File.WriteAllText(Path.Combine(_dir, "astrotool-export-notes.txt"), "look-alike");
        Directory.CreateDirectory(Path.Combine(_dir, "terrarium"));
        File.WriteAllText(Path.Combine(_dir, "terrarium", "tile.png"), "tile");
        File.WriteAllText(Path.Combine(_root, "outside.kml"), "outside");
        var before = Snapshot(_root);

        string p1 = ExportFiles.Write(_dir, "kml", "first ünï");
        Assert.Equal(Path.Combine(_dir, "astrotool-export-field-data.kml"), p1);
        Assert.Equal("first ünï", File.ReadAllText(p1));
        Assert.Equal(Encoding.UTF8.GetBytes("first ünï"), File.ReadAllBytes(p1)); // UTF-8, no BOM

        string p2 = ExportFiles.Write(_dir, "kml", "second");
        Assert.Equal(p1, p2);
        Assert.Equal("second", File.ReadAllText(p2));
        ExportFiles.Write(_dir, "geojson", "{}");
        ExportFiles.Write(_dir, "csv", "a,b");

        var after = Snapshot(_root);
        foreach (var (name, bytes) in before) Assert.Equal(bytes, after[name]);
        var added = after.Keys.Except(before.Keys).OrderBy(k => k).ToArray();
        Assert.Equal(new[]
        {
            Path.Combine("cache", "astrotool-export-field-data.csv"),
            Path.Combine("cache", "astrotool-export-field-data.geojson"),
            Path.Combine("cache", "astrotool-export-field-data.kml"),
        }, added); // no temporary file left behind
    }

    [Theory]
    [InlineData("exe")]
    [InlineData("KML")]
    [InlineData("../kml")]
    [InlineData("kml/../../x")]
    [InlineData("")]
    public void Unknown_kinds_are_refused_before_anything_is_written(string ext)
    {
        Assert.Throws<ArgumentException>(() => ExportFiles.Write(_dir, ext, "x"));
        Assert.Equal(new[] { _dir }, Directory.GetFileSystemEntries(_root, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public void A_missing_or_relative_directory_is_refused_and_not_created()
    {
        string missing = Path.Combine(_root, "nope");
        Assert.Throws<DirectoryNotFoundException>(() => ExportFiles.Write(missing, "kml", "x"));
        Assert.False(Directory.Exists(missing));
        Assert.Throws<ArgumentException>(() => ExportFiles.Write("cache", "kml", "x"));
        Assert.Throws<ArgumentException>(() => ExportFiles.Write("", "kml", "x"));
    }

    [Fact]
    public void A_directory_with_the_export_name_is_left_alone()
    {
        string squat = Path.Combine(_dir, "astrotool-export-field-data.csv");
        Directory.CreateDirectory(squat);
        File.WriteAllText(Path.Combine(squat, "inner.txt"), "keep");
        Assert.Throws<IOException>(() => ExportFiles.Write(_dir, "csv", "x"));
        Assert.Equal("keep", File.ReadAllText(Path.Combine(squat, "inner.txt")));
        Assert.False(File.Exists(squat + ".tmp"));
    }

    [Fact]
    public void A_link_with_the_export_name_is_not_followed()
    {
        string outside = Path.Combine(_root, "precious.txt");
        File.WriteAllText(outside, "precious");
        string link = Path.Combine(_dir, "astrotool-export-field-data.kml");
        try { File.CreateSymbolicLink(link, outside); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            return; // symbolic links need developer mode or elevation on Windows; nothing to test here then
        }
        Assert.Throws<IOException>(() => ExportFiles.Write(_dir, "kml", "overwritten"));
        Assert.Equal("precious", File.ReadAllText(outside));
    }

    [Fact]
    public void File_names_are_fixed_and_prefixed()
    {
        foreach (var ext in ExportFiles.Kinds.Keys)
            Assert.Equal(ExportFiles.Prefix + "field-data." + ext, ExportFiles.FileName(ext));
        Assert.Equal("application/vnd.google-earth.kml+xml", ExportFiles.Kinds["kml"]);
    }

    [Fact]
    public void Survey_set_files_have_their_own_fixed_names_and_bad_stems_are_refused()
    {
        // One API since the survey-set and saved-sites merges (2026-12-18): FileName(stem, extension), Write(dir, stem, ext, text).
        Assert.Equal("astrotool-export-survey-set.csv", ExportFiles.FileName("survey-set", "csv"));
        Assert.Equal(ExportFiles.FileName("kml"), ExportFiles.FileName("field-data", "kml"));
        string p = ExportFiles.Write(_dir, "survey-set", "geojson", "{}");
        Assert.Equal(Path.Combine(_dir, "astrotool-export-survey-set.geojson"), p);
        Assert.Equal("{}", File.ReadAllText(p));
        Assert.Throws<ArgumentException>(() => ExportFiles.Write(_dir, "../evil", "csv", "x"));
        Assert.Throws<ArgumentException>(() => ExportFiles.Write(_dir, "Survey Set", "csv", "x"));
        Assert.Throws<ArgumentException>(() => ExportFiles.FileName("survey-set", "exe"));
    }
}
