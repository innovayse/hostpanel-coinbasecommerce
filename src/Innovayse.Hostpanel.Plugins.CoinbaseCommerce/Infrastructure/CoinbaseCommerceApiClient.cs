using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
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
/// Low-level HTTP client for the Checkouts API calls this plugin uses: create a checkout, read a checkout and refund a
/// checkout. It turns every failure into a <see cref="CoinbaseCommerceApiException"/> and never logs or reports the API
/// key, a signed token or a response body. An answer is read only up to <see cref="MaxResponseBytes"/>, and only when
/// it comes over https from the host that was called.
/// </summary>
internal sealed class CoinbaseCommerceApiClient : ICoinbaseCommerceApi
{
    /// <summary>
    /// The most bytes of an answer the client reads, for a success and for a failure alike; the answers it expects are
    /// a few kilobytes at most.
    /// </summary>
    public const int MaxResponseBytes = 1024 * 1024;

    /// <summary>
    /// How many bytes of an answer are read in one step.
    /// </summary>
    private const int ReadChunkBytes = 8192;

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
    /// The longest one call may take before it counts as a timeout.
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
    /// The clock the timeout of a call runs on.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes the client.
    /// </summary>
    /// <param name="http">HTTP client used for every call.</param>
    /// <param name="mode">The environment the calls go to.</param>
    /// <param name="signer">Signs the token of every call.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="time">The clock the timeout of a call runs on.</param>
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
        var body = JsonSerializer.Serialize(CoinbaseCommerceCheckoutRequestWire.For(instruction, currency));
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
            CoinbaseCommerceAmounts.ToText(amountMinor, currency),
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

        using var timeout = new CancellationTokenSource(RequestTimeout, _time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
        try
        {
            // The headers only: with the default the client reads the whole body into memory before it returns, which
            // would make the limit on the body below no limit at all.
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            RequireCalledHost(response, operation);
            var text = await ReadBoundedAsync(response.Content, operation, response.StatusCode, linked.Token);
            if (response.IsSuccessStatusCode)
            {
                return text;
            }

            throw Failure(operation, response.StatusCode, text);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // Only the timeout fired: the caller did not cancel. The cause is dropped: it names nothing the message
            // needs, and a network exception can carry parts of the request.
            _logger.LogWarning("Coinbase Commerce {Operation} timed out", operation);
            throw new CoinbaseCommerceApiException(operation, CoinbaseCommerceFailureKind.Timeout);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            // An IOException is a body that broke after the headers had arrived; like a connection that never opened,
            // it names nothing the message needs, so only the type of the exception is kept.
            _logger.LogWarning(
                "Coinbase Commerce {Operation} could not be reached: {Reason}",
                operation,
                ex.GetType().Name);
            throw new CoinbaseCommerceApiException(operation, CoinbaseCommerceFailureKind.Transport);
        }
    }

    /// <summary>
    /// Reads at most <see cref="MaxResponseBytes"/> of an answer body as text. The answer arrives with its headers read
    /// only (see <see cref="SendAsync"/>), so the body is still on the wire when this starts: a body that announces
    /// more than the limit is refused without a byte of it being read, and one that does not announce its length is
    /// read in steps and abandoned as soon as it passes the limit.
    /// </summary>
    /// <param name="content">The body.</param>
    /// <param name="operation">What is being done, for the error.</param>
    /// <param name="status">The HTTP status of the answer, for the error.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The body text.</returns>
    /// <exception cref="CoinbaseCommerceApiException">
    /// The body is longer than <see cref="MaxResponseBytes"/>.
    /// </exception>
    private static async Task<string> ReadBoundedAsync(
        HttpContent content,
        string operation,
        HttpStatusCode status,
        CancellationToken ct)
    {
        if (content.Headers.ContentLength > MaxResponseBytes)
        {
            throw new CoinbaseCommerceApiException(operation, CoinbaseCommerceFailureKind.TooLarge, status);
        }

        await using var stream = await content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var chunk = new byte[ReadChunkBytes];
        int read;
        while ((read = await stream.ReadAsync(chunk.AsMemory(), ct)) > 0)
        {
            if (buffer.Length + read > MaxResponseBytes)
            {
                throw new CoinbaseCommerceApiException(operation, CoinbaseCommerceFailureKind.TooLarge, status);
            }

            buffer.Write(chunk, 0, read);
        }

        return Encoding.UTF8.GetString(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
    }

    /// <summary>
    /// Refuses an answer that did not come over https from the host that was called. The HTTP client of the host
    /// follows redirects on its own, and this plugin cannot switch that off, so a redirect to another host cannot be
    /// stopped before the request is repeated there. What this check guarantees is that such an answer is never read
    /// and never believed. An answer that does not report the address it came from is refused too: the client of the
    /// host always fills it in, so a missing one is not an answer this plugin can vouch for.
    /// </summary>
    /// <param name="response">The answer.</param>
    /// <param name="operation">What is being done, for the error.</param>
    /// <exception cref="CoinbaseCommerceApiException">
    /// The final address of the answer is missing, is not https, or is not on the API host.
    /// </exception>
    private void RequireCalledHost(HttpResponseMessage response, string operation)
    {
        var final = response.RequestMessage?.RequestUri;
        if (final is null
            || final.Scheme != Uri.UriSchemeHttps
            || !string.Equals(final.Host, CoinbaseCommerceHosts.ApiHost, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning("Coinbase Commerce {Operation} was answered from a host that was not called", operation);
            throw new CoinbaseCommerceApiException(
                operation,
                CoinbaseCommerceFailureKind.RedirectedAway,
                response.StatusCode);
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
