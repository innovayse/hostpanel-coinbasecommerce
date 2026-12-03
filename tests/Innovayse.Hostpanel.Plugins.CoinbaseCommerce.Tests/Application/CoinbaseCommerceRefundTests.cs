using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Exceptions.Enums;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Application;

/// <summary>
/// Refunding a paid payment: what is sent, what makes a retry safe, and everything that is refused before money moves.
/// </summary>
public sealed class CoinbaseCommerceRefundTests
{
    /// <summary>
    /// Builds the instruction of a refund of the checkout of the samples.
    /// </summary>
    /// <param name="refundId">The host's refund id.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <param name="alreadyRefundedMinor">What the host recorded as refunded before.</param>
    /// <returns>The instruction.</returns>
    private static RefundInstruction Refund(
        string refundId = "refund-1",
        long amountMinor = 500,
        long alreadyRefundedMinor = 0)
    {
        return new RefundInstruction(CoinbaseCommerceSamples.CheckoutId, amountMinor, refundId, alreadyRefundedMinor);
    }

    /// <summary>
    /// Builds the reason the plugin gives the refund of a host refund id.
    /// </summary>
    /// <param name="refundId">The host's refund id.</param>
    /// <returns>The reason.</returns>
    private static string ReasonOf(string refundId)
    {
        return CoinbaseCommerceRequestIds.RefundReason(CoinbaseCommerceRequestIds.ForRefund(refundId));
    }

    /// <summary>
    /// Builds the answer of a read of a completed checkout of 25.00 euros.
    /// </summary>
    /// <param name="refunds">The refunds already made, each from <see cref="CoinbaseCommerceSamples.Refund"/>.</param>
    /// <returns>The JSON body.</returns>
    private static string Paid(params string[] refunds)
    {
        return CoinbaseCommerceSamples.Checkout(
            "COMPLETED",
            "25.00",
            "EUR",
            CoinbaseCommerceSamples.CheckoutId,
            CoinbaseCommerceSamples.PaymentUrl,
            refunds);
    }

    /// <summary>
    /// Sets up the reply of the refund call on the sandbox path.
    /// </summary>
    /// <param name="harness">The harness.</param>
    /// <param name="body">The JSON body to answer.</param>
    /// <param name="status">The status to answer.</param>
    private static void ReplyToRefund(GatewayHarness harness, string body, HttpStatusCode status = HttpStatusCode.OK)
    {
        harness.Handler.Reply(HttpMethod.Post, CoinbaseCommerceSamples.RefundPath(), status, body);
    }

    /// <summary>
    /// A refund reads the checkout first, then asks Coinbase to refund it by the amount, in the currency of the
    /// checkout, under a key made from the host's refund id, with a reason that carries the same key.
    /// </summary>
    [Fact]
    public async Task Refund_ReadsTheCheckoutThenSendsTheRefund()
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(Paid());
        ReplyToRefund(harness, CoinbaseCommerceSamples.RefundResult(CoinbaseCommerceSamples.Refund()));

        var id = await harness.Gateway.RefundAsync(Refund(), default);

