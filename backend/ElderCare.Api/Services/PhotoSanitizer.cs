namespace ElderCare.Api.Services;

/// <summary>
/// Batch B review (CR-031): removes hidden metadata from uploaded photos on the server (the browser's re-encoding is not
/// relied on). No third-party library: the file is walked marker by marker / chunk by chunk and rebuilt.
/// - JPEG: keeps the image segments (SOI, APP0/JFIF, DQT, SOF, DHT, DRI, SOS + image data, EOI) and drops every
///   APP1–APP15 segment (EXIF incl. GPS, XMP, ICC colour profile, maker notes) and COM comments — also between the scans
///   of a progressive JPEG — and stops at the first EOI (appended images are discarded).
///   The ICC profile is dropped too: selfies come from the browser's re-encoding (sRGB, no profile) and an ICC block can
///   carry device details; at worst colours look slightly different.
/// - PNG: keeps only an allow-list of image chunks (see <see cref="PngKeep"/>), plus nothing after IEND.
/// Malformed input (bad lengths, missing end, unknown structure) is rejected rather than passed through.
/// </summary>
public static class PhotoSanitizer
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    /// <summary>
    /// PNG chunks kept: what is needed to show the picture correctly — IHDR, PLTE, IDAT, IEND, transparency (tRNS), colour
    /// and gamma basics (gAMA, cHRM, sRGB, sBIT), pixel size (pHYs) and background (bKGD). None of these can carry text.
    /// Everything else is dropped: text (tEXt/zTXt/iTXt incl. XMP), eXIf, tIME, iCCP (an embedded colour profile, which
    /// can name the device or person; colours may shift slightly without it) and any private / unknown ancillary chunk.
    /// An unknown critical chunk (upper-case first letter) means the image can't be read without it: rejected.
    /// </summary>
    private static readonly HashSet<string> PngKeep = ["IHDR", "PLTE", "IDAT", "IEND", "tRNS", "gAMA", "cHRM", "sRGB", "sBIT", "pHYs", "bKGD"];

    /// <summary>The cleaned image, or throws BookingException (400) when it isn't a well-formed JPEG / PNG.</summary>
    public static byte[] Strip(byte[] data, string contentType) => contentType switch
    {
        "image/jpeg" => StripJpeg(data),
        "image/png" => StripPng(data),
        _ => throw Bad(),
    };

    private static BookingException Bad() => new("The photo could not be read. Please take it again.");

    /// <summary>
    /// Walks every marker segment, including those between the scans of a progressive JPEG: the entropy-coded data after
    /// each SOS is copied up to the next real marker (stuffed FF 00 bytes and RST0–7 markers belong to the data). APP1–15
    /// and COM segments are dropped wherever they appear, and the output ends at the FIRST EOI — anything appended after
    /// it (a second image such as an HDR gain map, an MPF / multi-picture or motion-photo payload, with its own EXIF) is
    /// discarded. Every step moves forward and is bounds-checked; anything that doesn't parse is rejected.
    /// </summary>
    private static byte[] StripJpeg(byte[] d)
    {
        if (d.Length < 4 || d[0] != 0xFF || d[1] != 0xD8) throw Bad();
        using var output = new MemoryStream(d.Length);
        output.Write(d, 0, 2); // SOI
        var i = 2;
        var scans = 0;
        while (true)
        {
            if (i >= d.Length || d[i] != 0xFF) throw Bad();
            while (i < d.Length && d[i] == 0xFF) i++; // fill bytes
            if (i >= d.Length) throw Bad();
            var marker = d[i++];
            if (marker == 0xD9) // first EOI: done, everything after it is dropped
            {
                if (scans == 0) throw Bad();
                output.Write([0xFF, 0xD9]);
                return output.ToArray();
            }
            if (marker is 0xD8 or 0x00 or 0x01 or (>= 0xD0 and <= 0xD7)) throw Bad(); // not valid outside entropy data
            if (i + 2 > d.Length) throw Bad();
            var length = (d[i] << 8) | d[i + 1];
            if (length < 2 || i + length > d.Length) throw Bad();
            var segmentEnd = i + length;
            var drop = marker is (>= 0xE1 and <= 0xEF) or 0xFE;
            if (!drop)
            {
                output.WriteByte(0xFF);
                output.Write(d, i - 1, length + 1);
            }
            i = segmentEnd;
            if (marker != 0xDA) continue;

            // SOS: copy the entropy-coded data up to the next marker.
            scans++;
            var j = i;
            while (true)
            {
                if (j + 1 >= d.Length) throw Bad(); // data ran off the end without a marker
                if (d[j] != 0xFF) { j++; continue; }
                var next = d[j + 1];
                if (next == 0x00 || next is >= 0xD0 and <= 0xD7) { j += 2; continue; } // stuffed byte / restart marker
                break; // a real marker (FF FF fill counts as the start of one)
            }
            output.Write(d, i, j - i);
            i = j;
        }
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
            if (PngKeep.Contains(type)) output.Write(d, i, total);
            else if (char.IsAsciiLetterUpper(type[0])) throw Bad(); // unknown critical chunk
            i += total;
            if (type == "IEND") return output.ToArray(); // anything after IEND is dropped
        }
    }
}
