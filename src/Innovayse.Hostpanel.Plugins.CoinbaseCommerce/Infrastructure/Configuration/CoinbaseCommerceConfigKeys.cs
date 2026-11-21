namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Configuration;

/// <summary>
/// The setting keys of this plugin, exactly as <c>plugin.json</c> declares them.
/// </summary>
internal static class CoinbaseCommerceConfigKeys
{
    /// <summary>
    /// The environment the plugin talks to: <c>sandbox</c> or <c>live</c>.
    /// </summary>
    public const string Mode = "mode";

    /// <summary>
    /// The name of the API key, for example <c>organizations/{org}/apiKeys/{key}</c>.
    /// </summary>
    public const string ApiKeyName = "api_key_name";

    /// <summary>
    /// The private key of the API key, a PEM; stored encrypted by the host.
    /// </summary>
    public const string ApiKeySecret = "api_key_secret";

    /// <summary>
    /// The alphabetic ISO 4217 currency the plugin prices checkouts in.
    /// </summary>
    public const string Currency = "currency";

    /// <summary>
    /// The secret of the webhook subscription Coinbase signs its events with; optional, and stored encrypted by the host.
    /// </summary>
    public const string WebhookSecret = "webhook_secret";
}
