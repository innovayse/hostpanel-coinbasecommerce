using System.Diagnostics.CodeAnalysis;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

/// <summary>
/// The shape of the ids Coinbase writes for a checkout and for a refund: 24 lower case hexadecimal characters. An id of
/// any other shape is never put in a path.
/// </summary>
internal static class CoinbaseCommerceIdentifiers
{
    /// <summary>
    /// The length of an id.
    /// </summary>
    private const int IdLength = 24;

    /// <summary>
    /// Tells whether text is an id Coinbase writes.
    /// </summary>
    /// <param name="id">The text; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> for exactly 24 characters of <c>0-9</c> and <c>a-f</c>.</returns>
    public static bool IsWellFormed([NotNullWhen(true)] string? id)
    {
        return id is { Length: IdLength } && id.All(c => char.IsAsciiDigit(c) || c is >= 'a' and <= 'f');
    }
}
