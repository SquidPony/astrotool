using System.Text;

namespace AstroTool.Core.Services;

/// <summary>
/// Writes an export file for the share sheet, and nothing else: only into the directory given (the app's cache), only
/// under the fixed names <c>astrotool-export-field-data.{kml,geojson,csv}</c> (and <c>astrotool-export-survey-set.*</c> for
/// a survey set), so each export overwrites the previous one of its kind and never another file. Refuses a name that is a directory or a link, and a directory that does not
/// exist (it is not created).
/// </summary>
public static class ExportFiles
{
    public const string Prefix = "astrotool-export-";
    private const string Stem = Prefix + "field-data.";

    /// <summary>The only file stems written: the field log's and a survey set's.</summary>
    public static readonly IReadOnlyList<string> Stems = new[] { "field-data", "survey-set" };

    /// <summary>File extension → MIME type, the only kinds written.</summary>
    public static readonly IReadOnlyDictionary<string, string> Kinds = new Dictionary<string, string>
    {
        ["kml"] = "application/vnd.google-earth.kml+xml",
        ["geojson"] = "application/geo+json",
        ["csv"] = "text/csv",
    };

    /// <summary>The fixed file name for a kind, e.g. "astrotool-export-field-data.kml".</summary>
    public static string FileName(string extension) =>
        Kinds.ContainsKey(extension) ? Stem + extension : throw new ArgumentException("Not an export kind: " + extension, nameof(extension));

    /// <summary>The fixed file name for a kind under one of <see cref="Stems"/>, e.g. "astrotool-export-survey-set.csv".</summary>
    public static string FileName(string extension, string stem) =>
        Stems.Contains(stem) ? Prefix + stem + "." + FileName(extension)[Stem.Length..] : throw new ArgumentException("Not an export file stem: " + stem, nameof(stem));

    /// <summary>Write <paramref name="content"/> (UTF-8, no BOM) as the export file of that kind in <paramref name="directory"/>;
    /// returns its full path. Written to a temporary file of the same prefix first, then moved over the old export.</summary>
    public static string Write(string directory, string extension, string content) => Write(directory, extension, content, "field-data");

    /// <summary>As <see cref="Write(string, string, string)"/>, under the file stem <paramref name="stem"/> (one of <see cref="Stems"/>).</summary>
    public static string Write(string directory, string extension, string content, string stem)
    {
        string name = FileName(extension, stem);
        if (string.IsNullOrWhiteSpace(directory) || !Path.IsPathRooted(directory))
            throw new ArgumentException("The export directory must be a full path", nameof(directory));
        string dir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        if (!Directory.Exists(dir)) throw new DirectoryNotFoundException("No such directory: " + dir);

        string target = Inside(dir, name), temp = Inside(dir, name + ".tmp");
        RefuseNonFile(target);
        RefuseNonFile(temp);
        File.WriteAllText(temp, content, new UTF8Encoding(false));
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
