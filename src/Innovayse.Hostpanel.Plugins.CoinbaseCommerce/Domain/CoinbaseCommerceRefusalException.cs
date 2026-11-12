using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

/// <summary>
/// The plugin refused to act, because an answer cannot be trusted or an action cannot be told safe. The message is a
/// fixed sentence that names no secret, no response body and no payer data, and the exception keeps no inner exception.
/// </summary>
public sealed class CoinbaseCommerceRefusalException : Exception
{
    /// <summary>
    /// Initializes the exception.
    /// </summary>
    /// <param name="kind">Why the plugin refused.</param>
    /// <param name="message">A fixed sentence that is safe to show.</param>
    internal CoinbaseCommerceRefusalException(CoinbaseCommerceRefusalKind kind, string message)
        : base(message)
    {
        Kind = kind;
    }

    /// <summary>
    /// Gets why the plugin refused.
    /// </summary>
    internal CoinbaseCommerceRefusalKind Kind { get; }
}
