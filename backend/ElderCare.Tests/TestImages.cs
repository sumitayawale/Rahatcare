using System.Text;

namespace ElderCare.Tests;

/// <summary>Small, structurally valid JPEG / PNG files for upload tests (not real pictures).</summary>
public static class TestImages
{
    private static byte[] Segment(byte marker, byte[] payload)
    {
        var len = payload.Length + 2;
        return [0xFF, marker, (byte)(len >> 8), (byte)len, .. payload];
    }

    /// <summary>SOI, APP0 (JFIF), optional APP1 (EXIF with GPS) + COM, SOS with image bytes, EOI, optional trailing junk.</summary>
    public static byte[] Jpeg(bool withMetadata = false, bool trailingJunk = false)
    {
        var parts = new List<byte[]> { new byte[] { 0xFF, 0xD8 }, Segment(0xE0, [.. Encoding.ASCII.GetBytes("JFIF\0"), 1, 1, 0, 0, 1, 0, 1, 0, 0]) };
        if (withMetadata)
        {
            parts.Add(Segment(0xE1, [.. Encoding.ASCII.GetBytes("Exif\0\0"), .. Encoding.ASCII.GetBytes("GPSLatitude 18.5204 GPSLongitude 73.8567 Model PhoneX")]));
            parts.Add(Segment(0xFE, Encoding.ASCII.GetBytes("Taken at Kothrud by PhoneX")));
            parts.Add(Segment(0xE2, [.. Encoding.ASCII.GetBytes("ICC_PROFILE\0"), 1, 1, 9, 9]));
        }
        parts.Add(Segment(0xDB, [0, .. Enumerable.Repeat((byte)1, 64)]));   // DQT
        parts.Add(Segment(0xDA, [1, 1, 0, 0, 63, 0]));                     // SOS header
        parts.Add([0x12, 0x34, 0xFF, 0x00, 0x56, 0xFF, 0xD0, 0x78]);       // entropy-coded data (FF 00 stuffed byte, FF D0 restart)
        parts.Add([0xFF, 0xD9]);                                           // EOI
        if (trailingJunk) parts.Add(Encoding.ASCII.GetBytes("secret trailing data"));
        return [.. parts.SelectMany(p => p)];
    }

    private static byte[] Chunk(string type, byte[] data)
    {
        var len = data.Length;
        return [(byte)(len >> 24), (byte)(len >> 16), (byte)(len >> 8), (byte)len, .. Encoding.ASCII.GetBytes(type), .. data, 0, 0, 0, 0];
    }

    public static byte[] Png(bool withMetadata = false) =>
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        .. Chunk("IHDR", [0, 0, 0, 1, 0, 0, 0, 1, 8, 2, 0, 0, 0]),
        .. (withMetadata ? Chunk("tEXt", Encoding.ASCII.GetBytes("Comment\0Taken at Kothrud")) : []),
        .. (withMetadata ? Chunk("eXIf", Encoding.ASCII.GetBytes("MM\0*GPSLatitude 18.52")) : []),
        .. Chunk("IDAT", [0x78, 0x9C, 0x63, 0x60, 0, 0, 0, 2, 0, 1]),
        .. (withMetadata ? Chunk("iTXt", Encoding.ASCII.GetBytes("XML:com.adobe.xmp\0\0\0\0\0<x:xmpmeta/>")) : []),
        .. Chunk("IEND", []),
    ];

    private static readonly byte[] Exif = [.. Encoding.ASCII.GetBytes("Exif\0\0"), .. Encoding.ASCII.GetBytes("GPSLatitude 18.5204 GPSLongitude 73.8567 Model PhoneX")];

    /// <summary>A progressive-style JPEG: two scans, optionally with an EXIF (GPS) block and a comment between them.</summary>
    public static byte[] Progressive(bool exifBetweenScans)
    {
        var parts = new List<byte[]>
        {
            new byte[] { 0xFF, 0xD8 }, Segment(0xE0, [.. Encoding.ASCII.GetBytes("JFIF\0"), 1, 1, 0, 0, 1, 0, 1, 0, 0]),
            Segment(0xC2, [8, 0, 1, 0, 1, 1, 1, 0x11, 0]),            // SOF2 (progressive)
            Segment(0xDA, [1, 1, 0, 0, 0, 0]), new byte[] { 0x11, 0x22, 0xFF, 0x00, 0x33 },
        };
        if (exifBetweenScans) { parts.Add(Segment(0xE1, Exif)); parts.Add(Segment(0xFE, Encoding.ASCII.GetBytes("Kothrud"))); }
        parts.Add(Segment(0xDA, [1, 1, 0, 1, 63, 0]));
        parts.Add([0x44, 0xFF, 0xD1, 0x55]);
        parts.Add([0xFF, 0xD9]);
        return [.. parts.SelectMany(p => p)];
    }

    /// <summary>An image followed by a second, appended JPEG with GPS EXIF (like an HDR gain map / MPF / motion photo).</summary>
    public static byte[] WithAppendedImage() => [.. Jpeg(), .. new byte[] { 0xFF, 0xD8 }, .. Segment(0xE1, Exif), .. Segment(0xDA, [1, 1, 0, 0, 63, 0]), 9, 9, 0xFF, 0xD9];

    public static byte[] PngWith(params (string Type, byte[] Data)[] extra)
    {
        var png = Png();
        var iendAt = png.Length - 12;
        return [.. png[..33], .. extra.SelectMany(e => Chunk(e.Type, e.Data)), .. png[33..iendAt], .. png[iendAt..]];
    }
}
