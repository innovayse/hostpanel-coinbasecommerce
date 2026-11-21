using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Authentication;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Exceptions.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure;

/// <summary>
/// Low-level HTTP client for the Checkouts API calls this plugin uses: create, read, deactivate and refund a
/// checkout, and one call that only checks the key. It turns every failure into a
/// <see cref="CoinbaseCommerceApiException"/> and never logs or reports the API
/// key, a signed token or a response body. Through <see cref="PluginHttp"/> an answer is read only up to
/// <see cref="MaxResponseBytes"/>, a call has <see cref="RequestTimeout"/> on its clock, and an answer is believed only
/// when it comes over https from the host that was called.
/// </summary>
internal sealed class CoinbaseCommerceApiClient : ICoinbaseCommerceApi
{
    /// <summary>
    /// The most bytes of an answer the client reads, for a success and for a failure alike; the answers it expects are
    /// a few kilobytes at most.
    /// </summary>
    public const int MaxResponseBytes = 1024 * 1024;

    /// <summary>
    /// The scheme the signed token is sent under.
    /// </summary>
    private const string BearerScheme = "Bearer";

    /// <summary>
    /// The header that makes a repeated call a no-op at Coinbase.
    /// </summary>
    private const string IdempotencyHeader = "X-Idempotency-Key";

    /// <summary>
    /// The media type of every request and answer.
    /// </summary>
    private const string JsonMediaType = "application/json";

    /// <summary>
    /// The warning for a refused call whose answer names no documented error type.
    /// </summary>
    private const string RefusalTemplate = "Coinbase Commerce {Operation} answered HTTP {Status}";

    /// <summary>
    /// The warning for a refused call whose answer names a documented error type.
    /// </summary>
    private const string RefusalWithTypeTemplate = RefusalTemplate + " {ErrorType}";

    /// <summary>
    /// The warning for a call that took longer than <see cref="RequestTimeout"/>.
    /// </summary>
    private const string TimeoutTemplate = "Coinbase Commerce {Operation} timed out";

    /// <summary>
    /// The warning for a call that did not complete; it names the fault, never the transport's words.
    /// </summary>
    private const string TransportTemplate = "Coinbase Commerce {Operation} could not be reached: {Reason}";

    /// <summary>
    /// The warning for an answer that came from another address than the one called.
    /// </summary>
    private const string UnexpectedHostTemplate =
        "Coinbase Commerce {Operation} was answered from a host that was not called";

    /// <summary>
    /// The longest one call may take, to its headers and again to its whole body, before a timeout.
    /// </summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// HTTP client used for every call to Coinbase.
    /// </summary>
    private readonly HttpClient _http;

    /// <summary>
    /// The environment the calls go to.
    /// </summary>
    private readonly CoinbaseCommerceMode _mode;

    /// <summary>
    /// Signs the token of every call; holds the private key of the API key.
    /// </summary>
    private readonly CoinbaseCommerceTokenSigner _signer;

    /// <summary>
    /// Structured logger; the key, the tokens and bodies are never logged.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Sends the calls, reads the answers within a limit and checks where an answer came from.
    /// </summary>
    private readonly PluginHttp _pluginHttp;

    /// <summary>
    /// The clock the timeout of a call runs on, and the one that tells whether an invoice due date is still ahead.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes the client.
    /// </summary>
    /// <param name="http">HTTP client used for every call.</param>
    /// <param name="mode">The environment the calls go to.</param>
    /// <param name="signer">Signs the token of every call.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="time">
    /// The clock the timeout of a call runs on, handed to <see cref="PluginHttp"/>, and the clock an expiry is
    /// compared with.
    /// </param>
    public CoinbaseCommerceApiClient(
        HttpClient http,
        CoinbaseCommerceMode mode,
        CoinbaseCommerceTokenSigner signer,
        ILogger logger,
        TimeProvider time)
    {
        _http = http;
        _mode = mode;
        _signer = signer;
        _logger = logger;
        _pluginHttp = new PluginHttp(time);
        _time = time;
    }

