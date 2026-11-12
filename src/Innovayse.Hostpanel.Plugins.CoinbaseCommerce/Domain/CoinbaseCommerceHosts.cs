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
    /// The registrable domain every hosted payment page lives under.
    /// </summary>
    private const string Domain = "coinbase.com";

    /// <summary>
    /// The suffix every subdomain of the registrable domain ends with.
    /// </summary>
    private const string SubdomainSuffix = "." + Domain;

    /// <summary>
    /// Gets the https address of the Checkouts API host.
    /// </summary>
    public static Uri ApiBaseAddress => new($"{Uri.UriSchemeHttps}://{ApiHost}");

    /// <summary>
    /// Tells whether an address is a plain <c>https</c> address on <c>coinbase.com</c> or one of its subdomains: no
    /// user info and no port other than the default, so what the payer sees is what the browser opens.
    /// </summary>
    /// <param name="url">The address to check; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when it is a Coinbase https address.</returns>
    public static bool IsCoinbaseHttpsUrl([NotNullWhen(true)] string? url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && uri.IsDefaultPort
            && uri.UserInfo.Length == 0
            && (uri.Host.Equals(Domain, StringComparison.OrdinalIgnoreCase)
                || uri.Host.EndsWith(SubdomainSuffix, StringComparison.OrdinalIgnoreCase));
    }
}
