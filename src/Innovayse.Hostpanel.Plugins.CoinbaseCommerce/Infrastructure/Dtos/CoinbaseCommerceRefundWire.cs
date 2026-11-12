using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Dtos;

/// <summary>
/// A refund as the API returns it, on its own and inside a checkout.
/// </summary>
/// <param name="Id">The refund id.</param>
/// <param name="Status">The refund status word, for example <c>PENDING</c>.</param>
/// <param name="Reason">The reason the refund was made with.</param>
/// <param name="FiatAmount">The amount in the fiat currency the refund was asked in.</param>
/// <param name="FiatCurrency">The fiat currency the refund was asked in.</param>
internal sealed record CoinbaseCommerceRefundWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("status")] string? Status = null,
    [property: JsonPropertyName("reason")] string? Reason = null,
    [property: JsonPropertyName("fiatAmount")] string? FiatAmount = null,
    [property: JsonPropertyName("fiatCurrency")] string? FiatCurrency = null)
{
    /// <summary>
    /// Converts the wire refund into the plugin's own refund.
    /// </summary>
    /// <returns>The refund.</returns>
    public CoinbaseCommerceRefund ToDomain()
    {
        return new CoinbaseCommerceRefund(Id, Status, Reason, FiatAmount, FiatCurrency);
    }
}
