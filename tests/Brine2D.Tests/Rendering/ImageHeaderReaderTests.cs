using Brine2D.Rendering;

namespace Brine2D.Tests.Rendering;

public class ImageHeaderReaderTests
{
    [Fact]
    public void TryReadSize_Png_ReadsWidthAndHeight()
    {
        using var stream = new MemoryStream(ImageHeaders.Png(640, 480));

        var ok = ImageHeaderReader.TryReadSize(stream, out var width, out var height);

        Assert.True(ok);
        Assert.Equal((640, 480), (width, height));
    }

    [Fact]
    public void TryReadSize_Gif_ReadsWidthAndHeight()
    {
        using var stream = new MemoryStream(ImageHeaders.Gif(300, 200));

        var ok = ImageHeaderReader.TryReadSize(stream, out var width, out var height);

        Assert.True(ok);
        Assert.Equal((300, 200), (width, height));
    }

    [Fact]
    public void TryReadSize_Bmp_ReadsWidthAndHeight()
    {
        using var stream = new MemoryStream(ImageHeaders.Bmp(32, 16));

        var ok = ImageHeaderReader.TryReadSize(stream, out var width, out var height);

        Assert.True(ok);
        Assert.Equal((32, 16), (width, height));
    }

    [Fact]
    public void TryReadSize_BmpStoredTopDown_ReportsPositiveHeight()
    {
        using var stream = new MemoryStream(ImageHeaders.Bmp(32, -16));

        var ok = ImageHeaderReader.TryReadSize(stream, out _, out var height);

        Assert.True(ok);
        Assert.Equal(16, height);
    }

    [Fact]
    public void TryReadSize_BmpWithCoreHeader_ReadsSixteenBitDimensions()
    {
        using var stream = new MemoryStream(ImageHeaders.BmpCore(48, 24));

        var ok = ImageHeaderReader.TryReadSize(stream, out var width, out var height);

        Assert.True(ok);
        Assert.Equal((48, 24), (width, height));
    }

    [Fact]
    public void TryReadSize_JpegWithSegmentsBeforeTheFrameHeader_ReadsWidthAndHeight()
    {
        using var stream = new MemoryStream(ImageHeaders.Jpeg(1024, 768));

        var ok = ImageHeaderReader.TryReadSize(stream, out var width, out var height);

        Assert.True(ok);
        Assert.Equal((1024, 768), (width, height));
    }

    [Fact]
    public void TryReadSize_JpegWithoutFrameHeader_ReturnsFalse()
    {
        using var stream = new MemoryStream([0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x04, 0x00, 0x00, 0xFF, 0xD9, 0x00, 0x00]);

        Assert.False(ImageHeaderReader.TryReadSize(stream, out var width, out var height));
        Assert.Equal((0, 0), (width, height));
    }

    [Fact]
    public void TryReadSize_Qoi_ReadsWidthAndHeight()
    {
        using var stream = new MemoryStream(ImageHeaders.Qoi(200, 100));

        Assert.True(ImageHeaderReader.TryReadSize(stream, out var width, out var height));
        Assert.Equal((200, 100), (width, height));
    }

    [Fact]
    public void TryReadSize_Tga_ReadsWidthAndHeight()
    {
        using var stream = new MemoryStream(ImageHeaders.Tga(256, 128));

        Assert.True(ImageHeaderReader.TryReadSize(stream, out var width, out var height));
        Assert.Equal((256, 128), (width, height));
    }

    [Fact]
    public void TryReadSize_TgaWithImplausibleDepth_ReturnsFalse()
    {
        var bytes = ImageHeaders.Tga(256, 128);
        bytes[16] = 7;
        using var stream = new MemoryStream(bytes);

        Assert.False(ImageHeaderReader.TryReadSize(stream, out _, out _));
    }

