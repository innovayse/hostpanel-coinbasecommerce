using System.Buffers.Binary;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

/// <summary>
/// Reads the pixel size of a PNG image from its header, with no image library.
/// </summary>
internal static class PngHeader
{
    /// <summary>
    /// The fewest bytes a PNG file holds before its size fields: the signature and the image header up to the height.
    /// </summary>
    private const int MinimumLength = 24;

    /// <summary>
    /// The index of the name of the first chunk, which must be the image header.
    /// </summary>
    private const int ChunkNameOffset = 12;

    /// <summary>
    /// The length of a chunk name.
    /// </summary>
    private const int NameLength = 4;

    /// <summary>
    /// The chunk name of the image header.
    /// </summary>
    private const string HeaderChunk = "IHDR";

    /// <summary>
    /// The index of the big endian width.
    /// </summary>
    private const int WidthOffset = 16;

    /// <summary>
    /// The index of the big endian height.
    /// </summary>
    private const int HeightOffset = 20;

    /// <summary>
    /// The eight bytes every PNG file starts with.
    /// </summary>
    private static readonly byte[] Signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>
    /// Reads the size of a PNG image.
    /// </summary>
    /// <param name="bytes">The file content.</param>
    /// <returns>
    /// The width and height, or <see langword="null"/> when the content does not start with the PNG signature and an
    /// image header chunk.
    /// </returns>
    public static (int Width, int Height)? ReadSize(byte[] bytes)
    {
        if (bytes.Length < MinimumLength
            || !bytes.AsSpan(0, Signature.Length).SequenceEqual(Signature)
            || Encoding.ASCII.GetString(bytes, ChunkNameOffset, NameLength) != HeaderChunk)
        {
            return null;
        }

        return (
            BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(WidthOffset)),
            BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(HeightOffset)));
    }
}
