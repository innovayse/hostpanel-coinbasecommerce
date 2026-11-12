namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

/// <summary>
/// The currencies the plugin prices checkouts in. The Checkouts API takes an amount with at most two decimal places, so
/// the list holds the currencies whose minor unit has two decimals and the whole-unit yen and won; a currency with
/// three decimals cannot be sent exactly and is not offered.
/// </summary>
internal static class CoinbaseCommerceCurrencies
{
    /// <summary>
    /// The decimals of a currency with a cent.
    /// </summary>
    private const int CentExponent = 2;

    /// <summary>
    /// The decimals of a currency with no minor unit.
    /// </summary>
    private const int WholeUnitExponent = 0;

    /// <summary>
    /// The currencies offered.
    /// </summary>
    private static readonly CoinbaseCommerceCurrency[] Supported =
    [
        new("AED", "784", CentExponent),
        new("AUD", "036", CentExponent),
        new("BGN", "975", CentExponent),
        new("BRL", "986", CentExponent),
        new("CAD", "124", CentExponent),
        new("CHF", "756", CentExponent),
        new("CNY", "156", CentExponent),
        new("CZK", "203", CentExponent),
        new("DKK", "208", CentExponent),
        new("EUR", "978", CentExponent),
        new("GBP", "826", CentExponent),
        new("HKD", "344", CentExponent),
        new("HUF", "348", CentExponent),
        new("ILS", "376", CentExponent),
        new("INR", "356", CentExponent),
        new("JPY", "392", WholeUnitExponent),
        new("KRW", "410", WholeUnitExponent),
        new("MXN", "484", CentExponent),
        new("MYR", "458", CentExponent),
        new("NOK", "578", CentExponent),
        new("NZD", "554", CentExponent),
        new("PHP", "608", CentExponent),
        new("PLN", "985", CentExponent),
        new("QAR", "634", CentExponent),
        new("RON", "946", CentExponent),
        new("SAR", "682", CentExponent),
        new("SEK", "752", CentExponent),
        new("SGD", "702", CentExponent),
        new("THB", "764", CentExponent),
        new("TRY", "949", CentExponent),
        new("USD", "840", CentExponent),
        new("ZAR", "710", CentExponent),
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
}
