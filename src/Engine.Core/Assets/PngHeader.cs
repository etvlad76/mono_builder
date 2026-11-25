using System.Buffers.Binary;

namespace Engine.Core.Assets;

/// <summary>
/// Reads pixel dimensions from a PNG's IHDR chunk without decoding the image, so a skin file can
/// be checked against <see cref="Engine.Core.Skin.SkinTemplate"/> before a graphics device sees it.
/// </summary>
public static class PngHeader
{
    /// <summary>Signature (8) + IHDR length (4) + type (4) + width (4) + height (4).</summary>
    private const int HeaderBytes = 24;

    private static readonly byte[] Signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    /// <summary>
    /// True when the stream starts with a PNG signature followed by a well-formed IHDR chunk.
    /// Reads exactly one header and leaves the stream otherwise untouched.
    /// </summary>
    public static bool TryReadSize(Stream stream, out int width, out int height)
    {
        width = 0;
        height = 0;

        if (stream is null || !stream.CanRead)
        {
            return false;
        }

        var header = new byte[HeaderBytes];
        var read = 0;
        while (read < header.Length)
        {
            var chunk = stream.Read(header, read, header.Length - read);
            if (chunk <= 0)
            {
                return false;
            }

            read += chunk;
        }

        if (!header.AsSpan(0, Signature.Length).SequenceEqual(Signature))
        {
            return false;
        }

        // Bits 12-15 must spell "IHDR"; its length is fixed at 13 bytes.
        if (header[12] != 'I' || header[13] != 'H' || header[14] != 'D' || header[15] != 'R'
            || BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(8, 4)) != 13)
        {
            return false;
        }

        var parsedWidth = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16, 4));
        var parsedHeight = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20, 4));
        if (parsedWidth <= 0 || parsedHeight <= 0)
        {
            return false;
        }

        width = parsedWidth;
        height = parsedHeight;
        return true;
    }
}