    [Fact]
    public void TryReadSize_WebPExtended_ReadsWidthAndHeight()
    {
        using var stream = new MemoryStream(ImageHeaders.WebPExtended(1920, 1080));

        Assert.True(ImageHeaderReader.TryReadSize(stream, out var width, out var height));
        Assert.Equal((1920, 1080), (width, height));
    }

    [Fact]
    public void TryReadSize_WebPLossless_ReadsWidthAndHeight()
    {
        using var stream = new MemoryStream(ImageHeaders.WebPLossless(600, 450));

        Assert.True(ImageHeaderReader.TryReadSize(stream, out var width, out var height));
        Assert.Equal((600, 450), (width, height));
    }

    [Fact]
    public void TryReadSize_WebPLossy_ReadsWidthAndHeight()
    {
        using var stream = new MemoryStream(ImageHeaders.WebPLossy(320, 240));

        Assert.True(ImageHeaderReader.TryReadSize(stream, out var width, out var height));
        Assert.Equal((320, 240), (width, height));
    }

    [Fact]
    public void TryReadSize_TruncatedWebP_ReturnsFalse()
    {
        using var stream = new MemoryStream(ImageHeaders.WebPExtended(64, 64)[..20]);

        Assert.False(ImageHeaderReader.TryReadSize(stream, out _, out _));
    }
    [Fact]
    public void TryReadSize_TruncatedPng_ReturnsFalse()
    {
        using var stream = new MemoryStream(ImageHeaders.Png(64, 64)[..16]);

        Assert.False(ImageHeaderReader.TryReadSize(stream, out _, out _));
    }

    [Fact]
    public void TryReadSize_PngWithZeroWidth_ReturnsFalse()
    {
        using var stream = new MemoryStream(ImageHeaders.Png(0, 64));

        Assert.False(ImageHeaderReader.TryReadSize(stream, out _, out _));
    }

    [Fact]
    public void TryReadSize_UnknownFormat_ReturnsFalse()
    {
        using var stream = new MemoryStream(new byte[64]);

        Assert.False(ImageHeaderReader.TryReadSize(stream, out _, out _));
    }

    [Fact]
    public void TryReadSize_EmptyStream_ReturnsFalse()
    {
        using var stream = new MemoryStream();

        Assert.False(ImageHeaderReader.TryReadSize(stream, out _, out _));
    }

    [Fact]
    public void TryReadSize_MissingFile_ReturnsFalse()
    {
        var path = Path.Combine(Path.GetTempPath(), "brine2d-missing-" + Guid.NewGuid().ToString("N") + ".png");

        Assert.False(ImageHeaderReader.TryReadSize(path, out _, out _));
    }

    [Fact]
    public void TryReadSize_RealFile_ReadsWidthAndHeight()
    {
        var path = Path.Combine(Path.GetTempPath(), "brine2d-header-" + Guid.NewGuid().ToString("N") + ".png");
        File.WriteAllBytes(path, ImageHeaders.Png(21, 34));

        try
        {
            Assert.True(ImageHeaderReader.TryReadSize(path, out var width, out var height));
            Assert.Equal((21, 34), (width, height));
        }
        finally
        {
            File.Delete(path);
        }
    }
}

