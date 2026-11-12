namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

/// <summary>
/// A refund of a checkout as Coinbase reports it. Every text is exactly what Coinbase wrote and is read into a typed
/// value only where it is used.
/// </summary>
/// <param name="Id">The refund id; the reference this plugin gives the host for the refund.</param>
/// <param name="Status">The refund status word, for example <c>PENDING</c>.</param>
/// <param name="Reason">The reason the refund was made with.</param>
/// <param name="FiatAmount">The amount in the fiat currency the refund was asked in, as decimal text.</param>
/// <param name="FiatCurrency">The fiat currency the refund was asked in.</param>
internal sealed record CoinbaseCommerceRefund(
    string? Id,
    string? Status,
    string? Reason,
    string? FiatAmount,
    string? FiatCurrency);
