using System.Globalization;
using System.Text;

namespace AstroTool.Core.Sky;

/// <summary>
/// What a photo file says about itself, read from its bytes without decoding the picture: the format (by its magic
/// bytes, never by its name), the size in pixels, and from a JPEG's EXIF block the time it was taken, the GPS position
/// and the orientation. Anything missing or unreadable is null; nothing here is guessed.
/// </summary>
public sealed record ImageFacts
{
    /// <summary>"jpg", "png" or "webp"; null for anything else (not kept).</summary>
    public string? Extension { get; init; }
    public int? Width { get; init; }
    public int? Height { get; init; }
    /// <summary>EXIF DateTimeOriginal (else DateTime) as written: the camera's local clock.</summary>
    public DateTime? TakenLocal { get; init; }
    /// <summary>EXIF OffsetTimeOriginal (else OffsetTime), when the camera wrote one: with it the time is known in UTC.</summary>
    public TimeSpan? TakenOffset { get; init; }
    public double? LatitudeDeg { get; init; }
    public double? LongitudeDeg { get; init; }
    /// <summary>EXIF orientation 1–8 (1 = as stored).</summary>
    public int? Orientation { get; init; }

    /// <summary>The time taken in UTC, only when the camera wrote its offset from UTC.</summary>
    public DateTimeOffset? TakenUtc => TakenLocal is { } t && TakenOffset is { } o
        ? new DateTimeOffset(DateTime.SpecifyKind(t, DateTimeKind.Unspecified), o).ToUniversalTime()
        : null;
}

/// <summary>Reads <see cref="ImageFacts"/> from JPEG, PNG and WebP bytes.</summary>
public static class ImageFactsReader
{
    /// <summary>The formats kept as photos, by extension.</summary>
    public static readonly IReadOnlyDictionary<string, string> Kinds = new Dictionary<string, string>
    {
        ["jpg"] = "image/jpeg", ["png"] = "image/png", ["webp"] = "image/webp",
    };

    /// <summary>"jpg", "png", "webp", or null when the bytes are none of these.</summary>
    public static string? Sniff(ReadOnlySpan<byte> b)
    {
        if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return "jpg";
        if (b.Length >= 8 && b[0] == 0x89 && b[1] == (byte)'P' && b[2] == (byte)'N' && b[3] == (byte)'G'
            && b[4] == 0x0D && b[5] == 0x0A && b[6] == 0x1A && b[7] == 0x0A) return "png";
        if (b.Length >= 12 && b[..4].SequenceEqual("RIFF"u8) && b[8..12].SequenceEqual("WEBP"u8)) return "webp";
        return null;
    }

    public static ImageFacts Read(byte[] bytes)
    {
        var ext = Sniff(bytes);
        try
        {
            return ext switch
            {
                "jpg" => Jpeg(bytes),
                "png" => bytes.Length >= 24
                    ? new ImageFacts { Extension = ext, Width = (int)BigU32(bytes, 16), Height = (int)BigU32(bytes, 20) }
                    : new ImageFacts { Extension = ext },
                "webp" => WebP(bytes),
                _ => new ImageFacts(),
            };
        }
        catch (Exception ex) when (ex is IndexOutOfRangeException or ArgumentException or OverflowException)
        {
            return new ImageFacts { Extension = ext }; // damaged header: the format is still known
        }
    }

    // ---------------------------------------------------------------- JPEG

    private static ImageFacts Jpeg(byte[] b)
    {
        var f = new ImageFacts { Extension = "jpg" };
        int i = 2;
        while (i + 4 <= b.Length)
        {
            if (b[i] != 0xFF) break;
            byte marker = b[i + 1];
            if (marker == 0xFF) { i++; continue; }               // fill byte
            if (marker is 0xD8 or 0x01 or (>= 0xD0 and <= 0xD7)) { i += 2; continue; } // no length
            if (marker is 0xD9 or 0xDA) break;                    // end, or start of scan: no more headers
            int len = (b[i + 2] << 8) | b[i + 3];
            if (len < 2 || i + 2 + len > b.Length) break;
            int body = i + 4;
            if (marker == 0xE1 && len >= 8 && b.AsSpan(body, 6).SequenceEqual("Exif\0\0"u8))
                f = Exif(b, body + 6, i + 2 + len, f);
            else if (marker is >= 0xC0 and <= 0xCF && marker is not (0xC4 or 0xC8 or 0xCC) && len >= 7)
                f = f with { Height = (b[body + 1] << 8) | b[body + 2], Width = (b[body + 3] << 8) | b[body + 4] };
            i += 2 + len;
        }
        return f;
    }

