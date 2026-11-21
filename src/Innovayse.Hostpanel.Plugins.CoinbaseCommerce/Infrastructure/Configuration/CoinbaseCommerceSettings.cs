using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Authentication;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Configuration;

/// <summary>
/// Reads and checks the saved settings of the plugin. Every read goes through the one delegate the host's configuration
/// answers, trims the value, and turns a missing or malformed setting into a message that names the setting and never
/// repeats the value it holds.
/// </summary>
internal sealed class CoinbaseCommerceSettings
{
    /// <summary>
    /// The currency used until an administrator picks another, so a fresh install charges nothing odd.
    /// </summary>
    private const string DefaultCurrency = "USD";

    /// <summary>
    /// Answers the raw value of a setting key, or <see langword="null"/> when it is not stored.
    /// </summary>
    private readonly Func<string, string?> _read;

    /// <summary>
    /// Initializes the reader.
    /// </summary>
    /// <param name="read">
    /// Answers the raw value of a setting key, or <see langword="null"/> when it is not stored.
    /// </param>
    public CoinbaseCommerceSettings(Func<string, string?> read)
    {
        _read = read;
    }

    /// <summary>
    /// Reads the <c>mode</c> setting; an empty one means the sandbox, so a half-configured plugin moves no real money.
    /// </summary>
    /// <returns>The mode.</returns>
    /// <exception cref="InvalidOperationException">The setting holds something other than a known mode.</exception>
    public CoinbaseCommerceMode Mode()
    {
        var raw = Optional(CoinbaseCommerceConfigKeys.Mode);
        if (raw is null)
        {
            return CoinbaseCommerceMode.Sandbox;
        }

        return CoinbaseCommerceModes.TryParse(raw, out var mode)
            ? mode
            : throw Invalid(
                CoinbaseCommerceConfigKeys.Mode,
                $"must be '{CoinbaseCommerceModes.SandboxName}' or '{CoinbaseCommerceModes.LiveName}'");
    }

    /// <summary>
    /// Reads the <c>currency</c> setting as the text it was saved as, defaulting to US dollars.
    /// </summary>
    /// <returns>The alphabetic code; it may be one the plugin does not price checkouts in.</returns>
    public string CurrencyAlpha()
    {
        return Optional(CoinbaseCommerceConfigKeys.Currency) ?? DefaultCurrency;
    }

    /// <summary>
    /// Reads the <c>currency</c> setting and checks that the plugin prices checkouts in it.
    /// </summary>
    /// <returns>The currency.</returns>
    /// <exception cref="InvalidOperationException">
    /// The setting names a currency the plugin does not price checkouts in.
    /// </exception>
    public CoinbaseCommerceCurrency Currency()
    {
        return CoinbaseCommerceCurrencies.FromAlpha(CurrencyAlpha())
            ?? throw Invalid(CoinbaseCommerceConfigKeys.Currency, "must name a currency this plugin prices in");
    }

    /// <summary>
    /// Reads the <c>webhook_secret</c> setting.
    /// </summary>
    /// <returns>The secret, or <see langword="null"/> when none is saved, which refuses every webhook.</returns>
    public string? WebhookSecret()
    {
        return Optional(CoinbaseCommerceConfigKeys.WebhookSecret);
    }

    /// <summary>
    /// Builds the signer of the tokens from the API key name and its private key, both checked.
    /// </summary>
    /// <param name="time">The clock the validity of a token is counted on.</param>
    /// <returns>The signer.</returns>
    /// <exception cref="InvalidOperationException">
    /// The key name or the private key is missing or malformed. The messages name the setting, never its value.
    /// </exception>
    public CoinbaseCommerceTokenSigner Signer(TimeProvider time)
    {
        var name = Optional(CoinbaseCommerceConfigKeys.ApiKeyName)
            ?? throw Required(CoinbaseCommerceConfigKeys.ApiKeyName);
        if (!CoinbaseCommerceApiKeys.IsWellFormedName(name))
        {
            throw Invalid(CoinbaseCommerceConfigKeys.ApiKeyName, "must be visible ASCII only, with no space");
        }

        var rawSecret = Optional(CoinbaseCommerceConfigKeys.ApiKeySecret)
            ?? throw Required(CoinbaseCommerceConfigKeys.ApiKeySecret);
        var secret = CoinbaseCommerceApiKeys.NormalizeSecret(rawSecret);
        if (!CoinbaseCommerceTokenSigner.CanSignWith(secret))
        {
            throw Invalid(
                CoinbaseCommerceConfigKeys.ApiKeySecret,
                "must be the PEM of an ECDSA private key; create the API key with the ECDSA signature algorithm");
        }

        return new CoinbaseCommerceTokenSigner(name, secret, time);
    }

    /// <summary>
    /// Builds the error for a setting that is missing.
    /// </summary>
    /// <param name="setting">The setting key.</param>
    /// <returns>The exception to throw.</returns>
    private static InvalidOperationException Required(string setting)
    {
        return new InvalidOperationException($"Coinbase Commerce: '{setting}' setting is required.");
    }

    /// <summary>
    /// Builds the error for a setting that does not hold what it must.
    /// </summary>
    /// <param name="setting">The setting key.</param>
    /// <param name="rule">What the setting must be, as a clause; it never holds the saved value.</param>
    /// <returns>The exception to throw.</returns>
    private static InvalidOperationException Invalid(string setting, string rule)
    {
        return new InvalidOperationException($"Coinbase Commerce: the '{setting}' setting {rule}.");
    }

    /// <summary>
    /// Reads a setting, trimmed.
    /// </summary>
    /// <param name="key">The setting key.</param>
    /// <returns>The trimmed value, or <see langword="null"/> when the setting is empty.</returns>
    private string? Optional(string key)
    {
        var value = _read(key)?.Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }
}
