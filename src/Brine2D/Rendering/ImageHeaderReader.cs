namespace Brine2D.Rendering;

/// <summary>
/// Reads image dimensions from the file header without decoding pixels or touching SDL.
/// Understands PNG, JPEG, GIF, BMP, WebP, QOI and TGA.
/// </summary>
internal static class ImageHeaderReader
{
    private const int HeaderLength = 30;

    private const int BmpHeaderLength = 26;

    internal static bool TryReadSize(string path, out int width, out int height)
    {
        width = 0;
        height = 0;

        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            return TryReadSize(stream, out width, out height);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    internal static bool TryReadSize(Stream stream, out int width, out int height)
    {
        width = 0;
        height = 0;

        Span<byte> head = stackalloc byte[HeaderLength];
        int read = stream.ReadAtLeast(head, HeaderLength, throwOnEndOfStream: false);
        head = head[..read];

        if (IsPng(head))
        {
            width = ReadInt32BigEndian(head[16..]);
            height = ReadInt32BigEndian(head[20..]);
        }
        else if (IsGif(head))
        {
            width = head[6] | (head[7] << 8);
            height = head[8] | (head[9] << 8);
        }
        else if (IsBmp(head))
        {
            ReadBmpSize(head, out width, out height);
        }
        else if (head.Length >= 4 && head[0] == 0xFF && head[1] == 0xD8 && stream.CanSeek)
        {
            stream.Position = 2;
            ReadJpegSize(stream, out width, out height);
        }
        else if (IsQoi(head))
        {
            width = ReadInt32BigEndian(head[4..]);
            height = ReadInt32BigEndian(head[8..]);
        }
        else if (IsWebP(head))
        {
            ReadWebPSize(head, out width, out height);
        }
        else if (IsTga(head))
        {
            width = head[12] | (head[13] << 8);
            height = head[14] | (head[15] << 8);
        }

        return width > 0 && height > 0;
    }

    private static bool IsPng(ReadOnlySpan<byte> head) =>
        head.Length >= 24
        && head[0] == 0x89 && head[1] == 0x50 && head[2] == 0x4E && head[3] == 0x47
        && head[4] == 0x0D && head[5] == 0x0A && head[6] == 0x1A && head[7] == 0x0A;

    private static bool IsGif(ReadOnlySpan<byte> head) =>
        head.Length >= 10 && head[0] == (byte)'G' && head[1] == (byte)'I' && head[2] == (byte)'F' && head[3] == (byte)'8';

    private static bool IsBmp(ReadOnlySpan<byte> head) =>
        head.Length >= 22 && head[0] == (byte)'B' && head[1] == (byte)'M';

    private static bool IsQoi(ReadOnlySpan<byte> head) =>
        head.Length >= 12 && head[0] == (byte)'q' && head[1] == (byte)'o' && head[2] == (byte)'i' && head[3] == (byte)'f';

    private static bool IsWebP(ReadOnlySpan<byte> head) =>
        head.Length >= 16
        && head[0] == (byte)'R' && head[1] == (byte)'I' && head[2] == (byte)'F' && head[3] == (byte)'F'
        && head[8] == (byte)'W' && head[9] == (byte)'E' && head[10] == (byte)'B' && head[11] == (byte)'P';

    // TGA has no magic number, so the fixed header fields are checked for plausible values.
    private static bool IsTga(ReadOnlySpan<byte> head) =>
        head.Length >= 18
        && head[1] <= 1
        && head[2] is 1 or 2 or 3 or 9 or 10 or 11
        && head[16] is 8 or 15 or 16 or 24 or 32
        && (head[17] & 0xC0) == 0;

    private static int ReadInt32BigEndian(ReadOnlySpan<byte> bytes) =>
        (bytes[0] << 24) | (bytes[1] << 16) | (bytes[2] << 8) | bytes[3];

    private static void ReadBmpSize(ReadOnlySpan<byte> head, out int width, out int height)
    {
        width = 0;
        height = 0;

        int headerSize = head.Length >= 18 ? BitConverter.ToInt32(head[14..18]) : 0;

        // The old BITMAPCOREHEADER stores 16-bit dimensions; every later header uses signed 32-bit ones.
        if (headerSize == 12)
        {
            width = head[18] | (head[19] << 8);
            height = head[20] | (head[21] << 8);
        }
        else if (head.Length >= BmpHeaderLength)
        {
            width = BitConverter.ToInt32(head[18..22]);
            height = Math.Abs(BitConverter.ToInt32(head[22..26]));
        }
    }

    private static void ReadWebPSize(ReadOnlySpan<byte> head, out int width, out int height)
    {
        width = 0;
        height = 0;

        if (head.Length < 25)
            return;

        // The first chunk decides the layout: VP8X (extended), VP8L (lossless) or VP8 (lossy).
        if (head[12] == (byte)'V' && head[13] == (byte)'P' && head[14] == (byte)'8')
        {
            switch ((char)head[15])
            {
                case 'X' when head.Length >= 30:
                    width = 1 + (head[24] | (head[25] << 8) | (head[26] << 16));
                    height = 1 + (head[27] | (head[28] << 8) | (head[29] << 16));
                    break;
                case 'L' when head[20] == 0x2F:
                    width = 1 + (head[21] | ((head[22] & 0x3F) << 8));
                    height = 1 + (((head[22] >> 6) | (head[23] << 2) | ((head[24] & 0x0F) << 10)) & 0x3FFF);
                    break;
                case ' ' when head.Length >= 30 && head[23] == 0x9D && head[24] == 0x01 && head[25] == 0x2A:
                    width = (head[26] | (head[27] << 8)) & 0x3FFF;
                    height = (head[28] | (head[29] << 8)) & 0x3FFF;
                    break;
            }
        }
    }

    private static void ReadJpegSize(Stream stream, out int width, out int height)
    {
        width = 0;
        height = 0;

        while (true)
        {
            int b = stream.ReadByte();
            if (b < 0)
                return;

            if (b != 0xFF)
                continue;

            int marker;
            do
            {
                marker = stream.ReadByte();
            }
            while (marker == 0xFF);

            if (marker < 0 || marker == 0xD9 || marker == 0xDA)
                return;

            // Markers with no length: stuffed zero, TEM and RST0-RST7 / SOI
            if (marker == 0x00 || marker == 0x01 || (marker >= 0xD0 && marker <= 0xD8))
                continue;

            int length = ReadUInt16BigEndian(stream);
            if (length < 2)
                return;

            if (IsStartOfFrame(marker))
            {
                if (length < 7 || stream.ReadByte() < 0)
                    return;

                int h = ReadUInt16BigEndian(stream);
                int w = ReadUInt16BigEndian(stream);
                if (h > 0 && w > 0)
                {
                    width = w;
                    height = h;
                }

                return;
            }

            stream.Seek(length - 2, SeekOrigin.Current);
        }
    }

    private static bool IsStartOfFrame(int marker) =>
        marker is >= 0xC0 and <= 0xCF && marker is not (0xC4 or 0xC8 or 0xCC);

    private static int ReadUInt16BigEndian(Stream stream)
    {
        int hi = stream.ReadByte();
        int lo = stream.ReadByte();
        return hi < 0 || lo < 0 ? -1 : (hi << 8) | lo;
    }
}
