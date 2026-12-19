using System.Text;

namespace AstroTool.Core.Sky;

/// <summary>
/// Text chunks in a PNG file (PNG specification, 3rd edition, §11.3.3): adds key/value pairs to a picture's bytes
/// without touching its image data, and reads them back. A value that Latin-1 can hold goes in a <c>tEXt</c> chunk, as
/// most readers expect; one that it cannot (ΔT, a minus sign, a place name in Greek) goes in an uncompressed
/// <c>iTXt</c> chunk, UTF-8. The chunks are put straight after <c>IHDR</c>, before the image data, where readers that
/// stop early still find them. Every chunk carries its CRC-32 (ISO 3309, as the PNG specification gives it).
/// </summary>
public static class PngText
{
    /// <summary>The eight bytes every PNG file starts with.</summary>
    public static readonly byte[] Signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    private static readonly Encoding Latin1 = Encoding.Latin1;

    /// <summary>True when <paramref name="bytes"/> starts with the PNG signature.</summary>
    public static bool IsPng(ReadOnlySpan<byte> bytes) => bytes.Length >= 8 && bytes[..8].SequenceEqual(Signature);

    /// <summary>
    /// The picture with the text chunks added after its <c>IHDR</c>. Keys must be 1–79 printable Latin-1 characters with
    /// no leading, trailing or double spaces (the specification's rule); a key that is not is refused. Values may be any
    /// text; a NUL in one is refused. Throws <see cref="InvalidDataException"/> when the bytes are not a PNG that starts
    /// with a whole <c>IHDR</c>.
    /// </summary>
    public static byte[] Add(byte[] png, IEnumerable<KeyValuePair<string, string>> entries)
    {
        ArgumentNullException.ThrowIfNull(png);
        if (!IsPng(png)) throw new InvalidDataException("Not a PNG file.");
        // The first chunk must be IHDR (length 13): 8 signature + 4 length + 4 type + 13 data + 4 CRC = 33 bytes.
        if (png.Length < 33 || ReadUInt32(png, 8) != 13 || Latin1.GetString(png, 12, 4) != "IHDR")
            throw new InvalidDataException("The PNG does not start with its header chunk.");
        const int afterHeader = 33;

        using var outp = new MemoryStream(png.Length + 1024);
        outp.Write(png, 0, afterHeader);
        foreach (var (key, value) in entries)
        {
            CheckKey(key);
            ArgumentNullException.ThrowIfNull(value);
            if (value.Contains('\0')) throw new ArgumentException("A PNG text value cannot hold a NUL character.", nameof(entries));
            WriteChunk(outp, FitsLatin1(value) ? "tEXt" : "iTXt", TextData(key, value));
        }
        outp.Write(png, afterHeader, png.Length - afterHeader);
        return outp.ToArray();
    }

    /// <summary>The data of a text chunk for this pair: <c>tEXt</c> when the value fits Latin-1, else <c>iTXt</c>.</summary>
    private static byte[] TextData(string key, string value)
    {
        var data = new MemoryStream();
        var k = Latin1.GetBytes(key);
        data.Write(k);
        data.WriteByte(0);
        if (FitsLatin1(value))
        {
            data.Write(Latin1.GetBytes(value));
        }
        else
        {
            // iTXt: keyword NUL, compression flag 0, method 0, language tag "" NUL, translated keyword "" NUL, UTF-8 text.
            data.WriteByte(0);
            data.WriteByte(0);
            data.WriteByte(0);
            data.WriteByte(0);
            data.Write(new UTF8Encoding(false).GetBytes(value));
        }
        return data.ToArray();
    }

    private static bool FitsLatin1(string s) => s.All(c => c <= 0xFF);

    /// <summary>The PNG rule for a keyword: 1–79 Latin-1 characters 32–126 or 161–255, no leading, trailing or
    /// consecutive spaces.</summary>
    public static bool IsValidKey(string? key) =>
        key is { Length: >= 1 and <= 79 } && key.All(c => c is >= ' ' and <= '~' or >= '\u00A1' and <= '\u00FF')
        && key[0] != ' ' && key[^1] != ' ' && !key.Contains("  ", StringComparison.Ordinal);

    private static void CheckKey(string key)
    {
        if (!IsValidKey(key)) throw new ArgumentException("Not a PNG text keyword: \"" + key + "\"", nameof(key));
    }

