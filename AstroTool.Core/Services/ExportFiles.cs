using System.Text;

namespace AstroTool.Core.Services;

/// <summary>
/// Writes an export file for the share sheet, and nothing else: only into the directory given (the app's cache), only
/// under names <c>astrotool-export-{stem}.{ext}</c> (the field log's fixed <c>astrotool-export-field-data.{kml,geojson,csv}</c>,
/// <c>survey-set</c> for a survey set, <c>field-data-bundle.zip</c> and <c>survey-set-bundle.zip</c> with photos, <c>field-data-deposit.zip</c> and <c>survey-set-deposit.zip</c> for a deposit, <c>site-events</c> for the calendar (.ics); saved sites and horizons use their own stems of lower-case letters, digits and hyphens), so each export overwrites the
/// previous one of its name and never another file. Refuses a name that is a directory or a link, and a directory that
/// does not exist (it is not created).
/// </summary>
public static class ExportFiles
{
    public const string Prefix = "astrotool-export-";

    /// <summary>File extension → MIME type, the only kinds written.</summary>
    public static readonly IReadOnlyDictionary<string, string> Kinds = new Dictionary<string, string>
    {
        ["kml"] = "application/vnd.google-earth.kml+xml",
        ["geojson"] = "application/geo+json",
        ["csv"] = "text/csv",
        ["zip"] = "application/zip",
        ["ics"] = "text/calendar",
        // Kept copies shared as they are (Settings › Backup › Kept copies, review 2 #5).
        ["txt"] = "text/plain",
        ["json"] = "application/json",
        // A shared sky view: the picture with its caption and text chunks (Layers › Share this view).
        ["png"] = "image/png",
    };

    /// <summary>The fixed file name for a kind, e.g. "astrotool-export-field-data.kml".</summary>
    public static string FileName(string extension) => FileName("field-data", extension);

    /// <summary>"astrotool-export-{stem}.{extension}"; the stem must be 1–80 lower-case letters, digits and hyphens, not
    /// starting with a hyphen.</summary>
    public static string FileName(string stem, string extension)
    {
        if (!Kinds.ContainsKey(extension)) throw new ArgumentException("Not an export kind: " + extension, nameof(extension));
        if (string.IsNullOrEmpty(stem) || stem.Length > 80 || stem[0] == '-' || !stem.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-'))
            throw new ArgumentException("Not an export name: " + stem, nameof(stem));
        return Prefix + stem + "." + extension;
    }

    /// <summary>Write <paramref name="content"/> (UTF-8, no BOM) as the export file of that kind in <paramref name="directory"/>;
    /// returns its full path. Written to a temporary file of the same prefix first, then moved over the old export.</summary>
    public static string Write(string directory, string extension, string content) => Write(directory, "field-data", extension, content);

    /// <summary>As <see cref="Write(string,string,string)"/>, under <c>astrotool-export-{stem}.{extension}</c>.</summary>
    public static string Write(string directory, string stem, string extension, string content) =>
        WriteBytes(directory, stem, extension, new UTF8Encoding(false).GetBytes(content));

    /// <summary>Binary content (a ZIP) under <c>astrotool-export-{stem}.{extension}</c>, written the same safe way.</summary>
    public static string WriteBytes(string directory, string stem, string extension, byte[] content) =>
        WriteStream(directory, stem, extension, s => s.Write(content, 0, content.Length));

    /// <summary>As <see cref="WriteBytes"/>, the content written by <paramref name="fill"/> straight into the temporary
    /// file (a large ZIP need not be held in memory). If <paramref name="fill"/> throws, the temporary file is deleted
    /// and the previous export of that name is left as it was.</summary>
    public static string WriteStream(string directory, string stem, string extension, Action<Stream> fill)
    {
        string name = FileName(stem, extension);
        if (string.IsNullOrWhiteSpace(directory) || !Path.IsPathRooted(directory))
            throw new ArgumentException("The export directory must be a full path", nameof(directory));
        string dir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        if (!Directory.Exists(dir)) throw new DirectoryNotFoundException("No such directory: " + dir);

        string target = Inside(dir, name), temp = Inside(dir, name + ".tmp");
        RefuseNonFile(target);
        RefuseNonFile(temp);
        try
        {
            using (var f = new FileStream(temp, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            {
                fill(f);
                f.Flush(flushToDisk: true); // on disk before the move, so a backup checked after it is what is kept (audit 2026-12-21)
            }
        }
        catch
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            throw;
        }
        File.Move(temp, target, overwrite: true);
        return target;
    }

    private static string Inside(string dir, string name)
    {
        string full = Path.GetFullPath(Path.Combine(dir, name));
        var cmp = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!string.Equals(Path.GetDirectoryName(full), dir, cmp) || !Path.GetFileName(full).StartsWith(Prefix, StringComparison.Ordinal))
            throw new InvalidOperationException("Export path outside the export directory: " + full);
        return full;
    }

    private static void RefuseNonFile(string path)
    {
        if (Directory.Exists(path)) throw new IOException("A directory has the export file's name: " + path);
        if (File.Exists(path) && new FileInfo(path).Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("The export file's name is a link; not following it: " + path);
    }
}
