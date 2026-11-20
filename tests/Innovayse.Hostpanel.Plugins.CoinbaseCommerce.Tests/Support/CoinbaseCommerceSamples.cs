using System.Text;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

/// <summary>
/// Synthetic Checkouts API answers, the paths they are served on, and the payment and currency the tests start from. No
/// real id, key or payer data appears here.
/// </summary>
internal static class CoinbaseCommerceSamples
{
    /// <summary>
    /// The checkout id every sample uses unless a test says otherwise.
    /// </summary>
    public const string CheckoutId = "68f7a946db0529ea9b6d3a12";

    /// <summary>
    /// A second checkout id, for an answer that is for another checkout.
    /// </summary>
    public const string OtherCheckoutId = "68f7a946db0529ea9b6d3a99";

    /// <summary>
    /// The refund id every sample uses unless a test says otherwise.
    /// </summary>
    public const string RefundId = "68f7a946db0529ea9b6d3b01";

    /// <summary>
    /// The hosted payment page of a checkout, which is on a Coinbase host.
    /// </summary>
    public const string PaymentUrl = "https://payments.coinbase.com/payment-links/pl_01h8441j23abcd1234567890ef";

    /// <summary>
    /// A marker that sits in an error body where a secret or payer data could be, to prove it is dropped.
    /// </summary>
    public const string LeakMarker = "leaky_detail_marker";

    /// <summary>
    /// The currency the payments and the requests of the tests are made in.
    /// </summary>
    public static readonly CoinbaseCommerceCurrency Euro = new("EUR", "978", 2);

    /// <summary>
    /// The payment every test starts unless it needs another: 25.00 euros, in the currency of the harness.
    /// </summary>
    public static readonly PaymentInstruction Instruction = new(
        "INV-1001-1",
        2500,
        "https://billing.example.test/return",
        "Invoice 1001",
        "en");

    /// <summary>
    /// The path the checkouts are created at.
    /// </summary>
    /// <param name="sandbox"><see langword="true"/> for the sandbox, <see langword="false"/> for live.</param>
    /// <returns>The path.</returns>
    public static string CheckoutsPath(bool sandbox = true)
    {
        return sandbox ? "/sandbox/api/v1/checkouts" : "/api/v1/checkouts";
    }

    /// <summary>
    /// Gets the path of one checkout.
    /// </summary>
    /// <param name="id">The checkout id.</param>
    /// <param name="sandbox"><see langword="true"/> for the sandbox, <see langword="false"/> for live.</param>
    /// <returns>The path.</returns>
    public static string CheckoutPath(string id = CheckoutId, bool sandbox = true)
    {
        return $"{CheckoutsPath(sandbox)}/{id}";
    }

    /// <summary>
    /// Gets the path that deactivates one checkout.
    /// </summary>
    /// <param name="id">The checkout id.</param>
    /// <param name="sandbox"><see langword="true"/> for the sandbox, <see langword="false"/> for live.</param>
    /// <returns>The path.</returns>
    public static string DeactivatePath(string id = CheckoutId, bool sandbox = true)
    {
        return $"{CheckoutPath(id, sandbox)}/deactivate";
    }

    /// <summary>
    /// Gets the path that refunds one checkout.
    /// </summary>
    /// <param name="id">The checkout id.</param>
    /// <param name="sandbox"><see langword="true"/> for the sandbox, <see langword="false"/> for live.</param>
    /// <returns>The path.</returns>
    public static string RefundPath(string id = CheckoutId, bool sandbox = true)
    {
        return $"{CheckoutPath(id, sandbox)}/refund";
    }

