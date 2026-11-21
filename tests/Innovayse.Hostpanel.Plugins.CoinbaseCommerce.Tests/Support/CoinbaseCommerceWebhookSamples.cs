using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Application;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

/// <summary>
/// Synthetic webhook events, signed the way Coinbase documents, and the call the host would forward for one. The signing
/// is written out here on its own, so a test that passes proves the plugin agrees with the documented scheme and not
/// with itself.
/// </summary>
internal static class CoinbaseCommerceWebhookSamples
{
    /// <summary>
    /// The webhook secret every sample is signed with unless a test says otherwise.
    /// </summary>
    public const string Secret = "whsec_test_secret_value";

    /// <summary>
    /// The moment every sample is signed at.
    /// </summary>
    public static readonly DateTimeOffset SignedAt = new(2026, 11, 21, 12, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// Builds the body of an event about a checkout.
    /// </summary>
    /// <param name="checkoutId">The checkout id the event is about.</param>
    /// <param name="eventType">The event type; the plugin does not read it.</param>
    /// <returns>The JSON text.</returns>
    public static string Event(
        string checkoutId = CoinbaseCommerceSamples.CheckoutId,
        string eventType = "checkout.payment.success")
    {
        return $$"""{"eventType":"{{eventType}}","id":"{{checkoutId}}","status":"COMPLETED","amount":"25.00","currency":"EUR"}""";
    }

    /// <summary>
    /// Signs a body the way Coinbase does: the hexadecimal HMAC SHA-256 of the timestamp, a period and the body.
    /// </summary>
    /// <param name="body">The raw body.</param>
    /// <param name="signedAt">The time the event is signed at.</param>
    /// <param name="secret">The secret of the subscription.</param>
    /// <returns>The value of the signature header, with the fields in the order Coinbase writes them.</returns>
    public static string Sign(string body, DateTimeOffset signedAt, string secret = Secret)
    {
        var timestamp = signedAt.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var digest = Convert.ToHexString(
            HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{timestamp}.{body}")))
            .ToLowerInvariant();
        return $"t={timestamp},v0={digest},h=content-type,v1=ignored";
    }

    /// <summary>
    /// Builds the call the host forwards for a webhook.
    /// </summary>
    /// <param name="body">The raw body.</param>
    /// <param name="signature">The value of the signature header, or <see langword="null"/> to send none.</param>
    /// <param name="host">The host facts the call carries.</param>
    /// <param name="area">The panel the call comes from.</param>
    /// <param name="route">The route the call matched.</param>
    /// <param name="method">The HTTP method of the call.</param>
    /// <returns>The call.</returns>
    public static PluginCall Call(
        string body,
        string? signature,
        IPluginHostApi host,
        PluginArea area = PluginArea.Callback,
        string route = CoinbaseCommerceWebhooks.Route,
        PluginRouteMethod method = PluginRouteMethod.Post)
    {
        var headers = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["Content-Type"] = ["application/json"],
        };
        if (signature is not null)
        {
            // The host's map need not be case-insensitive, so the sample uses a case of its own.
            headers[CoinbaseCommerceWebhookSignature.HeaderName.ToLowerInvariant()] = [signature];
        }

        return new PluginCall
        {
            Area = area,
            Method = method,
            Route = route,
            Language = "en",
            Caller = new PluginCaller { UserRef = "callback" },
            Host = host,
            Store = new FakePluginStore(),
            Headers = headers,
            Body = Encoding.UTF8.GetBytes(body),
            ContentType = "application/json",
        };
    }
}
