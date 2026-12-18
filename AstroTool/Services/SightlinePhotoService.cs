using AstroTool.Core.Services;
using AstroTool.Core.Sky;

namespace AstroTool.Services;

/// <summary>
/// The photo files of sightlines (DECISIONS.md 2026-12-18): kept in the app's own data folder under <c>photos/</c>,
/// added from the camera or picked from the device (MAUI MediaPicker, scaled to <see cref="SightlinePhotos.MaxSidePx"/>
/// and JPEG quality <see cref="SightlinePhotos.JpegQuality"/>, EXIF kept where the platform can), shown as data URLs,
/// packed into export bundles, and deleted only as the app's own copy after the user confirms. Files outside that
/// folder are never written, moved or deleted; a picked image is only read.
/// </summary>
public sealed class SightlinePhotoService
{
    private readonly MeasurementStore _log;
    private readonly Dictionary<string, string> _urls = new(StringComparer.Ordinal);
    private readonly LinkedList<string> _recent = new();
    private const int CachedUrls = 12;

    public SightlinePhotoService(MeasurementStore log) => _log = log;

    /// <summary>The app's own photo folder (not created until a photo is kept).</summary>
    public static string Folder => Path.Combine(FileSystem.AppDataDirectory, SightlinePhotos.Folder);

    public bool CanCapture
    {
        get { try { return MediaPicker.Default.IsCaptureSupported; } catch (Exception) { return false; } }
    }

    /// <summary>What happened: a message for the user, and the sightline as saved when a photo was added or removed.</summary>
    public sealed record Outcome(bool Ok, string Message, Measurement? Saved = null);

    public Task<Outcome> CaptureAsync(Measurement m, string label) => AddAsync(m, label, fromCamera: true);
    public Task<Outcome> PickAsync(Measurement m, string label) => AddAsync(m, label, fromCamera: false);

    private async Task<Outcome> AddAsync(Measurement m, string label, bool fromCamera)
    {
        string folder = Folder;
        string? written = null;
        try
        {
            if (fromCamera && !CanCapture) return new(false, "This device has no camera the app can use: choose an image instead.");
            var options = new MediaPickerOptions
            {
                Title = "Photo for the sightline",
                MaximumWidth = SightlinePhotos.MaxSidePx, MaximumHeight = SightlinePhotos.MaxSidePx,
                CompressionQuality = SightlinePhotos.JpegQuality,
                RotateImage = true,        // turned upright, the orientation flag reset (so every viewer shows it the same)
                PreserveMetaData = true,   // EXIF time and GPS kept (not on Windows: then the record holds what is known)
                SelectionLimit = 1,
            };
            var picked = fromCamera ? await MediaPicker.Default.CapturePhotoAsync(options)
                : (await MediaPicker.Default.PickPhotosAsync(options))?.FirstOrDefault();
            if (picked == null) return new(false, "No photo added.");

            var bytes = await ReadLimited(picked);
            if (bytes == null) return new(false, $"{picked.FileName} is larger than {SightlinePhotos.MaxBytes / 1024 / 1024} MB: not kept.");
            var facts = ImageFactsReader.Read(bytes);
            if (facts.Extension is not { } ext)
                return new(false, $"{picked.FileName} is not a JPEG, PNG or WebP picture (a HEIC photo can be shared as JPEG first): not kept.");

            int i = _log.IndexOf(m);
            if (i < 0) return new(false, "That sightline is no longer in the log: the photo was not kept.");
            var current = _log.Items[i];
            var existing = Directory.Exists(folder) ? Directory.EnumerateFiles(folder).Select(Path.GetFileName).OfType<string>().ToList() : new List<string>();
            string name = SightlinePhotos.NewFileName(current, ext, existing);
            await Task.Run(() => SightlinePhotos.SaveNew(folder, name, bytes));
            written = name;

            var record = SightlinePhotos.Describe(name, label, facts, bytes.LongLength, fromCamera, DateTimeOffset.UtcNow, current);
            var saved = _log.AddPhoto(current, record);
            if (saved == null)
            {
                SightlinePhotos.DeleteOwnCopy(folder, name); // our own new file, never linked to anything
                return new(false, "That sightline is no longer in the log: the photo was not kept.");
            }
            written = null;
            string size = facts.Width is { } w && facts.Height is { } h ? $"{w}×{h}" : "";
            return new(true, $"Photo added: {record.Label}{(size.Length > 0 ? " (" + size + ")" : "")}.", saved);
        }
        catch (PermissionException)
        {
            return new(false, fromCamera
                ? "Taking a photo needs the camera permission (Android Settings › Apps › AstroTool › Permissions)."
                : "Choosing an image needs permission to read photos.");
        }
        catch (FeatureNotSupportedException)
        {
            return new(false, fromCamera ? "This device cannot take a photo from the app: choose an image instead." : "Choosing an image is not supported here.");
        }
        catch (Exception ex)
        {
            AppLog.Error("SightlinePhotos.Add", ex);
            if (written != null) { try { SightlinePhotos.DeleteOwnCopy(folder, written); } catch (Exception e2) { AppLog.Error("SightlinePhotos.Undo", e2); } }
            return new(false, "Could not add the photo: " + ex.Message);
        }
    }

    private static async Task<byte[]?> ReadLimited(FileResult picked)
    {
        await using var stream = await picked.OpenReadAsync();
        var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int n;
        while ((n = await stream.ReadAsync(chunk)) > 0)
        {
            if (buffer.Length + n > SightlinePhotos.MaxBytes) return null;
            buffer.Write(chunk, 0, n);
        }
        return buffer.ToArray();
    }

