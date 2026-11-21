using System.Net;
using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Application;

/// <summary>
/// Answers the webhook of a Coinbase subscription. A webhook is a hint, never proof: a body whose signature checks out
/// only asks the host to read the checkout now, and the status the host records is the one the plugin reads from
/// Coinbase itself. A webhook never marks anything paid and never carries a status the plugin believes. Neither the
/// secret, the signature nor the body is ever logged.
/// </summary>
internal sealed class CoinbaseCommerceWebhooks
{
    /// <summary>
    /// The callback route the webhook is delivered to, as <c>plugin.json</c> declares it.
    /// </summary>
    public const string Route = "/webhook";

    /// <summary>
    /// The largest body that is read, in bytes. A Coinbase event is a few kilobytes, so a larger body is refused before
    /// any work is done on it.
    /// </summary>
    public const int MaxBodyBytes = 64 * 1024;

    /// <summary>
    /// The media type of every answer: Coinbase reads only the status.
    /// </summary>
    private const string TextPlain = "text/plain; charset=utf-8";

    /// <summary>
    /// The body of the answer to a webhook that was verified, whether or not it was acted on.
    /// </summary>
    private const string Acknowledged = "ok";

    /// <summary>
    /// The body of the answer to a webhook that cannot be trusted; it names nothing about why.
    /// </summary>
    private const string Refused = "Invalid signature";

    /// <summary>
    /// The body of the answer given while the plugin has no webhook secret and so can verify nothing.
    /// </summary>
    private const string NotConfigured = "Webhook secret is not configured";

    /// <summary>
    /// The body of the answer to a body over <see cref="MaxBodyBytes"/>.
    /// </summary>
    private const string TooLarge = "Body too large";

    /// <summary>
    /// The error code of the problem answered for a call that is not the declared callback route.
    /// </summary>
    private const string RouteNotFoundCode = "route_not_found";

    /// <summary>
    /// Structured logger.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// The clock the age of a signed event is counted on.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes the handler.
    /// </summary>
    /// <param name="logger">Structured logger.</param>
    /// <param name="time">The clock the age of a signed event is counted on.</param>
    public CoinbaseCommerceWebhooks(ILogger logger, TimeProvider time)
    {
        _logger = logger;
        _time = time;
    }

    /// <summary>
    /// Answers one call. Only the declared webhook route is answered. The body must fit the limit and its signature must
    /// check out against the webhook secret (a missing secret or a bad signature is refused with 403), and then the id
    /// of the checkout must have the shape Coinbase writes. The checkout is then handed to the host to read when the host
    /// offers that (<see cref="IPluginHostPaymentApi"/>). A verified webhook the plugin does not act on is acknowledged
    /// with 200 all the same, because a non 2xx answer only makes Coinbase send it again.
    /// </summary>
    /// <param name="call">The call the host forwarded.</param>
    /// <param name="secret">The webhook secret that is saved, or <see langword="null"/> when there is none.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The reply.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="call"/> is <see langword="null"/>.</exception>
    public async Task<PluginReply> HandleAsync(PluginCall call, string? secret, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);

        if (call.Area != PluginArea.Callback || call.Method != PluginRouteMethod.Post || call.Route != Route)
        {
            // The host only forwards declared callback routes; this guards a call made some other way.
            return PluginReply.Problem((int)HttpStatusCode.NotFound, RouteNotFoundCode);
        }

        if (string.IsNullOrEmpty(secret))
        {
            _logger.LogWarning("A Coinbase webhook arrived but no webhook secret is set, so it cannot be verified");
            return Text(HttpStatusCode.Forbidden, NotConfigured);
        }

        if (call.Body.Length > MaxBodyBytes)
        {
            _logger.LogWarning("A Coinbase webhook body over the size limit was ignored");
            return Text(HttpStatusCode.RequestEntityTooLarge, TooLarge);
        }

        var signature = HeaderValue(call.Headers, CoinbaseCommerceWebhookSignature.HeaderName);
        if (!CoinbaseCommerceWebhookSignature.IsAuthentic(secret, signature, call.Body.Span, _time.GetUtcNow()))
        {
            _logger.LogWarning("A Coinbase webhook failed signature verification and was ignored");
            return Text(HttpStatusCode.Forbidden, Refused);
        }

        if (!CoinbaseCommerceWebhookPayloads.TryReadCheckoutId(call.Body, out var checkoutId))
        {
            _logger.LogWarning("A verified Coinbase webhook did not name a checkout and was dropped");
            return Text(HttpStatusCode.OK, Acknowledged);
        }

        if (call.Host is IPluginHostPaymentApi host)
        {
            await host.RequestOrderReadAsync(checkoutId, ct);
        }
        else
        {
            _logger.LogInformation(
                "A Coinbase webhook for checkout {CheckoutId} was verified, but the host cannot be asked to read it "
                + "now; it settles on the host's own schedule",
                checkoutId);
        }

        return Text(HttpStatusCode.OK, Acknowledged);
    }

    /// <summary>
    /// Builds a plain text answer.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="body">The text.</param>
    /// <returns>The reply.</returns>
    private static PluginReply Text(HttpStatusCode status, string body)
    {
        return PluginReply.Raw((int)status, Encoding.UTF8.GetBytes(body), TextPlain);
    }

    /// <summary>
    /// Finds the first value of a forwarded header, matching its name without regard to case.
    /// </summary>
    /// <param name="headers">The headers the host forwarded.</param>
    /// <param name="name">The header name.</param>
    /// <returns>The first value, or <see langword="null"/> when the header was not sent.</returns>
    private static string? HeaderValue(IReadOnlyDictionary<string, IReadOnlyList<string>> headers, string name)
    {
        foreach (var (key, values) in headers)
        {
            if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase) && values.Count > 0)
            {
                return values[0];
            }
        }

        return null;
    }
}
