using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Application.Interfaces;

/// <summary>
/// The calls this plugin makes to the Checkouts API. The application layer depends on this port, never on the HTTP
/// client behind it. A call that fails raises one typed exception that names the operation, the kind of failure (a
/// timeout, a transport fault, an unreadable, oversized or misdirected answer, a limit, a fault of the server or a
/// refusal), the HTTP status and a bounded error type, and carries no response body, no credential and no inner
/// exception. The type is not named here because this layer never references the layer that raises it.
/// </summary>
internal interface ICoinbaseCommerceApi
{
    /// <summary>
    /// Creates a checkout for one amount in a fiat currency. Coinbase answers with the checkout id and the address of
    /// the hosted payment page.
    /// </summary>
    /// <param name="instruction">The payment to start.</param>
    /// <param name="currency">The fiat currency the amount is in.</param>
    /// <param name="idempotencyKey">The key that makes a repeat of this call create no second checkout.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The created checkout.</returns>
    /// <remarks>Fails with the typed exception above when Coinbase refuses the call or cannot be reached.</remarks>
    Task<CoinbaseCommerceCheckout> CreateCheckoutAsync(
        PaymentInstruction instruction,
        CoinbaseCommerceCurrency currency,
        string idempotencyKey,
        CancellationToken ct);

    /// <summary>
    /// Reads a checkout with its refunds.
    /// </summary>
    /// <param name="checkoutId">The checkout id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The checkout, or <see langword="null"/> when Coinbase does not know it.</returns>
    /// <remarks>
    /// Fails with the typed exception above when Coinbase refuses the call or cannot be reached; an unknown checkout is
    /// the one answer that is a value, not a failure.
    /// </remarks>
    Task<CoinbaseCommerceCheckout?> GetCheckoutAsync(string checkoutId, CancellationToken ct);

    /// <summary>
    /// Refunds a completed checkout, fully or in part.
    /// </summary>
    /// <param name="checkoutId">The checkout id.</param>
    /// <param name="amountMinor">The amount to refund, in minor units of <paramref name="currency"/>.</param>
    /// <param name="currency">The fiat currency the checkout was created in.</param>
    /// <param name="idempotencyKey">The key that makes a repeat of this call refund once.</param>
    /// <param name="reason">The reason to record with the refund.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The refund Coinbase made.</returns>
    /// <remarks>Fails with the typed exception above when Coinbase refuses the call or cannot be reached.</remarks>
    Task<CoinbaseCommerceRefund> RefundCheckoutAsync(
        string checkoutId,
        long amountMinor,
        CoinbaseCommerceCurrency currency,
        string idempotencyKey,
        string reason,
        CancellationToken ct);

    /// <summary>
    /// Deactivates a checkout that is still open, so it takes no payment any more.
    /// </summary>
    /// <param name="checkoutId">The checkout id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The checkout as Coinbase reports it after the call, or <see langword="null"/> when Coinbase refused to deactivate
    /// it.
    /// </returns>
    /// <remarks>
    /// A refusal is the answer <see langword="null"/>: Coinbase deactivates only an open checkout, and what became of it
    /// is read with a new read. Any other failure is the typed exception above, as for every call, when Coinbase cannot be
    /// reached.
    /// </remarks>
    Task<CoinbaseCommerceCheckout?> DeactivateCheckoutAsync(string checkoutId, CancellationToken ct);

    /// <summary>
    /// Makes one authenticated call that changes nothing, so a rejected key shows up in the answer.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Whether Coinbase accepted the key in the mode of the client, refused it, or could not be asked.
    /// </returns>
    /// <remarks>A refusal and an unreachable Coinbase are answers, not failures, so this call raises none of them.</remarks>
    Task<CoinbaseCommerceKeyCheck> CheckApiKeyAsync(CancellationToken ct);
}
