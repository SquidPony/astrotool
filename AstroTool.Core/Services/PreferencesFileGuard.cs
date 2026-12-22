using System.Globalization;
using System.Text.Json;

namespace AstroTool.Core.Services;

/// <summary>
/// The one file that holds every MAUI Preference on Windows (unpackaged: <c>Settings\preferences.dat</c> beside the app
/// data folder), the field log and sky options included. MAUI rewrites it in place on every change, so a crash or a full
/// disk mid-write leaves it cut off, and MAUI then starts with empty settings and writes those over it at the next
/// change; the guarded values (<see cref="GuardedJson{T}"/>) never see what was lost (persistence audit 2026-12-21).
/// <see cref="Check"/> runs at start-up before Preferences are first used:
/// <list type="bullet">
/// <item>A file that reads is copied to <c>preferences.dat.good</c> (written to a temporary file, flushed, moved).</item>
/// <item>A file that does not read is moved aside as <c>preferences.dat.bad-{yyyyMMdd-HHmmss}</c> (UTC; copied when it
/// cannot be moved), never deleted, and the <c>.good</c> copy is put in its place.</item>
/// <item>A missing file with a <c>.good</c> copy beside it is put back from that copy.</item>
/// </list>
/// </summary>
public static class PreferencesFileGuard
{
    public const string GoodSuffix = ".good";
    public const string BadInfix = ".bad-";

    /// <summary>What <see cref="Check"/> did: <see cref="Problems"/> for the screen (empty normally), <see cref="Log"/>
    /// for the app's log.</summary>
    public sealed record Result(IReadOnlyList<string> Problems, IReadOnlyList<string> Log);

    public static Result Check(string path, DateTime utcNow)
    {
        var problems = new List<string>();
        var log = new List<string>();
        string good = path + GoodSuffix;
        try
        {
            if (Directory.Exists(path) || IsLink(path) || IsLink(good)) { log.Add("Settings file check skipped: a directory or link has its name."); return new(problems, log); }
            if (File.Exists(path))
            {
                if (Reads(path, out var error))
                {
                    Copy(path, good);
                    return new(problems, log);
                }
                if (!KeepAside(path, utcNow, out var aside, out var why))
                {
                    problems.Add($"The app's settings file on this computer could not be read ({error}) or kept aside ({why}). Its field log and options may be lost at the next change: copy {Path.GetFileName(path)} from {Path.GetDirectoryName(path)} somewhere safe before using the app.");
                    return new(problems, log);
                }
                string kept = $"The app's settings file on this computer could not be read ({error}; a crash or a full disk while it was being written can cut it off). It was kept as {Path.GetFileName(aside)} in {Path.GetDirectoryName(path)}";
                if (Reads(good, out _))
                {
                    Copy(good, path);
                    problems.Add(kept + ", and the settings, the field log and the sky options were put back from the copy made when the app last started; anything changed after that is only in the kept file.");
                }
                else problems.Add(kept + ". No earlier copy was found, so the app starts with empty settings; the kept file still holds what it held.");
                return new(problems, log);
            }
            if (Reads(good, out _))
            {
                Copy(good, path);
                problems.Add("The app's settings file on this computer was missing; the settings, the field log and the sky options were put back from the copy made when the app last started.");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Add("Settings file check failed: " + ex.Message);
        }
        return new(problems, log);
    }

    /// <summary>True when <paramref name="path"/> holds MAUI's preferences: a JSON object of share names, each an object
    /// of string (or null) values.</summary>
    public static bool Reads(string path, out string? error)
    {
        error = null;
        try
        {
            if (!File.Exists(path)) { error = "missing"; return false; }
            using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
            if (doc.RootElement.ValueKind != JsonValueKind.Object) { error = "not a JSON object"; return false; }
            foreach (var share in doc.RootElement.EnumerateObject())
            {
                if (share.Value.ValueKind != JsonValueKind.Object) { error = "unexpected layout"; return false; }
                foreach (var v in share.Value.EnumerateObject())
                    if (v.Value.ValueKind is not (JsonValueKind.String or JsonValueKind.Null)) { error = "unexpected value"; return false; }
            }
            return true;
        }
        catch (JsonException ex) { error = ex.Message; return false; }
        catch (IOException ex) { error = ex.Message; return false; }
        catch (UnauthorizedAccessException ex) { error = ex.Message; return false; }
    }

    // To a temporary file beside the target, flushed, then moved over it: the target is never part-written.
    private static void Copy(string from, string to)
    {
        string temp = to + ".tmp";
        if (Directory.Exists(temp) || IsLink(temp)) throw new IOException("The temporary name is taken: " + temp);
        DurableFile.WriteAllBytes(temp, File.ReadAllBytes(from));
        File.Move(temp, to, overwrite: true);
    }

    private static bool KeepAside(string path, DateTime utcNow, out string aside, out string? why)
    {
        string stamp = utcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        aside = path + BadInfix + stamp;
        for (int n = 1; File.Exists(aside) || Directory.Exists(aside); n++) aside = path + BadInfix + stamp + "-" + n;
        try { File.Move(path, aside); why = null; return true; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { why = ex.Message; }
        try { File.Copy(path, aside); why = null; return true; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { why += "; " + ex.Message; }
        return false;
    }

    private static bool IsLink(string path) => File.Exists(path) && new FileInfo(path).Attributes.HasFlag(FileAttributes.ReparsePoint);
}
