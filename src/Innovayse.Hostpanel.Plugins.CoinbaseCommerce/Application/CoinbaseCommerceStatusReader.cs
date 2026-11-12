using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Application;

/// <summary>
/// Reads the state of the checkout the host asked about: declined when Coinbase does not know it, and otherwise the
/// state the checkout reports, after it is checked to be for what was asked.
/// </summary>
internal sealed class CoinbaseCommerceStatusReader
{
    /// <summary>
    /// The raw status handed to the host for a checkout Coinbase does not know.
    /// </summary>
    private const string UnknownCheckoutText = "NotFound";

    /// <summary>
    /// The client to ask with.
    /// </summary>
    private readonly ICoinbaseCommerceApi _client;

    /// <summary>
    /// Tells a checkout that never existed from one made in the other environment.
    /// </summary>
    private readonly CoinbaseCommerceModeCheck _modeCheck;

    /// <summary>
    /// The currency the plugin is set to.
    /// </summary>
    private readonly CoinbaseCommerceCurrency _currency;

    /// <summary>
    /// Logger for the warnings written when an answer does not check out.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes the reader.
    /// </summary>
    /// <param name="client">The client to ask with.</param>
    /// <param name="modeCheck">Tells a checkout that never existed from one made in the other environment.</param>
    /// <param name="currency">The currency the plugin is set to.</param>
    /// <param name="logger">Logger for the warnings written when an answer does not check out.</param>
    public CoinbaseCommerceStatusReader(
        ICoinbaseCommerceApi client,
        CoinbaseCommerceModeCheck modeCheck,
        CoinbaseCommerceCurrency currency,
        ILogger logger)
    {
        _client = client;
        _modeCheck = modeCheck;
        _currency = currency;
        _logger = logger;
    }

    /// <summary>
    /// Reads a checkout.
    /// </summary>
    /// <param name="requestedId">The checkout id the host asked about.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The mapped status.</returns>
    /// <exception cref="CoinbaseCommerceRefusalException">
    /// The checkout is unknown here but exists in the other mode.
    /// </exception>
    public async Task<GatewayPaymentStatus> ReadAsync(string requestedId, CancellationToken ct)
    {
        var checkout = await _client.GetCheckoutAsync(requestedId, ct);
        if (checkout is null)
        {
            await _modeCheck.ThrowWhenCheckoutIsInOtherModeAsync(requestedId, ct);

            // Declined like a checkout that never completed: Coinbase has no such checkout to wait for.
            return new GatewayPaymentStatus(GatewayPaymentState.Declined, null, UnknownCheckoutText);
        }

        return CoinbaseCommerceCheckoutStatusMapper.Map(checkout, requestedId, _currency, _logger);
    }
}
