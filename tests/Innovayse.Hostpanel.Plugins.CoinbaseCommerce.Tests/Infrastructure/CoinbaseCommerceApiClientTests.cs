using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Exceptions.Enums;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Infrastructure;

/// <summary>
/// The HTTP client on its own: how it authorises a call, how it reads an answer, what a failure reveals, and when it
/// gives up on a call that does not answer.
/// </summary>
public sealed class CoinbaseCommerceApiClientTests
{
    /// <summary>
    /// Builds a client over a handler.
    /// </summary>
    /// <param name="handler">The handler standing in for Coinbase.</param>
    /// <param name="logger">The logger the client writes to.</param>
    /// <param name="time">The clock the timeout and the tokens run on; the real one when not given.</param>
    /// <param name="mode">The environment the client calls; the sandbox when not given.</param>
    /// <returns>The client.</returns>
    private static CoinbaseCommerceApiClient ClientOver(
        HttpMessageHandler handler,
        CapturingLogger<CoinbaseCommerceApiClientTests> logger,
        TimeProvider? time = null,
        CoinbaseCommerceMode mode = CoinbaseCommerceMode.Sandbox)
    {
        var clock = time ?? TimeProvider.System;
        return new CoinbaseCommerceApiClient(
            new HttpClient(handler),
            mode,
            CoinbaseCommerceTestKeys.Signer(clock),
            logger,
            clock);
    }

    /// <summary>
    /// Asks a client to refund the checkout of the samples by 5.00 euros under a key.
    /// </summary>
    /// <param name="client">The client.</param>
    /// <param name="key">The idempotency key of the refund.</param>
    /// <returns>The refund the API made.</returns>
    private static Task<CoinbaseCommerceRefund> RefundWith(CoinbaseCommerceApiClient client, string key)
    {
        return client.RefundCheckoutAsync(
            CoinbaseCommerceSamples.CheckoutId,
            500,
            CoinbaseCommerceSamples.Euro,
            key,
            "why",
            default);
    }