    private static void WriteChunk(Stream s, string type, byte[] data)
    {
        Span<byte> four = stackalloc byte[4];
        WriteUInt32(four, (uint)data.Length);
        s.Write(four);
        var typeBytes = Latin1.GetBytes(type);
        s.Write(typeBytes);
        s.Write(data);
        uint crc = Crc32.Update(Crc32.Update(0xFFFFFFFFu, typeBytes), data) ^ 0xFFFFFFFFu;
        WriteUInt32(four, crc);
        s.Write(four);
    }

    /// <summary>One chunk as found in a file: its type, its data and whether its CRC matched.</summary>
    public sealed record Chunk(string Type, byte[] Data, bool CrcOk);

    /// <summary>The chunks of a PNG in order, up to and including <c>IEND</c>. Throws <see cref="InvalidDataException"/>
    /// when the bytes are not a PNG or a chunk runs past the end.</summary>
    public static List<Chunk> Chunks(byte[] png)
    {
        if (!IsPng(png)) throw new InvalidDataException("Not a PNG file.");
        var list = new List<Chunk>();
        int at = 8;
        while (at < png.Length)
        {
            if (at + 12 > png.Length) throw new InvalidDataException("A PNG chunk is cut short.");
            uint len = ReadUInt32(png, at);
            if (len > int.MaxValue || at + 12L + len > png.Length) throw new InvalidDataException("A PNG chunk runs past the end of the file.");
            string type = Latin1.GetString(png, at + 4, 4);
            var data = png.AsSpan(at + 8, (int)len).ToArray();
            uint stored = ReadUInt32(png, at + 8 + (int)len);
            uint crc = Crc32.Update(Crc32.Update(0xFFFFFFFFu, png.AsSpan(at + 4, 4)), data) ^ 0xFFFFFFFFu;
            list.Add(new Chunk(type, data, crc == stored));
            at += 12 + (int)len;
            if (type == "IEND") break;
        }
        return list;
    }

    /// <summary>The text pairs of a PNG (<c>tEXt</c> and uncompressed <c>iTXt</c>; a chunk whose CRC fails is left out),
    /// in file order.</summary>
    public static List<KeyValuePair<string, string>> Read(byte[] png)
    {
        var list = new List<KeyValuePair<string, string>>();
        foreach (var c in Chunks(png))
        {
            if (!c.CrcOk) continue;
            int nul = Array.IndexOf(c.Data, (byte)0);
            if (nul <= 0) continue;
            string key = Latin1.GetString(c.Data, 0, nul);
            if (c.Type == "tEXt")
            {
                list.Add(new(key, Latin1.GetString(c.Data, nul + 1, c.Data.Length - nul - 1)));
            }
            else if (c.Type == "iTXt")
            {
                int p = nul + 1;
                if (p + 2 > c.Data.Length || c.Data[p] != 0) continue; // compressed: not written by this app
                p += 2;
                int lang = Array.IndexOf(c.Data, (byte)0, p);
                if (lang < 0) continue;
                int trans = Array.IndexOf(c.Data, (byte)0, lang + 1);
                if (trans < 0) continue;
                list.Add(new(key, Encoding.UTF8.GetString(c.Data, trans + 1, c.Data.Length - trans - 1)));
            }
        }
        return list;
    }

    private static uint ReadUInt32(byte[] b, int at) =>
        (uint)(b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3]);

    private static void WriteUInt32(Span<byte> b, uint v)
    {
        b[0] = (byte)(v >> 24); b[1] = (byte)(v >> 16); b[2] = (byte)(v >> 8); b[3] = (byte)v;
    }
}

/// <summary>CRC-32 as PNG and ZIP use it (polynomial 0xEDB88320, reflected), table-driven.</summary>
public static class Crc32
{
    private static readonly uint[] Table = MakeTable();

    private static uint[] MakeTable()
    {
        var t = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            t[n] = c;
        }
        return t;
    }

    /// <summary>Feed <paramref name="data"/> into a running CRC (start with 0xFFFFFFFF, finish by XOR with 0xFFFFFFFF).</summary>
    public static uint Update(uint crc, ReadOnlySpan<byte> data)
    {
        foreach (byte b in data) crc = Table[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return crc;
    }

    /// <summary>The CRC-32 of <paramref name="data"/>.</summary>
    public static uint Of(ReadOnlySpan<byte> data) => Update(0xFFFFFFFFu, data) ^ 0xFFFFFFFFu;
}
