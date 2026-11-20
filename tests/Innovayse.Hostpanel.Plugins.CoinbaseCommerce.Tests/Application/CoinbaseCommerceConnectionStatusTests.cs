using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Application;

/// <summary>
/// The status report behind the admin's Test Connection: one authenticated call in the mode of the plugin, so a
/// rejected key shows there and not when a payer pays.
/// </summary>
public sealed class CoinbaseCommerceConnectionStatusTests
{
    /// <summary>
    /// Asks the gateway for its status report through the contract the host uses.
    /// </summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The report.</returns>
    private static Task<PluginStatusReport> Report(GatewayHarness harness)
    {
        IPluginStatus plugin = harness.Gateway;
        return plugin.GetStatusAsync(CancellationToken.None);
    }

    /// <summary>
    /// An accepted key is healthy and the report names the mode; the call is a signed GET of the checkouts without a
    /// query.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_KeyAccepted_IsHealthyAndNamesTheMode()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, CoinbaseCommerceSamples.CheckoutsPath(), HttpStatusCode.OK, "{\"checkouts\":[]}");

        var report = await Report(harness);

        Assert.Equal(PluginHealth.Healthy, report.Health);
        Assert.Contains("sandbox", report.Detail, StringComparison.Ordinal);
        var request = Assert.Single(harness.Handler.Requests);
        Assert.Equal(CoinbaseCommerceSamples.CheckoutsPath(), request.Path);
        Assert.Equal(string.Empty, request.Query);
        Assert.StartsWith("Bearer ", request.Headers["Authorization"], StringComparison.Ordinal);
    }

    /// <summary>
    /// A key Coinbase rejects is unavailable, and the report carries neither a key nor the words of the answer.
    /// </summary>
    /// <param name="status">The status of the rejection.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task GetStatusAsync_KeyRejected_IsUnavailableWithoutLeaking(HttpStatusCode status)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, CoinbaseCommerceSamples.CheckoutsPath(), status, CoinbaseCommerceSamples.Error());

        var report = await Report(harness);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.Contains("rejected", report.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain(CoinbaseCommerceSamples.LeakMarker, report.Detail ?? string.Empty, StringComparison.Ordinal);
        Assert.DoesNotContain(CoinbaseCommerceTestKeys.Name, report.Detail ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>
    /// An outage is unavailable too, with the safe words of the failure and nothing from the answer.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_Outage_IsUnavailableWithoutTheAnswer()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            CoinbaseCommerceSamples.CheckoutsPath(),
            HttpStatusCode.BadGateway,
            CoinbaseCommerceSamples.Error());

        var report = await Report(harness);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.DoesNotContain(CoinbaseCommerceSamples.LeakMarker, report.Detail ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>
    /// A missing or malformed setting is unavailable without a call, and the detail names the setting.
    /// </summary>
    /// <param name="key">The setting key.</param>
    /// <param name="value">The value; <see langword="null"/> removes the setting.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(CoinbaseCommerceConfigKeys.ApiKeyName, null)]
    [InlineData(CoinbaseCommerceConfigKeys.ApiKeySecret, "not a pem")]
    [InlineData(CoinbaseCommerceConfigKeys.Mode, "maybe")]
    public async Task GetStatusAsync_UnusableSetting_IsUnavailableWithoutACall(string key, string? value)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [key] = value });

        var report = await Report(harness);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.Contains(key, report.Detail, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A working key with a currency the plugin does not price in is degraded, because the host offers the gateway for
    /// no invoice.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_UnknownCurrency_IsDegraded()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [CoinbaseCommerceConfigKeys.Currency] = "BTC" });
        harness.Handler.Reply(HttpMethod.Get, CoinbaseCommerceSamples.CheckoutsPath(), HttpStatusCode.OK, "{}");

        var report = await Report(harness);

        Assert.Equal(PluginHealth.Degraded, report.Health);
    }
}
