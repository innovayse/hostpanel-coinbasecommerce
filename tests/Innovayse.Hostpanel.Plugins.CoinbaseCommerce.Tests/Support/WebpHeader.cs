using System.Text;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

/// <summary>
/// Reads the pixel size of a WebP image from its header, with no image library.
/// </summary>
internal static class WebpHeader
{
    /// <summary>
    /// The fewest bytes a WebP file holds before its size fields.
    /// </summary>
    private const int MinimumLength = 30;

    /// <summary>
    /// The container signature at the start of the file.
    /// </summary>
    private const string ContainerSignature = "RIFF";

    /// <summary>
    /// The format signature after the container size.
    /// </summary>
    private const string FormatSignature = "WEBP";

    /// <summary>
    /// The chunk name of a lossy image.
    /// </summary>
    private const string LossyChunk = "VP8 ";

    /// <summary>
    /// The chunk name of a lossless image.
    /// </summary>
    private const string LosslessChunk = "VP8L";

    /// <summary>
    /// The chunk name of an extended image, which carries the size in its own header.
    /// </summary>
    private const string ExtendedChunk = "VP8X";

    /// <summary>
    /// The index of the format signature.
    /// </summary>
    private const int FormatOffset = 8;

    /// <summary>
    /// The index of the name of the first chunk.
    /// </summary>
    private const int ChunkNameOffset = 12;

    /// <summary>
    /// The length of a signature and of a chunk name.
    /// </summary>
    private const int NameLength = 4;

    /// <summary>
    /// The index of the width of a lossy image.
    /// </summary>
    private const int LossyWidthOffset = 26;

    /// <summary>
    /// The index of the height of a lossy image.
    /// </summary>
    private const int LossyHeightOffset = 28;

    /// <summary>
    /// The index of the four bytes that pack the size of a lossless image.
    /// </summary>
    private const int LosslessSizeOffset = 21;

    /// <summary>
    /// The index of the width, minus one, of an extended image.
    /// </summary>
    private const int ExtendedWidthOffset = 24;

    /// <summary>
    /// The index of the height, minus one, of an extended image.
    /// </summary>
    private const int ExtendedHeightOffset = 27;

    /// <summary>
    /// The number of bits one size field holds.
    /// </summary>
    private const int SizeBits = 14;

    /// <summary>
    /// The mask that keeps the bits of one size field.
    /// </summary>
    private const int SizeMask = (1 << SizeBits) - 1;

    /// <summary>
    /// Reads the size of a WebP image.
    /// </summary>
    /// <param name="bytes">The file content.</param>
    /// <returns>
    /// The width and height, or <see langword="null"/> when the content is not a lossy or lossless WebP image.
    /// </returns>
    public static (int Width, int Height)? ReadSize(byte[] bytes)
    {
        if (bytes.Length < MinimumLength
            || Encoding.ASCII.GetString(bytes, 0, NameLength) != ContainerSignature
            || Encoding.ASCII.GetString(bytes, FormatOffset, NameLength) != FormatSignature)
        {
            return null;
        }

        return Encoding.ASCII.GetString(bytes, ChunkNameOffset, NameLength) switch
        {
            LossyChunk => (
                BitConverter.ToUInt16(bytes, LossyWidthOffset) & SizeMask,
                BitConverter.ToUInt16(bytes, LossyHeightOffset) & SizeMask),
            LosslessChunk => LosslessSize(BitConverter.ToUInt32(bytes, LosslessSizeOffset)),
            ExtendedChunk => (Le24(bytes, ExtendedWidthOffset) + 1, Le24(bytes, ExtendedHeightOffset) + 1),
            _ => null,
        };
    }

    /// <summary>
    /// Reads the size packed into the four bytes of a lossless image header.
    /// </summary>
    /// <param name="bits">The four header bytes after the signature.</param>
    /// <returns>The width and height.</returns>
    private static (int Width, int Height) LosslessSize(uint bits)
    {
        return ((int)(bits & SizeMask) + 1, (int)((bits >> SizeBits) & SizeMask) + 1);
    }

    /// <summary>
    /// Reads a 24 bit little endian number.
    /// </summary>
    /// <param name="bytes">The file content.</param>
    /// <param name="offset">The index of the first byte.</param>
    /// <returns>The number.</returns>
    private static int Le24(byte[] bytes, int offset)
    {
        return bytes[offset] | (bytes[offset + 1] << 8) | (bytes[offset + 2] << 16);
    }
}
