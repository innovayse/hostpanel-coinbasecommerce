namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;

/// <summary>
/// What the check of the API key found. Values start at 1; 0 is not an outcome.
/// </summary>
internal enum CoinbaseCommerceKeyCheckOutcome
{
    /// <summary>
    /// Coinbase accepted the key in the mode of the client.
    /// </summary>
    Accepted = 1,

    /// <summary>
    /// Coinbase refused the key.
    /// </summary>
    Rejected = 2,

    /// <summary>
    /// Coinbase could not be asked or gave no usable answer, so the key is neither accepted nor refused.
    /// </summary>
    NotAnswered = 3,
}
