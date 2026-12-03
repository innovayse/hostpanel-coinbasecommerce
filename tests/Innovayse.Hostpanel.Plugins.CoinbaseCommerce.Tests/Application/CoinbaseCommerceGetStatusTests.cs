using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Exceptions.Enums;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Application;

/// <summary>
/// Reading a payment: when a checkout is paid, pending or declined, what is raised so the host asks again, and how a
/// checkout of the other environment is told from one that never existed.
/// </summary>
public sealed class CoinbaseCommerceGetStatusTests
{
    /// <summary>
    /// A completed checkout is paid, with the checkout id as the transaction, the original amount to the minor unit,
    /// the numeric code of the currency and the name of the status as the raw status.
    /// </summary>
    [Fact]
    public async Task GetStatus_Completed_IsPaidWithTheOriginalAmount()
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout("COMPLETED", "25.50"));

        var status = await harness.Gateway.GetStatusAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal(CoinbaseCommerceSamples.CheckoutId, status.TransactionId);
        Assert.Equal("Completed", status.RawStatus);
        Assert.Equal(2550L, status.AmountMinor);
        Assert.Equal("978", status.Currency);
        Assert.Empty(harness.Logger.Warnings);
    }

    /// <summary>
    /// A checkout refunded in full is declined with a warning that names the checkout, so the credit the host may still
    /// hold for it gets a look; it is never paid again.
    /// </summary>
    [Fact]
    public async Task GetStatus_ARefundedCheckout_IsDeclinedWithAWarning()
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout("REFUNDED"));

        var status = await harness.Gateway.GetStatusAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
        Assert.Null(status.TransactionId);
        Assert.Null(status.AmountMinor);
        Assert.Equal("Refunded", status.RawStatus);
        var warning = Assert.Single(harness.Logger.Warnings);
        Assert.Equal(
            "Coinbase Commerce checkout {CheckoutId} is refunded in full, so it is reported as declined; "
            + "check whether the host still holds a credit for it",
            warning.Template);
        Assert.Contains(CoinbaseCommerceSamples.CheckoutId, warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A partially refunded checkout is paid for what is left: the original amount less the refunds that have not
    /// failed, so the host refuses it as a short payment. A failed refund took nothing and is not subtracted.
    /// </summary>
    [Fact]
    public async Task GetStatus_APartiallyRefundedCheckout_IsPaidForTheNetAmount()
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout(
            "PARTIALLY_REFUNDED",
            "25.00",
            "EUR",
            CoinbaseCommerceSamples.CheckoutId,
            CoinbaseCommerceSamples.PaymentUrl,
            CoinbaseCommerceSamples.Refund("68f7a946db0529ea9b6d3b01", "COMPLETED", fiatAmount: "5.00"),
            CoinbaseCommerceSamples.Refund("68f7a946db0529ea9b6d3b02", "PENDING", fiatAmount: "2.50"),
            CoinbaseCommerceSamples.Refund("68f7a946db0529ea9b6d3b03", "FAILED", fiatAmount: "10.00")));

        var status = await harness.Gateway.GetStatusAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal(CoinbaseCommerceSamples.CheckoutId, status.TransactionId);
        Assert.Equal("PartiallyRefunded", status.RawStatus);
        Assert.Equal(1750L, status.AmountMinor);
        Assert.Equal("978", status.Currency);
        Assert.Empty(harness.Logger.Warnings);
    }

    /// <summary>
    /// A partially refunded checkout whose refunds cannot be read in the currency, or take back all of the payment, is
    /// pending with a warning and credits nothing.
    /// </summary>
    /// <param name="fiatAmount">The amount of the refund the answer carries.</param>
    /// <param name="fiatCurrency">The currency of the refund the answer carries.</param>
    [Theory]
    [InlineData("5.001", "EUR")]
    [InlineData("5.00", "USD")]
    [InlineData("25.00", "EUR")]
    [InlineData("30.00", "EUR")]
    public async Task GetStatus_APartiallyRefundedCheckoutWithRefundsThatDoNotCheckOut_IsPendingWithAWarning(
        string fiatAmount,
        string fiatCurrency)
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout(
            "PARTIALLY_REFUNDED",
            "25.00",
            "EUR",
            CoinbaseCommerceSamples.CheckoutId,
            CoinbaseCommerceSamples.PaymentUrl,
            CoinbaseCommerceSamples.Refund(status: "COMPLETED", fiatAmount: fiatAmount, fiatCurrency: fiatCurrency)));

        var status = await harness.Gateway.GetStatusAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.AmountMinor);
        Assert.Equal("PartiallyRefunded", status.RawStatus);
        Assert.Single(harness.Logger.Warnings);
    }

    /// <summary>
    /// A checkout in a currency with no minor unit is paid with a whole amount.
    /// </summary>
    [Fact]
    public async Task GetStatus_InYen_IsPaidWithAWholeAmount()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { ["currency"] = "JPY" });
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout("COMPLETED", "3000", "JPY"));

        var status = await harness.Gateway.GetStatusAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal(3000L, status.AmountMinor);
        Assert.Equal("392", status.Currency);
    }

    /// <summary>
    /// An open checkout and one that is being processed are pending and credit nothing.
    /// </summary>
    /// <param name="word">The status word.</param>
    /// <param name="raw">The raw status handed to the host.</param>
    [Theory]
    [InlineData("ACTIVE", "Active")]
    [InlineData("PROCESSING", "Processing")]
    public async Task GetStatus_AnUnfinishedCheckout_IsPending(string word, string raw)
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout(word));

        var status = await harness.Gateway.GetStatusAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
        Assert.Null(status.AmountMinor);
        Assert.Equal(raw, status.RawStatus);
    }

    /// <summary>
    /// A checkout that expired, was deactivated or failed is declined.
    /// </summary>
    /// <param name="word">The status word.</param>
    /// <param name="raw">The raw status handed to the host.</param>
    [Theory]
    [InlineData("EXPIRED", "Expired")]
    [InlineData("DEACTIVATED", "Deactivated")]
    [InlineData("FAILED", "Failed")]
    public async Task GetStatus_AnEndedCheckout_IsDeclined(string word, string raw)
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout(word));

        var status = await harness.Gateway.GetStatusAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
        Assert.Null(status.TransactionId);
        Assert.Equal(raw, status.RawStatus);
    }

    /// <summary>
    /// A status this plugin does not know, or knows only in another case, is pending with a warning, and the raw status
    /// handed to the host is the name of what was read, never the text of the answer.
    /// </summary>
    /// <param name="word">The status word.</param>
    [Theory]
    [InlineData("SETTLING")]
    [InlineData("completed")]
    [InlineData("COMPLETED,FAILED")]
    [InlineData("a status\\nwith a line break")]
    [InlineData("")]
    public async Task GetStatus_AnUnknownStatus_IsPendingWithAWarning(string word)
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout(word));

        var status = await harness.Gateway.GetStatusAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Equal("Unknown", status.RawStatus);
        var warning = Assert.Single(harness.Logger.Warnings);
        Assert.Equal(
            "Coinbase Commerce checkout {CheckoutId} has a status this plugin does not know, "
            + "so it is reported as pending",
            warning.Template);
        Assert.Equal(
            $"Coinbase Commerce checkout {CoinbaseCommerceSamples.CheckoutId} has a status this plugin does not know, "
            + "so it is reported as pending",
            warning.Message);
    }

    /// <summary>
    /// A completed checkout whose original amount or currency does not check out is pending with a warning: a
    /// half-readable answer never pays an invoice.
    /// </summary>
    /// <param name="fiatAmount">The original amount the answer carries; <see langword="null"/> leaves it out.</param>
    /// <param name="fiatCurrency">
    /// The original currency the answer carries; <see langword="null"/> leaves it out.
    /// </param>
    [Theory]
    [InlineData(null, "EUR")]
    [InlineData("25.00", null)]
    [InlineData(null, null)]
    [InlineData("25.00", "AMD")]
    [InlineData("25.00", "eur")]
    [InlineData("25.00", " EUR")]
    [InlineData("0.00", "EUR")]
    [InlineData("0", "EUR")]
    [InlineData("-25.00", "EUR")]
    [InlineData("25.001", "EUR")]
    [InlineData("25,00", "EUR")]
    [InlineData("1e2", "EUR")]
    [InlineData("abc", "EUR")]
    [InlineData("", "EUR")]
    public async Task GetStatus_CompletedWithAnAmountThatDoesNotCheckOut_IsPendingWithAWarning(
        string? fiatAmount,
        string? fiatCurrency)
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout("COMPLETED", fiatAmount, fiatCurrency));

        var status = await harness.Gateway.GetStatusAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
        Assert.Null(status.AmountMinor);
        Assert.Equal("Completed", status.RawStatus);
        var warning = Assert.Single(harness.Logger.Warnings);
        Assert.Equal(
            "Coinbase Commerce checkout {CheckoutId} reads {Status} but its currency or amounts do "
            + "not check out, so it is reported as pending",
            warning.Template);
        Assert.Equal(
            $"Coinbase Commerce checkout {CoinbaseCommerceSamples.CheckoutId} reads Completed but its currency or "
            + "amounts do not check out, so it is reported as pending",
            warning.Message);
    }

    /// <summary>
    /// A completed checkout in a listed currency other than the fallback setting is paid in its own currency, which the
    /// host compares with the invoice.
    /// </summary>
    [Fact]
    public async Task GetStatus_CompletedInAnotherListedCurrencyThanTheSetting_IsPaidInThatCurrency()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { ["currency"] = "USD" });
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout("COMPLETED", "25.00", "GBP"));

        var status = await harness.Gateway.GetStatusAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal(2500, status.AmountMinor);
        Assert.Equal("826", status.Currency);
    }

    /// <summary>
    /// An answer that is for another checkout than the one asked for is never believed, though it says completed.
    /// </summary>
    [Fact]
    public async Task GetStatus_AnAnswerForAnotherCheckout_IsPendingWithAWarning()
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(
            CoinbaseCommerceSamples.Checkout("COMPLETED", id: CoinbaseCommerceSamples.OtherCheckoutId));

        var status = await harness.Gateway.GetStatusAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
        Assert.Equal("Unknown", status.RawStatus);
        var warning = Assert.Single(harness.Logger.Warnings);
        Assert.Equal(
            $"Coinbase Commerce checkout {CoinbaseCommerceSamples.CheckoutId} was asked for but the answer is for "
            + "another checkout, so it is reported as pending",
            warning.Message);
    }

    /// <summary>
    /// An answer that names no checkout id is not believed either.
    /// </summary>
    [Fact]
    public async Task GetStatus_AnAnswerWithoutAnId_IsPending()
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout("COMPLETED", id: null));

        var status = await harness.Gateway.GetStatusAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
    }

    /// <summary>
    /// A checkout Coinbase knows in neither environment is declined: there is nothing to wait for.
    /// </summary>
    [Fact]
    public async Task GetStatus_AnUnknownCheckout_IsDeclinedAfterLookingInBothEnvironments()
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Error("not_found"), HttpStatusCode.NotFound);
        harness.Handler.Reply(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(sandbox: false),
            HttpStatusCode.NotFound,
            CoinbaseCommerceSamples.Error("not_found"));

        var status = await harness.Gateway.GetStatusAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
        Assert.Equal("NotFound", status.RawStatus);
        Assert.Equal(
            new[] { CoinbaseCommerceSamples.CheckoutPath(), CoinbaseCommerceSamples.CheckoutPath(sandbox: false) },
            harness.Handler.Requests.Select(r => r.Path).ToArray());
    }

    /// <summary>
    /// A 404 that is not the documented <c>not_found</c> answer of Coinbase, such as an HTML page, is not a missing
    /// checkout: the failure is raised and the payment is not declined, so the host asks again.
    /// </summary>
    /// <param name="body">The body of the 404 answer.</param>
    [Theory]
    [InlineData("<html><body>404 Not Found</body></html>")]
    [InlineData("{ \"message\": \"no such page\" }")]
    public async Task GetStatus_ANotFoundWithoutTheDocumentedErrorType_IsRaisedNotDeclined(string body)
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(body, HttpStatusCode.NotFound);

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => harness.Gateway.GetStatusAsync(CoinbaseCommerceSamples.CheckoutId, default));

        Assert.Equal(CoinbaseCommerceFailureKind.Refused, ex.Kind);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>
    /// A checkout unknown here but known in the other environment is a setup mistake the administrator must see, not a
    /// payment that was never made.
    /// </summary>
    /// <param name="mode">The mode the plugin is set to.</param>
    /// <param name="other">The name of the other mode, as the message words it.</param>
    [Theory]
    [InlineData("sandbox", "live")]
    [InlineData("live", "sandbox")]
    public async Task GetStatus_ACheckoutOfTheOtherEnvironment_IsRaisedAsAModeMismatch(string mode, string other)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { ["mode"] = mode });
        var here = mode == "sandbox";
        harness.Handler.Reply(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(sandbox: here),
            HttpStatusCode.NotFound,
            CoinbaseCommerceSamples.Error("not_found"));
        harness.Handler.Reply(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(sandbox: !here),
            HttpStatusCode.OK,
            CoinbaseCommerceSamples.Checkout("ACTIVE"));

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceRefusalException>(
            () => harness.Gateway.GetStatusAsync(CoinbaseCommerceSamples.CheckoutId, default));

        Assert.Equal(CoinbaseCommerceRefusalKind.ModeMismatch, ex.Kind);
        Assert.Contains($"exists in {other} mode", ex.Message, StringComparison.Ordinal);
        Assert.Contains($"set to {mode} mode", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// When the look in the other environment cannot be answered, the failure is raised: a question that was not
    /// answered is never read as a missing checkout.
    /// </summary>
    [Fact]
    public async Task GetStatus_AnUnknownCheckoutAndAFailedLookInTheOtherEnvironment_IsRaised()
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Error("not_found"), HttpStatusCode.NotFound);
        harness.Handler.Reply(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(sandbox: false),
            HttpStatusCode.InternalServerError,
            CoinbaseCommerceSamples.Error("internal_server_error"));

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => harness.Gateway.GetStatusAsync(CoinbaseCommerceSamples.CheckoutId, default));

        Assert.Equal(CoinbaseCommerceFailureKind.ServerError, ex.Kind);
    }

    /// <summary>
    /// A refusal, a limit and an outage are raised, never turned into a declined payment, so the host asks again.
    /// </summary>
    /// <param name="status">The status Coinbase answers.</param>
    /// <param name="kind">The name of the kind it must be raised as.</param>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, nameof(CoinbaseCommerceFailureKind.Refused))]
    [InlineData(HttpStatusCode.Forbidden, nameof(CoinbaseCommerceFailureKind.Refused))]
    [InlineData(HttpStatusCode.TooManyRequests, nameof(CoinbaseCommerceFailureKind.RateLimited))]
    [InlineData(HttpStatusCode.InternalServerError, nameof(CoinbaseCommerceFailureKind.ServerError))]
    [InlineData(HttpStatusCode.ServiceUnavailable, nameof(CoinbaseCommerceFailureKind.ServerError))]
    public async Task GetStatus_ARefusalALimitOrAnOutage_IsRaised(HttpStatusCode status, string kind)
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Error("unauthorized"), status);

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => harness.Gateway.GetStatusAsync(CoinbaseCommerceSamples.CheckoutId, default));

        Assert.Equal(Enum.Parse<CoinbaseCommerceFailureKind>(kind), ex.Kind);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>
    /// A call nobody answers is raised as a timeout on the clock the gateway is given, with no real waiting.
    /// </summary>
    [Fact]
    public async Task GetStatus_ACallNobodyAnswers_IsRaisedAsATimeout()
    {
        var time = new FakeTimeProvider();
        var harness = new GatewayHarness(handler: new HangingHttpMessageHandler(), time: time);

        var call = harness.Gateway.GetStatusAsync(CoinbaseCommerceSamples.CheckoutId, default);
        time.Advance(TimeSpan.FromSeconds(31));
        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(() => call);

        Assert.Equal(CoinbaseCommerceFailureKind.Timeout, ex.Kind);
        Assert.Equal("Coinbase Commerce get checkout timed out", Assert.Single(harness.Logger.Warnings).Message);
    }

    /// <summary>
    /// An id that is not one Coinbase writes is refused before any call, so it can never reach a path.
    /// </summary>
    /// <param name="id">The gateway order id.</param>
    [Theory]
    [InlineData("")]
    [InlineData("pay_1")]
    [InlineData("../../api/v1/accounts")]
    [InlineData("68f7a946db0529ea9b6d3a12/refund")]
    [InlineData("550e8400-e29b-41d4-a716-446655440000")]
    public async Task GetStatus_AnIdThatIsNotCoinbases_IsRefusedBeforeAnyCall(string id)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(() => harness.Gateway.GetStatusAsync(id, default));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A warning of a status read is written at the warning level and holds neither a key nor a token.
    /// </summary>
    [Fact]
    public async Task GetStatus_TheWarningsHoldNoSecret()
    {
        var harness = new GatewayHarness();
        harness.ReplyToRead(CoinbaseCommerceSamples.Checkout("COMPLETED", null, null));

        await harness.Gateway.GetStatusAsync(CoinbaseCommerceSamples.CheckoutId, default);

        var entry = Assert.Single(harness.Logger.Entries);
        var token = CoinbaseCommerceTokens.FromHeader(Assert.Single(harness.Handler.Requests).Headers["Authorization"]);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.DoesNotContain(token, entry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("PRIVATE KEY", entry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(CoinbaseCommerceTestKeys.Name, entry.Message, StringComparison.Ordinal);
    }
}