    /// <summary>Take a photo off its sightline, then delete the app's copy (call only after the user confirmed).</summary>
    public Outcome Remove(Measurement m, string file)
    {
        var why = _log.RemovePhoto(m, file, out var saved);
        if (why != null) return new(false, why);
        Forget(file);
        try { SightlinePhotos.DeleteOwnCopy(Folder, file); }
        catch (Exception ex) { AppLog.Error("SightlinePhotos.Remove", ex); return new(true, "Photo taken off; its file could not be deleted: " + ex.Message, saved); }
        return new(true, "Photo deleted.", saved);
    }

    /// <summary>Delete the app's copies of orphaned photos and take them off the list (call only after the user
    /// confirmed). The number deleted; one that could not be deleted stays listed.</summary>
    public int DeleteOrphans(IEnumerable<string> files)
    {
        var gone = new List<string>();
        foreach (var f in files.Distinct(StringComparer.Ordinal).ToList())
        {
            try
            {
                SightlinePhotos.DeleteOwnCopy(Folder, f);
                gone.Add(f);
                Forget(f);
            }
            catch (Exception ex) { AppLog.Error("SightlinePhotos.DeleteOrphan", ex); }
        }
        _log.ForgetOrphans(gone);
        return gone.Count;
    }

    public bool Exists(string file) => SightlinePhotos.OwnPath(Folder, file) is { } p && File.Exists(p);

    /// <summary>The photo as a data URL for an &lt;img&gt; (the last few are kept in memory), or null when its file is missing.</summary>
    public string? DataUrl(string file)
    {
        if (_urls.TryGetValue(file, out var url)) return url;
        try
        {
            if (SightlinePhotos.OwnPath(Folder, file) is not { } path || !File.Exists(path)) return null;
            var bytes = File.ReadAllBytes(path);
            var ext = ImageFactsReader.Sniff(bytes);
            if (ext == null) return null;
            url = "data:" + ImageFactsReader.Kinds[ext] + ";base64," + Convert.ToBase64String(bytes);
            _urls[file] = url;
            _recent.AddFirst(file);
            while (_recent.Count > CachedUrls) { _urls.Remove(_recent.Last!.Value); _recent.RemoveLast(); }
            return url;
        }
        catch (Exception ex) { AppLog.Error("SightlinePhotos.DataUrl", ex); return null; }
    }

    private void Forget(string file) { if (_urls.Remove(file)) _recent.Remove(file); }

    // ---------------------------------------------------------------- export bundle

    /// <summary>
    /// Write a ZIP bundle (<see cref="FieldBundle"/>) of the data files and the sightlines' photos into the cache as
    /// <c>astrotool-export-{stem}.zip</c> (<see cref="ExportFiles"/>), refusing above <see cref="FieldBundle.MaxBytes"/>,
    /// then share it (Windows: say where it is). Throws <see cref="InvalidOperationException"/> with the reason when too large.
    /// </summary>
    public async Task<(string Path, FieldBundle.Result Result)> ExportBundleAsync(string stem, string title,
        IReadOnlyList<FieldBundle.DataFile> data, IReadOnlyList<Measurement> list)
    {
        var photos = SightlinePhotos.All(list);
        string folder = Folder;
        var sizes = photos.Select(p => SightlinePhotos.OwnPath(folder, p.File) is { } f && File.Exists(f) ? new FileInfo(f).Length : 0L).ToList();
        if (FieldBundle.Check(FieldBundle.Estimate(data, sizes, photos.Count)) is { } why) throw new InvalidOperationException(why);

        FieldBundle.Result? result = null;
        var now = DateTimeOffset.UtcNow;
        string path = await Task.Run(() => ExportFiles.WriteStream(FileSystem.CacheDirectory, stem, "zip", s =>
            result = FieldBundle.Write(s, data, photos,
                f => SightlinePhotos.OwnPath(folder, f) is { } p && File.Exists(p) ? File.OpenRead(p) : null, title, now)));
        await FileTransfer.ShareAsync(title, new[] { path });
        return (path, result!);
    }

    /// <summary>
    /// As <see cref="ExportBundleAsync"/>, the deposit bundle (<see cref="DepositBundle"/>: sites with their horizons,
    /// methods, metadata, README and checksums besides the data and photos) as <c>astrotool-export-{stem}.zip</c>.
    /// </summary>
    public async Task<(string Path, FieldBundle.Result Result)> ExportDepositAsync(string stem, DepositBundle.Input input)
    {
        var photos = SightlinePhotos.All(input.Sightlines);
        string folder = Folder;
        var sizes = photos.Select(p => SightlinePhotos.OwnPath(folder, p.File) is { } f && File.Exists(f) ? new FileInfo(f).Length : 0L).ToList();
        long estimate = await Task.Run(() => DepositBundle.Estimate(input, photos, sizes));
        if (FieldBundle.Check(estimate) is { } why) throw new InvalidOperationException(why);

        FieldBundle.Result? result = null;
        string path = await Task.Run(() => ExportFiles.WriteStream(FileSystem.CacheDirectory, stem, "zip", s =>
            result = DepositBundle.Write(s, input, photos,
                f => SightlinePhotos.OwnPath(folder, f) is { } p && File.Exists(p) ? File.OpenRead(p) : null)));
        await FileTransfer.ShareAsync(input.Title, new[] { path });
        return (path, result!);
    }
}
