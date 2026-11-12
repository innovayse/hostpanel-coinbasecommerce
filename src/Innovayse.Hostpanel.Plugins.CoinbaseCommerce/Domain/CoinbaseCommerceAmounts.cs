using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

/// <summary>
/// Converts between the host's whole minor units and the decimal text of the Checkouts API, in one place. The text
/// holds at most two decimal places and is never rounded: an amount that does not read exactly is refused.
/// </summary>
internal static class CoinbaseCommerceAmounts
{
    /// <summary>
    /// The separator between the whole part and the decimals.
    /// </summary>
    private const char DecimalPoint = '.';

    /// <summary>
    /// The most digits Coinbase writes after the decimal point.
    /// </summary>
    private const int MaxDecimals = 2;

    /// <summary>
    /// The most digits of the whole part that are read; with two decimals the result still fits a <see cref="long"/>.
    /// </summary>
    private const int MaxWholeDigits = 15;

    /// <summary>
    /// The number of minor units in one major unit of a currency with a cent.
    /// </summary>
    private const int MinorPerMajor = 100;

    /// <summary>
    /// Writes an amount of minor units as the decimal text the API takes.
    /// </summary>
    /// <param name="amountMinor">The amount in minor units; zero or more.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <returns>The text, for example <c>100.50</c>, or <c>1000</c> for a currency with no minor unit.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amountMinor"/> is negative.</exception>
    public static string ToText(long amountMinor, CoinbaseCommerceCurrency currency)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amountMinor);
        if (currency.Exponent == 0)
        {
            return amountMinor.ToString(CultureInfo.InvariantCulture);
        }

        var whole = amountMinor / MinorPerMajor;
        var cents = amountMinor % MinorPerMajor;
        return string.Create(CultureInfo.InvariantCulture, $"{whole}{DecimalPoint}{cents:D2}");
    }

    /// <summary>
    /// Reads decimal text into whole minor units. Only plain digits are read: an optional point followed by one or two
    /// digits, with no sign, no space, no exponent and no group separator. The decimals beyond the minor unit of the
    /// currency must be zero, so the amount is exactly a whole number of minor units.
    /// </summary>
    /// <param name="text">The text as Coinbase wrote it; may be <see langword="null"/>.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <param name="amountMinor">The amount in minor units; zero when the text does not read.</param>
    /// <returns><see langword="true"/> when the text is an exact amount in that currency.</returns>
    public static bool TryParseMinor(string? text, CoinbaseCommerceCurrency currency, out long amountMinor)
    {
        amountMinor = 0;
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        var point = text.IndexOf(DecimalPoint);
        var wholeText = point < 0 ? text : text[..point];
        var decimalText = point < 0 ? string.Empty : text[(point + 1)..];
        var hasShape = wholeText.Length is > 0 and <= MaxWholeDigits
            && wholeText.All(char.IsAsciiDigit)
            && (point < 0 || decimalText.Length is > 0 and <= MaxDecimals)
            && decimalText.All(char.IsAsciiDigit);
        if (!hasShape)
        {
            return false;
        }

        var cents = decimalText.Length == 0
            ? 0
            : int.Parse(decimalText.PadRight(MaxDecimals, '0'), CultureInfo.InvariantCulture);
        var whole = long.Parse(wholeText, CultureInfo.InvariantCulture);
        if (currency.Exponent == 0)
        {
            amountMinor = cents == 0 ? whole : 0;
            return cents == 0;
        }

        amountMinor = (whole * MinorPerMajor) + cents;
        return true;
    }
}