    /// <summary>Read the TIFF structure of an EXIF block at [start, end).</summary>
    private static ImageFacts Exif(byte[] b, int start, int end, ImageFacts f)
    {
        var t = new Tiff(b, start, end);
        if (!t.Ok) return f;
        uint ifd0 = t.U32(4);
        uint exifIfd = 0, gpsIfd = 0;
        string? dateTime = null, original = null, offset = null, offsetOriginal = null;
        foreach (var e in t.Entries(ifd0))
        {
            switch (e.Tag)
            {
                case 0x0112: f = f with { Orientation = (int)t.Short(e) is var o and >= 1 and <= 8 ? o : null }; break;
                case 0x0132: dateTime = t.Ascii(e); break;
                case 0x8769: exifIfd = t.Long(e); break;
                case 0x8825: gpsIfd = t.Long(e); break;
            }
        }
        if (exifIfd != 0)
            foreach (var e in t.Entries(exifIfd))
            {
                if (e.Tag == 0x9003) original = t.Ascii(e);
                else if (e.Tag == 0x9011) offsetOriginal = t.Ascii(e);
                else if (e.Tag == 0x9010) offset = t.Ascii(e);
            }
        if (ExifTime(original ?? dateTime) is { } taken)
            f = f with { TakenLocal = taken, TakenOffset = ExifOffset(original != null ? offsetOriginal : offset) };

        if (gpsIfd != 0)
        {
            string? latRef = null, lonRef = null;
            double? lat = null, lon = null;
            foreach (var e in t.Entries(gpsIfd))
            {
                switch (e.Tag)
                {
                    case 1: latRef = t.Ascii(e); break;
                    case 2: lat = t.Dms(e); break;
                    case 3: lonRef = t.Ascii(e); break;
                    case 4: lon = t.Dms(e); break;
                }
            }
            if (lat is { } la && lon is { } lo && la <= 90 && lo <= 180 && latRef is "N" or "S" && lonRef is "E" or "W")
                f = f with { LatitudeDeg = latRef == "S" ? -la : la, LongitudeDeg = lonRef == "W" ? -lo : lo };
        }
        return f;
    }

