namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Exceptions.Enums;

/// <summary>
/// How a call to the Checkouts API failed. The gateway decides by the kind, never by the text of a message. Values
/// start at 1, are written out, and a number is never reused for another kind; 0 is not a kind.
/// </summary>
internal enum CoinbaseCommerceFailureKind
{
    /// <summary>
    /// The call took longer than the plugin waits for it.
    /// </summary>
    Timeout = 1,

    /// <summary>
    /// The connection broke or could not be made, or the body of the answer broke while it was read.
    /// </summary>
    Transport = 2,

    /// <summary>
    /// Coinbase answered with a success status and a body that is not the JSON the call promises.
    /// </summary>
    Unreadable = 3,

    /// <summary>
    /// Coinbase answered 404 with the documented <c>not_found</c> error type: it does not know what was asked for.
    /// A 404 without that error type is <see cref="Refused"/>.
    /// </summary>
    NotFound = 4,

    /// <summary>
    /// Coinbase refused the call with a failure status that has no kind of its own.
    /// </summary>
    Refused = 5,

    /// <summary>
    /// Coinbase answered 429: too many calls, so the same call may work later.
    /// </summary>
    RateLimited = 6,

    /// <summary>
    /// Coinbase answered 5xx: it failed on its own side, so the same call may work later.
    /// </summary>
    ServerError = 7,

    /// <summary>
    /// The answer is longer than the client reads, whatever its status.
    /// </summary>
    TooLarge = 8,

    /// <summary>
    /// The answer came from another address than the one that was called, as after a redirect.
    /// </summary>
    RedirectedAway = 9,
}
