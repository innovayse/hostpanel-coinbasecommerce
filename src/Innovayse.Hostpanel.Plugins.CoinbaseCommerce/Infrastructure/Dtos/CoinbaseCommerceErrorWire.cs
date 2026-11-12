using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Dtos;

/// <summary>
/// The error body of a failed call. Coinbase also writes a message, a correlation id and a link; they are deliberately
/// not read, because they can repeat what was sent.
/// </summary>
/// <param name="ErrorType">The error type, for example <c>invalid_request</c>.</param>
internal sealed record CoinbaseCommerceErrorWire([property: JsonPropertyName("errorType")] string? ErrorType);
