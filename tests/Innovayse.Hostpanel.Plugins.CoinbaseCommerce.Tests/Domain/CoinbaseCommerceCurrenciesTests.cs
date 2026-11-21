using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Domain;

/// <summary>
/// The currencies the plugin prices checkouts in.
/// </summary>
public sealed class CoinbaseCommerceCurrenciesTests
{
    /// <summary>
    /// A listed currency is found by its exact code and carries the numeric code the host uses.
    /// </summary>
    /// <param name="alpha">The code.</param>
    /// <param name="numeric">The numeric code it must carry.</param>
    /// <param name="exponent">The decimals of its minor unit.</param>
    [Theory]
    [InlineData("EUR", "978", 2)]
    [InlineData("USD", "840", 2)]
    [InlineData("GBP", "826", 2)]
    [InlineData("JPY", "392", 0)]
    [InlineData("KRW", "410", 0)]
    public void FromAlpha_FindsAListedCurrency(string alpha, string numeric, int exponent)
    {
        var currency = CoinbaseCommerceCurrencies.FromAlpha(alpha);

        Assert.NotNull(currency);
        Assert.Equal(numeric, currency.Numeric);
        Assert.Equal(exponent, PluginMoney.GetMinorUnitDigits(currency.Alpha));
    }

    /// <summary>
    /// A code that is not listed, or is in another case, or has white space, is not a currency of the plugin.
    /// </summary>
    /// <param name="alpha">The code.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("eur")]
    [InlineData("Eur")]
    [InlineData(" EUR")]
    [InlineData("EUR ")]
    [InlineData("USDC")]
    [InlineData("KWD")]
    [InlineData("BTC")]
    [InlineData("AMD")]
    public void FromAlpha_ACodeThatIsNotListed_AnswersNull(string? alpha)
    {
        Assert.Null(CoinbaseCommerceCurrencies.FromAlpha(alpha));
    }

    /// <summary>
    /// Every listed currency is one the SDK knows by both of its codes, with at most the two decimals the Checkouts API
    /// takes.
    /// </summary>
    [Fact]
    public void Supported_Currencies_AreKnownToTheSdkWithAtMostTwoDecimals()
    {
        var found = new List<CoinbaseCommerceCurrency>();
        for (var first = 'A'; first <= 'Z'; first++)
        {
            for (var second = 'A'; second <= 'Z'; second++)
            {
                for (var third = 'A'; third <= 'Z'; third++)
                {
                    var currency = CoinbaseCommerceCurrencies.FromAlpha(new string([first, second, third]));
                    if (currency is not null)
                    {
                        found.Add(currency);
                    }
                }
            }
        }

        Assert.NotEmpty(found);
        Assert.All(found, c => Assert.InRange(PluginMoney.GetMinorUnitDigits(c.Alpha), 0, 2));
        Assert.All(
            found,
            c => Assert.Equal(PluginMoney.GetMinorUnitDigits(c.Alpha), PluginMoney.GetMinorUnitDigits(c.Numeric)));
    }
}
