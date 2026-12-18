using AstroTool.Core.Services;

namespace AstroTool.Services;

/// <summary>
/// Export and import plumbing shared by the site list and the horizon exchange, as the field log does it
/// (Components/Pages/FieldLogTransfer.razor): files are written only into the app's cache under
/// <c>astrotool-export-*</c> names (<see cref="ExportFiles"/>), then offered through the share sheet on a phone or named
/// in place on Windows; a picked file is opened read-only and read up to a size limit, never written.
/// </summary>
public static class FileTransfer
{
    /// <summary>One file to export: its name stem (<c>astrotool-export-{stem}.{ext}</c>), kind and content.</summary>
    public sealed record Item(string Stem, string Extension, byte[] Content);

    public static Item Text(string stem, string extension, string text) => new(stem, extension, new System.Text.UTF8Encoding(false).GetBytes(text));

    /// <summary>Write the files and share them; returns the paths written. On Windows there is no share sheet: the caller
    /// says where they are (<see cref="Where"/>).</summary>
    public static async Task<List<string>> ExportAsync(string title, IReadOnlyList<Item> items)
    {
        var paths = new List<string>();
        foreach (var it in items)
            paths.Add(await Task.Run(() => ExportFiles.WriteBytes(FileSystem.CacheDirectory, it.Stem, it.Extension, it.Content)));
        await ShareAsync(title, paths);
        return paths;
    }

    /// <summary>Offer files already written by <see cref="ExportFiles"/> through the share sheet (nothing on Windows).</summary>
    public static async Task ShareAsync(string title, IReadOnlyList<string> paths)
    {
        if (OperatingSystem.IsWindows() || paths.Count == 0) return;
        var files = paths.Select(p => new ShareFile(p, ExportFiles.Kinds[Path.GetExtension(p).TrimStart('.')])).ToList();
        if (files.Count == 1) await Share.Default.RequestAsync(new ShareFileRequest { Title = title, File = files[0] });
        else await Share.Default.RequestAsync(new ShareMultipleFilesRequest { Title = title, Files = files });
    }

    /// <summary>"name1, name2 in folder" for a message on Windows.</summary>
    public static string Where(IReadOnlyList<string> paths) =>
        string.Join(", ", paths.Select(Path.GetFileName)) + " in " + Path.GetDirectoryName(paths[0]);

    /// <summary>Open Explorer at the first file (Windows only; elsewhere nothing).</summary>
    public static void ShowInFolder(IReadOnlyList<string>? paths)
    {
#if WINDOWS
        try
        {
            if (paths is { Count: > 0 } p && File.Exists(p[0]))
                System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + p[0] + "\"");
        }
        catch (Exception ex) { AppLog.Error("FileTransfer.ShowInFolder", ex); }
#endif
    }

    /// <summary>Let the user pick a file and read it (read-only). Null when nothing was picked; throws
    /// <see cref="InvalidDataException"/> when it is larger than <paramref name="maxBytes"/>.</summary>
    public static async Task<(string Name, byte[] Bytes)?> PickAsync(string pickerTitle, int maxBytes)
    {
        var picked = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = pickerTitle });
        if (picked == null) return null;
        await using var stream = await picked.OpenReadAsync();
        var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int n;
        while ((n = await stream.ReadAsync(chunk)) > 0)
        {
            if (buffer.Length + n > maxBytes) throw new InvalidDataException($"{picked.FileName} is larger than {maxBytes / 1024 / 1024} MB.");
            buffer.Write(chunk, 0, n);
        }
        return (picked.FileName, buffer.ToArray());
    }
}
