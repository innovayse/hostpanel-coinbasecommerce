using System.Net;
using System.Security.Cryptography;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Application;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Application;

/// <summary>
/// The settings of the plugin: the currency it offers itself for, the mode, the API key, and what a wrong setting
/// reveals. A setting is checked before any call, and no message repeats the value it holds.
/// </summary>
public sealed class CoinbaseCommerceConfigurationTests
{
    /// <summary>
    /// A value that stands in for a secret in a setting, to prove that no message repeats it.
    /// </summary>
    private const string SecretMarker = "marker-secret-must-not-leak";

    /// <summary>
    /// Builds the settings of a harness with one setting replaced.
    /// </summary>
    /// <param name="key">The setting key.</param>
    /// <param name="value">The value; <see langword="null"/> removes the setting.</param>
    /// <returns>The overrides.</returns>
    private static Dictionary<string, string?> With(string key, string? value)
    {
        return new Dictionary<string, string?> { [key] = value };
    }

    /// <summary>
    /// Reads a payment status on the sandbox path, so a test can see a setting work or fail end to end.
    /// </summary>
    /// <param name="harness">The harness.</param>
    /// <returns>A task that completes when the status was read.</returns>
    private static async Task ReadStatusAsync(GatewayHarness harness)
    {
        harness.Handler.Reply(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(),
            HttpStatusCode.OK,
            CoinbaseCommerceSamples.Checkout("ACTIVE"));
        await harness.Gateway.GetStatusAsync(CoinbaseCommerceSamples.CheckoutId, default);
    }

    /// <summary>
    /// The gateway answers the numeric code of the currency of the setting as its own, and accepts every currency of
    /// its list by numeric code, but nothing else.
    /// </summary>
    [Fact]
    public void Currency_TheSettingIsTheFallback_AndEveryListedCurrencyIsAccepted()
    {
        var gateway = new GatewayHarness(With("currency", "GBP")).Gateway;

        Assert.Equal("826", gateway.CurrencyCode);
        Assert.True(gateway.AcceptsCurrency("826"));
        Assert.True(gateway.AcceptsCurrency("978"));
        Assert.True(gateway.AcceptsCurrency("036"));
        Assert.False(gateway.AcceptsCurrency("051"));
        Assert.False(gateway.AcceptsCurrency("36"));
        Assert.False(gateway.AcceptsCurrency("USD"));
        Assert.False(gateway.AcceptsCurrency(string.Empty));
    }

    /// <summary>
    /// A currency setting that is empty means US dollars.
    /// </summary>
    /// <param name="value">The saved value.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Currency_WhenEmpty_IsUsDollars(string? value)
    {
        var gateway = new GatewayHarness(With("currency", value)).Gateway;

        Assert.Equal("840", gateway.CurrencyCode);
        Assert.True(gateway.AcceptsCurrency("840"));
    }

    /// <summary>
    /// A fallback currency the plugin cannot price in never throws while the host lists gateways: it answers a
    /// placeholder, and the currencies of the list are still accepted.
    /// </summary>
    /// <param name="value">The saved value.</param>
    [Theory]
    [InlineData("AMD")]
    [InlineData("eur")]
    [InlineData("USDC")]
    [InlineData("KWD")]
    [InlineData("nonsense")]
    public void Currency_ThePluginCannotPriceIn_AnswersAPlaceholderAndNeverThrows(string value)
    {
        var gateway = new GatewayHarness(With("currency", value)).Gateway;

        Assert.Equal(string.Empty, gateway.CurrencyCode);
        Assert.False(gateway.AcceptsCurrency(string.Empty));
        Assert.True(gateway.AcceptsCurrency("978"));
        Assert.True(gateway.AcceptsCurrency("840"));
    }

    /// <summary>
    /// A mode setting that is empty means the sandbox, so a half-configured plugin moves no real money.
    /// </summary>
    /// <param name="value">The saved value.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task Mode_WhenEmpty_IsTheSandbox(string? value)
    {
        var harness = new GatewayHarness(With("mode", value));

        await ReadStatusAsync(harness);

        Assert.Equal(CoinbaseCommerceSamples.CheckoutPath(), Assert.Single(harness.Handler.Requests).Path);
    }

    /// <summary>
    /// A mode that is not exactly <c>sandbox</c> or <c>live</c> is refused before any call, and the message does not
    /// repeat the value.
    /// </summary>
    /// <param name="value">The saved value.</param>
    [Theory]
    [InlineData("production")]
    [InlineData("Live")]
    [InlineData("SANDBOX")]
    [InlineData("marker-secret-must-not-leak")]
    public async Task Mode_Unknown_IsRefusedBeforeAnyCall(string value)
    {
        var harness = new GatewayHarness(With("mode", value));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => ReadStatusAsync(harness));

        Assert.Equal("Coinbase Commerce: the 'mode' setting must be 'sandbox' or 'live'.", ex.Message);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A missing API key name is refused before any call, and the message names the setting.
    /// </summary>
    /// <param name="value">The saved value.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task ApiKeyName_Missing_IsRefusedBeforeAnyCall(string? value)
    {
        var harness = new GatewayHarness(With("api_key_name", value));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => ReadStatusAsync(harness));

