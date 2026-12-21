using System.Globalization;
using System.Text;

namespace AstroTool.Core.Services;

/// <summary>
/// Copies of the owner's data kept aside in the app's own data folder before something could lose it: a stored value
/// that could not be read (so it is not overwritten by the next save), or a horizon survey about to be replaced. Each
/// copy is a new file, <c>{stem}-{yyyyMMdd-HHmmss}[-n].{ext}</c> (UTC), never overwriting another; nothing here deletes.
/// </summary>
public static class SetAside
{
    /// <summary>Write <paramref name="text"/> to a new file in <paramref name="directory"/> (created if missing) and return
    /// its full path. <paramref name="stem"/>: letters, digits, '.', '-' and '_' only.</summary>
    public static string Write(string directory, string stem, string extension, string text, DateTime utc)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Path.IsPathRooted(directory)) throw new ArgumentException("The folder must be a full path", nameof(directory));
        if (string.IsNullOrEmpty(stem) || stem.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_')))
            throw new ArgumentException("Bad file stem: " + stem, nameof(stem));
        if (string.IsNullOrEmpty(extension) || !extension.All(char.IsAsciiLetterOrDigit)) throw new ArgumentException("Bad extension: " + extension, nameof(extension));
        Directory.CreateDirectory(directory);
        string baseName = $"{stem}-{utc.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}";
        for (int n = 0; n < 1000; n++)
        {
            string path = Path.Combine(directory, (n == 0 ? baseName : $"{baseName}-{n}") + "." + extension);
            if (File.Exists(path) || Directory.Exists(path)) continue;
            FileStream f;
            // CreateNew: never replaces a file (an earlier copy, or a link someone put there in the meantime).
            try { f = new FileStream(path, FileMode.CreateNew, FileAccess.Write); }
            catch (IOException) when (File.Exists(path) || Directory.Exists(path)) { continue; }
            using (f)
            {
                var bytes = new UTF8Encoding(false).GetBytes(text);
                f.Write(bytes, 0, bytes.Length);
                f.Flush(flushToDisk: true);
            }
            return path;
        }
        throw new IOException("Could not find a free file name for " + baseName);
    }
}
