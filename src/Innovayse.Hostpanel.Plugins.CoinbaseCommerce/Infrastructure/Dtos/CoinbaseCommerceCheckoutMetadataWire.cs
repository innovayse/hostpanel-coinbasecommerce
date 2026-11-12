using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Dtos;

/// <summary>
/// The metadata this plugin puts on a checkout, so a checkout can be traced to the order it was made for.
/// </summary>
/// <param name="Reference">The host's order number, unique per payment attempt.</param>
internal sealed record CoinbaseCommerceCheckoutMetadataWire([property: JsonPropertyName("reference")] string Reference);
