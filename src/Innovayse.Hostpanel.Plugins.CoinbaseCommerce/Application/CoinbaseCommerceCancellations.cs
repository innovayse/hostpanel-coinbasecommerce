using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Application;

/// <summary>
/// Cancels a checkout that nobody has paid, by deactivating it at Coinbase, safe to repeat. It reads the checkout first
/// and deactivates only an open one, so asking again for a checkout that is already deactivated, expired or failed
/// changes nothing and answers "already cancelled", and a checkout that is being paid or was paid is never touched and
/// answers "not cancellable". A checkout that Coinbase does not know in the mode of the plugin but knows in the other
/// one is refused as a mode mismatch, like a status read; one it knows in neither cannot be paid any more, so it is
/// answered as already cancelled.
/// </summary>
internal sealed class CoinbaseCommerceCancellations
{
    /// <summary>
    /// The reason given when the answer is not for the checkout asked for.
    /// </summary>
    private const string NotTheCheckout = "the answer is not for the checkout that was asked for";

    /// <summary>
    /// The client to ask with.
    /// </summary>
    private readonly ICoinbaseCommerceApi _client;

    /// <summary>
    /// Tells a checkout that never existed from one made in the other environment.
    /// </summary>
    private readonly CoinbaseCommerceModeCheck _modeCheck;

    /// <summary>
    /// Logger for the warning written when a checkout has a status this plugin does not know.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes the cancellations.
    /// </summary>
    /// <param name="client">The client to ask with.</param>
    /// <param name="modeCheck">Tells a checkout that never existed from one made in the other environment.</param>
    /// <param name="logger">Logger for the warning written when a checkout has a status this plugin does not know.</param>
    public CoinbaseCommerceCancellations(
        ICoinbaseCommerceApi client,
        CoinbaseCommerceModeCheck modeCheck,
        ILogger logger)
    {
        _client = client;
        _modeCheck = modeCheck;
        _logger = logger;
    }

    /// <summary>
    /// Cancels a checkout.
    /// </summary>
    /// <param name="checkoutId">The checkout id the host asked about.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How the cancellation ended, with the checkout id as the reference when it was cancelled now.</returns>
    /// <remarks>
    /// Coinbase refusing a call or not being reachable fails with the typed exception of the port.
    /// </remarks>
    /// <exception cref="CoinbaseCommerceRefusalException">
    /// The answer is for another checkout, the checkout is unknown here but exists in the other mode, or the checkout
    /// is still open after Coinbase was asked to deactivate it.
    /// </exception>
    public async Task<PaymentCancelResult> CancelAsync(string checkoutId, CancellationToken ct)
    {
        var checkout = await _client.GetCheckoutAsync(checkoutId, ct);
        if (checkout is null)
        {
            await _modeCheck.ThrowWhenCheckoutIsInOtherModeAsync(checkoutId, ct);

            // Coinbase has no such checkout, so nobody can pay it: the same end as a deactivated one.
            return new PaymentCancelResult(PaymentCancelOutcome.AlreadyCancelled, null);
        }

        RequireAnswerFor(checkout, checkoutId);
        var status = CoinbaseCommerceStatusWords.ParseCheckout(checkout.Status);
        if (OutcomeOf(status) is { } settled)
        {
            return new PaymentCancelResult(settled, null);
        }

        var deactivated = await _client.DeactivateCheckoutAsync(checkoutId, ct);
        if (deactivated is not null)
        {
            RequireAnswerFor(deactivated, checkoutId);
            return Result(checkoutId, CoinbaseCommerceStatusWords.ParseCheckout(deactivated.Status));
        }

        // Coinbase deactivates only an open checkout, so a refusal is most likely a payment that began meanwhile. The
        // checkout is read again to tell that from a refusal for another reason, which is refused here.
        var current = await _client.GetCheckoutAsync(checkoutId, ct);
        if (current is null)
        {
            throw NotCancelled();
        }

        RequireAnswerFor(current, checkoutId);
        var outcome = OutcomeOf(CoinbaseCommerceStatusWords.ParseCheckout(current.Status)) ?? throw NotCancelled();
        return new PaymentCancelResult(outcome, null);
    }

