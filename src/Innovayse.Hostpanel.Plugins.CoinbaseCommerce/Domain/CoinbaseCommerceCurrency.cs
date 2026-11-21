using Hostpanel.Sdk.Plugins.Payment;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

/// <summary>
/// One currency the plugin prices checkouts in. The digits of its minor unit come from <see cref="PluginMoney"/>.
/// </summary>
/// <param name="Alpha">The alphabetic ISO 4217 code Coinbase uses, for example <c>EUR</c>.</param>
/// <param name="Numeric">The ISO 4217 numeric code the host uses, for example <c>978</c>.</param>
internal sealed record CoinbaseCommerceCurrency(string Alpha, string Numeric)
{
    /// <summary>
    /// Reads the amount text of a checkout or a refund into minor units, the one rule for it: the text is a plain,
    /// exact, non negative decimal amount that fits a 64 bit integer. Text that would need rounding, carries a sign,
    /// an exponent, a separator or white space, or is too large does not read.
    /// </summary>
    /// <param name="text">The amount as Coinbase wrote it; may be <see langword="null"/>.</param>
    /// <param name="amountMinor">The amount in minor units; zero when the method answers false.</param>
    /// <returns><see langword="true"/> when the text reads exactly.</returns>
    public bool TryReadMinor(string? text, out long amountMinor)
    {
        amountMinor = 0;
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        try
        {
            var minor = PluginMoney.ToMinorUnits(text, Alpha);
            if (minor < 0)
            {
                return false;
            }

            amountMinor = minor;
            return true;
        }
        catch (Exception error) when (error is FormatException or OverflowException)
        {
            return false;
        }
    }
}
