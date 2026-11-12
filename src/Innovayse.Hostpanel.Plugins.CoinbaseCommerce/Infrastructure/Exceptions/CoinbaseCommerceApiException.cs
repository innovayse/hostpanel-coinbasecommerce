using System.Net;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Exceptions.Enums;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Exceptions;

/// <summary>
/// A call to the Checkouts API failed: Coinbase refused it, answered with something unreadable, oversized or from
/// another address, or did not answer. The message names the operation, the kind of failure, the HTTP status and a
/// documented error type, and nothing else: no response detail, no credential and no payer data. It carries no inner
/// exception either, because the text of a network exception can name an address or part of the request, and a host
/// or a logger writes the inner exception when it prints the whole exception.
/// </summary>
public sealed class CoinbaseCommerceApiException : Exception
{
    /// <summary>
    /// Initializes the exception.
    /// </summary>
    /// <param name="operation">What was being done, for example <c>create checkout</c>.</param>
    /// <param name="kind">How the call failed.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/> for a failure that produced none.</param>
    /// <param name="errorType">
    /// The error type Coinbase named, already bounded to the documented ones, or <see langword="null"/>.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined kind.</exception>
    internal CoinbaseCommerceApiException(
        string operation,
        CoinbaseCommerceFailureKind kind,
        HttpStatusCode? status = null,
        string? errorType = null)
        : base(BuildMessage(operation, kind, status, errorType))
    {
        Kind = kind;
        Status = status;
        ErrorType = errorType;
    }

    /// <summary>
    /// Gets how the call failed.
    /// </summary>
    internal CoinbaseCommerceFailureKind Kind { get; }

    /// <summary>
    /// Gets the HTTP status, or <see langword="null"/> when there was none.
    /// </summary>
    internal HttpStatusCode? Status { get; }

    /// <summary>
    /// Gets the documented error type Coinbase named, or <see langword="null"/>.
    /// </summary>
    internal string? ErrorType { get; }

    /// <summary>
    /// Builds the message from the parts that are safe to show.
    /// </summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="kind">How the call failed.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/>.</param>
    /// <param name="errorType">The bounded error type, or <see langword="null"/>.</param>
    /// <returns>The message.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined kind.</exception>
    private static string BuildMessage(
        string operation,
        CoinbaseCommerceFailureKind kind,
        HttpStatusCode? status,
        string? errorType)
    {
        var shown = kind switch
        {
            CoinbaseCommerceFailureKind.Timeout => "timed out",
            CoinbaseCommerceFailureKind.Transport => "could not be reached",
            CoinbaseCommerceFailureKind.Unreadable => "the answer was not readable",
            CoinbaseCommerceFailureKind.TooLarge => "the answer was too large",
            CoinbaseCommerceFailureKind.RedirectedAway => "the answer came from another address",
            CoinbaseCommerceFailureKind.NotFound => HttpText(status),
            CoinbaseCommerceFailureKind.Refused => HttpText(status),
            CoinbaseCommerceFailureKind.RateLimited => HttpText(status),
            CoinbaseCommerceFailureKind.ServerError => HttpText(status),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown Coinbase Commerce failure kind."),
        };
        var name = string.IsNullOrEmpty(errorType) ? string.Empty : $" {errorType}";
        return $"Coinbase Commerce {operation} failed: {shown}{name}.";
    }

    /// <summary>
    /// Words the status of an answer that failed with one.
    /// </summary>
    /// <param name="status">The HTTP status, or <see langword="null"/>.</param>
    /// <returns>The status as <c>HTTP 422</c>, or a sentence when there was none.</returns>
    private static string HttpText(HttpStatusCode? status)
    {
        return status is { } code ? $"HTTP {(int)code}" : "no usable response";
    }
}