        Assert.Equal(CoinbaseCommerceSamples.RefundId, id);
        Assert.Equal(
            new[] { HttpMethod.Get, HttpMethod.Post },
            harness.Handler.Requests.Select(r => r.Method).ToArray());
        var post = harness.Handler.Requests[1];
        Assert.Equal(CoinbaseCommerceRequestIds.ForRefund("refund-1"), post.Headers["X-Idempotency-Key"]);
        using var body = JsonDocument.Parse(post.Body);
        Assert.Equal("5.00", body.RootElement.GetProperty("amount").GetString());
        Assert.Equal("EUR", body.RootElement.GetProperty("currency").GetString());
        Assert.Equal(ReasonOf("refund-1"), body.RootElement.GetProperty("reason").GetString());
    }

    /// <summary>
    /// A host that names the currency of the payment gets the refund asked in that currency, whatever the setting
    /// says, and a currency outside the list is refused before any call.
    /// </summary>
    [Fact]
    public async Task Refund_IsAskedInTheCurrencyTheHostNames()
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout("COMPLETED", "25.00", "GBP"));
        ReplyToRefund(
            harness,
            CoinbaseCommerceSamples.RefundResult(CoinbaseCommerceSamples.Refund(fiatCurrency: "GBP")));

        await harness.Gateway.RefundAsync(Refund() with { Currency = "826" }, default);

        using var body = JsonDocument.Parse(harness.Handler.Requests[1].Body);
        Assert.Equal("GBP", body.RootElement.GetProperty("currency").GetString());

        var other = new GatewayHarness();
        await Assert.ThrowsAsync<ArgumentException>(
            () => other.Gateway.RefundAsync(Refund() with { Currency = "051" }, default));
        Assert.Empty(other.Handler.Requests);
    }

    /// <summary>
    /// A refund Coinbase has already completed is accepted as made.
    /// </summary>
    [Fact]
    public async Task Refund_ACompletedRefund_IsAccepted()
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(Paid());
        ReplyToRefund(
            harness,
            CoinbaseCommerceSamples.RefundResult(CoinbaseCommerceSamples.Refund(status: "COMPLETED")));

        var id = await harness.Gateway.RefundAsync(Refund(), default);

        Assert.Equal(CoinbaseCommerceSamples.RefundId, id);
    }

    /// <summary>
    /// A checkout already partly or wholly refunded can still be asked about a retry, and a new refund of a partly
    /// refunded checkout is sent.
    /// </summary>
    [Fact]
    public async Task Refund_APartlyRefundedCheckout_TakesAnotherRefund()
    {
        var harness = new GatewayHarness();
        var earlier = CoinbaseCommerceSamples.Refund(
            "68f7a946db0529ea9b6d3b99",
            "COMPLETED",
            ReasonOf("refund-0"),
            "5.00");
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout(
            "PARTIALLY_REFUNDED",
            "25.00",
            "EUR",
            CoinbaseCommerceSamples.CheckoutId,
            CoinbaseCommerceSamples.PaymentUrl,
            earlier));
        ReplyToRefund(harness, CoinbaseCommerceSamples.RefundResult(CoinbaseCommerceSamples.Refund()));

        var id = await harness.Gateway.RefundAsync(Refund("refund-1", 500, 500), default);

        Assert.Equal(CoinbaseCommerceSamples.RefundId, id);
        Assert.Equal(HttpMethod.Post, harness.Handler.Requests[1].Method);
    }

    /// <summary>
    /// A retry finds its refund by the mark in the reason and answers its id without sending anything, even after
    /// Coinbase has forgotten the idempotency key.
    /// </summary>
    [Fact]
    public async Task Refund_ARetry_AnswersTheEarlierRefundAndSendsNothing()
    {
        var harness = new GatewayHarness();
        var earlier = CoinbaseCommerceSamples.Refund(
            "68f7a946db0529ea9b6d3b77",
            "COMPLETED",
            ReasonOf("refund-1"),
            "5.00");
        harness.ReplyToRead(Paid(earlier));

        var id = await harness.Gateway.RefundAsync(Refund("refund-1", 500, 0), default);

        Assert.Equal("68f7a946db0529ea9b6d3b77", id);
        Assert.Equal(HttpMethod.Get, Assert.Single(harness.Handler.Requests).Method);
    }

    /// <summary>
    /// A retry of a refund that emptied the checkout still finds it: the checkout reads refunded, which stays a
    /// refundable state although it is no longer a paid one.
    /// </summary>
    [Fact]
    public async Task Refund_ARetryAfterTheLastRefund_AnswersTheEarlierRefund()
    {
        var harness = new GatewayHarness();
        var earlier = CoinbaseCommerceSamples.Refund(
            "68f7a946db0529ea9b6d3b77",
            "COMPLETED",
            ReasonOf("refund-1"),
            "25.00");
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout(
            "REFUNDED",
            "25.00",
            "EUR",
            CoinbaseCommerceSamples.CheckoutId,
            CoinbaseCommerceSamples.PaymentUrl,
            earlier));

        var id = await harness.Gateway.RefundAsync(Refund("refund-1", 2500, 0), default);

        Assert.Equal("68f7a946db0529ea9b6d3b77", id);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>
    /// A retry finds its refund by the mark before any amount is read, so a refund paid back in USDC that carries no
    /// fiat amount, or another refund that cannot be read, does not stop a retry of a refund that already succeeded.
    /// </summary>
    [Fact]
    public async Task Refund_ARetryNextToARefundThatCannotBeRead_AnswersTheEarlierRefund()
    {
        var harness = new GatewayHarness();
        var marked = CoinbaseCommerceSamples.Refund(
            "68f7a946db0529ea9b6d3b77",
            "COMPLETED",
            ReasonOf("refund-1"),
            "5.00");
        var unreadable = CoinbaseCommerceSamples.Refund(
            "68f7a946db0529ea9b6d3b88",
            "COMPLETED",
            "other",
            fiatAmount: null,
            fiatCurrency: null);
        harness.ReplyToRead(Paid(unreadable, marked));

        var id = await harness.Gateway.RefundAsync(Refund("refund-1", 500, 0), default);

        Assert.Equal("68f7a946db0529ea9b6d3b77", id);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>
    /// A failed earlier refund under the same mark is not an answer: the refund is sent again.
    /// </summary>
    [Fact]
    public async Task Refund_AFailedEarlierRefund_IsSentAgain()
    {
        var harness = new GatewayHarness();
        var failed = CoinbaseCommerceSamples.Refund("68f7a946db0529ea9b6d3b77", "FAILED", ReasonOf("refund-1"), "5.00");
        harness.ReplyToRead(Paid(failed));
        ReplyToRefund(harness, CoinbaseCommerceSamples.RefundResult(CoinbaseCommerceSamples.Refund()));

        var id = await harness.Gateway.RefundAsync(Refund(), default);

        Assert.Equal(CoinbaseCommerceSamples.RefundId, id);
        Assert.Equal(2, harness.Handler.Requests.Count);
    }

    /// <summary>
    /// When the total refunded already covers this refund and no refund carries its mark, a retry cannot be told from a
    /// new refund, so nothing is sent.
    /// </summary>
    [Fact]
    public async Task Refund_WhenTheTotalAlreadyCoversItAndNoRefundCarriesTheMark_NothingIsSent()
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(
            Paid(CoinbaseCommerceSamples.Refund("68f7a946db0529ea9b6d3b77", "COMPLETED", "other", "5.00")));

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceRefusalException>(
            () => harness.Gateway.RefundAsync(Refund("refund-1", 500, 0), default));

        Assert.Equal(CoinbaseCommerceRefusalKind.RetryAmbiguous, ex.Kind);
        Assert.Equal(HttpMethod.Get, Assert.Single(harness.Handler.Requests).Method);
    }

    /// <summary>
    /// A refund that failed took nothing back, so it does not count towards the total.
    /// </summary>
    [Fact]
    public async Task Refund_AFailedRefundOfAnotherIdDoesNotCountTowardsTheTotal()
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(
            Paid(CoinbaseCommerceSamples.Refund("68f7a946db0529ea9b6d3b77", "FAILED", "other", "5.00")));
        ReplyToRefund(harness, CoinbaseCommerceSamples.RefundResult(CoinbaseCommerceSamples.Refund()));

        var id = await harness.Gateway.RefundAsync(Refund("refund-1", 500, 0), default);

        Assert.Equal(CoinbaseCommerceSamples.RefundId, id);
    }

    /// <summary>
    /// A checkout that was not paid is not refunded, whatever it is: nothing is sent.
    /// </summary>
    /// <param name="word">The status word.</param>
    [Theory]
    [InlineData("ACTIVE")]
    [InlineData("PROCESSING")]
    [InlineData("EXPIRED")]
    [InlineData("DEACTIVATED")]
    [InlineData("FAILED")]
    [InlineData("SETTLING")]
    public async Task Refund_ACheckoutThatWasNotPaid_IsRefused(string word)
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout(word));

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceRefusalException>(
            () => harness.Gateway.RefundAsync(Refund(), default));

        Assert.Equal(CoinbaseCommerceRefusalKind.NotPaid, ex.Kind);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>
    /// A checkout made in another currency than the one the plugin is set to is not refunded: the amount of the refund
    /// would be in another unit than the checkout.
    /// </summary>
    /// <param name="fiatCurrency">The currency the checkout was made in; <see langword="null"/> leaves it out.</param>
    [Theory]
    [InlineData("USD")]
    [InlineData("eur")]
    [InlineData(null)]
    public async Task Refund_ACheckoutOfAnotherCurrency_IsRefused(string? fiatCurrency)
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout("COMPLETED", "25.00", fiatCurrency));

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceRefusalException>(
            () => harness.Gateway.RefundAsync(Refund(), default));

        Assert.Equal(CoinbaseCommerceRefusalKind.AmountsUnreadable, ex.Kind);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>
    /// A checkout in the configured currency whose original amount cannot be read exactly fails the total of its
    /// refunds closed, so nothing is sent: without that amount there is nothing the refunds can be measured against.
    /// </summary>
    /// <param name="fiatAmount">The original amount of the checkout; <see langword="null"/> leaves it out.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("25.001")]
    [InlineData("-25.00")]
    [InlineData("2,500.00")]
    public async Task Refund_ACheckoutWhoseAmountCannotBeRead_IsRefused(string? fiatAmount)
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout("COMPLETED", fiatAmount));

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceRefusalException>(
            () => harness.Gateway.RefundAsync(Refund(), default));

        Assert.Equal(CoinbaseCommerceRefusalKind.AmountsUnreadable, ex.Kind);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>
    /// A refund whose amount or currency cannot be read exactly makes the total unreadable, so nothing is sent.
    /// </summary>
    /// <param name="fiatAmount">The amount of the earlier refund; <see langword="null"/> leaves it out.</param>
    /// <param name="fiatCurrency">The currency of the earlier refund; <see langword="null"/> leaves it out.</param>
    [Theory]
    [InlineData(null, "EUR")]
    [InlineData("5.00", null)]
    [InlineData("5.00", "USD")]
    [InlineData("5.001", "EUR")]
    [InlineData("-5.00", "EUR")]
    [InlineData("abc", "EUR")]
    public async Task Refund_AnEarlierRefundThatCannotBeRead_IsRefused(string? fiatAmount, string? fiatCurrency)
    {
        var harness = new GatewayHarness();
        var earlier = CoinbaseCommerceSamples.Refund(
            "68f7a946db0529ea9b6d3b77",
            "COMPLETED",
            "other",
            fiatAmount,
            fiatCurrency);
        harness.ReplyToRead(Paid(earlier));

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceRefusalException>(
            () => harness.Gateway.RefundAsync(Refund(), default));

        Assert.Equal(CoinbaseCommerceRefusalKind.AmountsUnreadable, ex.Kind);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>
    /// A checkout Coinbase knows in neither environment is refused as unknown.
    /// </summary>
    [Fact]
    public async Task Refund_AnUnknownCheckout_IsRefused()
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Error("not_found"), HttpStatusCode.NotFound);
        harness.Handler.Reply(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(sandbox: false),
            HttpStatusCode.NotFound,
            CoinbaseCommerceSamples.Error("not_found"));

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceRefusalException>(
            () => harness.Gateway.RefundAsync(Refund(), default));

        Assert.Equal(CoinbaseCommerceRefusalKind.CheckoutUnknown, ex.Kind);
        Assert.DoesNotContain(HttpMethod.Post, harness.Handler.Requests.Select(r => r.Method));
    }

    /// <summary>
    /// A checkout made in the other environment is refused as a mode mismatch, which tells the administrator what to
    /// fix.
    /// </summary>
    [Fact]
    public async Task Refund_ACheckoutOfTheOtherEnvironment_IsRefusedAsAModeMismatch()
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Error("not_found"), HttpStatusCode.NotFound);
        harness.Handler.Reply(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(sandbox: false),
            HttpStatusCode.OK,
            Paid());

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceRefusalException>(
            () => harness.Gateway.RefundAsync(Refund(), default));

        Assert.Equal(CoinbaseCommerceRefusalKind.ModeMismatch, ex.Kind);
        Assert.DoesNotContain(HttpMethod.Post, harness.Handler.Requests.Select(r => r.Method));
    }

    /// <summary>
    /// An answer for another checkout than the one asked for is never believed, so nothing is refunded.
    /// </summary>
    [Fact]
    public async Task Refund_AnAnswerForAnotherCheckout_IsRefused()
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(
            CoinbaseCommerceSamples.Checkout("COMPLETED", id: CoinbaseCommerceSamples.OtherCheckoutId));

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceRefusalException>(
            () => harness.Gateway.RefundAsync(Refund(), default));

        Assert.Equal(CoinbaseCommerceRefusalKind.AnswerForAnotherResource, ex.Kind);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>
    /// A refund that comes back failed, or in a state the plugin does not know, is refused, and the warning names the
    /// refund, the checkout and the state.
    /// </summary>
    /// <param name="word">The status word of the refund.</param>
    /// <param name="state">The name the warning gives the state.</param>
    [Theory]
    [InlineData("FAILED", "Failed")]
    [InlineData("SETTLING", "Unknown")]
    public async Task Refund_ARefundThatIsNotAccepted_IsRefusedWithAWarning(string word, string state)
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(Paid());
        ReplyToRefund(harness, CoinbaseCommerceSamples.RefundResult(CoinbaseCommerceSamples.Refund(status: word)));

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceRefusalException>(
            () => harness.Gateway.RefundAsync(Refund(), default));

        Assert.Equal(CoinbaseCommerceRefusalKind.RefundNotAccepted, ex.Kind);
        Assert.Equal(
            $"Coinbase Commerce refund {CoinbaseCommerceSamples.RefundId} of checkout "
            + $"{CoinbaseCommerceSamples.CheckoutId} came back as {state}",
            Assert.Single(harness.Logger.Warnings).Message);
    }

    /// <summary>
    /// A refund that comes back without an id Coinbase writes is refused, with a warning that names the checkout.
    /// </summary>
    /// <param name="id">The id the refund carries; <see langword="null"/> leaves it out.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("refund_1")]
    [InlineData("68F7A946DB0529EA9B6D3B01")]
    public async Task Refund_ARefundWithoutAUsableId_IsRefusedWithAWarning(string? id)
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(Paid());
        ReplyToRefund(harness, CoinbaseCommerceSamples.RefundResult(CoinbaseCommerceSamples.Refund(id)));

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceRefusalException>(
            () => harness.Gateway.RefundAsync(Refund(), default));

        Assert.Equal(CoinbaseCommerceRefusalKind.MissingRefundId, ex.Kind);
        Assert.Equal(
            $"Coinbase Commerce refund of checkout {CoinbaseCommerceSamples.CheckoutId} came back without a usable id",
            Assert.Single(harness.Logger.Warnings).Message);
    }

    /// <summary>
    /// A refusal by Coinbase is raised with its kind and the documented error type, and nothing of the body.
    /// </summary>
    [Fact]
    public async Task Refund_ARefusalByCoinbase_IsRaisedWithoutTheBody()
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(Paid());
        ReplyToRefund(harness, CoinbaseCommerceSamples.Error("invalid_request"), HttpStatusCode.BadRequest);

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => harness.Gateway.RefundAsync(Refund(), default));

        Assert.Equal(CoinbaseCommerceFailureKind.Refused, ex.Kind);
        Assert.DoesNotContain(CoinbaseCommerceSamples.LeakMarker, ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A limit and an outage are raised, so the host repeats the same refund id, which cannot refund twice.
    /// </summary>
    /// <param name="status">The status Coinbase answers.</param>
    /// <param name="kind">The name of the kind it must be raised as.</param>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, nameof(CoinbaseCommerceFailureKind.RateLimited))]
    [InlineData(HttpStatusCode.ServiceUnavailable, nameof(CoinbaseCommerceFailureKind.ServerError))]
    public async Task Refund_ALimitOrAnOutage_IsRaised(HttpStatusCode status, string kind)
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(Paid());
        ReplyToRefund(harness, CoinbaseCommerceSamples.Error("service_unavailable"), status);

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => harness.Gateway.RefundAsync(Refund(), default));

        Assert.Equal(Enum.Parse<CoinbaseCommerceFailureKind>(kind), ex.Kind);
    }

    /// <summary>
    /// The overload without the host's refund id is the default of the SDK, which refuses it because a retry of it
    /// could refund twice, and nothing is sent.
    /// </summary>
    [Fact]
    public async Task Refund_WithoutTheHostsRefundId_IsNotSupported()
    {
        var harness = new GatewayHarness();
        IPaymentPlugin plugin = harness.Gateway;

        await Assert.ThrowsAsync<NotSupportedException>(
            () => plugin.RefundAsync(CoinbaseCommerceSamples.CheckoutId, 500, default));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A bad instruction is refused before any call: a missing one, an id that is not Coinbase's, an amount that is not
    /// above zero, an amount already refunded below zero, a blank refund id.
    /// </summary>
    [Fact]
    public async Task Refund_ABadInstruction_IsRefusedBeforeAnyCall()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentNullException>(() => harness.Gateway.RefundAsync(null!, default));
        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.RefundAsync(Refund() with { GatewayOrderId = "pay_1" }, default));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => harness.Gateway.RefundAsync(Refund(amountMinor: 0), default));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => harness.Gateway.RefundAsync(Refund(alreadyRefundedMinor: -1), default));
        await Assert.ThrowsAsync<ArgumentException>(() => harness.Gateway.RefundAsync(Refund(" "), default));

        Assert.Empty(harness.Handler.Requests);
    }
}
