using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

/// <summary>
/// Reads Coinbase status words into this plugin's enums. Each enum has its own table, so a word that two enums share
/// (<c>COMPLETED</c> is both a checkout and a refund status) is matched only against the enum that was asked for.
/// </summary>
internal static class CoinbaseCommerceStatusWords
{
    /// <summary>
    /// The spellings the Checkouts API documents for the statuses of a checkout. The words are written out here, not
    /// derived from the member names, so renaming a member never changes what is read. <c>Unknown</c> has no row: it is
    /// what every other word reads as.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, CoinbaseCommerceCheckoutStatus> CheckoutWords =
        new Dictionary<string, CoinbaseCommerceCheckoutStatus>(StringComparer.Ordinal)
        {
            ["ACTIVE"] = CoinbaseCommerceCheckoutStatus.Active,
            ["PROCESSING"] = CoinbaseCommerceCheckoutStatus.Processing,
            ["DEACTIVATED"] = CoinbaseCommerceCheckoutStatus.Deactivated,
            ["EXPIRED"] = CoinbaseCommerceCheckoutStatus.Expired,
            ["COMPLETED"] = CoinbaseCommerceCheckoutStatus.Completed,
            ["FAILED"] = CoinbaseCommerceCheckoutStatus.Failed,
            ["REFUNDED"] = CoinbaseCommerceCheckoutStatus.Refunded,
            ["PARTIALLY_REFUNDED"] = CoinbaseCommerceCheckoutStatus.PartiallyRefunded,
        };

    /// <summary>
    /// The spellings the Checkouts API documents for the statuses of a refund; <c>Unknown</c> has no row.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, CoinbaseCommerceRefundStatus> RefundWords =
        new Dictionary<string, CoinbaseCommerceRefundStatus>(StringComparer.Ordinal)
        {
            ["PENDING"] = CoinbaseCommerceRefundStatus.Pending,
            ["COMPLETED"] = CoinbaseCommerceRefundStatus.Completed,
            ["FAILED"] = CoinbaseCommerceRefundStatus.Failed,
        };

    /// <summary>
    /// Reads a status word such as <c>PARTIALLY_REFUNDED</c> into the checkout status whose documented spelling it is.
    /// The word must equal the spelling exactly, case included: a different case, a list, a number, a flag sum or a
    /// word with a space never reads as a status. Anything else is
    /// <see cref="CoinbaseCommerceCheckoutStatus.Unknown"/>, so a status Coinbase adds later never throws and never
    /// counts as success.
    /// </summary>
    /// <param name="raw">The status word as Coinbase sent it; may be <see langword="null"/>.</param>
    /// <returns>The status that names the word, or <see cref="CoinbaseCommerceCheckoutStatus.Unknown"/>.</returns>
    public static CoinbaseCommerceCheckoutStatus ParseCheckout(string? raw)
    {
        return raw is not null && CheckoutWords.TryGetValue(raw, out var status)
            ? status
            : CoinbaseCommerceCheckoutStatus.Unknown;
    }

    /// <summary>
    /// Reads a status word such as <c>PENDING</c> into the refund status whose documented spelling it is, with the same
    /// exactness as <see cref="ParseCheckout"/>. Anything else is <see cref="CoinbaseCommerceRefundStatus.Unknown"/>.
    /// </summary>
    /// <param name="raw">The status word as Coinbase sent it; may be <see langword="null"/>.</param>
    /// <returns>The status that names the word, or <see cref="CoinbaseCommerceRefundStatus.Unknown"/>.</returns>
    public static CoinbaseCommerceRefundStatus ParseRefund(string? raw)
    {
        return raw is not null && RefundWords.TryGetValue(raw, out var status)
            ? status
            : CoinbaseCommerceRefundStatus.Unknown;
    }
}
