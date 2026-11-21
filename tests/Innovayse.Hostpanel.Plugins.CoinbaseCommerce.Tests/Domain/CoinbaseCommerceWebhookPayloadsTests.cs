using System.Text;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Domain;

/// <summary>
/// Which checkout a webhook body is about: only a top level <c>id</c> of the shape Coinbase writes is taken.
/// </summary>
public sealed class CoinbaseCommerceWebhookPayloadsTests
{
    /// <summary>
    /// Reads the checkout id of a body given as text.
    /// </summary>
    /// <param name="body">The body.</param>
    /// <param name="checkoutId">The checkout id that was read.</param>
    /// <returns>Whether an id was read.</returns>
    private static bool Read(string body, out string? checkoutId)
    {
        return CoinbaseCommerceWebhookPayloads.TryReadCheckoutId(Encoding.UTF8.GetBytes(body), out checkoutId);
    }

    /// <summary>
    /// The id at the top level of an event is the checkout id, whatever the event type is.
    /// </summary>
    /// <param name="eventType">The event type.</param>
    [Theory]
    [InlineData("checkout.payment.success")]
    [InlineData("checkout.payment.failed")]
    [InlineData("checkout.payment.expired")]
    [InlineData("checkout.refund.success")]
    [InlineData("checkout.refund.failed")]
    public void TryReadCheckoutId_AnEvent_YieldsTheCheckoutId(string eventType)
    {
        var read = Read(CoinbaseCommerceWebhookSamples.Event(eventType: eventType), out var checkoutId);

        Assert.True(read);
        Assert.Equal(CoinbaseCommerceSamples.CheckoutId, checkoutId);
    }

    /// <summary>
    /// A refund of the event has an id of its own that is never taken for the checkout.
    /// </summary>
    [Fact]
    public void TryReadCheckoutId_ARefundInsideTheEvent_IsNotTheCheckout()
    {
        var body = $$"""{"id":"{{CoinbaseCommerceSamples.CheckoutId}}","refunds":[{"id":"{{CoinbaseCommerceSamples.RefundId}}"}]}""";

        Assert.True(Read(body, out var checkoutId));
        Assert.Equal(CoinbaseCommerceSamples.CheckoutId, checkoutId);
    }

    /// <summary>
    /// A body that is not an object with a well formed text id names no checkout.
    /// </summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("\"68f7a946db0529ea9b6d3a12\"")]
    [InlineData("{}")]
    [InlineData("{\"id\":null}")]
    [InlineData("{\"id\":12}")]
    [InlineData("{\"id\":\"short\"}")]
    [InlineData("{\"id\":\"68F7A946DB0529EA9B6D3A12\"}")]
    [InlineData("{\"id\":\"../../68f7a946db0529ea9b\"}")]
    [InlineData("{\"data\":{\"id\":\"68f7a946db0529ea9b6d3a12\"}}")]
    public void TryReadCheckoutId_AnythingElse_NamesNoCheckout(string body)
    {
        var read = Read(body, out var checkoutId);

        Assert.False(read);
        Assert.Null(checkoutId);
    }
}