    /// <summary>
    /// Builds the answer of a checkout create or read.
    /// </summary>
    /// <param name="status">The checkout status word.</param>
    /// <param name="fiatAmount">The original amount as text; <see langword="null"/> leaves it out.</param>
    /// <param name="fiatCurrency">The original currency; <see langword="null"/> leaves it out.</param>
    /// <param name="id">The checkout id the answer carries; <see langword="null"/> leaves it out.</param>
    /// <param name="url">The payment page; <see langword="null"/> leaves it out.</param>
    /// <param name="refunds">The refunds, each from <see cref="Refund"/> or the text <c>null</c>.</param>
    /// <returns>The JSON body.</returns>
    public static string Checkout(
        string status,
        string? fiatAmount = "25.00",
        string? fiatCurrency = "EUR",
        string? id = CheckoutId,
        string? url = PaymentUrl,
        params string[] refunds)
    {
        var members = new StringBuilder($"\"status\": \"{status}\", \"amount\": \"27.50\", \"currency\": \"USDC\"");
        if (id is not null)
        {
            members.Append($", \"id\": \"{id}\"");
        }

        if (url is not null)
        {
            members.Append($", \"url\": \"{url}\"");
        }

        if (fiatAmount is not null)
        {
            members.Append($", \"fiatAmount\": \"{fiatAmount}\"");
        }

        if (fiatCurrency is not null)
        {
            members.Append($", \"fiatCurrency\": \"{fiatCurrency}\"");
        }

        if (refunds.Length > 0)
        {
            members.Append($", \"refunds\": [{string.Join(", ", refunds)}]");
        }

        return $"{{ {members} }}";
    }

    /// <summary>
    /// Builds one refund.
    /// </summary>
    /// <param name="id">The refund id; <see langword="null"/> leaves it out.</param>
    /// <param name="status">The refund status word.</param>
    /// <param name="reason">The reason; <see langword="null"/> leaves it out.</param>
    /// <param name="fiatAmount">The refund amount as text; <see langword="null"/> leaves it out.</param>
    /// <param name="fiatCurrency">The refund currency; <see langword="null"/> leaves it out.</param>
    /// <returns>The JSON object.</returns>
    public static string Refund(
        string? id = RefundId,
        string status = "PENDING",
        string? reason = null,
        string? fiatAmount = "5.00",
        string? fiatCurrency = "EUR")
    {
        var members = new StringBuilder($"\"status\": \"{status}\", \"currency\": \"USDC\"");
        if (id is not null)
        {
            members.Append($", \"id\": \"{id}\"");
        }

        if (reason is not null)
        {
            members.Append($", \"reason\": \"{reason}\"");
        }

        if (fiatAmount is not null)
        {
            members.Append($", \"fiatAmount\": \"{fiatAmount}\"");
        }

        if (fiatCurrency is not null)
        {
            members.Append($", \"fiatCurrency\": \"{fiatCurrency}\"");
        }

        return $"{{ {members} }}";
    }

    /// <summary>
    /// Builds the answer of a refund request: the checkout as it is now and the refund that was made.
    /// </summary>
    /// <param name="refund">The refund, from <see cref="Refund"/>, or <see langword="null"/> to leave it out.</param>
    /// <returns>The JSON body.</returns>
    public static string RefundResult(string? refund)
    {
        var checkout = Checkout("PARTIALLY_REFUNDED");
        var refundMember = refund is null ? string.Empty : $", \"refund\": {refund}";
        return $"{{ \"checkout\": {checkout}{refundMember} }}";
    }

    /// <summary>
    /// Builds an error body whose message and correlation id carry a marker, so a test can prove that nothing but the
    /// documented error type is ever reported.
    /// </summary>
    /// <param name="errorType">The error type.</param>
    /// <returns>The JSON body.</returns>
    public static string Error(string errorType = "invalid_request")
    {
        return $"{{ \"errorType\": \"{errorType}\", \"errorMessage\": \"{LeakMarker}\", "
            + "\"correlationId\": \"41deb8d59a9dc9a7-IAD\" }";
    }

    /// <summary>
    /// Pads a JSON body with trailing white space to an exact length in bytes.
    /// </summary>
    /// <param name="json">The body; ASCII only, so that its length in characters is its length in bytes.</param>
    /// <param name="length">The length to reach; not shorter than the body.</param>
    /// <returns>The padded body, which is still the same JSON.</returns>
    public static string PadTo(string json, int length)
    {
        return json + new string(' ', length - json.Length);
    }
}