    /// <summary>
    /// Refuses an answer that is for another checkout than the one asked about, whatever it says.
    /// </summary>
    /// <param name="checkout">The checkout as Coinbase reports it.</param>
    /// <param name="checkoutId">The checkout id that was asked about.</param>
    /// <exception cref="CoinbaseCommerceRefusalException">The answer names another checkout.</exception>
    private static void RequireAnswerFor(CoinbaseCommerceCheckout checkout, string checkoutId)
    {
        if (!checkout.IsFor(checkoutId))
        {
            throw new CoinbaseCommerceRefusalException(
                CoinbaseCommerceRefusalKind.AnswerForAnotherResource,
                $"Coinbase Commerce: {NotTheCheckout}.");
        }
    }

    /// <summary>
    /// Tells how a checkout that is not open ends a cancellation. A checkout that takes no payment any more is already
    /// cancelled for the host's purpose, and one that is being paid, was paid or has a status this plugin does not know
    /// is not cancelled, so it is never reported as such.
    /// </summary>
    /// <param name="status">The status of the checkout.</param>
    /// <returns>The outcome, or <see langword="null"/> for an open checkout, which still has to be deactivated.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The status is a member this method does not handle.</exception>
    private static PaymentCancelOutcome? OutcomeOf(CoinbaseCommerceCheckoutStatus status)
    {
        return status switch
        {
            CoinbaseCommerceCheckoutStatus.Active => null,
            CoinbaseCommerceCheckoutStatus.Deactivated
                or CoinbaseCommerceCheckoutStatus.Expired
                or CoinbaseCommerceCheckoutStatus.Failed => PaymentCancelOutcome.AlreadyCancelled,
            CoinbaseCommerceCheckoutStatus.Processing
                or CoinbaseCommerceCheckoutStatus.Completed
                or CoinbaseCommerceCheckoutStatus.Refunded
                or CoinbaseCommerceCheckoutStatus.PartiallyRefunded
                or CoinbaseCommerceCheckoutStatus.Unknown => PaymentCancelOutcome.NotCancellable,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "The checkout status is not handled."),
        };
    }

    /// <summary>
    /// Builds the result of a deactivation from the status Coinbase reports after it.
    /// </summary>
    /// <param name="checkoutId">The checkout id.</param>
    /// <param name="status">The status Coinbase reports after the call.</param>
    /// <returns>Cancelled for a deactivated checkout, otherwise the outcome of the status it moved to.</returns>
    /// <exception cref="CoinbaseCommerceRefusalException">The checkout is still open after the call.</exception>
    private PaymentCancelResult Result(string checkoutId, CoinbaseCommerceCheckoutStatus status)
    {
        if (status == CoinbaseCommerceCheckoutStatus.Deactivated)
        {
            return new PaymentCancelResult(PaymentCancelOutcome.Cancelled, checkoutId);
        }

        if (status == CoinbaseCommerceCheckoutStatus.Unknown)
        {
            _logger.LogWarning(
                "Coinbase Commerce checkout {CheckoutId} has a status this plugin does not know after it was "
                + "deactivated, so it is reported as not cancellable",
                checkoutId);
        }

        return OutcomeOf(status) is { } outcome
            ? new PaymentCancelResult(outcome, null)
            : throw NotCancelled();
    }

    /// <summary>
    /// Builds the refusal for a checkout that is still open although the plugin tried to deactivate it.
    /// </summary>
    /// <returns>The exception to throw.</returns>
    private static CoinbaseCommerceRefusalException NotCancelled()
    {
        return new CoinbaseCommerceRefusalException(
            CoinbaseCommerceRefusalKind.NotCancelled,
            "Coinbase Commerce: the checkout is still open although it was asked to be deactivated.");
    }
}
