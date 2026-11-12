using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Dtos;

/// <summary>
/// The answer to a refund request: the checkout as it is now and the refund that was made. Only the refund is read.
/// </summary>
/// <param name="Refund">The refund that was made.</param>
internal sealed record CoinbaseCommerceRefundResultWire(
    [property: JsonPropertyName("refund")] CoinbaseCommerceRefundWire? Refund);
