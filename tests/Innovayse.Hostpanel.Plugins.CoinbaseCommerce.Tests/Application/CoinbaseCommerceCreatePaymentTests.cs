using System.Net;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Exceptions.Enums;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Application;

/// <summary>
/// Starting a payment: the checkout that is created, what the payer is sent to, and everything that is refused before
/// or after the call.
/// </summary>
public sealed class CoinbaseCommerceCreatePaymentTests
{
    /// <summary>
    /// Sets up the reply of a checkout create on the sandbox path.
    /// </summary>
    /// <param name="harness">The harness.</param>
    /// <param name="body">The JSON body to answer.</param>
    /// <param name="status">The status to answer.</param>
    private static void ReplyToCreate(
        GatewayHarness harness,
        string body,
        HttpStatusCode status = HttpStatusCode.Created)
    {
        harness.Handler.Reply(HttpMethod.Post, CoinbaseCommerceSamples.CheckoutsPath(), status, body);
    }

    /// <summary>
    /// A payment creates one checkout, and the payer is sent to the page Coinbase names for it.
    /// </summary>
    [Fact]
    public async Task CreatePayment_CreatesTheCheckoutAndReturnsItsPage()
    {
        var harness = new GatewayHarness();
        ReplyToCreate(harness, CoinbaseCommerceSamples.Checkout("ACTIVE"));

        var session = await harness.Gateway.CreatePaymentAsync(CoinbaseCommerceSamples.Instruction, default);

        Assert.Equal(CoinbaseCommerceSamples.CheckoutId, session.GatewayOrderId);
        Assert.Equal(CoinbaseCommerceSamples.PaymentUrl, session.RedirectUrl);
        var request = Assert.Single(harness.Handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(CoinbaseCommerceSamples.CheckoutsPath(), request.Path);
        using var body = JsonDocument.Parse(request.Body);
        Assert.Equal("25.00", body.RootElement.GetProperty("amount").GetString());
        Assert.Equal("EUR", body.RootElement.GetProperty("currency").GetString());
        Assert.Equal("INV-1001-1", body.RootElement.GetProperty("metadata").GetProperty("reference").GetString());
    }

    /// <summary>
    /// The payer is handed the normalised address that was checked, not the raw text Coinbase wrote: the host is lower
    /// cased and the default port is dropped.
    /// </summary>
    [Fact]
    public async Task CreatePayment_TheRedirectIsTheNormalisedAddress()
    {
        var harness = new GatewayHarness();
        ReplyToCreate(
            harness,
            CoinbaseCommerceSamples.Checkout(
                "ACTIVE",
                "25.00",
                "EUR",
                CoinbaseCommerceSamples.CheckoutId,
                "https://PAYMENTS.COINBASE.COM:443/payment-links/pl_1"));

        var session = await harness.Gateway.CreatePaymentAsync(CoinbaseCommerceSamples.Instruction, default);

        Assert.Equal("https://payments.coinbase.com/payment-links/pl_1", session.RedirectUrl);
    }

    /// <summary>
    /// A repeat of the same attempt carries the same idempotency key, and another attempt carries another one.
    /// </summary>
    [Fact]
    public async Task CreatePayment_TheIdempotencyKeyFollowsTheOrderNumber()
    {
        var harness = new GatewayHarness();
        ReplyToCreate(harness, CoinbaseCommerceSamples.Checkout("ACTIVE"));

        await harness.Gateway.CreatePaymentAsync(CoinbaseCommerceSamples.Instruction, default);
        await harness.Gateway.CreatePaymentAsync(CoinbaseCommerceSamples.Instruction, default);
        await harness.Gateway.CreatePaymentAsync(
            CoinbaseCommerceSamples.Instruction with { OrderNumber = "INV-1001-2" },
            default);

        var keys = harness.Handler.Requests.Select(r => r.Headers["X-Idempotency-Key"]).ToList();
        Assert.Equal(keys[0], keys[1]);
        Assert.NotEqual(keys[0], keys[2]);
        Assert.Equal(CoinbaseCommerceRequestIds.ForCheckout("INV-1001-1"), keys[0]);
    }

    /// <summary>
    /// In live mode the live path is called, not the sandbox one.
    /// </summary>
    [Fact]
    public async Task CreatePayment_InLiveMode_CallsTheLivePath()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { ["mode"] = "live" });
        harness.Handler.Reply(
            HttpMethod.Post,
            CoinbaseCommerceSamples.CheckoutsPath(sandbox: false),
            HttpStatusCode.Created,
            CoinbaseCommerceSamples.Checkout("ACTIVE"));

        await harness.Gateway.CreatePaymentAsync(CoinbaseCommerceSamples.Instruction, default);

