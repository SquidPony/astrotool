using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace AstroTool.Core.Sky;

/// <summary>
/// A ZIP bundle of field data with its photos: the data files (CSV, GeoJSON, KML, as the caller gives them, which
/// name each photo as "photos/{file}"), a <c>photos/</c> folder with every photo found, a README.txt saying what is
/// where, and <c>photos-missing.txt</c> when a photo's file was not there. Photos are stored as they are (JPEG does not
/// compress); text is deflated. Built only after <see cref="Check"/> says the size is reasonable.
/// </summary>
public static class FieldBundle
{
    /// <summary>The largest bundle written (bytes). A phone's share sheet and most mail cannot take more.</summary>
    public const long MaxBytes = 200L * 1024 * 1024;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>One data file in the bundle, at its top level: name ("field-data.csv") and text.</summary>
    public sealed record DataFile(string Name, string Text);

    /// <summary>What was written: photos packed and those whose files were missing.</summary>
    public sealed record Result(int Photos, IReadOnlyList<string> Missing, long PhotoBytes);

    /// <summary>The bundle's size at most (stored photos plus the text uncompressed plus ZIP headers).</summary>
    public static long Estimate(IEnumerable<DataFile> data, IEnumerable<long> photoBytes, int photoCount) =>
        data.Sum(d => (long)Encoding.UTF8.GetByteCount(d.Text) + 200) + photoBytes.Sum() + 200L * photoCount + 4096;

    /// <summary>Null when a bundle of that size may be written, else the reason it is refused.</summary>
    public static string? Check(long estimatedBytes, long maxBytes = MaxBytes) => estimatedBytes <= maxBytes ? null
        : $"The bundle would be about {Mb(estimatedBytes)} MB, more than the {Mb(maxBytes)} MB limit. Export a smaller part " +
          "(a survey set), or export without photos (KML, GeoJSON and CSV).";

    private static string Mb(long b) => (b / (1024.0 * 1024.0)).ToString(b < 10L * 1024 * 1024 ? "0.0" : "0", Inv);

    /// <summary>
    /// Write the bundle to <paramref name="output"/>. <paramref name="open"/> opens a photo's file by name (null when it
    /// is missing); each one is read once, into the ZIP, and closed. Photo names must be own names
    /// (<see cref="SightlinePhotos.IsOwnFileName"/>); any other is listed as missing and not read.
    /// </summary>
    public static Result Write(Stream output, IReadOnlyList<DataFile> data, IReadOnlyList<SightlinePhoto> photos,
        Func<string, Stream?> open, string title, DateTimeOffset exportedUtc)
    {
        var missing = new List<string>();
        int packed = 0;
        long bytes = 0;
        using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true, Encoding.UTF8))
        {
            foreach (var d in data) Text(zip, d.Name, d.Text);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in photos)
            {
                if (!seen.Add(p.File)) continue;
                Stream? s = SightlinePhotos.IsOwnFileName(p.File) ? open(p.File) : null;
                if (s == null) { missing.Add(p.File); continue; }
                using (s)
                {
                    var e = zip.CreateEntry(SightlinePhotos.BundlePath(p), CompressionLevel.NoCompression);
                    if (p.TakenUtc is { Year: > 1980 and < 2107 } t) e.LastWriteTime = t;
                    using var w = e.Open();
                    s.CopyTo(w);
                    bytes += s.CanSeek ? s.Length : 0;
                }
                packed++;
            }
            Text(zip, "README.txt", Readme(title, data, packed, missing, exportedUtc));
            if (missing.Count > 0)
                Text(zip, "photos-missing.txt", "Photos named in the data whose files were not on the device when this was exported:\n"
                    + string.Join("\n", missing.Select(m => SightlinePhotos.Folder + "/" + m)) + "\n");
        }
        return new Result(packed, missing, bytes);
    }

    private static void Text(ZipArchive zip, string name, string text)
    {
        var e = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var w = e.Open();
        var b = new UTF8Encoding(false).GetBytes(text);
        w.Write(b, 0, b.Length);
    }

    private static string Readme(string title, IReadOnlyList<DataFile> data, int photos, IReadOnlyList<string> missing, DateTimeOffset exportedUtc)
    {
        var sb = new StringBuilder();
        sb.Append(title).Append('\n');
        sb.Append("Exported from AstroTool ").Append(exportedUtc.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", Inv)).Append(" UTC.\n\n");
        foreach (var d in data)
        {
            string what = Path.GetExtension(d.Name) switch
            {
                ".csv" => "spreadsheet; the photo_files and photo_labels columns (last) name each sightline's photos",
                ".geojson" => "GIS (and imports back into AstroTool); each sightline's photoFiles and photos properties name its photos",
                ".kml" => "Google Earth",
                _ => "data",
            };
            sb.Append(d.Name).Append(": ").Append(what).Append('\n');
        }
        sb.Append(SightlinePhotos.Folder).Append("/: ").Append(photos.ToString(Inv)).Append(photos == 1 ? " photo" : " photos")
          .Append(", named sl-<UT date and time>-a<azimuth in thousandths of a degree>-<number>, as the data files refer to them.\n");
        if (missing.Count > 0) sb.Append("photos-missing.txt: ").Append(missing.Count.ToString(Inv)).Append(" photo(s) the data names but whose files were not found.\n");
        sb.Append("\nPhoto times and positions: in the GeoJSON, timeSource and positionSource say whether they come from the photo's own EXIF data or from the phone's clock and the sightline's site.\n");
        return sb.ToString();
    }
}
