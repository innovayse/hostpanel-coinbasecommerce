namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

/// <summary>
/// The currencies the plugin prices checkouts in. The Checkouts API takes an amount with at most two decimal places, so
/// the list holds the currencies whose minor unit has two decimals and the whole-unit yen and won; a currency with
/// three decimals cannot be sent exactly and is not offered.
/// </summary>
internal static class CoinbaseCommerceCurrencies
{
    /// <summary>
    /// The currencies offered.
    /// </summary>
    private static readonly CoinbaseCommerceCurrency[] Supported =
    [
        new("AED", "784"),
        new("AUD", "036"),
        new("BGN", "975"),
        new("BRL", "986"),
        new("CAD", "124"),
        new("CHF", "756"),
        new("CNY", "156"),
        new("CZK", "203"),
        new("DKK", "208"),
        new("EUR", "978"),
        new("GBP", "826"),
        new("HKD", "344"),
        new("HUF", "348"),
        new("ILS", "376"),
        new("INR", "356"),
        new("JPY", "392"),
        new("KRW", "410"),
        new("MXN", "484"),
        new("MYR", "458"),
        new("NOK", "578"),
        new("NZD", "554"),
        new("PHP", "608"),
        new("PLN", "985"),
        new("QAR", "634"),
        new("RON", "946"),
        new("SAR", "682"),
        new("SEK", "752"),
        new("SGD", "702"),
        new("THB", "764"),
        new("TRY", "949"),
        new("USD", "840"),
        new("ZAR", "710"),
    ];

    /// <summary>
    /// Finds a currency by its alphabetic code. The code must match exactly, case included: Coinbase writes it in
    /// capitals, and a lower case code is not the code that was asked for.
    /// </summary>
    /// <param name="alpha">The code; may be <see langword="null"/>.</param>
    /// <returns>The currency, or <see langword="null"/> when the plugin does not price checkouts in it.</returns>
    public static CoinbaseCommerceCurrency? FromAlpha(string? alpha)
    {
        return Supported.FirstOrDefault(c => string.Equals(c.Alpha, alpha, StringComparison.Ordinal));
    }

    /// <summary>
    /// Finds a currency by its ISO 4217 numeric code, the form the host uses. The code must match exactly, leading
    /// zeros included.
    /// </summary>
    /// <param name="numeric">The code; may be <see langword="null"/>.</param>
    /// <returns>The currency, or <see langword="null"/> when the plugin does not price checkouts in it.</returns>
    public static CoinbaseCommerceCurrency? FromNumeric(string? numeric)
    {
        return Supported.FirstOrDefault(c => string.Equals(c.Numeric, numeric, StringComparison.Ordinal));
    }
}
