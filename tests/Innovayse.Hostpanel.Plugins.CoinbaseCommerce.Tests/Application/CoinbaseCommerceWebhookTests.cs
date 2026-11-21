using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Application;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Application;

/// <summary>
/// The webhook of a Coinbase subscription: a verified one only asks the host to read the checkout, and an unverified
/// one is refused. No webhook ever reaches Coinbase or changes a status.
/// </summary>
public sealed class CoinbaseCommerceWebhookTests
{
    /// <summary>
    /// The status of an acknowledged webhook.
    /// </summary>
    private const int Ok = 200;

    /// <summary>
    /// The status of a webhook that is refused.
    /// </summary>
    private const int Forbidden = 403;

    /// <summary>
    /// A harness whose clock stands at the moment the samples are signed, with the webhook secret saved unless a test
    /// says otherwise.
    /// </summary>
    /// <param name="secret">The saved webhook secret, or <see langword="null"/> for none.</param>
    /// <returns>The harness.</returns>
    private static GatewayHarness HarnessWith(string? secret = CoinbaseCommerceWebhookSamples.Secret)
    {
        var overrides = new Dictionary<string, string?> { [CoinbaseCommerceConfigKeys.WebhookSecret] = secret };
        return new GatewayHarness(overrides, time: new FakeTimeProvider(CoinbaseCommerceWebhookSamples.SignedAt));
    }

    /// <summary>
    /// Reads the text a raw reply carries.
    /// </summary>
    /// <param name="reply">The reply.</param>
    /// <returns>The body as text.</returns>
    private static string TextOf(PluginReply reply)
    {
        Assert.Equal(PluginReplyKind.Raw, reply.Kind);
        Assert.Equal("text/plain; charset=utf-8", reply.ContentType);
        return Encoding.UTF8.GetString(reply.RawBody.Span);
    }

    /// <summary>
    /// A signed event asks the host to read the checkout it names, and nothing else: no call reaches Coinbase.
    /// </summary>
    [Fact]
    public async Task AVerifiedEvent_AsksTheHostToReadTheCheckout_AndCallsNothing()
    {
        var harness = HarnessWith();
        var host = new RecordingPaymentHost();
        var body = CoinbaseCommerceWebhookSamples.Event();
        var call = CoinbaseCommerceWebhookSamples.Call(
            body,
            CoinbaseCommerceWebhookSamples.Sign(body, CoinbaseCommerceWebhookSamples.SignedAt),
            host);

        var reply = await harness.Gateway.HandleAsync(call, default);

        Assert.Equal(Ok, reply.Status);
        Assert.Equal("ok", TextOf(reply));
        Assert.Equal(new[] { CoinbaseCommerceSamples.CheckoutId }, host.RequestedOrders.ToArray());
        Assert.Empty(harness.Handler.Requests);
        Assert.Empty(harness.Logger.Warnings);
    }

