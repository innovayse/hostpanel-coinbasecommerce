using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Application;

/// <summary>
/// Refunds a paid checkout, safe to repeat. It sends nothing unless the checkout is the one asked for, was paid, and
/// the refunds made so far can be read in the configured currency; a retry is answered from the refund already made,
/// found by its mark before any amount is read, and a retry that cannot be told from a new refund is refused. A
/// checkout that Coinbase does not know in the mode of the plugin but knows in the other one is refused as a mode
/// mismatch, which tells the administrator what to fix. The refund is made by Coinbase in USDC to the payer; this
/// class only asks for it.
/// </summary>
internal sealed class CoinbaseCommerceRefunds
{
    /// <summary>
    /// The reason given when the answer is not for the checkout asked for.
    /// </summary>
    private const string NotTheCheckout = "the answer is not for the checkout that was asked for";

    /// <summary>
    /// The reason given when Coinbase does not know the checkout.
    /// </summary>
    private const string UnknownCheckout = "the checkout is not known to Coinbase, so it cannot be refunded";

    /// <summary>
    /// The reason given when the checkout was not paid.
    /// </summary>
    private const string NotPaid = "the checkout is not paid, so it cannot be refunded";

    /// <summary>
    /// The reason given when the amounts of the checkout cannot be read.
    /// </summary>
    private const string AmountsUnreadable =
        "the amounts of the checkout and its refunds cannot be read in the configured currency, "
        + "so the refund was not sent";

    /// <summary>
    /// The reason given when a retry cannot be told from a new refund.
    /// </summary>
    private const string RetryAmbiguous =
        "the checkout is already refunded by this amount and no refund carries this id, "
        + "so a retry cannot be told from a new refund";

    /// <summary>
    /// The reason given when the refund came back without an id Coinbase writes.
    /// </summary>
    private const string NoRefundId = "the refund came back without a usable refund id";

    /// <summary>
    /// The reason given when the refund did not come back pending or completed.
    /// </summary>
    private const string NotAccepted = "Coinbase did not accept the refund";

    /// <summary>
    /// The client to ask with.
    /// </summary>
    private readonly ICoinbaseCommerceApi _client;

    /// <summary>
    /// Tells a checkout that never existed from one made in the other environment.
    /// </summary>
    private readonly CoinbaseCommerceModeCheck _modeCheck;

    /// <summary>
    /// The currency the plugin is set to, and the one refunds are asked in.
    /// </summary>
    private readonly CoinbaseCommerceCurrency _currency;

    /// <summary>
    /// Logger for the warnings written when a refund does not come back as expected.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes the refunds.
    /// </summary>
    /// <param name="client">The client to ask with.</param>
    /// <param name="modeCheck">Tells a checkout that never existed from one made in the other environment.</param>
    /// <param name="currency">The currency the plugin is set to.</param>
    /// <param name="logger">Logger for the warnings written when a refund does not come back as expected.</param>
    public CoinbaseCommerceRefunds(
        ICoinbaseCommerceApi client,
        CoinbaseCommerceModeCheck modeCheck,
        CoinbaseCommerceCurrency currency,
        ILogger logger)
    {
        _client = client;
        _modeCheck = modeCheck;
        _currency = currency;
        _logger = logger;
    }

    /// <summary>
    /// Refunds a paid checkout.
    /// </summary>
    /// <param name="checkoutId">The checkout id.</param>
    /// <param name="amountMinor">The amount in minor units; above zero.</param>
    /// <param name="refundKey">
    /// The idempotency key of the refund, from <see cref="CoinbaseCommerceRequestIds.ForRefund"/>.
    /// </param>
    /// <param name="alreadyRefundedMinor">What the host has recorded as refunded before this refund.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The id of the refund; the same one on a repeat under the same key.</returns>
    /// <exception cref="CoinbaseCommerceRefusalException">
    /// The checkout is unknown or made in the other mode, the answer is for another checkout, the checkout is not paid,
    /// its amounts cannot be read, a retry cannot be told from a new refund, or the refund was not accepted.
    /// </exception>
    public async Task<string> RefundAsync(
        string checkoutId,
        long amountMinor,
        string refundKey,
        long alreadyRefundedMinor,
        CancellationToken ct)
    {
        var checkout = await _client.GetCheckoutAsync(checkoutId, ct);
        if (checkout is null)
        {
            await _modeCheck.ThrowWhenCheckoutIsInOtherModeAsync(checkoutId, ct);
            throw Refuse(CoinbaseCommerceRefusalKind.CheckoutUnknown, UnknownCheckout);
        }

        if (!checkout.IsFor(checkoutId))
        {
            throw Refuse(CoinbaseCommerceRefusalKind.AnswerForAnotherResource, NotTheCheckout);
        }

        var status = CoinbaseCommerceStatusWords.ParseCheckout(checkout.Status);
        if (!CoinbaseCommerceCheckoutStates.IsRefundable(status))
        {
            throw Refuse(CoinbaseCommerceRefusalKind.NotPaid, NotPaid);
        }

        // The mark is searched before any amount is read: finding it needs no amount, and a refund paid back in USDC
        // can carry none, which must not stop a retry of a refund that already succeeded.
        var reason = CoinbaseCommerceRequestIds.RefundReason(refundKey);
        if (checkout.Refunds.FirstOrDefault(r => IsEarlierRefund(r, reason)) is { Id: { } earlierId })
        {
            return earlierId;
        }

        var refundedMinor = RefundedTotal(checkout);

        // Failing closed: the total says this refund, or one of the same size, was made, and refunding again could pay
        // the payer twice. The difference cannot overflow: both numbers are at least zero.
        if (refundedMinor - alreadyRefundedMinor >= amountMinor)
        {
            throw Refuse(CoinbaseCommerceRefusalKind.RetryAmbiguous, RetryAmbiguous);
        }

        var refund = await _client.RefundCheckoutAsync(checkoutId, amountMinor, _currency, refundKey, reason, ct);
        return AcceptedRefundId(refund, checkoutId);
    }

