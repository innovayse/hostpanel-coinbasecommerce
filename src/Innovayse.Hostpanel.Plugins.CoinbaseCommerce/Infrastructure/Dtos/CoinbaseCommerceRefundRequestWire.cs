using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Dtos;

/// <summary>
/// The body that refunds a checkout.
/// </summary>
/// <param name="Amount">The amount to refund as decimal text with at most two decimals.</param>
/// <param name="Currency">The alphabetic fiat currency code the amount is in.</param>
/// <param name="Reason">The reason to record; it carries the key of the refund so a retry can find it.</param>
internal sealed record CoinbaseCommerceRefundRequestWire(
    [property: JsonPropertyName("amount")] string Amount,
    [property: JsonPropertyName("currency")] string Currency,
    [property: JsonPropertyName("reason")] string Reason);
