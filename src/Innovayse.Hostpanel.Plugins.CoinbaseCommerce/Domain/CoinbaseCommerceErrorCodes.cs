namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

/// <summary>
/// The error types the Checkouts API documents. Only a type of this list is ever reported, so a message or a log line
/// never repeats text that came from the other side.
/// </summary>
internal static class CoinbaseCommerceErrorCodes
{
    /// <summary>
    /// The error type Coinbase writes for a resource it does not know; the only answer that proves a checkout is not
    /// there.
    /// </summary>
    public const string NotFound = "not_found";

    /// <summary>
    /// The error types of the documented <c>ErrorType</c> enumeration, spelt as Coinbase writes them.
    /// </summary>
    private static readonly string[] Documented =
    [
        "already_exists",
        "bad_gateway",
        "forbidden",
        "idempotency_error",
        "internal_server_error",
        "invalid_request",
        NotFound,
        "rate_limit_exceeded",
        "request_canceled",
        "service_unavailable",
        "timed_out",
        "unauthorized",
    ];

    /// <summary>
    /// Bounds an error type to the documented list.
    /// </summary>
    /// <param name="errorType">The error type as the answer wrote it; may be <see langword="null"/>.</param>
    /// <returns>
    /// The error type when it equals a documented one exactly, otherwise <see langword="null"/>: an unknown or reshaped
    /// value could repeat what was sent.
    /// </returns>
    public static string? Bound(string? errorType)
    {
        return Documented.FirstOrDefault(code => string.Equals(code, errorType, StringComparison.Ordinal));
    }
}
