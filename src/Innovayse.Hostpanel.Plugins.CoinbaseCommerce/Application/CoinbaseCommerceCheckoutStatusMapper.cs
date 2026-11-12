using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Application;

/// <summary>
/// Turns a checkout into the status the host understands.
/// </summary>
internal static class CoinbaseCommerceCheckoutStatusMapper
{
    /// <summary>
    /// Maps a checkout. A checkout is paid only when Coinbase says it is completed (or completed and refunded since)
    /// and the answer checks out: it is the checkout that was asked for, its original amount is a positive amount in
    /// the configured currency, read exactly. Anything else that says paid is pending, which credits nothing, so a
    /// half-readable answer never pays an invoice. An expired, deactivated or failed checkout is declined. An open
    /// checkout, one that is being processed and a status this plugin does not know are pending: the Checkouts API has
    /// no state for a payment that is too small or late, so such a checkout simply stays in one of these. The raw
    /// status handed to the host is the name of the status this plugin read, never the text of the answer.
    /// </summary>
    /// <param name="checkout">The checkout as Coinbase reports it.</param>
    /// <param name="requestedId">The checkout id that was asked about.</param>
    /// <param name="currency">The currency the plugin is set to.</param>
    /// <param name="logger">Logger for the warnings written when an answer does not check out.</param>
    /// <returns>The mapped status, with the checkout id as transaction id and the amount when paid.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The status is a member this method does not handle.</exception>
    public static GatewayPaymentStatus Map(
        CoinbaseCommerceCheckout checkout,
        string requestedId,
        CoinbaseCommerceCurrency currency,
        ILogger logger)
    {
        var unknown = CoinbaseCommerceCheckoutStatus.Unknown.ToString();
        if (!checkout.IsFor(requestedId))
        {
            logger.LogWarning(
                "Coinbase Commerce checkout {CheckoutId} was asked for but the answer is for another checkout, "
                + "so it is reported as pending",
                requestedId);
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, unknown);
        }

        var status = CoinbaseCommerceStatusWords.Parse(checkout.Status, CoinbaseCommerceCheckoutStatus.Unknown);
        var raw = status.ToString();
        if (CoinbaseCommerceCheckoutStates.IsPaid(status))
        {
            return MapPaid(checkout, status, currency, logger);
        }

        if (CoinbaseCommerceCheckoutStates.IsDeclined(status))
        {
            return new GatewayPaymentStatus(GatewayPaymentState.Declined, null, raw);
        }

        switch (status)
        {
            case CoinbaseCommerceCheckoutStatus.Active:
            case CoinbaseCommerceCheckoutStatus.Processing:
                return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, raw);
            case CoinbaseCommerceCheckoutStatus.Unknown:
                logger.LogWarning(
                    "Coinbase Commerce checkout {CheckoutId} has a status this plugin does not know, "
                    + "so it is reported as pending",
                    requestedId);
                return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, raw);
            default:
                throw new ArgumentOutOfRangeException(nameof(checkout), status, "The checkout status is not handled.");
        }
    }

    /// <summary>
    /// Maps a checkout Coinbase calls paid, failing closed when its currency or amount does not check out.
    /// </summary>
    /// <param name="checkout">The checkout; its id was checked by the caller.</param>
    /// <param name="status">The parsed status.</param>
    /// <param name="currency">The currency the plugin is set to.</param>
    /// <param name="logger">Logger for the warning.</param>
    /// <returns>Paid when the currency and the amount are both good, otherwise pending.</returns>
    private static GatewayPaymentStatus MapPaid(
        CoinbaseCommerceCheckout checkout,
        CoinbaseCommerceCheckoutStatus status,
        CoinbaseCommerceCurrency currency,
        ILogger logger)
    {
        var raw = status.ToString();
        var amountMinor = 0L;
        var checksOut = string.Equals(checkout.FiatCurrency, currency.Alpha, StringComparison.Ordinal)
            && CoinbaseCommerceAmounts.TryParseMinor(checkout.FiatAmount, currency, out amountMinor)
            && amountMinor > 0;
        if (!checksOut)
        {
            logger.LogWarning(
                "Coinbase Commerce checkout {CheckoutId} reads {Status} but its original amount or currency does "
                + "not check out, so it is reported as pending",
                checkout.Id,
                raw);
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, raw);
        }

        return new GatewayPaymentStatus(GatewayPaymentState.Paid, checkout.Id, raw, amountMinor, currency.Numeric);
    }
}