        Assert.Equal("Coinbase Commerce: 'api_key_name' setting is required.", ex.Message);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// An API key name with a space or a control character is refused, and the message does not repeat it.
    /// </summary>
    /// <param name="value">The saved value.</param>
    [Theory]
    [InlineData("two words")]
    [InlineData("tab\there")]
    public async Task ApiKeyName_WithASpaceOrAControlCharacter_IsRefused(string value)
    {
        var harness = new GatewayHarness(With("api_key_name", value));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => ReadStatusAsync(harness));

        Assert.Equal(
            "Coinbase Commerce: the 'api_key_name' setting must be visible ASCII only, with no space.",
            ex.Message);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A missing private key is refused before any call, and the message names the setting.
    /// </summary>
    /// <param name="value">The saved value.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task ApiKeySecret_Missing_IsRefusedBeforeAnyCall(string? value)
    {
        var harness = new GatewayHarness(With("api_key_secret", value));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => ReadStatusAsync(harness));

        Assert.Equal("Coinbase Commerce: 'api_key_secret' setting is required.", ex.Message);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A private key that is not the PEM of a P-256 key is refused before any call, and the message does not repeat it:
    /// not text, not a key on another curve, not an Ed25519 key in its base64 form.
    /// </summary>
    /// <param name="kind">Which kind of wrong key to save.</param>
    [Theory]
    [InlineData("text")]
    [InlineData("curve")]
    [InlineData("ed25519")]
    public async Task ApiKeySecret_NotAP256Pem_IsRefusedWithoutRepeatingIt(string kind)
    {
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        var wrong = kind switch
        {
            "text" => SecretMarker,
            "curve" => other.ExportECPrivateKeyPem(),
            _ => Convert.ToBase64String(RandomNumberGenerator.GetBytes(64)),
        };
        var harness = new GatewayHarness(With("api_key_secret", wrong));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => ReadStatusAsync(harness));

        Assert.StartsWith(
            "Coinbase Commerce: the 'api_key_secret' setting must be the PEM of an ECDSA",
            ex.Message,
            StringComparison.Ordinal);
        Assert.DoesNotContain(wrong, ex.ToString(), StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A private key saved on one line, with <c>\n</c> for each line break, works as the key with real line breaks.
    /// </summary>
    [Fact]
    public async Task ApiKeySecret_SavedOnOneLine_Works()
    {
        var harness = new GatewayHarness(With("api_key_secret", CoinbaseCommerceTestKeys.OneLinePem));

        await ReadStatusAsync(harness);

        var token = CoinbaseCommerceTokens.FromHeader(Assert.Single(harness.Handler.Requests).Headers["Authorization"]);
        using var claims = CoinbaseCommerceTokens.Claims(token);
        Assert.Equal(CoinbaseCommerceTestKeys.Name, claims.RootElement.GetProperty("sub").GetString());
    }

    /// <summary>
    /// A wrong setting never lets a call out, so neither the key nor a token appears in anything it raised.
    /// </summary>
    [Fact]
    public async Task AWrongSetting_NeverLogsOrRaisesTheKey()
    {
        var harness = new GatewayHarness(With("mode", "somewhere"));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => ReadStatusAsync(harness));

        Assert.DoesNotContain("PRIVATE KEY", ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(CoinbaseCommerceTestKeys.Name, ex.ToString(), StringComparison.Ordinal);
        Assert.Empty(harness.Logger.Entries);
    }

    /// <summary>
    /// The tokens the gateway signs are valid on the clock the gateway is given.
    /// </summary>
    [Fact]
    public async Task TheClockOfTheGateway_IsTheClockOfTheTokens()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 12, 10, 0, 0, TimeSpan.Zero));
        var harness = new GatewayHarness(time: time);

        await ReadStatusAsync(harness);

        var token = CoinbaseCommerceTokens.FromHeader(Assert.Single(harness.Handler.Requests).Headers["Authorization"]);
        using var claims = CoinbaseCommerceTokens.Claims(token);
        Assert.Equal(time.GetUtcNow().ToUnixTimeSeconds(), claims.RootElement.GetProperty("nbf").GetInt64());
    }

    /// <summary>
    /// The public constructor, the one the host's activator uses, asks the HTTP client factory for the client named
    /// after the plugin and works with the settings of the configuration.
    /// </summary>
    [Fact]
    public async Task PublicConstructor_AsksTheFactoryForTheClientOfThePlugin()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutPath(),
            HttpStatusCode.OK,
            CoinbaseCommerceSamples.Checkout("ACTIVE"));
        var factory = new FakeHttpClientFactory(new HttpClient(handler));
        var settings = new Dictionary<string, string?>
        {
            ["integration:coinbasecommerce:api_key_name"] = CoinbaseCommerceTestKeys.Name,
            ["integration:coinbasecommerce:api_key_secret"] = CoinbaseCommerceTestKeys.Pem,
        };
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var gateway = new CoinbaseCommercePaymentGateway(
            configuration,
            new CapturingLogger<CoinbaseCommercePaymentGateway>(),
            factory);

        var status = await gateway.GetStatusAsync(CoinbaseCommerceSamples.CheckoutId, default);

        Assert.Equal("coinbasecommerce", Assert.Single(factory.RequestedNames));
        Assert.Equal("Active", status.RawStatus);
    }
}
