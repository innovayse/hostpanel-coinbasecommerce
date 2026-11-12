using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

/// <summary>
/// Builds the ids a call is sent under. Coinbase takes an idempotency key only as a version 4 UUID, so a key is derived
/// from the host's own stable value by hashing it, which gives a retry of the same operation the same key and another
/// operation another one.
/// </summary>
internal static class CoinbaseCommerceRequestIds
{
    /// <summary>
    /// The text put before the order number, so a checkout key never equals a refund key of the same text.
    /// </summary>
    private const string CheckoutScope = "checkout:";

    /// <summary>
    /// The text put before the refund id.
    /// </summary>
    private const string RefundScope = "refund:";

    /// <summary>
    /// The start of the reason of every refund made by this plugin; the reason ends with the key of the refund, which
    /// is how a retry finds an earlier refund after Coinbase has forgotten the key.
    /// </summary>
    private const string RefundReasonPrefix = "Hostpanel refund ";

    /// <summary>
    /// The bytes of a UUID.
    /// </summary>
    private const int UuidBytes = 16;

    /// <summary>
    /// The index of the byte that holds the version of a UUID.
    /// </summary>
    private const int VersionByte = 6;

    /// <summary>
    /// The index of the byte that holds the variant of a UUID.
    /// </summary>
    private const int VariantByte = 8;

    /// <summary>
    /// Builds the idempotency key of a checkout from the host's order number. The host makes the number unique per
    /// attempt, so a retry of the same attempt gets the same key and creates no second checkout.
    /// </summary>
    /// <param name="orderNumber">The host's order number.</param>
    /// <returns>A version 4 UUID in lower case.</returns>
    /// <exception cref="ArgumentException"><paramref name="orderNumber"/> is null, empty or white space.</exception>
    public static string ForCheckout(string orderNumber)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(orderNumber);
        return Derive(CheckoutScope + orderNumber);
    }

    /// <summary>
    /// Builds the idempotency key of a refund from the host's stable refund id. The host reuses the id on every retry
    /// of one refund and gives another refund another id.
    /// </summary>
    /// <param name="refundId">The host's refund id, opaque ASCII of at most 64 characters.</param>
    /// <returns>A version 4 UUID in lower case.</returns>
    /// <exception cref="ArgumentException"><paramref name="refundId"/> is null, empty or white space.</exception>
    public static string ForRefund(string refundId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(refundId);
        return Derive(RefundScope + refundId);
    }

    /// <summary>
    /// Builds the reason a refund is sent with. It holds the key of the refund, so the refunds of a checkout can be
    /// searched for the one a retry belongs to.
    /// </summary>
    /// <param name="refundKey">The key from <see cref="ForRefund"/>.</param>
    /// <returns>The reason, well under the 500 characters Coinbase allows.</returns>
    public static string RefundReason(string refundKey)
    {
        return RefundReasonPrefix + refundKey;
    }

    /// <summary>
    /// Hashes a text into a version 4 UUID. The hash is the digest of the whole text, never a cut of it, so two texts
    /// that share a beginning stay two keys.
    /// </summary>
    /// <param name="text">The text to derive the key from.</param>
    /// <returns>The UUID, in the form <c>xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx</c>.</returns>
    private static string Derive(string text)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(text))[..UuidBytes];
        bytes[VersionByte] = (byte)((bytes[VersionByte] & 0x0F) | 0x40);
        bytes[VariantByte] = (byte)((bytes[VariantByte] & 0x3F) | 0x80);
        return new Guid(bytes, bigEndian: true).ToString("D");
    }
}