    /// <summary>
    /// Builds the refusal of a refund with a fixed sentence.
    /// </summary>
    /// <param name="kind">Why the refund is refused.</param>
    /// <param name="reason">The reason, as a short clause with no data in it.</param>
    /// <returns>The exception to throw.</returns>
    private static CoinbaseCommerceRefusalException Refuse(CoinbaseCommerceRefusalKind kind, string reason)
    {
        return new CoinbaseCommerceRefusalException(kind, $"Coinbase Commerce: {reason}.");
    }

    /// <summary>
    /// Tells whether a refund of a checkout is the earlier attempt of the refund being retried: it carries the reason
    /// of this refund and has not failed, and it has an id.
    /// </summary>
    /// <param name="refund">A refund of the checkout.</param>
    /// <param name="reason">The reason of the refund being made.</param>
    /// <returns><see langword="true"/> when the refund is the earlier attempt.</returns>
    private static bool IsEarlierRefund(CoinbaseCommerceRefund refund, string reason)
    {
        return string.Equals(refund.Reason, reason, StringComparison.Ordinal)
            && CoinbaseCommerceIdentifiers.IsWellFormed(refund.Id)
            && CoinbaseCommerceStatusWords.ParseRefund(refund.Status) != CoinbaseCommerceRefundStatus.Failed;
    }

    /// <summary>
    /// Adds up what the refunds of a checkout took back, in the configured currency, see
    /// <see cref="CoinbaseCommerceRefundTotals.TrySum"/>. The checkout itself must have been made in the configured
    /// currency, with an original amount that reads exactly, or its refunds are not in the same unit as the amount of
    /// the new refund.
    /// </summary>
    /// <param name="checkout">The checkout with its refunds.</param>
    /// <returns>The total in minor units; zero or more.</returns>
    /// <exception cref="CoinbaseCommerceRefusalException">
    /// The checkout was made in another currency or has no original amount that reads exactly, or a refund carries no
    /// amount that reads exactly in the currency.
    /// </exception>
    private long RefundedTotal(CoinbaseCommerceCheckout checkout)
    {
        if (!checkout.TryReadOriginalMinor(_currency, out _)
            || !CoinbaseCommerceRefundTotals.TrySum(checkout.Refunds, _currency, out var total))
        {
            throw Refuse(CoinbaseCommerceRefusalKind.AmountsUnreadable, AmountsUnreadable);
        }

        return total;
    }

    /// <summary>
    /// Checks the refund Coinbase made and takes its id.
    /// </summary>
    /// <param name="refund">The refund as Coinbase reports it.</param>
    /// <param name="checkoutId">The checkout id, for the log.</param>
    /// <returns>The id of the refund.</returns>
    /// <exception cref="CoinbaseCommerceRefusalException">
    /// The refund has no usable id, or it is failed or in a state this plugin does not know.
    /// </exception>
    private string AcceptedRefundId(CoinbaseCommerceRefund refund, string checkoutId)
    {
        if (!CoinbaseCommerceIdentifiers.IsWellFormed(refund.Id))
        {
            _logger.LogWarning(
                "Coinbase Commerce refund of checkout {CheckoutId} came back without a usable id",
                checkoutId);
            throw Refuse(CoinbaseCommerceRefusalKind.MissingRefundId, NoRefundId);
        }

        var status = CoinbaseCommerceStatusWords.ParseRefund(refund.Status);
        if (status is not (CoinbaseCommerceRefundStatus.Pending or CoinbaseCommerceRefundStatus.Completed))
        {
            _logger.LogWarning(
                "Coinbase Commerce refund {RefundId} of checkout {CheckoutId} came back as {Status}",
                refund.Id,
                checkoutId,
                status);
            throw Refuse(CoinbaseCommerceRefusalKind.RefundNotAccepted, NotAccepted);
        }

        return refund.Id;
    }
}
