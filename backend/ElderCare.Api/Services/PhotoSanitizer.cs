namespace ElderCare.Api.Services;

/// <summary>
/// Batch B review (CR-031): removes hidden metadata from uploaded photos on the server (the browser's re-encoding is not
/// relied on). No third-party library: the file is walked marker by marker / chunk by chunk and rebuilt.
/// - JPEG: keeps the image segments (SOI, APP0/JFIF, DQT, SOF, DHT, DRI, SOS + image data, EOI) and drops every
///   APP1–APP15 segment (EXIF incl. GPS, XMP, ICC colour profile, maker notes) and COM comments, plus anything after EOI.
///   The ICC profile is dropped too: selfies come from the browser's re-encoding (sRGB, no profile) and an ICC block can
///   carry device details; at worst colours look slightly different.
/// - PNG: keeps the image chunks and drops tEXt, zTXt, iTXt (text, incl. XMP), eXIf and tIME, plus anything after IEND.
/// Malformed input (bad lengths, missing end, unknown structure) is rejected rather than passed through.
/// </summary>
public static class PhotoSanitizer
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly HashSet<string> PngDrop = ["tEXt", "zTXt", "iTXt", "eXIf", "tIME"];

    /// <summary>The cleaned image, or throws BookingException (400) when it isn't a well-formed JPEG / PNG.</summary>
    public static byte[] Strip(byte[] data, string contentType) => contentType switch
    {
        "image/jpeg" => StripJpeg(data),
        "image/png" => StripPng(data),
        _ => throw Bad(),
    };

    private static BookingException Bad() => new("The photo could not be read. Please take it again.");

    private static byte[] StripJpeg(byte[] d)
    {
        if (d.Length < 4 || d[0] != 0xFF || d[1] != 0xD8) throw Bad();
        using var output = new MemoryStream(d.Length);
        output.Write(d, 0, 2); // SOI
        var i = 2;
        while (true)
        {
            if (i + 4 > d.Length || d[i] != 0xFF) throw Bad();
            while (i < d.Length && d[i] == 0xFF) i++; // fill bytes
            if (i >= d.Length) throw Bad();
            var marker = d[i++];
            if (marker is 0xD8 or 0xD9 or (>= 0xD0 and <= 0xD7) or 0x01) throw Bad(); // no image data before SOS
            if (i + 2 > d.Length) throw Bad();
            var length = (d[i] << 8) | d[i + 1];
            if (length < 2 || i + length > d.Length) throw Bad();
            var segmentEnd = i + length;
            if (marker == 0xDA) // SOS: header, then entropy-coded data up to EOI
            {
                var eoi = LastEoi(d, segmentEnd);
                if (eoi < 0) throw Bad();
                output.WriteByte(0xFF);
                output.Write(d, i - 1, eoi + 2 - (i - 1)); // marker byte .. EOI (inclusive); trailing bytes dropped
                return output.ToArray();
            }
            var drop = marker is (>= 0xE1 and <= 0xEF) or 0xFE;
            if (!drop)
            {
                output.WriteByte(0xFF);
                output.Write(d, i - 1, length + 1);
            }
            i = segmentEnd;
        }
    }

    private static int LastEoi(byte[] d, int from)
    {
        for (var j = d.Length - 2; j >= from; j--)
            if (d[j] == 0xFF && d[j + 1] == 0xD9) return j;
        return -1;
    }

    private static byte[] StripPng(byte[] d)
    {
        if (d.Length < PngSignature.Length + 12 || !d.AsSpan(0, 8).SequenceEqual(PngSignature)) throw Bad();
        using var output = new MemoryStream(d.Length);
        output.Write(PngSignature);
        var i = 8;
        var first = true;
        while (true)
        {
            if (i + 12 > d.Length) throw Bad();
            var length = (long)((uint)(d[i] << 24) | (uint)(d[i + 1] << 16) | (uint)(d[i + 2] << 8) | d[i + 3]);
            var type = System.Text.Encoding.ASCII.GetString(d, i + 4, 4);
            if (!type.All(char.IsAsciiLetter) || length > int.MaxValue || i + 12 + length > d.Length) throw Bad();
            if (first && type != "IHDR") throw Bad();
            first = false;
            var total = 12 + (int)length;
            if (!PngDrop.Contains(type)) output.Write(d, i, total);
            i += total;
            if (type == "IEND") return output.ToArray(); // anything after IEND is dropped
        }
    }
}
