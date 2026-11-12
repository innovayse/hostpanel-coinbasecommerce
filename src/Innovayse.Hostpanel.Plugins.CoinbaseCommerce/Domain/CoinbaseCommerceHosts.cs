using System.Diagnostics.CodeAnalysis;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

/// <summary>
/// Knows the hosts of Coinbase, so the plugin never calls or sends a payer to a foreign one.
/// </summary>
internal static class CoinbaseCommerceHosts
{
    /// <summary>
    /// The host of the Checkouts API, the same for the sandbox and for live.
    /// </summary>
    public const string ApiHost = "business.coinbase.com";

    /// <summary>
    /// The one host the hosted payment pages live on, as the documentation example shows it.
    /// </summary>
    public const string PaymentPageHost = "payments.coinbase.com";

    /// <summary>
    /// Gets the https address of the Checkouts API host.
    /// </summary>
    public static Uri ApiBaseAddress => new($"{Uri.UriSchemeHttps}://{ApiHost}");

    /// <summary>
    /// Tells whether an address is a plain <c>https</c> address on the payment page host: no user info and no port
    /// other than the default, so what the payer sees is what the browser opens. The path is not pinned, because the
    /// documentation does not say what the pages of the sandbox look like.
    /// </summary>
    /// <param name="url">The address to check; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when it is an https address on the payment page host.</returns>
    public static bool IsPaymentPageUrl([NotNullWhen(true)] string? url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && uri.IsDefaultPort
            && uri.UserInfo.Length == 0
            && uri.Host.Equals(PaymentPageHost, StringComparison.OrdinalIgnoreCase);
    }
}
