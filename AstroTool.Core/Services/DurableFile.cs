namespace AstroTool.Core.Services;

/// <summary>
/// Writes that reach the disk before they are relied on (persistence audit 2026-12-21): the bytes are flushed through
/// the OS cache (<see cref="FileStream.Flush(bool)"/>) before the file is closed, so a temporary file moved into place
/// afterwards is never an empty or partial file after a power cut.
/// </summary>
public static class DurableFile
{
    /// <summary>Write <paramref name="bytes"/> to <paramref name="path"/> (created or truncated) and flush it to disk.</summary>
    public static void WriteAllBytes(string path, ReadOnlySpan<byte> bytes, FileMode mode = FileMode.Create)
    {
        using var f = new FileStream(path, mode, FileAccess.Write, FileShare.None);
        f.Write(bytes);
        f.Flush(flushToDisk: true);
    }

    /// <summary>As <see cref="WriteAllBytes"/>, the text as UTF-8 without a BOM.</summary>
    public static void WriteAllText(string path, string text, FileMode mode = FileMode.Create) =>
        WriteAllBytes(path, new System.Text.UTF8Encoding(false).GetBytes(text), mode);
}
