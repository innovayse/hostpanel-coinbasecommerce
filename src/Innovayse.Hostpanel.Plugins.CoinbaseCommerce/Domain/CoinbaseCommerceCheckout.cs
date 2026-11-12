namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

/// <summary>
/// A checkout as Coinbase reports it, on creation and on a read. Every text is exactly what Coinbase wrote and is read
/// into a typed value only where it is used.
/// </summary>
/// <param name="Id">The checkout id; the gateway order id of this plugin.</param>
/// <param name="Url">The hosted payment page the payer is sent to.</param>
/// <param name="Status">The checkout status word, for example <c>COMPLETED</c>.</param>
/// <param name="FiatAmount">The amount the checkout was created with, as decimal text.</param>
/// <param name="FiatCurrency">The fiat currency the checkout was created in.</param>
/// <param name="Refunds">The refunds made on the checkout; empty when there are none.</param>
internal sealed record CoinbaseCommerceCheckout(
    string? Id,
    string? Url,
    string? Status,
    string? FiatAmount,
    string? FiatCurrency,
    IReadOnlyList<CoinbaseCommerceRefund> Refunds)
{
    /// <summary>
    /// Tells whether this answer is for the checkout that was asked about. An answer for another checkout is never
    /// believed, whatever it says.
    /// </summary>
    /// <param name="requestedId">The checkout id that was asked about.</param>
    /// <returns><see langword="true"/> when the answer names exactly that id.</returns>
    public bool IsFor(string requestedId)
    {
        return string.Equals(Id, requestedId, StringComparison.Ordinal);
    }
}
