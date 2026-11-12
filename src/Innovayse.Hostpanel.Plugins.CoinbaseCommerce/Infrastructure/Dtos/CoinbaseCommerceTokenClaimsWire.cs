using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Dtos;

/// <summary>
/// The claims of the signed token that authorises one call. The token names the one request it is good for.
/// </summary>
/// <param name="Subject">The name of the API key.</param>
/// <param name="Issuer">The issuer, <c>cdp</c>.</param>
/// <param name="NotBefore">The first second the token is valid, in Unix time.</param>
/// <param name="Expires">The last second the token is valid, in Unix time.</param>
/// <param name="Uri">The request the token is for, as <c>METHOD host/path</c>.</param>
internal sealed record CoinbaseCommerceTokenClaimsWire(
    [property: JsonPropertyName("sub")] string Subject,
    [property: JsonPropertyName("iss")] string Issuer,
    [property: JsonPropertyName("nbf")] long NotBefore,
    [property: JsonPropertyName("exp")] long Expires,
    [property: JsonPropertyName("uri")] string Uri);
