namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;

/// <summary>
/// Which Coinbase environment the plugin talks to, the <c>mode</c> setting. Both environments are served by the same
/// host and take the same API keys; they differ by a path segment, and a checkout made in one is unknown in the other.
/// Values start at 1; 0 is not a mode.
/// </summary>
internal enum CoinbaseCommerceMode
{
    /// <summary>
    /// The sandbox: payments are simulated and no real money moves.
    /// </summary>
    Sandbox = 1,

    /// <summary>
    /// The live environment: payments are real and money moves.
    /// </summary>
    Live = 2,
}
