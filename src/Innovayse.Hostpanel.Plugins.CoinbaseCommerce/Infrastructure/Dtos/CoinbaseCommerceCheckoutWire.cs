using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Dtos;

/// <summary>
/// A checkout as the API returns it, on creation and on a read.
/// </summary>
/// <param name="Id">The checkout id; the gateway order id of this plugin.</param>
/// <param name="Url">The hosted payment page the payer is sent to.</param>
/// <param name="Status">The checkout status word, for example <c>COMPLETED</c>.</param>
/// <param name="FiatAmount">
/// The amount the checkout was created with; present for a checkout made in a fiat currency.
/// </param>
/// <param name="FiatCurrency">The fiat currency the checkout was made in; present with the amount.</param>
/// <param name="Refunds">The refunds made on the checkout; absent when there are none.</param>
internal sealed record CoinbaseCommerceCheckoutWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("url")] string? Url = null,
    [property: JsonPropertyName("status")] string? Status = null,
    [property: JsonPropertyName("fiatAmount")] string? FiatAmount = null,
    [property: JsonPropertyName("fiatCurrency")] string? FiatCurrency = null,
    [property: JsonPropertyName("refunds")] IReadOnlyList<CoinbaseCommerceRefundWire?>? Refunds = null)
{
    /// <summary>
    /// Converts the wire checkout into the plugin's own checkout.
    /// </summary>
    /// <returns>The checkout.</returns>
    public CoinbaseCommerceCheckout ToDomain()
    {
        var refunds = (Refunds ?? []).OfType<CoinbaseCommerceRefundWire>().Select(r => r.ToDomain()).ToList();
        return new CoinbaseCommerceCheckout(Id, Url, Status, FiatAmount, FiatCurrency, refunds);
    }
}
