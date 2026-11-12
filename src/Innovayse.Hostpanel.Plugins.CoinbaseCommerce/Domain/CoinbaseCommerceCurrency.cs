namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

/// <summary>
/// One currency the plugin prices checkouts in.
/// </summary>
/// <param name="Alpha">The alphabetic ISO 4217 code Coinbase uses, for example <c>EUR</c>.</param>
/// <param name="Numeric">The ISO 4217 numeric code the host uses, for example <c>978</c>.</param>
/// <param name="Exponent">How many decimal places the minor unit has: 2 for a cent, 0 for the yen.</param>
internal sealed record CoinbaseCommerceCurrency(string Alpha, string Numeric, int Exponent);
