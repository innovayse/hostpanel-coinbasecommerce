using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Dtos;

/// <summary>
/// The header of the signed token that authorises one call.
/// </summary>
/// <param name="Algorithm">The signature algorithm, <c>ES256</c>.</param>
/// <param name="KeyName">The name of the API key that signed the token.</param>
/// <param name="Nonce">A random value that makes every token different.</param>
/// <param name="Type">The token type, <c>JWT</c>.</param>
internal sealed record CoinbaseCommerceTokenHeaderWire(
    [property: JsonPropertyName("alg")] string Algorithm,
    [property: JsonPropertyName("kid")] string KeyName,
    [property: JsonPropertyName("nonce")] string Nonce,
    [property: JsonPropertyName("typ")] string Type);
