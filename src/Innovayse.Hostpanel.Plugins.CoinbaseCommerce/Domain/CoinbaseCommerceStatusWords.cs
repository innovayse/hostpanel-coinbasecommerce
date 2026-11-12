using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

/// <summary>
/// Reads Coinbase status words into this plugin's enums.
/// </summary>
internal static class CoinbaseCommerceStatusWords
{
    /// <summary>
    /// The spellings the Checkouts API documents for the words this plugin tests for, one row per enum member. The
    /// words are written out here, not derived from the member names, so renaming a member never changes what is read.
    /// The <c>Unknown</c> members have no row: they are what every other word reads as.
    /// </summary>
    private static readonly IReadOnlyList<KeyValuePair<Enum, string>> Words =
    [
        new KeyValuePair<Enum, string>(CoinbaseCommerceCheckoutStatus.Active, "ACTIVE"),
        new KeyValuePair<Enum, string>(CoinbaseCommerceCheckoutStatus.Processing, "PROCESSING"),
        new KeyValuePair<Enum, string>(CoinbaseCommerceCheckoutStatus.Deactivated, "DEACTIVATED"),
        new KeyValuePair<Enum, string>(CoinbaseCommerceCheckoutStatus.Expired, "EXPIRED"),
        new KeyValuePair<Enum, string>(CoinbaseCommerceCheckoutStatus.Completed, "COMPLETED"),
        new KeyValuePair<Enum, string>(CoinbaseCommerceCheckoutStatus.Failed, "FAILED"),
        new KeyValuePair<Enum, string>(CoinbaseCommerceCheckoutStatus.Refunded, "REFUNDED"),
        new KeyValuePair<Enum, string>(CoinbaseCommerceCheckoutStatus.PartiallyRefunded, "PARTIALLY_REFUNDED"),
        new KeyValuePair<Enum, string>(CoinbaseCommerceRefundStatus.Pending, "PENDING"),
        new KeyValuePair<Enum, string>(CoinbaseCommerceRefundStatus.Completed, "COMPLETED"),
        new KeyValuePair<Enum, string>(CoinbaseCommerceRefundStatus.Failed, "FAILED"),
    ];

    /// <summary>
    /// Reads a status word such as <c>PARTIALLY_REFUNDED</c> into the member of one enum whose documented spelling it
    /// is. The word must equal the spelling exactly, case included: a different case, a list, a number, a flag sum or
    /// a word with a space never reads as a member. Anything else answers <paramref name="unknown"/>, so a status
    /// Coinbase adds later never throws and never counts as success. A word that two enums share (<c>COMPLETED</c> is
    /// both a checkout and a refund status) is matched only against the enum that was asked for.
    /// </summary>
    /// <typeparam name="TEnum">The status enum.</typeparam>
    /// <param name="raw">The status word as Coinbase sent it; may be <see langword="null"/>.</param>
    /// <param name="unknown">The member to answer for a word that is not understood.</param>
    /// <returns>The member that names the word, or <paramref name="unknown"/>.</returns>
    public static TEnum Parse<TEnum>(string? raw, TEnum unknown)
        where TEnum : struct, Enum
    {
        foreach (var (member, word) in Words)
        {
            if (member is TEnum known && string.Equals(word, raw, StringComparison.Ordinal))
            {
                return known;
            }
        }

        return unknown;
    }
}
