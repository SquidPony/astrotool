namespace AstroTool.Core.Services;

/// <summary>A copy the app kept aside and never deletes: a set-aside file (a replaced horizon survey, an unreadable
/// stored value) or a saved-site file that could not be read. <see cref="Folder"/> is <see cref="KeptCopies.SetAside"/>
/// or <see cref="KeptCopies.Sites"/>.</summary>
public sealed record KeptFile(string Folder, string Name, string Path, long Bytes, DateTime WrittenUtc);

/// <summary>
/// The copies the app keeps aside (review 2 #5): the files of the set-aside folder (<see cref="SetAside"/>, written by
/// <see cref="Services.SetAside.Write"/>) and the saved-site files moved aside as unreadable (<see cref="Sites"/>:
/// <c>sites.v1.json.unreadable-*</c> beside the site file, <see cref="SiteStore"/>). They go into the full backup under
/// <c>kept/&lt;folder&gt;/&lt;name&gt;</c>; a restore puts one back only when no file of that name is there, and Settings ›
/// Backup lists them with Share.
/// </summary>
public static class KeptCopies
{
    public const string SetAside = "set-aside", Sites = "sites";
    public const string ZipDir = "kept/";
    public static readonly IReadOnlyList<string> Folders = new[] { SetAside, Sites };

    /// <summary>Kept copies larger than this are left out of the backup (with a note); they are text files of a few kB.</summary>
    public const long MaxBytes = BackupReader.MaxDataBytes;

    private const string UnreadableSite = SiteStore.FileName + ".unreadable-";

    /// <summary>True for a file name the app writes in that folder: plain ASCII letters, digits, '.', '-' and '_', not
    /// starting with '.', at most 160 characters; in the site folder only the unreadable site files.</summary>
    public static bool IsOwnName(string folder, string? name)
    {
        if (string.IsNullOrEmpty(name) || name.Length > 160 || name[0] == '.' || name.Contains("..", StringComparison.Ordinal)
            || name.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_')))
            return false;
        return folder switch
        {
            SetAside => !name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase),
            Sites => name.StartsWith(UnreadableSite, StringComparison.Ordinal) && name.Length > UnreadableSite.Length,
            _ => false,
        };
    }

    public static string ZipPath(string folder, string name) => ZipDir + folder + "/" + name;

    /// <summary>The folder and name of a backup member under <see cref="ZipDir"/>, when it is one the app writes.</summary>
    public static bool TryParseZipPath(string path, out string folder, out string name)
    {
        folder = name = "";
        if (!path.StartsWith(ZipDir, StringComparison.Ordinal)) return false;
        string rest = path[ZipDir.Length..];
        int slash = rest.IndexOf('/');
        if (slash <= 0) return false;
        folder = rest[..slash];
        name = rest[(slash + 1)..];
        return Folders.Contains(folder) && IsOwnName(folder, name);
    }

    /// <summary>The kept copies in the folders given (folder name → full path), newest first; regular files only (no
    /// links), with own names. A folder that does not exist or cannot be listed gives none.</summary>
    public static List<KeptFile> List(IReadOnlyDictionary<string, string> folders)
    {
        var list = new List<KeptFile>();
        foreach (var (folder, dir) in folders)
        {
            if (!Folders.Contains(folder) || string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
            try
            {
                foreach (var path in Directory.EnumerateFiles(dir))
                {
                    string name = Path.GetFileName(path);
                    if (!IsOwnName(folder, name)) continue;
                    var info = new FileInfo(path);
                    if (info.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;
                    list.Add(new KeptFile(folder, name, path, info.Length, info.LastWriteTimeUtc));
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        return list.OrderByDescending(k => k.WrittenUtc).ThenBy(k => k.Folder, StringComparer.Ordinal).ThenBy(k => k.Name, StringComparer.Ordinal).ToList();
    }

    /// <summary>A name stem for sharing a copy through the app's export folder: "kept-" and the file name in lower-case
    /// letters, digits and hyphens (<see cref="ExportFiles.FileName(string,string)"/>).</summary>
    public static string ShareStem(string name)
    {
        var chars = name.ToLowerInvariant().Select(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' ? c : '-').ToArray();
        string s = "kept-" + new string(chars).Trim('-');
        while (s.Contains("--", StringComparison.Ordinal)) s = s.Replace("--", "-", StringComparison.Ordinal);
        return s.Length <= 80 ? s : s[..80].TrimEnd('-');
    }

    /// <summary>The export kind a copy is shared as: its own for .json and .zip, else plain text.</summary>
    public static string ShareExtension(string name) =>
        name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ? "zip" : name.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? "json" : "txt";
}
