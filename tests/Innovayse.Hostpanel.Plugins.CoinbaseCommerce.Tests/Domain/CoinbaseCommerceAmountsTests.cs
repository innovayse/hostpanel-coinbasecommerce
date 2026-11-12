using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Domain;

/// <summary>
/// The conversion between whole minor units and the decimal text of the Checkouts API, to the minor unit.
/// </summary>
public sealed class CoinbaseCommerceAmountsTests
{
    /// <summary>
    /// A currency with no minor unit.
    /// </summary>
    private static readonly CoinbaseCommerceCurrency Yen = new("JPY", "392", 0);

    /// <summary>
    /// Minor units are written with two decimals, and with none for a currency that has no minor unit.
    /// </summary>
    /// <param name="minor">The amount in minor units.</param>
    /// <param name="euro">The text for a currency with a cent.</param>
    /// <param name="yen">The text for a currency with no minor unit.</param>
    [Theory]
    [InlineData(1L, "0.01", "1")]
    [InlineData(5L, "0.05", "5")]
    [InlineData(100L, "1.00", "100")]
    [InlineData(2550L, "25.50", "2550")]
    [InlineData(9_999_999_999_999L, "99999999999.99", "9999999999999")]
    public void ToText_WritesTheAmountExactly(long minor, string euro, string yen)
    {
        Assert.Equal(euro, CoinbaseCommerceAmounts.ToText(minor, CoinbaseCommerceSamples.Euro));
        Assert.Equal(yen, CoinbaseCommerceAmounts.ToText(minor, Yen));
    }

    /// <summary>
    /// A negative amount is refused, never written as a text with a sign.
    /// </summary>
    [Fact]
    public void ToText_ANegativeAmount_IsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CoinbaseCommerceAmounts.ToText(-1, CoinbaseCommerceSamples.Euro));
    }

    /// <summary>
    /// Text with a point and one or two decimals, or none, reads to the exact minor units.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">The minor units it must read as.</param>
    [Theory]
    [InlineData("25", 2500L)]
    [InlineData("25.5", 2550L)]
    [InlineData("25.50", 2550L)]
    [InlineData("0.01", 1L)]
    [InlineData("0.10", 10L)]
    [InlineData("0", 0L)]
    [InlineData("007.05", 705L)]
    public void TryParseMinor_ReadsAnExactAmount(string text, long expected)
    {
        Assert.True(CoinbaseCommerceAmounts.TryParseMinor(text, CoinbaseCommerceSamples.Euro, out var minor));
        Assert.Equal(expected, minor);
    }

    /// <summary>
    /// Text that is not plain digits with at most two decimals does not read: a sign, a space, an exponent, a group
    /// separator, a third decimal, a missing digit or a number too long to be an amount.
    /// </summary>
    /// <param name="text">The text.</param>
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
    [InlineData("1000000000000000")]
    public void TryParseMinor_ATextThatIsNotAnExactAmount_DoesNotRead(string? text)
    {
        Assert.False(CoinbaseCommerceAmounts.TryParseMinor(text, CoinbaseCommerceSamples.Euro, out var minor));
        Assert.Equal(0L, minor);
    }

    /// <summary>
    /// The longest whole part that is read still fits the minor units, with no wrap.
    /// </summary>
    [Fact]
    public void TryParseMinor_TheLongestWholePart_ReadsWithoutWrapping()
    {
        Assert.True(CoinbaseCommerceAmounts.TryParseMinor(
            "999999999999999.99",
            CoinbaseCommerceSamples.Euro,
            out var minor));
        Assert.Equal(99_999_999_999_999_999L, minor);
    }

    /// <summary>
    /// A currency with no minor unit reads a whole amount, and a fraction only when it is all zeros.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="reads">Whether it reads.</param>
    /// <param name="expected">The minor units when it reads.</param>
    [Theory]
    [InlineData("1000", true, 1000L)]
    [InlineData("1000.00", true, 1000L)]
    [InlineData("1000.0", true, 1000L)]
    [InlineData("1000.50", false, 0L)]
    [InlineData("1000.01", false, 0L)]
    public void TryParseMinor_AWholeUnitCurrency_NeedsNoFraction(string text, bool reads, long expected)
    {
        Assert.Equal(reads, CoinbaseCommerceAmounts.TryParseMinor(text, Yen, out var minor));
        Assert.Equal(expected, minor);
    }

    /// <summary>
    /// What is written reads back to the same minor units, for both kinds of currency.
    /// </summary>
    /// <param name="minor">The amount in minor units.</param>
    [Theory]
    [InlineData(1L)]
    [InlineData(99L)]
    [InlineData(100L)]
    [InlineData(123_456_789L)]
    public void ToText_ReadsBackToTheSameAmount(long minor)
    {
        var euroText = CoinbaseCommerceAmounts.ToText(minor, CoinbaseCommerceSamples.Euro);
        var yenText = CoinbaseCommerceAmounts.ToText(minor, Yen);

        Assert.True(CoinbaseCommerceAmounts.TryParseMinor(euroText, CoinbaseCommerceSamples.Euro, out var euros));
        Assert.True(CoinbaseCommerceAmounts.TryParseMinor(yenText, Yen, out var yen));
        Assert.Equal(minor, euros);
        Assert.Equal(minor, yen);
    }
}
