using Hostpanel.Sdk.Plugins.Store;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

/// <summary>
/// A stand-in for the plugin store a call carries: a webhook never keeps anything, so every member refuses, and a test
/// fails loudly if the plugin ever starts to.
/// </summary>
internal sealed class FakePluginStore : IPluginStore
{
    /// <inheritdoc/>
    public Task<string?> GetAsync(string key, CancellationToken ct)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public Task SetAsync(string key, string value, CancellationToken ct)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public Task<bool> RemoveAsync(string key, CancellationToken ct)
    {
        throw new NotSupportedException();
    }
}
