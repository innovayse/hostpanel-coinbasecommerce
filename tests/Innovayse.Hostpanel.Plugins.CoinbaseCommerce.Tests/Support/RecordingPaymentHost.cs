using Hostpanel.Sdk.Plugins.Host;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

/// <summary>
/// A host that offers the payment capability and records every order the plugin asks it to read.
/// </summary>
internal sealed class RecordingPaymentHost : FakePluginHost, IPluginHostPaymentApi
{
    /// <summary>
    /// Gets the gateway order ids the plugin asked the host to read, in order.
    /// </summary>
    public List<string> RequestedOrders { get; } = [];

    /// <inheritdoc/>
    public Task RequestOrderReadAsync(string gatewayOrderId, CancellationToken ct)
    {
        RequestedOrders.Add(gatewayOrderId);
        return Task.CompletedTask;
    }
}
