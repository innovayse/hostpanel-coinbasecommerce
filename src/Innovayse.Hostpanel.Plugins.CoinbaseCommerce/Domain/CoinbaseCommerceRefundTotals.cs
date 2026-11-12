using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

/// <summary>
/// Adds up the refunds of a checkout, the one place that knows which refunds count.
/// </summary>
internal static class CoinbaseCommerceRefundTotals
{
    /// <summary>
    /// Adds up what the refunds of a checkout took back, in one currency. A failed refund took nothing; any other
    /// refund counts, including one whose status is not understood, so the total is never too low.
    /// </summary>
    /// <param name="refunds">The refunds of the checkout; empty when there are none.</param>
    /// <param name="currency">The currency every counted refund must be in.</param>
    /// <param name="totalMinor">The total in minor units; zero or more, and zero when the method answers false.</param>
    /// <returns>
    /// <see langword="false"/> when a counted refund carries a currency other than <paramref name="currency"/> or an
    /// amount that does not read exactly, or when the total would overflow; the total is not known then.
    /// </returns>
    public static bool TrySum(
        IReadOnlyList<CoinbaseCommerceRefund> refunds,
        CoinbaseCommerceCurrency currency,
        out long totalMinor)
    {
        var total = 0L;
        foreach (var refund in refunds)
        {
            if (CoinbaseCommerceStatusWords.ParseRefund(refund.Status) == CoinbaseCommerceRefundStatus.Failed)
            {
                continue;
            }

            if (!string.Equals(refund.FiatCurrency, currency.Alpha, StringComparison.Ordinal)
                || !CoinbaseCommerceAmounts.TryParseMinor(refund.FiatAmount, currency, out var amountMinor)
                || amountMinor > long.MaxValue - total)
            {
                totalMinor = 0;
                return false;
            }

            total += amountMinor;
        }

        totalMinor = total;
        return true;
    }
}
