using System.Net;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Application;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

/// <summary>
/// A gateway wired to the fake Coinbase with sandbox-mode settings, ready for one test.
/// </summary>
internal sealed class GatewayHarness
{
    /// <summary>
    /// The host of the Checkouts API, the same for the sandbox and for live.
    /// </summary>
    public const string ApiHost = "business.coinbase.com";

    /// <summary>
    /// Initializes the harness.
    /// </summary>
    /// <param name="overrides">Settings to replace; a <see langword="null"/> value removes the setting.</param>
    /// <param name="handler">The handler standing in for Coinbase; the fake one when not given.</param>
    /// <param name="time">The clock the timeouts and the tokens run on; the real one when not given.</param>
    public GatewayHarness(
        IReadOnlyDictionary<string, string?>? overrides = null,
        HttpMessageHandler? handler = null,
        TimeProvider? time = null)
    {
        var settings = new Dictionary<string, string?>
        {
            [Key(CoinbaseCommerceConfigKeys.Mode)] = "sandbox",
            [Key(CoinbaseCommerceConfigKeys.ApiKeyName)] = CoinbaseCommerceTestKeys.Name,
            [Key(CoinbaseCommerceConfigKeys.ApiKeySecret)] = CoinbaseCommerceTestKeys.Pem,
            [Key(CoinbaseCommerceConfigKeys.Currency)] = "EUR",
        };
        foreach (var (name, value) in overrides ?? new Dictionary<string, string?>())
        {
            settings[Key(name)] = value;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var http = new HttpClient(handler ?? Handler);
        Gateway = new CoinbaseCommercePaymentGateway(configuration, Logger, http, time ?? TimeProvider.System);
    }

    /// <summary>
    /// Gets the fake Coinbase the gateway talks to.
    /// </summary>
    public FakeHttpMessageHandler Handler { get; } = new();

    /// <summary>
    /// Gets the logger the gateway writes to, which keeps every line.
    /// </summary>
    public CapturingLogger<CoinbaseCommercePaymentGateway> Logger { get; } = new();

    /// <summary>
    /// Gets the gateway under test.
    /// </summary>
    public CoinbaseCommercePaymentGateway Gateway { get; }

    /// <summary>
    /// Sets up the reply of a checkout read on the sandbox path.
    /// </summary>
    /// <param name="body">The JSON body to answer.</param>
    /// <param name="status">The status to answer.</param>
    public void ReplyToRead(string body, HttpStatusCode status = HttpStatusCode.OK)
    {
        Handler.Reply(HttpMethod.Get, CoinbaseCommerceSamples.CheckoutPath(), status, body);
    }

    /// <summary>
    /// Builds the full configuration key of a setting, the way the SDK base class reads it.
    /// </summary>
    /// <param name="name">The setting key.</param>
    /// <returns>The key.</returns>
    private static string Key(string name)
    {
        return $"integration:{CoinbaseCommercePaymentGateway.PluginId}:{name}";
    }
}
