using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

/// <summary>
/// The result of asking Coinbase whether the API key is accepted.
/// </summary>
/// <param name="Outcome">What the check found.</param>
/// <param name="Detail">
/// Why Coinbase could not be asked, safe to show (no key, no token, no answer text), or <see langword="null"/> when it
/// was asked.
/// </param>
internal sealed record CoinbaseCommerceKeyCheck(CoinbaseCommerceKeyCheckOutcome Outcome, string? Detail);