    /// <summary>
    /// A deactivation is an empty POST to the deactivate path, signed for exactly that request, and answers the
    /// checkout as Coinbase reports it afterwards.
    /// </summary>
    [Fact]
    public async Task DeactivateCheckout_IsASignedEmptyPostAndAnswersTheCheckout()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Post,
            CoinbaseCommerceSamples.DeactivatePath(),
            HttpStatusCode.OK,
            CoinbaseCommerceSamples.Checkout("DEACTIVATED"));

        var checkout = await ClientOver(handler, new()).DeactivateCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(string.Empty, request.Body);
        Assert.False(request.Headers.ContainsKey("X-Idempotency-Key"));
        using var claims = CoinbaseCommerceTokens.Claims(CoinbaseCommerceTokens.FromHeader(request.Headers["Authorization"]));
        Assert.Equal(
            $"POST business.coinbase.com{CoinbaseCommerceSamples.DeactivatePath()}",
            claims.RootElement.GetProperty("uri").GetString());
        Assert.Equal("DEACTIVATED", checkout?.Status);
    }

    /// <summary>
    /// A refused deactivation is the answer null, because Coinbase deactivates only an open checkout; a fault of the
    /// server, a limit and an unreadable answer are not, and are raised.
    /// </summary>
    /// <param name="status">The status Coinbase answers.</param>
    /// <param name="refusal"><see langword="true"/> when the answer is the null of a refusal.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.BadRequest, true)]
    [InlineData(HttpStatusCode.Forbidden, true)]
    [InlineData(HttpStatusCode.NotFound, true)]
    [InlineData(HttpStatusCode.TooManyRequests, false)]
    [InlineData(HttpStatusCode.InternalServerError, false)]
    public async Task DeactivateCheckout_FailureAnswer_IsNullOnlyForARefusal(HttpStatusCode status, bool refusal)
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Post, CoinbaseCommerceSamples.DeactivatePath(), status, CoinbaseCommerceSamples.Error());
        var client = ClientOver(handler, new());

        if (refusal)
        {
            Assert.Null(await client.DeactivateCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default));
        }
        else
        {
            await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
                () => client.DeactivateCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default));
        }
    }

    /// <summary>
    /// An answer to a deactivation that is not a checkout is unreadable and is raised.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task DeactivateCheckout_AnswerThatIsNotJson_IsUnreadable()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Post, CoinbaseCommerceSamples.DeactivatePath(), HttpStatusCode.OK, "<html>ok</html>");

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => ClientOver(handler, new()).DeactivateCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default));

        Assert.Equal(CoinbaseCommerceFailureKind.Unreadable, ex.Kind);
    }

    /// <summary>
    /// The key check is a signed GET of the checkouts collection without a query, and its answer is not read.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CheckApiKey_IsASignedGetOfTheCollectionWithoutAQuery()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, CoinbaseCommerceSamples.CheckoutsPath(), HttpStatusCode.OK, "<not json>");

        await ClientOver(handler, new()).CheckApiKeyAsync(default);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(string.Empty, request.Query);
        using var claims = CoinbaseCommerceTokens.Claims(CoinbaseCommerceTokens.FromHeader(request.Headers["Authorization"]));
        Assert.Equal(
            $"GET business.coinbase.com{CoinbaseCommerceSamples.CheckoutsPath()}",
            claims.RootElement.GetProperty("uri").GetString());
    }

    /// <summary>
    /// A key Coinbase rejects is reported as rejected, not raised.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CheckApiKey_RejectedKey_IsReportedAsRejected()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get, CoinbaseCommerceSamples.CheckoutsPath(), HttpStatusCode.Unauthorized, CoinbaseCommerceSamples.Error());

        var check = await ClientOver(handler, new()).CheckApiKeyAsync(default);

        Assert.Equal(CoinbaseCommerceKeyCheckOutcome.Rejected, check.Outcome);
        Assert.Null(check.Detail);
    }

    /// <summary>
    /// A Coinbase that fails is reported as not answered, with a detail that names no answer text.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CheckApiKey_ServerFailure_IsReportedAsNotAnswered()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get, CoinbaseCommerceSamples.CheckoutsPath(), HttpStatusCode.InternalServerError, CoinbaseCommerceSamples.Error());

        var check = await ClientOver(handler, new()).CheckApiKeyAsync(default);

        Assert.Equal(CoinbaseCommerceKeyCheckOutcome.NotAnswered, check.Outcome);
        Assert.Contains("HTTP 500", check.Detail, StringComparison.Ordinal);
    }

    /// <summary>
    /// A read is sent to the API host with a signed token as a bearer credential and no idempotency key.
    /// </summary>
    [Fact]
    public async Task GetCheckout_IsAuthorisedWithASignedBearerToken()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(),
            HttpStatusCode.OK,
            CoinbaseCommerceSamples.Checkout("COMPLETED"));

        var checkout = await ClientOver(handler, new()).GetCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("business.coinbase.com", request.Host);
        Assert.Equal(3, CoinbaseCommerceTokens.FromHeader(request.Headers["Authorization"]).Split('.').Length);
        Assert.Contains("application/json", request.Headers["Accept"], StringComparison.Ordinal);
        Assert.False(request.Headers.ContainsKey("X-Idempotency-Key"));
        Assert.Equal(CoinbaseCommerceSamples.CheckoutId, checkout?.Id);
    }

    /// <summary>
    /// The token names the request it is sent with: the method, the host and the path of the mode.
    /// </summary>
    [Fact]
    public async Task GetCheckout_TheTokenNamesTheRequest()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(),
            HttpStatusCode.OK,
            CoinbaseCommerceSamples.Checkout("ACTIVE"));

        await ClientOver(handler, new()).GetCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default);

        var token = CoinbaseCommerceTokens.FromHeader(Assert.Single(handler.Requests).Headers["Authorization"]);
        using var claims = CoinbaseCommerceTokens.Claims(token);
        Assert.Equal(
            $"GET business.coinbase.com{CoinbaseCommerceSamples.CheckoutPath()}",
            claims.RootElement.GetProperty("uri").GetString());
    }

    /// <summary>
    /// The token of a create names the POST, the host and the path of the mode, the sandbox segment included, so it is
    /// good for that one request only.
    /// </summary>
    /// <param name="sandbox"><see langword="true"/> for the sandbox, <see langword="false"/> for live.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CreateCheckout_TheTokenNamesThePostOfTheMode(bool sandbox)
    {
        var mode = sandbox ? CoinbaseCommerceMode.Sandbox : CoinbaseCommerceMode.Live;
        var handler = new FakeHttpMessageHandler();
        var path = CoinbaseCommerceSamples.CheckoutsPath(sandbox);
        handler.Reply(HttpMethod.Post, path, HttpStatusCode.Created, CoinbaseCommerceSamples.Checkout("ACTIVE"));

        await ClientOver(handler, new(), mode: mode).CreateCheckoutAsync(
            CoinbaseCommerceSamples.Instruction,
            CoinbaseCommerceSamples.Euro,
            "key",
            default);

        var token = CoinbaseCommerceTokens.FromHeader(Assert.Single(handler.Requests).Headers["Authorization"]);
        using var claims = CoinbaseCommerceTokens.Claims(token);
        Assert.Equal($"POST business.coinbase.com{path}", claims.RootElement.GetProperty("uri").GetString());
    }

    /// <summary>
    /// The token of a refund names the POST, the host and the refund path of the mode, the sandbox segment included.
    /// </summary>
    /// <param name="sandbox"><see langword="true"/> for the sandbox, <see langword="false"/> for live.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RefundCheckout_TheTokenNamesThePostOfTheMode(bool sandbox)
    {
        var mode = sandbox ? CoinbaseCommerceMode.Sandbox : CoinbaseCommerceMode.Live;
        var handler = new FakeHttpMessageHandler();
        var path = CoinbaseCommerceSamples.RefundPath(sandbox: sandbox);
        var result = CoinbaseCommerceSamples.RefundResult(CoinbaseCommerceSamples.Refund());
        handler.Reply(HttpMethod.Post, path, HttpStatusCode.OK, result);

        await RefundWith(ClientOver(handler, new(), mode: mode), "key");

        var token = CoinbaseCommerceTokens.FromHeader(Assert.Single(handler.Requests).Headers["Authorization"]);
        using var claims = CoinbaseCommerceTokens.Claims(token);
        Assert.Equal($"POST business.coinbase.com{path}", claims.RootElement.GetProperty("uri").GetString());
    }

    /// <summary>
    /// The sandbox and live are told apart by the path alone, on the same host.
    /// </summary>
    /// <param name="sandbox"><see langword="true"/> for the sandbox, <see langword="false"/> for live.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetCheckout_UsesThePathOfTheMode(bool sandbox)
    {
        var mode = sandbox ? CoinbaseCommerceMode.Sandbox : CoinbaseCommerceMode.Live;
        var handler = new FakeHttpMessageHandler();
        var path = CoinbaseCommerceSamples.CheckoutPath(sandbox: sandbox);
        handler.Reply(HttpMethod.Get, path, HttpStatusCode.OK, CoinbaseCommerceSamples.Checkout("ACTIVE"));

        await ClientOver(handler, new(), mode: mode).GetCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(path, request.Path);
        Assert.Equal("business.coinbase.com", request.Host);
    }

    /// <summary>
    /// The status, the original amount and currency, the payment page and the refunds are read from the checkout.
    /// </summary>
    [Fact]
    public async Task GetCheckout_ReadsTheStatusTheAmountAndTheRefunds()
    {
        var handler = new FakeHttpMessageHandler();
        var body = CoinbaseCommerceSamples.Checkout(
            "PARTIALLY_REFUNDED",
            "25.00",
            "EUR",
            CoinbaseCommerceSamples.CheckoutId,
            CoinbaseCommerceSamples.PaymentUrl,
            CoinbaseCommerceSamples.Refund(CoinbaseCommerceSamples.RefundId, "COMPLETED", "why", "5.00", "EUR"));
        handler.Reply(HttpMethod.Get, CoinbaseCommerceSamples.CheckoutPath(), HttpStatusCode.OK, body);

        var checkout = await ClientOver(handler, new()).GetCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.NotNull(checkout);
        Assert.Equal("PARTIALLY_REFUNDED", checkout.Status);
        Assert.Equal("25.00", checkout.FiatAmount);
        Assert.Equal("EUR", checkout.FiatCurrency);
        Assert.Equal(CoinbaseCommerceSamples.PaymentUrl, checkout.Url);
        Assert.Equal(
            new CoinbaseCommerceRefund(CoinbaseCommerceSamples.RefundId, "COMPLETED", "why", "5.00", "EUR"),
            Assert.Single(checkout.Refunds));
    }

    /// <summary>
    /// A null entry in the refunds is dropped instead of failing the whole read.
    /// </summary>
    [Fact]
    public async Task GetCheckout_DropsNullRefunds()
    {
        var handler = new FakeHttpMessageHandler();
        var body = CoinbaseCommerceSamples.Checkout(
            "PARTIALLY_REFUNDED",
            "25.00",
            "EUR",
            CoinbaseCommerceSamples.CheckoutId,
            CoinbaseCommerceSamples.PaymentUrl,
            "null",
            CoinbaseCommerceSamples.Refund());
        handler.Reply(HttpMethod.Get, CoinbaseCommerceSamples.CheckoutPath(), HttpStatusCode.OK, body);

        var checkout = await ClientOver(handler, new()).GetCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.NotNull(checkout);
        Assert.Equal(CoinbaseCommerceSamples.RefundId, Assert.Single(checkout.Refunds).Id);
    }

    /// <summary>
    /// A checkout without refunds reads with an empty list, not a missing one.
    /// </summary>
    [Fact]
    public async Task GetCheckout_WithoutRefunds_HasAnEmptyList()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(),
            HttpStatusCode.OK,
            CoinbaseCommerceSamples.Checkout("ACTIVE"));

        var checkout = await ClientOver(handler, new()).GetCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.NotNull(checkout);
        Assert.Empty(checkout.Refunds);
    }

    /// <summary>
    /// An id that holds path characters cannot change the path of the call.
    /// </summary>
    [Fact]
    public async Task GetCheckout_EscapesTheIdInThePath()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            "/sandbox/api/v1/checkouts/a%2Fb%3Fc",
            HttpStatusCode.OK,
            CoinbaseCommerceSamples.Checkout("ACTIVE"));

        await ClientOver(handler, new()).GetCheckoutAsync("a/b?c", default);

        Assert.Equal("/sandbox/api/v1/checkouts/a%2Fb%3Fc", Assert.Single(handler.Requests).Path);
    }

    /// <summary>
    /// A checkout Coinbase does not know is answered as no checkout, not raised.
    /// </summary>
    [Fact]
    public async Task GetCheckout_NotFound_AnswersNull()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(),
            HttpStatusCode.NotFound,
            CoinbaseCommerceSamples.Error("not_found"));

        var checkout = await ClientOver(handler, new()).GetCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.Null(checkout);
    }

    /// <summary>
    /// A 404 that does not name the documented <c>not_found</c> error type proves nothing about the checkout: an HTML
    /// page of a proxy, an answer with no error type and one that names another type are raised as a refusal, never
    /// read as a missing checkout.
    /// </summary>
    /// <param name="body">The body of the 404 answer.</param>
    [Theory]
    [InlineData("<html><body>404 Not Found</body></html>")]
    [InlineData("{ \"message\": \"no such page\" }")]
    [InlineData("")]
    [InlineData("{ \"errorType\": \"forbidden\" }")]
    [InlineData("{ \"errorType\": \"Not_Found\" }")]
    public async Task GetCheckout_ANotFoundWithoutTheDocumentedErrorType_IsRaisedAsARefusal(string body)
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, CoinbaseCommerceSamples.CheckoutPath(), HttpStatusCode.NotFound, body);

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => ClientOver(handler, new()).GetCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default));

        Assert.Equal(CoinbaseCommerceFailureKind.Refused, ex.Kind);
    }

    /// <summary>
    /// Any other refusal of a read is raised, never read as a missing checkout.
    /// </summary>
    [Fact]
    public async Task GetCheckout_OtherRefusal_IsRaised()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(),
            HttpStatusCode.Unauthorized,
            CoinbaseCommerceSamples.Error("unauthorized"));

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => ClientOver(handler, new()).GetCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default));

        Assert.Equal(CoinbaseCommerceFailureKind.Refused, ex.Kind);
    }

    /// <summary>
    /// A checkout is created with the amount as text, the currency, the order number as the metadata reference, the
    /// payer returned to the host's address, and the idempotency key in its header.
    /// </summary>
    [Fact]
    public async Task CreateCheckout_SendsTheAmountTheReferenceAndTheIdempotencyKey()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Post,
            CoinbaseCommerceSamples.CheckoutsPath(),
            HttpStatusCode.Created,
            CoinbaseCommerceSamples.Checkout("ACTIVE"));
        var key = CoinbaseCommerceRequestIds.ForCheckout(CoinbaseCommerceSamples.Instruction.OrderNumber);

        var checkout = await ClientOver(handler, new()).CreateCheckoutAsync(
            CoinbaseCommerceSamples.Instruction,
            CoinbaseCommerceSamples.Euro,
            key,
            default);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(key, request.Headers["X-Idempotency-Key"]);
        using var body = JsonDocument.Parse(request.Body);
        var root = body.RootElement;
        Assert.Equal("25.00", root.GetProperty("amount").GetString());
        Assert.Equal("EUR", root.GetProperty("currency").GetString());
        Assert.Equal("Invoice 1001", root.GetProperty("description").GetString());
        Assert.Equal("INV-1001-1", root.GetProperty("metadata").GetProperty("reference").GetString());
        Assert.Equal("https://billing.example.test/return", root.GetProperty("successRedirectUrl").GetString());
        Assert.Equal("https://billing.example.test/return", root.GetProperty("failRedirectUrl").GetString());
        Assert.Equal(CoinbaseCommerceSamples.CheckoutId, checkout.Id);
    }

    /// <summary>
    /// A currency with no minor unit is written as a whole number.
    /// </summary>
    [Fact]
    public async Task CreateCheckout_AWholeUnitCurrency_IsWrittenWithoutDecimals()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Post,
            CoinbaseCommerceSamples.CheckoutsPath(),
            HttpStatusCode.Created,
            CoinbaseCommerceSamples.Checkout("ACTIVE"));
        var instruction = CoinbaseCommerceSamples.Instruction with { AmountMinor = 3000 };

        await ClientOver(handler, new()).CreateCheckoutAsync(instruction, new("JPY", "392", 0), "key", default);

        using var body = JsonDocument.Parse(Assert.Single(handler.Requests).Body);
        Assert.Equal("3000", body.RootElement.GetProperty("amount").GetString());
        Assert.Equal("JPY", body.RootElement.GetProperty("currency").GetString());
    }

    /// <summary>
    /// A blank description falls back to the order number, and a long one is cut to the 500 characters Coinbase takes.
    /// </summary>
    [Fact]
    public async Task CreateCheckout_TheDescriptionFallsBackAndIsBounded()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Post,
            CoinbaseCommerceSamples.CheckoutsPath(),
            HttpStatusCode.Created,
            CoinbaseCommerceSamples.Checkout("ACTIVE"));
        var client = ClientOver(handler, new());

        var blankDescription = CoinbaseCommerceSamples.Instruction with { Description = " " };
        var longDescription = CoinbaseCommerceSamples.Instruction with { Description = new string('d', 501) };

        await client.CreateCheckoutAsync(blankDescription, CoinbaseCommerceSamples.Euro, "key", default);
        await client.CreateCheckoutAsync(longDescription, CoinbaseCommerceSamples.Euro, "key", default);

        using var blank = JsonDocument.Parse(handler.Requests[0].Body);
        using var longest = JsonDocument.Parse(handler.Requests[1].Body);
        Assert.Equal("INV-1001-1", blank.RootElement.GetProperty("description").GetString());
        Assert.Equal(new string('d', 500), longest.RootElement.GetProperty("description").GetString());
    }

    /// <summary>
    /// A refund is sent with the amount as text, the currency, the reason and the idempotency key in its header, and
    /// answers the refund the API made.
    /// </summary>
    [Fact]
    public async Task RefundCheckout_SendsTheAmountTheReasonAndTheIdempotencyKey()
    {
        var handler = new FakeHttpMessageHandler();
        var result = CoinbaseCommerceSamples.RefundResult(CoinbaseCommerceSamples.Refund());
        handler.Reply(HttpMethod.Post, CoinbaseCommerceSamples.RefundPath(), HttpStatusCode.OK, result);

        var refund = await ClientOver(handler, new()).RefundCheckoutAsync(
            CoinbaseCommerceSamples.CheckoutId,
            500,
            CoinbaseCommerceSamples.Euro,
            "key-1",
            "the reason",
            default);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("key-1", request.Headers["X-Idempotency-Key"]);
        using var body = JsonDocument.Parse(request.Body);
        Assert.Equal("5.00", body.RootElement.GetProperty("amount").GetString());
        Assert.Equal("EUR", body.RootElement.GetProperty("currency").GetString());
        Assert.Equal("the reason", body.RootElement.GetProperty("reason").GetString());
        Assert.Equal(CoinbaseCommerceSamples.RefundId, refund.Id);
    }

    /// <summary>
    /// A refund answer that holds no refund is an unreadable answer.
    /// </summary>
    [Fact]
    public async Task RefundCheckout_AnAnswerWithoutARefund_IsUnreadable()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Post,
            CoinbaseCommerceSamples.RefundPath(),
            HttpStatusCode.OK,
            CoinbaseCommerceSamples.RefundResult(null));

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => RefundWith(ClientOver(handler, new()), "key"));

        Assert.Equal(CoinbaseCommerceFailureKind.Unreadable, ex.Kind);
    }

    /// <summary>
    /// A request id that is not a valid header value stops the call before anything is sent, instead of sending it
    /// without its idempotency key.
    /// </summary>
    [Fact]
    public async Task RefundCheckout_WithAKeyThatIsNotAHeaderValue_SendsNothing()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Post,
            CoinbaseCommerceSamples.RefundPath(),
            HttpStatusCode.OK,
            CoinbaseCommerceSamples.RefundResult(CoinbaseCommerceSamples.Refund()));
        var client = ClientOver(handler, new());

        await Assert.ThrowsAsync<FormatException>(
            () => RefundWith(client, "key\nbad"));

        Assert.Empty(handler.Requests);
    }

    /// <summary>
    /// A refusal reports the operation, the status and the documented error type, and nothing of the body, the key or
    /// the token.
    /// </summary>
    [Fact]
    public async Task Failure_ReportsOnlyTheOperationTheStatusAndTheErrorType()
    {
        var handler = new FakeHttpMessageHandler();
        var body = CoinbaseCommerceSamples.Error("invalid_request");
        handler.Reply(HttpMethod.Post, CoinbaseCommerceSamples.RefundPath(), HttpStatusCode.BadRequest, body);
        var logger = new CapturingLogger<CoinbaseCommerceApiClientTests>();
        var client = ClientOver(handler, logger);

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => RefundWith(client, "key"));

        Assert.Equal(CoinbaseCommerceFailureKind.Refused, ex.Kind);
        Assert.Equal("Coinbase Commerce refund checkout failed: HTTP 400 invalid_request.", ex.Message);
        var token = CoinbaseCommerceTokens.FromHeader(Assert.Single(handler.Requests).Headers["Authorization"]);
        Assert.DoesNotContain(CoinbaseCommerceSamples.LeakMarker, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("41deb8d59a9dc9a7", ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(token, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("PRIVATE KEY", ex.ToString(), StringComparison.Ordinal);
        Assert.All(logger.Entries, entry => Assert.DoesNotContain(token, entry.Message, StringComparison.Ordinal));
        Assert.All(
            logger.Entries,
            entry => Assert.DoesNotContain(
                CoinbaseCommerceSamples.LeakMarker,
                entry.Message,
                StringComparison.Ordinal));
    }

    /// <summary>
    /// The warning of a refusal names the operation, the status and the error type, and holds no secret.
    /// </summary>
    [Fact]
    public async Task Failure_WritesAWarningWithTheOperationTheStatusAndTheErrorType()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(),
            HttpStatusCode.TooManyRequests,
            CoinbaseCommerceSamples.Error("rate_limit_exceeded"));
        var logger = new CapturingLogger<CoinbaseCommerceApiClientTests>();

        await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => ClientOver(handler, logger).GetCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default));

        var warning = Assert.Single(logger.Warnings);
        Assert.Equal("Coinbase Commerce {Operation} answered HTTP {Status} {ErrorType}", warning.Template);
        Assert.Equal("Coinbase Commerce get checkout answered HTTP 429 rate_limit_exceeded", warning.Message);
    }

    /// <summary>
    /// An error type outside the documented list, in another case or with anything added, is not reported.
    /// </summary>
    /// <param name="errorType">The error type the body carries.</param>
    [Theory]
    [InlineData("Invalid_Request")]
    [InlineData("invalid-request")]
    [InlineData("invalid_request\nsecret")]
    [InlineData("a_type_coinbase_adds_later")]
    [InlineData("")]
    public async Task Failure_WithAnErrorTypeOutsideTheList_ReportsNoErrorType(string errorType)
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(),
            HttpStatusCode.BadRequest,
            CoinbaseCommerceSamples.Error(errorType));

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => ClientOver(handler, new()).GetCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default));

        Assert.Equal("Coinbase Commerce get checkout failed: HTTP 400.", ex.Message);
    }

    /// <summary>
    /// The warning of a refusal whose answer names no error type ends after the status, with no trailing space.
    /// </summary>
    [Fact]
    public async Task Failure_WithoutAnErrorType_WritesAWarningWithoutATrailingSpace()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(),
            HttpStatusCode.BadGateway,
            "<html></html>");
        var logger = new CapturingLogger<CoinbaseCommerceApiClientTests>();

        await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => ClientOver(handler, logger).GetCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default));

        var warning = Assert.Single(logger.Warnings);
        Assert.Equal("Coinbase Commerce {Operation} answered HTTP {Status}", warning.Template);
        Assert.Equal("Coinbase Commerce get checkout answered HTTP 502", warning.Message);
    }

    /// <summary>
    /// An error page that is not JSON still reports the status.
    /// </summary>
    [Fact]
    public async Task Failure_WithAnHtmlBody_ReportsTheStatusAlone()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(),
            HttpStatusCode.BadGateway,
            "<html>secret page</html>");

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => ClientOver(handler, new()).GetCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default));

        Assert.Equal("Coinbase Commerce get checkout failed: HTTP 502.", ex.Message);
    }

    /// <summary>
    /// A failure status is told apart by its kind: a refusal, too many calls, or an outage on Coinbase's side, so a
    /// caller can tell a retry later from a permanent refusal without reading a message.
    /// </summary>
    /// <param name="status">The HTTP status of the failure answer.</param>
    /// <param name="kind">The name of the kind it must be raised as.</param>
    [Theory]
    [InlineData(HttpStatusCode.BadRequest, nameof(CoinbaseCommerceFailureKind.Refused))]
    [InlineData(HttpStatusCode.Unauthorized, nameof(CoinbaseCommerceFailureKind.Refused))]
    [InlineData(HttpStatusCode.Forbidden, nameof(CoinbaseCommerceFailureKind.Refused))]
    [InlineData(HttpStatusCode.Conflict, nameof(CoinbaseCommerceFailureKind.Refused))]
    [InlineData(HttpStatusCode.RequestEntityTooLarge, nameof(CoinbaseCommerceFailureKind.Refused))]
    [InlineData(HttpStatusCode.TooManyRequests, nameof(CoinbaseCommerceFailureKind.RateLimited))]
    [InlineData(HttpStatusCode.InternalServerError, nameof(CoinbaseCommerceFailureKind.ServerError))]
    [InlineData(HttpStatusCode.BadGateway, nameof(CoinbaseCommerceFailureKind.ServerError))]
    [InlineData(HttpStatusCode.ServiceUnavailable, nameof(CoinbaseCommerceFailureKind.ServerError))]
    public async Task Failure_StatusDecidesTheKind(HttpStatusCode status, string kind)
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Post,
            CoinbaseCommerceSamples.CheckoutsPath(),
            status,
            CoinbaseCommerceSamples.Error());

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => ClientOver(handler, new()).CreateCheckoutAsync(
                CoinbaseCommerceSamples.Instruction,
                CoinbaseCommerceSamples.Euro,
                "key",
                default));

        Assert.Equal(Enum.Parse<CoinbaseCommerceFailureKind>(kind), ex.Kind);
        Assert.Equal($"Coinbase Commerce create checkout failed: HTTP {(int)status} invalid_request.", ex.Message);
    }

    /// <summary>
    /// A missing checkout is told apart from every other refusal by its kind when a create asks for one.
    /// </summary>
    [Fact]
    public async Task Failure_NotFound_HasItsOwnKind()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Post,
            CoinbaseCommerceSamples.RefundPath(),
            HttpStatusCode.NotFound,
            CoinbaseCommerceSamples.Error("not_found"));

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => RefundWith(ClientOver(handler, new()), "key"));

        Assert.Equal(CoinbaseCommerceFailureKind.NotFound, ex.Kind);
    }

    /// <summary>
    /// A success answer that is not the JSON the call promises is an unreadable answer with no status and no inner
    /// exception.
    /// </summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[1, 2]")]
    [InlineData("{ \"id\": 5 }")]
    public async Task Read_AnUnreadableSuccessBody_IsAnUnreadableFailureWithNoStatus(string body)
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, CoinbaseCommerceSamples.CheckoutPath(), HttpStatusCode.OK, body);

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => ClientOver(handler, new()).GetCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default));

        Assert.Equal(CoinbaseCommerceFailureKind.Unreadable, ex.Kind);
        Assert.Equal("Coinbase Commerce get checkout failed: the answer was not readable.", ex.Message);
        Assert.Null(ex.InnerException);
    }

    /// <summary>
    /// A member that differs from the documented name only in case is not read, so an answer of another shape never
    /// reads as the expected one.
    /// </summary>
    [Fact]
    public async Task GetCheckout_MembersInAnotherCase_AreNotRead()
    {
        var handler = new FakeHttpMessageHandler();
        var body = "{ \"ID\": \"68f7a946db0529ea9b6d3a12\", \"STATUS\": \"COMPLETED\", \"FiatAmount\": \"25.00\" }";
        handler.Reply(HttpMethod.Get, CoinbaseCommerceSamples.CheckoutPath(), HttpStatusCode.OK, body);

        var checkout = await ClientOver(handler, new()).GetCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.NotNull(checkout);
        Assert.Null(checkout.Id);
        Assert.Null(checkout.Status);
        Assert.Null(checkout.FiatAmount);
    }

    /// <summary>
    /// A broken connection is a transport failure that does not repeat what the transport said, not in the message and
    /// not in the whole exception text a host or a logger prints, because the cause is not kept.
    /// </summary>
    [Fact]
    public async Task Transport_ABrokenConnection_IsATransportFailure()
    {
        var logger = new CapturingLogger<CoinbaseCommerceApiClientTests>();
        var client = ClientOver(new ThrowingHttpMessageHandler(), logger);

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => client.GetCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default));

        Assert.Equal(CoinbaseCommerceFailureKind.Transport, ex.Kind);
        Assert.Null(ex.InnerException);
        Assert.Equal("Coinbase Commerce get checkout failed: could not be reached.", ex.Message);
        Assert.DoesNotContain("connection_marker_secret", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("connection_marker_secret", ex.ToString(), StringComparison.Ordinal);
        var warning = Assert.Single(logger.Warnings);
        Assert.Equal("Coinbase Commerce {Operation} could not be reached: {Reason}", warning.Template);
        Assert.Equal("Coinbase Commerce get checkout could not be reached: Transport", warning.Message);
    }

    /// <summary>
    /// A body that breaks after the headers have arrived is a transport failure that keeps neither the cause nor its
    /// text, in the message, the exception text or the log.
    /// </summary>
    [Fact]
    public async Task Transport_ABodyThatBreaksWhileRead_IsATransportFailure()
    {
        var handler = new FakeHttpMessageHandler();
        handler.ReplyWith(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(),
            new FakeReply(HttpStatusCode.OK, string.Empty, BodyReadFails: true));
        var logger = new CapturingLogger<CoinbaseCommerceApiClientTests>();

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => ClientOver(handler, logger).GetCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default));

        Assert.Equal(CoinbaseCommerceFailureKind.Transport, ex.Kind);
        Assert.Null(ex.InnerException);
        Assert.DoesNotContain(FailingReadStream.ConnectionDetail, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(FailingReadStream.ConnectionDetail, ex.ToString(), StringComparison.Ordinal);
        var warning = Assert.Single(logger.Warnings);
        Assert.Equal("Coinbase Commerce get checkout could not be reached: Transport", warning.Message);
        Assert.DoesNotContain(FailingReadStream.ConnectionDetail, warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A refund whose answer breaks while read is reported as a transport failure, and the request was sent once.
    /// </summary>
    [Fact]
    public async Task Transport_ARefundBodyThatBreaksWhileRead_IsATransportFailure()
    {
        var handler = new FakeHttpMessageHandler();
        handler.ReplyWith(
            HttpMethod.Post,
            CoinbaseCommerceSamples.RefundPath(),
            new FakeReply(HttpStatusCode.OK, string.Empty, BodyReadFails: true));

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => RefundWith(ClientOver(handler, new()), "key"));

        Assert.Single(handler.Requests);
        Assert.Equal(CoinbaseCommerceFailureKind.Transport, ex.Kind);
    }

    /// <summary>
    /// A call that is not answered within 30 seconds on the clock of the client is a timeout, with no real waiting.
    /// </summary>
    [Fact]
    public async Task Timeout_ACallNobodyAnswers_IsATimeoutAfterThirtySeconds()
    {
        var time = new FakeTimeProvider();
        var logger = new CapturingLogger<CoinbaseCommerceApiClientTests>();
        var client = ClientOver(new HangingHttpMessageHandler(), logger, time);

        var call = client.GetCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default);
        time.Advance(TimeSpan.FromSeconds(29));
        Assert.False(call.IsCompleted);
        time.Advance(TimeSpan.FromSeconds(2));
        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(() => call);

        Assert.Equal(CoinbaseCommerceFailureKind.Timeout, ex.Kind);
        Assert.Null(ex.InnerException);
        Assert.Equal("Coinbase Commerce get checkout failed: timed out.", ex.Message);
        var warning = Assert.Single(logger.Warnings);
        Assert.Equal("Coinbase Commerce {Operation} timed out", warning.Template);
        Assert.Equal("Coinbase Commerce get checkout timed out", warning.Message);
    }

    /// <summary>
    /// A cancellation the caller asked for stays a cancellation and is not turned into a failure.
    /// </summary>
    [Fact]
    public async Task Cancellation_ByTheCaller_IsNotWrapped()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(),
            HttpStatusCode.OK,
            CoinbaseCommerceSamples.Checkout("ACTIVE"));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => ClientOver(handler, new()).GetCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, cts.Token));
    }

    /// <summary>
    /// The HTTP client the plugin sends on does not follow a redirect, which is the rule a host of 3.7.0 or later keeps
    /// for the client it gives a payment plugin; the SDK contract check proves it against a local listener.
    /// </summary>
    /// <returns>A task that completes when the check has run.</returns>
    [Fact]
    public async Task HttpClient_RedirectAnswer_IsNotFollowed()
    {
        await PluginHttpContract.AssertRedirectIsNotFollowedAsync(
            () => new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }));
    }

    /// <summary>
    /// The warnings the client writes are at the warning level, so a test can find them.
    /// </summary>
    [Fact]
    public async Task Failure_WarningsAreAtTheWarningLevel()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(),
            HttpStatusCode.Forbidden,
            CoinbaseCommerceSamples.Error("forbidden"));
        var logger = new CapturingLogger<CoinbaseCommerceApiClientTests>();

        await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => ClientOver(handler, logger).GetCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default));

        Assert.Equal(LogLevel.Warning, Assert.Single(logger.Entries).Level);
    }

    /// <summary>
    /// An answer longer than the limit is refused whatever its status and whether or not it announces its length. The
    /// body is otherwise a good checkout, so only its size can make the client refuse it.
    /// </summary>
    /// <param name="status">The HTTP status of the oversized answer.</param>
    /// <param name="announcesLength">Whether the answer announces the length of its body.</param>
    [Theory]
    [InlineData(HttpStatusCode.OK, true)]
    [InlineData(HttpStatusCode.OK, false)]
    [InlineData(HttpStatusCode.InternalServerError, true)]
    [InlineData(HttpStatusCode.InternalServerError, false)]
    public async Task Answer_OverTheLimit_IsTooLarge(HttpStatusCode status, bool announcesLength)
    {
        var handler = new FakeHttpMessageHandler();
        var body = CoinbaseCommerceSamples.PadTo(
            CoinbaseCommerceSamples.Checkout("COMPLETED"),
            CoinbaseCommerceApiClient.MaxResponseBytes + 1);
        handler.ReplyWith(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(),
            new FakeReply(status, body, AnnouncesLength: announcesLength));

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => ClientOver(handler, new()).GetCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default));

        Assert.Equal(CoinbaseCommerceFailureKind.TooLarge, ex.Kind);
        Assert.Equal("Coinbase Commerce get checkout failed: the answer was too large.", ex.Message);
    }

    /// <summary>
    /// An answer exactly as long as the limit is still read, whether or not it announces its length.
    /// </summary>
    /// <param name="announcesLength">Whether the answer announces the length of its body.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Answer_AtTheLimit_IsRead(bool announcesLength)
    {
        var handler = new FakeHttpMessageHandler();
        var body = CoinbaseCommerceSamples.PadTo(
            CoinbaseCommerceSamples.Checkout("COMPLETED"),
            CoinbaseCommerceApiClient.MaxResponseBytes);
        handler.ReplyWith(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(),
            new FakeReply(HttpStatusCode.OK, body, AnnouncesLength: announcesLength));

        var checkout = await ClientOver(handler, new()).GetCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.Equal(CoinbaseCommerceSamples.CheckoutId, checkout?.Id);
    }

    /// <summary>
    /// An answer that says it came from another host, as after a redirect, or over plain http, is never read or
    /// believed, though its body is a good checkout.
    /// </summary>
    /// <param name="finalAddress">The address the answer says it came from.</param>
    [Theory]
    [InlineData("https://evil.example.test/api/v1/checkouts/68f7a946db0529ea9b6d3a12")]
    [InlineData("https://business.coinbase.com.evil.example.test/api/v1/checkouts/68f7a946db0529ea9b6d3a12")]
    [InlineData("https://api.commerce.coinbase.com/charges/68f7a946db0529ea9b6d3a12")]
    [InlineData("http://business.coinbase.com/sandbox/api/v1/checkouts/68f7a946db0529ea9b6d3a12")]
    public async Task Answer_FromAnotherAddress_IsRedirectedAway(string finalAddress)
    {
        var handler = new FakeHttpMessageHandler();
        handler.ReplyWith(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(),
            new FakeReply(HttpStatusCode.OK, CoinbaseCommerceSamples.Checkout("COMPLETED"), new Uri(finalAddress)));
        var logger = new CapturingLogger<CoinbaseCommerceApiClientTests>();

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => ClientOver(handler, logger).GetCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default));

        Assert.Equal(CoinbaseCommerceFailureKind.RedirectedAway, ex.Kind);
        Assert.Equal("Coinbase Commerce get checkout failed: the answer came from another address.", ex.Message);
        Assert.Equal(
            "Coinbase Commerce get checkout was answered from a host that was not called",
            Assert.Single(logger.Warnings).Message);
    }

    /// <summary>
    /// An answer that does not say which request it answers cannot be vouched for, so it is refused.
    /// </summary>
    [Fact]
    public async Task Answer_WithoutItsRequest_IsRedirectedAway()
    {
        var handler = new FakeHttpMessageHandler();
        handler.ReplyWith(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(),
            new FakeReply(HttpStatusCode.OK, CoinbaseCommerceSamples.Checkout("COMPLETED"), KnowsItsRequest: false));

        var ex = await Assert.ThrowsAsync<CoinbaseCommerceApiException>(
            () => ClientOver(handler, new()).GetCheckoutAsync(CoinbaseCommerceSamples.CheckoutId, default));

        Assert.Equal(CoinbaseCommerceFailureKind.RedirectedAway, ex.Kind);
    }
}
