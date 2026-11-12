using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Application;

/// <summary>
/// Tells a checkout that never existed from one made in the other environment. Used when Coinbase does not know a
/// checkout in the mode of the plugin: the sandbox and live take the same API key, so the other environment can always
/// be asked, and a checkout found there was made in the other mode. That is a setup mistake the administrator must see,
/// not a payment that was never made by the payer.
/// </summary>
internal sealed class CoinbaseCommerceModeCheck
{
    /// <summary>
    /// The mode the plugin is set to.
    /// </summary>
    private readonly CoinbaseCommerceMode _mode;

    /// <summary>
    /// Builds the client of the other environment. Called only when the checkout is unknown, so nothing is built for
    /// the other mode before then.
    /// </summary>
    private readonly Func<ICoinbaseCommerceApi> _otherClient;

    /// <summary>
    /// Initializes the check.
    /// </summary>
    /// <param name="mode">The mode the plugin is set to.</param>
    /// <param name="otherClient">Builds the client of the other environment.</param>
    public CoinbaseCommerceModeCheck(CoinbaseCommerceMode mode, Func<ICoinbaseCommerceApi> otherClient)
    {
        _mode = mode;
        _otherClient = otherClient;
    }

    /// <summary>
    /// Looks the checkout up in the other environment. Only a missing checkout there counts as "not there"; any other
    /// answer (a refused key, a rate limit, an outage, a timeout) is raised by the client, so a question that was not
    /// answered is never read as a missing checkout.
    /// </summary>
    /// <param name="checkoutId">The checkout id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the checkout is not in the other environment.</returns>
    /// <exception cref="CoinbaseCommerceRefusalException">The checkout exists in the other environment.</exception>
    public async Task ThrowWhenCheckoutIsInOtherModeAsync(string checkoutId, CancellationToken ct)
    {
        if (await _otherClient().GetCheckoutAsync(checkoutId, ct) is null)
        {
            return;
        }

        var other = CoinbaseCommerceModes.Other(_mode);
        throw new CoinbaseCommerceRefusalException(
            CoinbaseCommerceRefusalKind.ModeMismatch,
            $"Coinbase Commerce: the checkout exists in {CoinbaseCommerceModes.Name(other)} mode, but the plugin is "
            + $"set to {CoinbaseCommerceModes.Name(_mode)} mode. Set the 'mode' setting to match the payment.");
    }
}
