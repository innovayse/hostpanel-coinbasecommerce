using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Domain;

/// <summary>
/// The exact reading of an amount text into the minor units of a currency.
/// </summary>
public sealed class CoinbaseCommerceCurrencyTests
{
    /// <summary>
    /// The currency without a minor unit.
    /// </summary>
    private static readonly CoinbaseCommerceCurrency Yen = new("JPY", "392");

    /// <summary>
    /// An exact amount reads to its minor units.
    /// </summary>
    /// <param name="text">The amount text.</param>
    /// <param name="expected">The expected amount in minor units.</param>
    [Theory]
    [InlineData("25", 2500L)]
    [InlineData("25.5", 2550L)]
    [InlineData("25.50", 2550L)]
    [InlineData("0.01", 1L)]
    [InlineData("0.10", 10L)]
    [InlineData("0", 0L)]
    [InlineData("007.05", 705L)]
    [InlineData("999999999999999.99", 99_999_999_999_999_999L)]
    public void TryReadMinor_ReadsAnExactAmount(string text, long expected)
    {
        Assert.True(CoinbaseCommerceSamples.Euro.TryReadMinor(text, out var minor));
        Assert.Equal(expected, minor);
    }

    /// <summary>
    /// Text that is not an exact, non negative amount does not read and leaves zero.
    /// </summary>
    /// <param name="text">The text; may be <see langword="null"/>.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("-5.00")]
    [InlineData("+5.00")]
    [InlineData(" 5.00")]
    [InlineData("5.00 ")]
    [InlineData("1e2")]
    [InlineData("1,000.00")]
    [InlineData("5.001")]
    [InlineData("5.")]
    [InlineData(".5")]
    [InlineData("5..0")]
    [InlineData("5.0.0")]
    [InlineData("abc")]
    [InlineData("١٢٣")]
    [InlineData("99999999999999999999")]
    public void TryReadMinor_ATextThatIsNotAnExactAmount_DoesNotRead(string? text)
    {
        Assert.False(CoinbaseCommerceSamples.Euro.TryReadMinor(text, out var minor));
        Assert.Equal(0L, minor);
    }

    /// <summary>
    /// A currency without a minor unit reads a whole amount, and a fraction only when it is zero.
    /// </summary>
    /// <param name="text">The amount text.</param>
    /// <param name="reads">Whether it reads.</param>
    /// <param name="expected">The expected amount in minor units.</param>
    [Theory]
    [InlineData("1000", true, 1000L)]
    [InlineData("1000.00", true, 1000L)]
    [InlineData("1000.0", true, 1000L)]
    [InlineData("1000.50", false, 0L)]
    [InlineData("1000.01", false, 0L)]
    public void TryReadMinor_AWholeUnitCurrency_NeedsNoFraction(string text, bool reads, long expected)
    {
        Assert.Equal(reads, Yen.TryReadMinor(text, out var minor));
        Assert.Equal(expected, minor);
    }
}