        Assert.Equal("/api/v1/checkouts", Assert.Single(harness.Handler.Requests).Path);
    }

    /// <summary>
    /// A currency with no minor unit is sent as a whole amount.
    /// </summary>
    [Fact]
    public async Task CreatePayment_InYen_SendsAWholeAmount()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { ["currency"] = "JPY" });
        ReplyToCreate(harness, CoinbaseCommerceSamples.Checkout("ACTIVE", "3000", "JPY"));

        await harness.Gateway.CreatePaymentAsync(
            CoinbaseCommerceSamples.Instruction with { AmountMinor = 3000 },
            default);

        using var body = JsonDocument.Parse(Assert.Single(harness.Handler.Requests).Body);
        Assert.Equal("3000", body.RootElement.GetProperty("amount").GetString());
        Assert.Equal("JPY", body.RootElement.GetProperty("currency").GetString());
    }

    /// <summary>
    /// A host that names the invoice currency gets a checkout in that currency, whatever the setting says.
    /// </summary>
    [Fact]
    public async Task CreatePayment_ChargesInTheInvoiceCurrencyTheHostNames()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { ["currency"] = "EUR" });
        ReplyToCreate(harness, CoinbaseCommerceSamples.Checkout("ACTIVE", "25.00", "GBP"));

        await harness.Gateway.CreatePaymentAsync(
            CoinbaseCommerceSamples.Instruction with { Currency = "826" },
            default);

        using var body = JsonDocument.Parse(Assert.Single(harness.Handler.Requests).Body);
        Assert.Equal("GBP", body.RootElement.GetProperty("currency").GetString());
    }

    /// <summary>
    /// An invoice currency outside the list is refused before any call, and a bad fallback setting does not matter
    /// when the host names the currency.
    /// </summary>
    [Fact]
    public async Task CreatePayment_AnInvoiceCurrencyOutsideTheList_IsRefusedBeforeAnyCall()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { ["currency"] = "AMD" });

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.CreatePaymentAsync(
                CoinbaseCommerceSamples.Instruction with { Currency = "051" },
                default));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A payment of nothing or less is refused before any call.
    /// </summary>
    /// <param name="amountMinor">The amount.</param>
    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    public async Task CreatePayment_AnAmountNotAboveZero_IsRefusedBeforeAnyCall(long amountMinor)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => harness.Gateway.CreatePaymentAsync(
                CoinbaseCommerceSamples.Instruction with { AmountMinor = amountMinor },
                default));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// An order number that is blank or longer than Coinbase takes as metadata is refused before any call.
    /// </summary>
    /// <param name="orderNumber">The order number.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreatePayment_ABlankOrderNumber_IsRefusedBeforeAnyCall(string orderNumber)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.CreatePaymentAsync(
                CoinbaseCommerceSamples.Instruction with { OrderNumber = orderNumber },
                default));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// An order number of 100 characters is accepted and one of 101 is refused.
    /// </summary>
    [Fact]
    public async Task CreatePayment_TheOrderNumberIsBoundedAtOneHundredCharacters()
    {
        var harness = new GatewayHarness();
        ReplyToCreate(harness, CoinbaseCommerceSamples.Checkout("ACTIVE"));

        await harness.Gateway.CreatePaymentAsync(
            CoinbaseCommerceSamples.Instruction with { OrderNumber = new string('a', 100) },
            default);
        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.CreatePaymentAsync(
                CoinbaseCommerceSamples.Instruction with { OrderNumber = new string('a', 101) },
                default));

        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>
    /// A return address that is not an absolute https address is refused before any call.
    /// </summary>
    /// <param name="returnUrl">The return address.</param>
    [Theory]
    [InlineData("http://billing.example.test/return")]
    [InlineData("/return")]
    [InlineData("")]
    [InlineData("javascript:alert(1)")]
    public async Task CreatePayment_AReturnUrlThatIsNotHttps_IsRefusedBeforeAnyCall(string returnUrl)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.CreatePaymentAsync(
                CoinbaseCommerceSamples.Instruction with { ReturnUrl = returnUrl },
                default));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A missing instruction is refused.
    /// </summary>
    [Fact]
    public async Task CreatePayment_NoInstruction_IsRefused()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentNullException>(() => harness.Gateway.CreatePaymentAsync(null!, default));
    }

    /// <summary>
    /// A currency setting the plugin cannot price in refuses the payment with a message that names the setting.
    /// </summary>
    [Fact]
    public async Task CreatePayment_AnUnsupportedCurrencySetting_IsRefusedBeforeAnyCall()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { ["currency"] = "AMD" });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(CoinbaseCommerceSamples.Instruction, default));

        Assert.Contains("'currency'", ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// An answer without a checkout id, or with one Coinbase does not write, is refused.
    /// </summary>
    /// <param name="id">The id the answer carries; <see langword="null"/> leaves it out.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("68f7a946db0529ea9b6d3a1")]
    [InlineData("68F7A946DB0529EA9B6D3A12")]
    [InlineData("550e8400-e29b-41d4-a716-446655440000")]
    public async Task CreatePayment_AnAnswerWithoutAUsableId_IsRefused(string? id)
    {
        var harness = new GatewayHarness();
        ReplyToCreate(harness, CoinbaseCommerceSamples.Checkout("ACTIVE", id: id));

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceRefusalException>(
            () => harness.Gateway.CreatePaymentAsync(CoinbaseCommerceSamples.Instruction, default));

        Assert.Equal(CoinbaseCommerceRefusalKind.MissingCheckoutId, ex.Kind);
    }

    /// <summary>
    /// A payment page that is not on a Coinbase host, not https, or not there at all is never handed to the payer.
    /// </summary>
    /// <param name="url">The page the answer names; <see langword="null"/> leaves it out.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://evil.example.test/pay")]
    [InlineData("https://coinbase.com.evil.example.test/pay")]
    [InlineData("http://payments.coinbase.com/pay")]
    [InlineData("https://payments.coinbase.com@evil.example.test/pay")]
    public async Task CreatePayment_APageThatIsNotCoinbases_IsNeverHandedToThePayer(string? url)
    {
        var harness = new GatewayHarness();
        ReplyToCreate(harness, CoinbaseCommerceSamples.Checkout("ACTIVE", url: url));

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceRefusalException>(
            () => harness.Gateway.CreatePaymentAsync(CoinbaseCommerceSamples.Instruction, default));

        Assert.Equal(CoinbaseCommerceRefusalKind.ForeignRedirect, ex.Kind);
        Assert.DoesNotContain("evil", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A checkout that reports another amount or currency than the one asked for, or leaves either out, is refused: a
    /// checkout that cannot be checked is never handed to the payer.
    /// </summary>
    /// <param name="fiatAmount">The amount the answer carries; <see langword="null"/> leaves it out.</param>
    /// <param name="fiatCurrency">The currency the answer carries; <see langword="null"/> leaves it out.</param>
    [Theory]
    [InlineData("30.00", "EUR")]
    [InlineData("25.00", "USD")]
    [InlineData("25.001", "EUR")]
    [InlineData("abc", "EUR")]
    [InlineData("25.00", "eur")]
    [InlineData(null, "EUR")]
    [InlineData("25.00", null)]
    [InlineData(null, null)]
    public async Task CreatePayment_ACheckoutOfAnotherAmountOrCurrency_IsRefused(
        string? fiatAmount,
        string? fiatCurrency)
    {
        var harness = new GatewayHarness();
        ReplyToCreate(harness, CoinbaseCommerceSamples.Checkout("ACTIVE", fiatAmount, fiatCurrency));

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceRefusalException>(
            () => harness.Gateway.CreatePaymentAsync(CoinbaseCommerceSamples.Instruction, default));

        Assert.Equal(CoinbaseCommerceRefusalKind.AmountMismatch, ex.Kind);
    }

    /// <summary>
    /// A refusal by Coinbase is raised with its kind, the status and the documented error type, and nothing of the
    /// body, the key or the token.
    /// </summary>
    [Fact]
    public async Task CreatePayment_ARefusal_IsRaisedWithoutTheBodyOrTheKey()
    {
        var harness = new GatewayHarness();
        ReplyToCreate(harness, CoinbaseCommerceSamples.Error("invalid_request"), HttpStatusCode.BadRequest);

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => harness.Gateway.CreatePaymentAsync(CoinbaseCommerceSamples.Instruction, default));

        Assert.Equal(CoinbaseCommerceFailureKind.Refused, ex.Kind);
        Assert.Equal("Coinbase Commerce create checkout failed: HTTP 400 invalid_request.", ex.Message);
        Assert.DoesNotContain(CoinbaseCommerceSamples.LeakMarker, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("PRIVATE KEY", ex.ToString(), StringComparison.Ordinal);
        Assert.All(
            harness.Logger.Entries,
            entry => Assert.DoesNotContain(
                CoinbaseCommerceSamples.LeakMarker,
                entry.Message,
                StringComparison.Ordinal));
    }

    /// <summary>
    /// A limit and an outage are raised, never turned into a payment that did not start, so the host tries again.
    /// </summary>
    /// <param name="status">The status Coinbase answers.</param>
    /// <param name="kind">The name of the kind it must be raised as.</param>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, nameof(CoinbaseCommerceFailureKind.RateLimited))]
    [InlineData(HttpStatusCode.InternalServerError, nameof(CoinbaseCommerceFailureKind.ServerError))]
    [InlineData(HttpStatusCode.ServiceUnavailable, nameof(CoinbaseCommerceFailureKind.ServerError))]
    public async Task CreatePayment_ALimitOrAnOutage_IsRaised(HttpStatusCode status, string kind)
    {
        var harness = new GatewayHarness();
        ReplyToCreate(harness, CoinbaseCommerceSamples.Error("internal_server_error"), status);

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => harness.Gateway.CreatePaymentAsync(CoinbaseCommerceSamples.Instruction, default));

        Assert.Equal(Enum.Parse<CoinbaseCommerceFailureKind>(kind), ex.Kind);
    }
}
