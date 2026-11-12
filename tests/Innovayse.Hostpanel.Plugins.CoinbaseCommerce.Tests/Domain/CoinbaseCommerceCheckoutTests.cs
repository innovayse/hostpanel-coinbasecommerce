using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Domain;

/// <summary>
/// The rule for the original amount of a checkout: the configured currency, read exactly.
/// </summary>
public sealed class CoinbaseCommerceCheckoutTests
{
    /// <summary>
    /// Builds a checkout with the given original amount and currency and no refunds.
    /// </summary>
    /// <param name="fiatAmount">The amount text; <see langword="null"/> for none.</param>
    /// <param name="fiatCurrency">The currency code; <see langword="null"/> for none.</param>
    /// <returns>The checkout.</returns>
    private static CoinbaseCommerceCheckout Checkout(string? fiatAmount, string? fiatCurrency)
    {
        return new CoinbaseCommerceCheckout(
            CoinbaseCommerceSamples.CheckoutId,
            CoinbaseCommerceSamples.PaymentUrl,
            "COMPLETED",
            fiatAmount,
            fiatCurrency,
            []);
    }

    /// <summary>
    /// A checkout in the configured currency with an exact amount reads in minor units.
    /// </summary>
    [Fact]
    public void TryReadOriginalMinor_TheConfiguredCurrencyAndAnExactAmount_ReadsMinorUnits()
    {
        var read = Checkout("25.50", "EUR").TryReadOriginalMinor(CoinbaseCommerceSamples.Euro, out var minor);

        Assert.True(read);
        Assert.Equal(2550, minor);
    }

    /// <summary>
    /// Another currency, a currency in another case, a missing currency and an amount that does not read exactly are
    /// all refused, with zero as the amount.
    /// </summary>
    /// <param name="fiatAmount">The amount text; <see langword="null"/> for none.</param>
    /// <param name="fiatCurrency">The currency code; <see langword="null"/> for none.</param>
    [Theory]
    [InlineData("25.00", "USD")]
    [InlineData("25.00", "eur")]
    [InlineData("25.00", null)]
    [InlineData(null, "EUR")]
    [InlineData("25.001", "EUR")]
    [InlineData("-25.00", "EUR")]
    [InlineData("abc", "EUR")]
    public void TryReadOriginalMinor_AnythingElse_IsRefused(string? fiatAmount, string? fiatCurrency)
    {
        var read = Checkout(fiatAmount, fiatCurrency).TryReadOriginalMinor(CoinbaseCommerceSamples.Euro, out var minor);

        Assert.False(read);
        Assert.Equal(0, minor);
    }
}
