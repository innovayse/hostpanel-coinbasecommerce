using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Infrastructure;

/// <summary>
/// The paths of the calls: the sandbox is the same API behind one more segment, and an id can never change a path.
/// </summary>
public sealed class CoinbaseCommerceEndpointsTests
{
    /// <summary>
    /// Live calls the collection path as it is, and the sandbox puts its segment in front.
    /// </summary>
    [Fact]
    public void Checkouts_TheSandboxHasItsOwnSegment()
    {
        Assert.Equal("/api/v1/checkouts", CoinbaseCommerceEndpoints.Checkouts(CoinbaseCommerceMode.Live));
        Assert.Equal("/sandbox/api/v1/checkouts", CoinbaseCommerceEndpoints.Checkouts(CoinbaseCommerceMode.Sandbox));
    }

    /// <summary>
    /// One checkout and its refund hang below the collection of the mode.
    /// </summary>
    [Fact]
    public void CheckoutAndRefund_HangBelowTheCollection()
    {
        Assert.Equal("/api/v1/checkouts/abc", CoinbaseCommerceEndpoints.Checkout(CoinbaseCommerceMode.Live, "abc"));
        Assert.Equal(
            "/sandbox/api/v1/checkouts/abc/refund",
            CoinbaseCommerceEndpoints.Refund(CoinbaseCommerceMode.Sandbox, "abc"));
    }

    /// <summary>
    /// The deactivation of a checkout hangs below the checkout of the mode.
    /// </summary>
    [Fact]
    public void Deactivate_HangsBelowTheCheckout()
    {
        Assert.Equal(
            "/api/v1/checkouts/abc/deactivate", CoinbaseCommerceEndpoints.Deactivate(CoinbaseCommerceMode.Live, "abc"));
        Assert.Equal(
            "/sandbox/api/v1/checkouts/a%2Fb/deactivate",
            CoinbaseCommerceEndpoints.Deactivate(CoinbaseCommerceMode.Sandbox, "a/b"));
    }

    /// <summary>
    /// An id that holds path characters is escaped and cannot change the path.
    /// </summary>
    [Fact]
    public void Checkout_EscapesTheId()
    {
        var path = CoinbaseCommerceEndpoints.Checkout(CoinbaseCommerceMode.Live, "a/../b?c#d");

        Assert.Equal("/api/v1/checkouts/a%2F..%2Fb%3Fc%23d", path);
    }

    /// <summary>
    /// An undefined mode never falls back to live: every path refuses it.
    /// </summary>
    [Fact]
    public void UndefinedMode_IsRefused()
    {
        var undefined = (CoinbaseCommerceMode)0;

        Assert.Throws<ArgumentOutOfRangeException>(() => CoinbaseCommerceEndpoints.Checkouts(undefined));
        Assert.Throws<ArgumentOutOfRangeException>(() => CoinbaseCommerceEndpoints.Checkout(undefined, "abc"));
        Assert.Throws<ArgumentOutOfRangeException>(() => CoinbaseCommerceEndpoints.Refund(undefined, "abc"));
    }
}
