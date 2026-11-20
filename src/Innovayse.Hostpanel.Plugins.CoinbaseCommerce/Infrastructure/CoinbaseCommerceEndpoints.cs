using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure;

/// <summary>
/// The Checkouts API paths this plugin calls, below the API host. The sandbox is the same API behind one more path
/// segment.
/// </summary>
internal static class CoinbaseCommerceEndpoints
{
    /// <summary>
    /// The path prefix of the sandbox environment.
    /// </summary>
    private const string SandboxPrefix = "/sandbox";

    /// <summary>
    /// The path of the checkouts collection of the live environment.
    /// </summary>
    private const string CheckoutsPath = "/api/v1/checkouts";

    /// <summary>
    /// The last path segment of the refund of a checkout.
    /// </summary>
    private const string RefundSegment = "refund";

    /// <summary>
    /// The last path segment of the deactivation of a checkout.
    /// </summary>
    private const string DeactivateSegment = "deactivate";

    /// <summary>
    /// Gets the path of the checkouts collection: create one with a POST.
    /// </summary>
    /// <param name="mode">The environment.</param>
    /// <returns>The path.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static string Checkouts(CoinbaseCommerceMode mode)
    {
        return mode switch
        {
            CoinbaseCommerceMode.Sandbox => SandboxPrefix + CheckoutsPath,
            CoinbaseCommerceMode.Live => CheckoutsPath,
            _ => throw CoinbaseCommerceModes.Undefined(mode),
        };
    }

    /// <summary>
    /// Gets the path of one checkout.
    /// </summary>
    /// <param name="mode">The environment.</param>
    /// <param name="checkoutId">The checkout id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static string Checkout(CoinbaseCommerceMode mode, string checkoutId)
    {
        return $"{Checkouts(mode)}/{Uri.EscapeDataString(checkoutId)}";
    }

    /// <summary>
    /// Gets the path that refunds one checkout.
    /// </summary>
    /// <param name="mode">The environment.</param>
    /// <param name="checkoutId">The checkout id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static string Refund(CoinbaseCommerceMode mode, string checkoutId)
    {
        return $"{Checkout(mode, checkoutId)}/{RefundSegment}";
    }

    /// <summary>
    /// Gets the path that deactivates one checkout.
    /// </summary>
    /// <param name="mode">The environment.</param>
    /// <param name="checkoutId">The checkout id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static string Deactivate(CoinbaseCommerceMode mode, string checkoutId)
    {
        return $"{Checkout(mode, checkoutId)}/{DeactivateSegment}";
    }
}