/// <summary>
/// Builds just enough of each image format for its size to be read. The pixel data is absent.
/// </summary>
internal static class ImageHeaders
{
    public static byte[] Png(int width, int height)
    {
        var bytes = new List<byte> { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R' };
        bytes.AddRange(BigEndian(width));
        bytes.AddRange(BigEndian(height));
        bytes.AddRange(new byte[] { 8, 6, 0, 0, 0 });
        return [.. bytes];
    }

    public static byte[] Gif(int width, int height) =>
        [(byte)'G', (byte)'I', (byte)'F', (byte)'8', (byte)'9', (byte)'a',
         (byte)width, (byte)(width >> 8), (byte)height, (byte)(height >> 8), 0, 0, 0];

    public static byte[] Bmp(int width, int height)
    {
        var bytes = new List<byte> { (byte)'B', (byte)'M', 0, 0, 0, 0, 0, 0, 0, 0, 54, 0, 0, 0, 40, 0, 0, 0 };
        bytes.AddRange(BitConverter.GetBytes(width));
        bytes.AddRange(BitConverter.GetBytes(height));
        bytes.AddRange(new byte[] { 1, 0, 24, 0 });
        return [.. bytes];
    }

    public static byte[] BmpCore(int width, int height) =>
        [(byte)'B', (byte)'M', 0, 0, 0, 0, 0, 0, 0, 0, 26, 0, 0, 0, 12, 0, 0, 0,
         (byte)width, (byte)(width >> 8), (byte)height, (byte)(height >> 8), 1, 0, 24, 0];

    public static byte[] Jpeg(int width, int height)
    {
        var bytes = new List<byte> { 0xFF, 0xD8 };
        bytes.AddRange(new byte[] { 0xFF, 0xE0, 0x00, 0x06, 0x4A, 0x46, 0x49, 0x46 });
        bytes.AddRange(new byte[] { 0xFF, 0xDB, 0x00, 0x03, 0x00 });
        bytes.AddRange(new byte[] { 0xFF, 0xC0, 0x00, 0x0B, 0x08 });
        bytes.Add((byte)(height >> 8));
        bytes.Add((byte)height);
        bytes.Add((byte)(width >> 8));
        bytes.Add((byte)width);
        bytes.AddRange(new byte[] { 0x01, 0x01, 0x11, 0x00 });
        return [.. bytes];
    }

    public static byte[] Qoi(int width, int height)
    {
        var bytes = new List<byte> { (byte)'q', (byte)'o', (byte)'i', (byte)'f' };
        bytes.AddRange(BigEndian(width));
        bytes.AddRange(BigEndian(height));
        bytes.AddRange(new byte[] { 4, 0 });
        return [.. bytes];
    }

    public static byte[] Tga(int width, int height) =>
        [0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0,
         (byte)width, (byte)(width >> 8), (byte)height, (byte)(height >> 8), 32, 8];

    public static byte[] WebPExtended(int width, int height)
    {
        var bytes = WebPPrefix("VP8X", 10);
        bytes.AddRange(new byte[] { 0, 0, 0, 0 });
        bytes.AddRange(LittleEndian24(width - 1));
        bytes.AddRange(LittleEndian24(height - 1));
        return [.. bytes];
    }

    public static byte[] WebPLossless(int width, int height)
    {
        var bytes = WebPPrefix("VP8L", 5);
        uint packed = (uint)(width - 1) | ((uint)(height - 1) << 14);
        bytes.Add(0x2F);
        bytes.AddRange(BitConverter.GetBytes(packed));
        return [.. bytes];
    }

    public static byte[] WebPLossy(int width, int height)
    {
        var bytes = WebPPrefix("VP8 ", 10);
        bytes.AddRange(new byte[] { 0x10, 0x02, 0x00, 0x9D, 0x01, 0x2A });
        bytes.AddRange(BitConverter.GetBytes((ushort)width));
        bytes.AddRange(BitConverter.GetBytes((ushort)height));
        return [.. bytes];
    }

    private static List<byte> WebPPrefix(string chunk, int chunkSize)
    {
        var bytes = new List<byte> { (byte)'R', (byte)'I', (byte)'F', (byte)'F', 0, 0, 0, 0, (byte)'W', (byte)'E', (byte)'B', (byte)'P' };
        bytes.AddRange(chunk.Select(c => (byte)c));
        bytes.AddRange(BitConverter.GetBytes(chunkSize));
        return bytes;
    }

    private static byte[] LittleEndian24(int value) =>
        [(byte)value, (byte)(value >> 8), (byte)(value >> 16)];
    private static byte[] BigEndian(int value) =>
        [(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value];
}