    /// <summary>
    /// The status of the event is never believed: a paid looking event for a checkout the host cannot read yet still
    /// only asks for a read.
    /// </summary>
    [Fact]
    public async Task APaidLookingEvent_IsOnlyAHint()
    {
        var harness = HarnessWith();
        var host = new RecordingPaymentHost();
        var body = CoinbaseCommerceWebhookSamples.Event(eventType: "checkout.payment.success");
        var call = CoinbaseCommerceWebhookSamples.Call(
            body,
            CoinbaseCommerceWebhookSamples.Sign(body, CoinbaseCommerceWebhookSamples.SignedAt),
            host);

        await harness.Gateway.HandleAsync(call, default);

        Assert.Single(host.RequestedOrders);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A host that cannot be asked to read an order still gets an acknowledged webhook, so Coinbase does not send it
    /// again, and the plugin says in the log that the checkout settles on the host's own schedule.
    /// </summary>
    [Fact]
    public async Task AHostWithoutThePaymentCapability_IsAcknowledged()
    {
        var harness = HarnessWith();
        var body = CoinbaseCommerceWebhookSamples.Event();
        var call = CoinbaseCommerceWebhookSamples.Call(
            body,
            CoinbaseCommerceWebhookSamples.Sign(body, CoinbaseCommerceWebhookSamples.SignedAt),
            new FakePluginHost());

        var reply = await harness.Gateway.HandleAsync(call, default);

        Assert.Equal(Ok, reply.Status);
        Assert.Single(harness.Logger.Entries, entry => entry.Message.Contains(CoinbaseCommerceSamples.CheckoutId));
    }

    /// <summary>
    /// A verified event that names no checkout the plugin recognises is acknowledged and dropped, so nothing is asked of
    /// the host and Coinbase does not send it again.
    /// </summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("{\"eventType\":\"checkout.payment.success\"}")]
    [InlineData("{\"id\":\"../1\"}")]
    [InlineData("not json")]
    public async Task AVerifiedEventWithoutACheckout_IsAcknowledgedAndDropped(string body)
    {
        var harness = HarnessWith();
        var host = new RecordingPaymentHost();
        var call = CoinbaseCommerceWebhookSamples.Call(
            body,
            CoinbaseCommerceWebhookSamples.Sign(body, CoinbaseCommerceWebhookSamples.SignedAt),
            host);

        var reply = await harness.Gateway.HandleAsync(call, default);

        Assert.Equal(Ok, reply.Status);
        Assert.Empty(host.RequestedOrders);
        Assert.Single(harness.Logger.Warnings);
    }

    /// <summary>
    /// An event signed with another secret is refused and the host is never asked.
    /// </summary>
    [Fact]
    public async Task AnEventSignedWithAnotherSecret_IsRefused()
    {
        var harness = HarnessWith();
        var host = new RecordingPaymentHost();
        var body = CoinbaseCommerceWebhookSamples.Event();
        var call = CoinbaseCommerceWebhookSamples.Call(
            body,
            CoinbaseCommerceWebhookSamples.Sign(body, CoinbaseCommerceWebhookSamples.SignedAt, "another_secret"),
            host);

        var reply = await harness.Gateway.HandleAsync(call, default);

        Assert.Equal(Forbidden, reply.Status);
        Assert.Empty(host.RequestedOrders);
        Assert.Single(harness.Logger.Warnings);
    }

    /// <summary>
    /// An event without a signature header, and one whose body was changed after it was signed, are refused.
    /// </summary>
    [Fact]
    public async Task AMissingSignatureAndATamperedBody_AreRefused()
    {
        var harness = HarnessWith();
        var host = new RecordingPaymentHost();
        var body = CoinbaseCommerceWebhookSamples.Event();
        var signature = CoinbaseCommerceWebhookSamples.Sign(body, CoinbaseCommerceWebhookSamples.SignedAt);
        var tampered = CoinbaseCommerceWebhookSamples.Event(CoinbaseCommerceSamples.OtherCheckoutId);

        var unsigned = await harness.Gateway.HandleAsync(CoinbaseCommerceWebhookSamples.Call(body, null, host), default);
        var changed = await harness.Gateway.HandleAsync(CoinbaseCommerceWebhookSamples.Call(tampered, signature, host), default);

        Assert.Equal(Forbidden, unsigned.Status);
        Assert.Equal(Forbidden, changed.Status);
        Assert.Empty(host.RequestedOrders);
    }

    /// <summary>
    /// An event signed too long ago is refused, so a captured request cannot be played back.
    /// </summary>
    [Fact]
    public async Task AnOldEvent_IsRefused()
    {
        var harness = HarnessWith();
        var host = new RecordingPaymentHost();
        var body = CoinbaseCommerceWebhookSamples.Event();
        var signature = CoinbaseCommerceWebhookSamples.Sign(
            body,
            CoinbaseCommerceWebhookSamples.SignedAt.AddMinutes(-6));

        var reply = await harness.Gateway.HandleAsync(CoinbaseCommerceWebhookSamples.Call(body, signature, host), default);

        Assert.Equal(Forbidden, reply.Status);
        Assert.Empty(host.RequestedOrders);
    }

    /// <summary>
    /// Without a saved secret every webhook is refused, even one that carries a signature, because nothing can be
    /// verified.
    /// </summary>
    /// <param name="secret">The saved secret, which is none or blank.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task WithoutASecret_EveryWebhookIsRefused(string? secret)
    {
        var harness = HarnessWith(secret);
        var host = new RecordingPaymentHost();
        var body = CoinbaseCommerceWebhookSamples.Event();
        var call = CoinbaseCommerceWebhookSamples.Call(
            body,
            CoinbaseCommerceWebhookSamples.Sign(body, CoinbaseCommerceWebhookSamples.SignedAt, "anything"),
            host);

        var reply = await harness.Gateway.HandleAsync(call, default);

        Assert.Equal(Forbidden, reply.Status);
        Assert.Empty(host.RequestedOrders);
    }

    /// <summary>
    /// A body over the limit is refused before its signature is looked at, and the host is never asked.
    /// </summary>
    [Fact]
    public async Task ABodyOverTheLimit_IsRefused()
    {
        var harness = HarnessWith();
        var host = new RecordingPaymentHost();
        var body = CoinbaseCommerceWebhookSamples.Event() + new string(' ', CoinbaseCommerceWebhooks.MaxBodyBytes);
        var call = CoinbaseCommerceWebhookSamples.Call(
            body,
            CoinbaseCommerceWebhookSamples.Sign(body, CoinbaseCommerceWebhookSamples.SignedAt),
            host);

        var reply = await harness.Gateway.HandleAsync(call, default);

        Assert.Equal(413, reply.Status);
        Assert.Empty(host.RequestedOrders);
    }

    /// <summary>
    /// A call that is not a post to the declared webhook route, or does not come from the callback area, is a 404
    /// problem and never reaches the check.
    /// </summary>
    [Fact]
    public async Task ACallThatIsNotTheDeclaredRoute_IsNotFound()
    {
        var harness = HarnessWith();
        var host = new RecordingPaymentHost();
        var body = CoinbaseCommerceWebhookSamples.Event();
        var signature = CoinbaseCommerceWebhookSamples.Sign(body, CoinbaseCommerceWebhookSamples.SignedAt);

        var calls = new[]
        {
            CoinbaseCommerceWebhookSamples.Call(body, signature, host, route: "/other"),
            CoinbaseCommerceWebhookSamples.Call(body, signature, host, area: PluginArea.Client),
            CoinbaseCommerceWebhookSamples.Call(body, signature, host, method: PluginRouteMethod.Get),
        };

        foreach (var call in calls)
        {
            var reply = await harness.Gateway.HandleAsync(call, default);

            Assert.Equal(PluginReplyKind.Problem, reply.Kind);
            Assert.Equal(404, reply.Status);
        }

        Assert.Empty(host.RequestedOrders);
    }

    /// <summary>
    /// A null call is a mistake of the host, not a webhook.
    /// </summary>
    [Fact]
    public async Task ANullCall_IsRefusedWithAnException()
    {
        var harness = HarnessWith();

        await Assert.ThrowsAsync<ArgumentNullException>(() => harness.Gateway.HandleAsync(null!, default));
    }

    /// <summary>
    /// No secret, signature or body is ever written to the log, whichever way the webhook ends.
    /// </summary>
    [Fact]
    public async Task NothingSecretIsEverLogged()
    {
        var harness = HarnessWith();
        var body = CoinbaseCommerceWebhookSamples.Event();
        var signature = CoinbaseCommerceWebhookSamples.Sign(body, CoinbaseCommerceWebhookSamples.SignedAt, "other");
        var call = CoinbaseCommerceWebhookSamples.Call(body, signature, new FakePluginHost());

        await harness.Gateway.HandleAsync(call, default);

        Assert.All(
            harness.Logger.Entries,
            entry =>
            {
                Assert.DoesNotContain(CoinbaseCommerceWebhookSamples.Secret, entry.Message, StringComparison.Ordinal);
                Assert.DoesNotContain(signature, entry.Message, StringComparison.Ordinal);
                Assert.DoesNotContain("COMPLETED", entry.Message, StringComparison.Ordinal);
            });
    }
}
