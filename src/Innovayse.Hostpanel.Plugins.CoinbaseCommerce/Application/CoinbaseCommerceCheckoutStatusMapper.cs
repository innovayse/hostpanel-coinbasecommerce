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
    /// Maps a checkout. Only a completed checkout is paid, and only when the answer checks out: it is the checkout that
    /// was asked for, its original amount is a positive amount in the configured currency, read exactly. A partially
    /// refunded checkout is paid for what is left: the amount handed to the host is the original amount less the
    /// refunds that have not failed, so the host refuses a payment that is short. A refunded checkout is declined with
    /// a warning, because the host may still hold the credit and needs a look. Anything else that says paid is pending,
    /// which credits nothing, so a half-readable answer never pays an invoice. An expired, deactivated or failed
    /// checkout is declined. An open checkout, one that is being processed and a status this plugin does not know are
    /// pending: the Checkouts API has no state for a payment that is too small or late, so such a checkout simply stays
    /// in one of these. The raw status handed to the host is the name of the status this plugin read, never the text of
    /// the answer.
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
        if (!checkout.IsFor(requestedId))
        {
            logger.LogWarning(
                "Coinbase Commerce checkout {CheckoutId} was asked for but the answer is for another checkout, "
                + "so it is reported as pending",
                requestedId);
            return new GatewayPaymentStatus(
                GatewayPaymentState.Pending,
                null,
                CoinbaseCommerceCheckoutStatus.Unknown.ToString());
        }

        var status = CoinbaseCommerceStatusWords.ParseCheckout(checkout.Status);
        var raw = status.ToString();
        switch (status)
        {
            case CoinbaseCommerceCheckoutStatus.Completed:
            case CoinbaseCommerceCheckoutStatus.PartiallyRefunded:
                return MapPaid(checkout, status, currency, logger);
            case CoinbaseCommerceCheckoutStatus.Refunded:
                logger.LogWarning(
                    "Coinbase Commerce checkout {CheckoutId} is refunded in full, so it is reported as declined; "
                    + "check whether the host still holds a credit for it",
                    requestedId);
                return new GatewayPaymentStatus(GatewayPaymentState.Declined, null, raw);
            case CoinbaseCommerceCheckoutStatus.Expired:
            case CoinbaseCommerceCheckoutStatus.Deactivated:
            case CoinbaseCommerceCheckoutStatus.Failed:
                return new GatewayPaymentStatus(GatewayPaymentState.Declined, null, raw);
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
    /// Maps a checkout Coinbase calls paid, failing closed when its currency or amounts do not check out.
    /// </summary>
    /// <param name="checkout">The checkout; its id was checked by the caller.</param>
    /// <param name="status">The parsed status; completed or partially refunded.</param>
    /// <param name="currency">The currency the plugin is set to.</param>
    /// <param name="logger">Logger for the warning.</param>
    /// <returns>
    /// Paid with the amount that is left when the currency and the amounts are good, otherwise pending.
    /// </returns>
    private static GatewayPaymentStatus MapPaid(
        CoinbaseCommerceCheckout checkout,
        CoinbaseCommerceCheckoutStatus status,
        CoinbaseCommerceCurrency currency,
        ILogger logger)
    {
        var raw = status.ToString();
        var originalMinor = 0L;
        var refundedMinor = 0L;
        var checksOut = string.Equals(checkout.FiatCurrency, currency.Alpha, StringComparison.Ordinal)
            && CoinbaseCommerceAmounts.TryParseMinor(checkout.FiatAmount, currency, out originalMinor)
            && originalMinor > 0
            && (status != CoinbaseCommerceCheckoutStatus.PartiallyRefunded
                || CoinbaseCommerceRefundTotals.TrySum(checkout.Refunds, currency, out refundedMinor))
            && refundedMinor < originalMinor;
        if (!checksOut)
        {
            logger.LogWarning(
                "Coinbase Commerce checkout {CheckoutId} reads {Status} but its currency or amounts do "
                + "not check out, so it is reported as pending",
                checkout.Id,
                raw);
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, raw);
        }

        return new GatewayPaymentStatus(
            GatewayPaymentState.Paid,
            checkout.Id,
            raw,
            originalMinor - refundedMinor,
            currency.Numeric);
    }
}
