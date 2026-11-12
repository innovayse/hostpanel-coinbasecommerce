using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Domain;

/// <summary>
/// The hosts of Coinbase: the API host the plugin calls and the addresses a payer may be sent to.
/// </summary>
public sealed class CoinbaseCommerceHostsTests
{
    /// <summary>
    /// The API is called over https on the one host, for the sandbox and for live alike.
    /// </summary>
    [Fact]
    public void ApiBaseAddress_IsTheHttpsAddressOfTheApiHost()
    {
        var address = CoinbaseCommerceHosts.ApiBaseAddress;

        Assert.Equal("https", address.Scheme);
        Assert.Equal("business.coinbase.com", address.Host);
        Assert.Equal(CoinbaseCommerceHosts.ApiHost, address.Host);
    }

    /// <summary>
    /// An https address on the payment page host, on the default port and with no user info, may be handed to the
    /// payer; the host is matched without regard to case.
    /// </summary>
    /// <param name="url">The address.</param>
    [Theory]
    [InlineData("https://payments.coinbase.com/payment-links/pl_01h8441j23abcd1234567890ef")]
    [InlineData("https://PAYMENTS.COINBASE.COM/payment-links/ABC")]
    [InlineData("https://payments.coinbase.com:443/x")]
    public void TryReadPaymentPage_AnAddressOnThePaymentPageHost_IsAccepted(string url)
    {
        Assert.True(CoinbaseCommerceHosts.TryReadPaymentPage(url, out var page));
        Assert.NotNull(page);
        Assert.Equal(new Uri(url).AbsoluteUri, page.AbsoluteUri);
    }

    /// <summary>
    /// Another host, another Coinbase host, a look-alike, plain http, user info that hides the real host, another port,
    /// a relative address and nothing at all are never handed to the payer.
    /// </summary>
    /// <param name="url">The address.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/payment-links/pl_1")]
    [InlineData("https://coinbase.com/pay")]
    [InlineData("https://commerce.coinbase.com/charges/ABC")]
    [InlineData("https://sandbox.payments.coinbase.com/pay")]
    [InlineData("https://evil.example.test/payments.coinbase.com")]
    [InlineData("https://coinbase.com.evil.example.test/pay")]
    [InlineData("https://evilcoinbase.com/pay")]
    [InlineData("https://payments.coinbase.com@evil.example.test/pay")]
    [InlineData("https://user:secret@payments.coinbase.com/pay")]
    [InlineData("https://payments.coinbase.com:8443/pay")]
    [InlineData("http://payments.coinbase.com/pay")]
    [InlineData("javascript:alert(1)")]
    public void TryReadPaymentPage_AnythingElse_IsRefused(string? url)
    {
        Assert.False(CoinbaseCommerceHosts.TryReadPaymentPage(url, out var page));
        Assert.Null(page);
    }
}