    /// <inheritdoc/>
    /// <exception cref="CoinbaseCommerceApiException">Coinbase refused the call or could not be reached.</exception>
    public async Task<CoinbaseCommerceCheckout> CreateCheckoutAsync(
        PaymentInstruction instruction,
        CoinbaseCommerceCurrency currency,
        string idempotencyKey,
        CancellationToken ct)
    {
        var body = JsonSerializer.Serialize(
            CoinbaseCommerceCheckoutRequestWire.For(instruction, currency, _time.GetUtcNow()));
        var operation = CoinbaseCommerceOperations.CreateCheckout;
        var path = CoinbaseCommerceEndpoints.Checkouts(_mode);
        var text = await SendAsync(HttpMethod.Post, path, operation, body, idempotencyKey, ct);
        return Read<CoinbaseCommerceCheckoutWire>(text, operation).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="CoinbaseCommerceApiException">Coinbase refused the call or could not be reached.</exception>
    public async Task<CoinbaseCommerceCheckout?> GetCheckoutAsync(string checkoutId, CancellationToken ct)
    {
        var operation = CoinbaseCommerceOperations.GetCheckout;
        var path = CoinbaseCommerceEndpoints.Checkout(_mode, checkoutId);
        try
        {
            var text = await SendAsync(HttpMethod.Get, path, operation, null, null, ct);
            return Read<CoinbaseCommerceCheckoutWire>(text, operation).ToDomain();
        }
        catch (CoinbaseCommerceApiException ex) when (ex.Kind == CoinbaseCommerceFailureKind.NotFound)
        {
            return null;
        }
    }

    /// <inheritdoc/>
    /// <exception cref="CoinbaseCommerceApiException">Coinbase refused the call or could not be reached.</exception>
    public async Task<CoinbaseCommerceRefund> RefundCheckoutAsync(
        string checkoutId,
        long amountMinor,
        CoinbaseCommerceCurrency currency,
        string idempotencyKey,
        string reason,
        CancellationToken ct)
    {
        var wire = new CoinbaseCommerceRefundRequestWire(
            PluginMoney.ToDecimalText(amountMinor, currency.Alpha),
            currency.Alpha,
            reason);
        var operation = CoinbaseCommerceOperations.RefundCheckout;
        var path = CoinbaseCommerceEndpoints.Refund(_mode, checkoutId);
        var body = JsonSerializer.Serialize(wire);
        var text = await SendAsync(HttpMethod.Post, path, operation, body, idempotencyKey, ct);
        var refund = Read<CoinbaseCommerceRefundResultWire>(text, operation).Refund
            ?? throw new CoinbaseCommerceApiException(operation, CoinbaseCommerceFailureKind.Unreadable);
        return refund.ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="CoinbaseCommerceApiException">Coinbase failed in a way other than refusing the call.</exception>
    public async Task<CoinbaseCommerceCheckout?> DeactivateCheckoutAsync(string checkoutId, CancellationToken ct)
    {
        var operation = CoinbaseCommerceOperations.DeactivateCheckout;
        var path = CoinbaseCommerceEndpoints.Deactivate(_mode, checkoutId);
        try
        {
            var text = await SendAsync(HttpMethod.Post, path, operation, null, null, ct);
            return Read<CoinbaseCommerceCheckoutWire>(text, operation).ToDomain();
        }
        catch (CoinbaseCommerceApiException ex) when (ex.Kind == CoinbaseCommerceFailureKind.Refused)
        {
            // Only an open checkout can be deactivated, so a refusal is an answer, not a failure: the caller reads the
            // checkout again to see what became of it.
            return null;
        }
    }

    /// <inheritdoc/>
    public async Task<CoinbaseCommerceKeyCheck> CheckApiKeyAsync(CancellationToken ct)
    {
        // The list is asked for without a query, because the token names the request path alone; the answer is only
        // proof that the key is accepted, so it is not read.
        var path = CoinbaseCommerceEndpoints.Checkouts(_mode);
        try
        {
            await SendAsync(HttpMethod.Get, path, CoinbaseCommerceOperations.CheckApiKey, null, null, ct);
            return new CoinbaseCommerceKeyCheck(CoinbaseCommerceKeyCheckOutcome.Accepted, null);
        }
        catch (CoinbaseCommerceApiException ex) when (ex.Kind == CoinbaseCommerceFailureKind.Refused)
        {
            // The call carries nothing but the key, so a refusal of it is the key being refused.
            return new CoinbaseCommerceKeyCheck(CoinbaseCommerceKeyCheckOutcome.Rejected, null);
        }
        catch (CoinbaseCommerceApiException ex)
        {
            return new CoinbaseCommerceKeyCheck(CoinbaseCommerceKeyCheckOutcome.NotAnswered, ex.Message);
        }
    }

    /// <summary>
    /// Sends an authorised call and returns the body of a success answer.
    /// </summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">The path below the API host.</param>
    /// <param name="operation">What is being done, for the error message.</param>
    /// <param name="jsonBody">The JSON body, or <see langword="null"/> for none.</param>
    /// <param name="idempotencyKey">The <c>X-Idempotency-Key</c>, or <see langword="null"/> for none.</param>
    /// <param name="ct">
    /// Cancellation token of the caller; a cancellation the caller asked for stays a cancellation.
    /// </param>
    /// <returns>The response body text.</returns>
    /// <exception cref="CoinbaseCommerceApiException">
    /// Coinbase answered with a failure status, answered from another host, answered with more than
    /// <see cref="MaxResponseBytes"/>, or could not be reached in time.
    /// </exception>
    /// <exception cref="InvalidOperationException">The private key of the API key cannot sign.</exception>
    private async Task<string> SendAsync(
        HttpMethod method,
        string path,
        string operation,
        string? jsonBody,
        string? idempotencyKey,
        CancellationToken ct)
    {
        var address = new Uri(CoinbaseCommerceHosts.ApiBaseAddress, path);
        using var request = new HttpRequestMessage(method, address);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        request.Headers.Authorization = new AuthenticationHeaderValue(
            BearerScheme,
            _signer.Sign(method, CoinbaseCommerceHosts.ApiHost, path));
        if (idempotencyKey is not null)
        {
            request.Headers.Add(IdempotencyHeader, idempotencyKey);
        }

        if (jsonBody is not null)
        {
            request.Content = new StringContent(jsonBody, Encoding.UTF8, JsonMediaType);
        }

        HttpStatusCode? status = null;
        try
        {
            using var response = await _pluginHttp.SendAsync(_http, request, RequestTimeout, ct);
            status = response.StatusCode;
            PluginHttp.EnsureFinalHost(response, address);
            var bytes = await _pluginHttp.ReadBoundedAsync(response, MaxResponseBytes, RequestTimeout, ct);
            var text = Encoding.UTF8.GetString(bytes);
            if (response.IsSuccessStatusCode)
            {
                return text;
            }

            throw Failure(operation, response.StatusCode, text);
        }
        catch (PluginHttpException ex)
        {
            throw Translate(ex, operation, status);
        }
    }

    /// <summary>
    /// Turns a fault of <see cref="PluginHttp"/> into the exception of this plugin. This is the one place the faults
    /// are mapped. The cause is dropped: it names nothing the message needs, and a network exception can carry parts of
    /// the request.
    /// </summary>
    /// <param name="fault">The fault.</param>
    /// <param name="operation">What was being done.</param>
    /// <param name="status">
    /// The HTTP status of the answer when its headers had arrived, or <see langword="null"/> when they had not.
    /// </param>
    /// <returns>The exception to throw.</returns>
    private CoinbaseCommerceApiException Translate(PluginHttpException fault, string operation, HttpStatusCode? status)
    {
        switch (fault.Fault)
        {
            case PluginHttpFault.TooLarge:
                return new CoinbaseCommerceApiException(operation, CoinbaseCommerceFailureKind.TooLarge, status);
            case PluginHttpFault.UnexpectedHost:
                _logger.LogWarning(UnexpectedHostTemplate, operation);
                return new CoinbaseCommerceApiException(operation, CoinbaseCommerceFailureKind.RedirectedAway, status);
            case PluginHttpFault.TimedOut:
                _logger.LogWarning(TimeoutTemplate, operation);
                return new CoinbaseCommerceApiException(operation, CoinbaseCommerceFailureKind.Timeout);
            default:
                _logger.LogWarning(TransportTemplate, operation, fault.Fault);
                return new CoinbaseCommerceApiException(operation, CoinbaseCommerceFailureKind.Transport);
        }
    }

    /// <summary>
    /// Builds the exception for a failure answer, taking only a documented error type from the body.
    /// </summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="status">The HTTP status.</param>
    /// <param name="text">The response body text; read for the error type and discarded.</param>
    /// <returns>The exception.</returns>
    private CoinbaseCommerceApiException Failure(string operation, HttpStatusCode status, string text)
    {
        string? errorType = null;
        try
        {
            errorType = CoinbaseCommerceErrorCodes.Bound(
                JsonSerializer.Deserialize<CoinbaseCommerceErrorWire>(text)?.ErrorType);
        }
        catch (JsonException)
        {
            // An HTML or empty error page: the status alone is reported.
        }

        if (errorType is null)
        {
            _logger.LogWarning(RefusalTemplate, operation, (int)status);
        }
        else
        {
            _logger.LogWarning(RefusalWithTypeTemplate, operation, (int)status, errorType);
        }

        return new CoinbaseCommerceApiException(operation, FailureKindOf(status, errorType), status, errorType);
    }

    /// <summary>
    /// Tells which kind of failure an HTTP status is, so a retry later differs from a refusal.
    /// </summary>
    /// <param name="status">The HTTP status of a failure answer.</param>
    /// <param name="errorType">
    /// The bounded error type of the answer, or <see langword="null"/> when it named none.
    /// </param>
    /// <returns>
    /// The kind. A 404 is <see cref="CoinbaseCommerceFailureKind.NotFound"/> only when Coinbase names the documented
    /// <c>not_found</c> error type; any other 404, such as the HTML page of a proxy or an answer with no error type,
    /// proves nothing about the checkout and is a refusal.
    /// </returns>
    private static CoinbaseCommerceFailureKind FailureKindOf(HttpStatusCode status, string? errorType)
    {
        // A missing checkout declines the payment, so the word of whatever answered is not enough: the Checkouts API
        // spec gives the not_found error type as the body of its 404 on a checkout, and only that body proves Coinbase
        // itself said the checkout is not there. Any other 404, such as the page of a proxy, stays a refusal and the
        // host asks again.
        return status switch
        {
            HttpStatusCode.NotFound when errorType == CoinbaseCommerceErrorCodes.NotFound
                => CoinbaseCommerceFailureKind.NotFound,
            HttpStatusCode.TooManyRequests => CoinbaseCommerceFailureKind.RateLimited,
            >= HttpStatusCode.InternalServerError => CoinbaseCommerceFailureKind.ServerError,
            _ => CoinbaseCommerceFailureKind.Refused,
        };
    }

    /// <summary>
    /// Reads a success body into a wire record.
    /// </summary>
    /// <typeparam name="T">The wire record.</typeparam>
    /// <param name="text">The response body text.</param>
    /// <param name="operation">What was being done, for the error message.</param>
    /// <returns>The record.</returns>
    /// <exception cref="CoinbaseCommerceApiException">The body is not the JSON the call promises.</exception>
    private static T Read<T>(string text, string operation)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(text)
                ?? throw new CoinbaseCommerceApiException(operation, CoinbaseCommerceFailureKind.Unreadable);
        }
        catch (JsonException)
        {
            // The parser's message can quote the body, so the cause is dropped.
            throw new CoinbaseCommerceApiException(operation, CoinbaseCommerceFailureKind.Unreadable);
        }
    }
}
