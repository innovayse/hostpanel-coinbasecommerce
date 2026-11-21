using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

/// <summary>
/// Reads what a verified webhook body says about which checkout it is about. The event type, the status and every other
/// member are left out on purpose, because the plugin never decides a status from a webhook: it only asks the host to
/// read the checkout again.
/// </summary>
internal static class CoinbaseCommerceWebhookPayloads
{
    /// <summary>
    /// The member of the body that holds the checkout id, at the top level of every event.
    /// </summary>
    private const string CheckoutIdMember = "id";

    /// <summary>
    /// Reads the checkout id out of a webhook body.
    /// </summary>
    /// <param name="body">The raw body.</param>
    /// <param name="checkoutId">The checkout id, set only when the method answers <see langword="true"/>.</param>
    /// <returns>
    /// <see langword="true"/> when the body is a JSON object whose top level <c>id</c> is text of the shape Coinbase
    /// writes for a checkout id; <see langword="false"/> for anything else, including a body that is not JSON.
    /// </returns>
    public static bool TryReadCheckoutId(ReadOnlyMemory<byte> body, [NotNullWhen(true)] out string? checkoutId)
    {
        checkoutId = null;
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty(CheckoutIdMember, out var member)
                && member.ValueKind == JsonValueKind.String
                && member.GetString() is { } text
                && CoinbaseCommerceIdentifiers.IsWellFormed(text))
            {
                checkoutId = text;
                return true;
            }
        }
        catch (JsonException)
        {
            // Not JSON: nothing the plugin can tie to a checkout.
            return false;
        }

        return false;
    }
}