    private static DateTime? ExifTime(string? s) =>
        s != null && DateTime.TryParseExact(s.Trim(), "yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

    private static TimeSpan? ExifOffset(string? s)
    {
        if (s is not { Length: 6 } || (s[0] != '+' && s[0] != '-') || s[3] != ':') return null;
        if (!int.TryParse(s.AsSpan(1, 2), NumberStyles.None, CultureInfo.InvariantCulture, out int h)
            || !int.TryParse(s.AsSpan(4, 2), NumberStyles.None, CultureInfo.InvariantCulture, out int m) || h > 14 || m > 59) return null;
        var span = new TimeSpan(h, m, 0);
        return s[0] == '-' ? -span : span;
    }

    private readonly record struct Entry(ushort Tag, ushort Type, uint Count, int ValueAt);

    /// <summary>A TIFF block inside the file: offsets are from <c>start</c>; nothing is read past <c>end</c>.</summary>
    private sealed class Tiff
    {
        private readonly byte[] _b;
        private readonly int _start, _end;
        private readonly bool _little;
        public bool Ok { get; }

        public Tiff(byte[] b, int start, int end)
        {
            _b = b; _start = start; _end = end;
            if (end - start < 8) return;
            if (b[start] == 'I' && b[start + 1] == 'I') _little = true;
            else if (!(b[start] == 'M' && b[start + 1] == 'M')) return;
            Ok = U16(2) == 42;
        }

        private bool In(long offset, long length) => offset >= 0 && length >= 0 && _start + offset + length <= _end;

        public ushort U16(long o)
        {
            if (!In(o, 2)) throw new ArgumentException("outside the EXIF block");
            int p = _start + (int)o;
            return _little ? (ushort)(_b[p] | (_b[p + 1] << 8)) : (ushort)((_b[p] << 8) | _b[p + 1]);
        }

        public uint U32(long o)
        {
            if (!In(o, 4)) throw new ArgumentException("outside the EXIF block");
            int p = _start + (int)o;
            return _little
                ? (uint)(_b[p] | (_b[p + 1] << 8) | (_b[p + 2] << 16) | (_b[p + 3] << 24))
                : (uint)((_b[p] << 24) | (_b[p + 1] << 16) | (_b[p + 2] << 8) | _b[p + 3]);
        }

        public IEnumerable<Entry> Entries(uint ifd)
        {
            if (!In(ifd, 2)) yield break;
            int n = U16(ifd);
            for (int k = 0; k < n && k < 512; k++)
            {
                long at = ifd + 2 + 12L * k;
                if (!In(at, 12)) yield break;
                ushort type = U16(at + 2);
                uint count = U32(at + 4);
                long size = (long)TypeSize(type) * count;
                // A value of four bytes or fewer sits in the entry itself; a longer one at the offset it gives.
                long valueAt = size <= 4 ? at + 8 : U32(at + 8);
                if (size > 4 && !In(valueAt, size)) continue;
                yield return new Entry(U16(at), type, count, (int)valueAt);
            }
        }

        private static int TypeSize(ushort type) => type switch { 1 or 2 or 6 or 7 => 1, 3 or 8 => 2, 4 or 9 or 11 => 4, 5 or 10 or 12 => 8, _ => 1 };

        public uint Short(Entry e) => e.Type == 3 ? (uint)U16(e.ValueAt) : e.Type == 4 ? U32(e.ValueAt) : 0u;
        public uint Long(Entry e) => e.Type == 4 ? U32(e.ValueAt) : e.Type == 3 ? (uint)U16(e.ValueAt) : 0u;

        public string? Ascii(Entry e)
        {
            if (e.Type != 2 || e.Count == 0 || e.Count > 256 || !In(e.ValueAt, e.Count)) return null;
            var s = Encoding.ASCII.GetString(_b, _start + e.ValueAt, (int)e.Count);
            int nul = s.IndexOf('\0');
            return (nul >= 0 ? s[..nul] : s).Trim();
        }

        /// <summary>Degrees from three RATIONALs (degrees, minutes, seconds).</summary>
        public double? Dms(Entry e)
        {
            if (e.Type != 5 || e.Count != 3) return null;
            double v = 0, scale = 1;
            for (int k = 0; k < 3; k++)
            {
                uint num = U32(e.ValueAt + 8 * k), den = U32(e.ValueAt + 8 * k + 4);
                if (den == 0) return null;
                v += (double)num / den / scale;
                scale *= 60;
            }
            return double.IsFinite(v) ? v : null;
        }
    }

    // ---------------------------------------------------------------- PNG, WebP

    private static uint BigU32(byte[] b, int p) => ((uint)b[p] << 24) | ((uint)b[p + 1] << 16) | ((uint)b[p + 2] << 8) | b[p + 3];

    private static ImageFacts WebP(byte[] b)
    {
        var f = new ImageFacts { Extension = "webp" };
        if (b.Length < 30) return f;
        var chunk = Encoding.ASCII.GetString(b, 12, 4);
        if (chunk == "VP8X")
            return f with { Width = 1 + (b[24] | (b[25] << 8) | (b[26] << 16)), Height = 1 + (b[27] | (b[28] << 8) | (b[29] << 16)) };
        if (chunk == "VP8 " && b[23] == 0x9D && b[24] == 0x01 && b[25] == 0x2A)
            return f with { Width = (b[26] | (b[27] << 8)) & 0x3FFF, Height = (b[28] | (b[29] << 8)) & 0x3FFF };
        if (chunk == "VP8L" && b[20] == 0x2F)
        {
            uint bits = (uint)(b[21] | (b[22] << 8) | (b[23] << 16) | (b[24] << 24));
            return f with { Width = (int)(bits & 0x3FFF) + 1, Height = (int)((bits >> 14) & 0x3FFF) + 1 };
        }
        return f;
    }
}
