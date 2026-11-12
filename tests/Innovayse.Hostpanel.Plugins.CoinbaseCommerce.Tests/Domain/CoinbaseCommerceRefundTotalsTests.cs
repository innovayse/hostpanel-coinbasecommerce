using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Domain;

/// <summary>
/// Adding up the refunds of a checkout: which refunds count, and when the total cannot be known.
/// </summary>
public sealed class CoinbaseCommerceRefundTotalsTests
{
    /// <summary>
    /// Builds a refund of the euro with a status and an amount.
    /// </summary>
    /// <param name="status">The refund status word.</param>
    /// <param name="fiatAmount">The amount as text; <see langword="null"/> leaves it out.</param>
    /// <param name="fiatCurrency">The currency; <see langword="null"/> leaves it out.</param>
    /// <returns>The refund.</returns>
    private static CoinbaseCommerceRefund RefundOf(string status, string? fiatAmount, string? fiatCurrency = "EUR")
    {
        return new CoinbaseCommerceRefund(CoinbaseCommerceSamples.RefundId, status, null, fiatAmount, fiatCurrency);
    }

    /// <summary>
    /// No refunds add up to zero.
    /// </summary>
    [Fact]
    public void TrySum_NoRefunds_IsZero()
    {
        Assert.True(CoinbaseCommerceRefundTotals.TrySum([], CoinbaseCommerceSamples.Euro, out var total));
        Assert.Equal(0L, total);
    }

    /// <summary>
    /// A pending, a completed and a refund of an unknown status all count, and a failed one took nothing.
    /// </summary>
    [Fact]
    public void TrySum_CountsEveryRefundButAFailedOne()
    {
        var refunds = new[]
        {
            RefundOf("PENDING", "1.00"),
            RefundOf("COMPLETED", "2.50"),
            RefundOf("SETTLING", "0.25"),
            RefundOf("FAILED", "10.00"),
        };

        Assert.True(CoinbaseCommerceRefundTotals.TrySum(refunds, CoinbaseCommerceSamples.Euro, out var total));
        Assert.Equal(375L, total);
    }

    /// <summary>
    /// A counted refund with an amount that does not read exactly, or in another currency, makes the total unknown.
    /// </summary>
    /// <param name="fiatAmount">The amount of the refund; <see langword="null"/> leaves it out.</param>
    /// <param name="fiatCurrency">The currency of the refund; <see langword="null"/> leaves it out.</param>
    [Theory]
    [InlineData(null, "EUR")]
    [InlineData("1.00", null)]
    [InlineData("1.00", "USD")]
    [InlineData("1.005", "EUR")]
    [InlineData("abc", "EUR")]
    public void TrySum_ARefundThatDoesNotReadExactly_IsUnknown(string? fiatAmount, string? fiatCurrency)
    {
        var refunds = new[] { RefundOf("COMPLETED", fiatAmount, fiatCurrency) };

        Assert.False(CoinbaseCommerceRefundTotals.TrySum(refunds, CoinbaseCommerceSamples.Euro, out var total));
        Assert.Equal(0L, total);
    }

    /// <summary>
    /// A failed refund is skipped before its amount is read, so an unreadable one does not hide the rest.
    /// </summary>
    [Fact]
    public void TrySum_AFailedRefundWithNoAmount_IsSkipped()
    {
        var refunds = new[] { RefundOf("FAILED", null, null), RefundOf("COMPLETED", "1.00") };

        Assert.True(CoinbaseCommerceRefundTotals.TrySum(refunds, CoinbaseCommerceSamples.Euro, out var total));
        Assert.Equal(100L, total);
    }

    /// <summary>
    /// A total that would pass the largest number (9224 refunds of the largest amount) is unknown, never a wrapped
    /// around number.
    /// </summary>
    [Fact]
    public void TrySum_ATotalThatOverflows_IsUnknown()
    {
        var wholeUnit = new CoinbaseCommerceCurrency("JPY", "392", 0);
        var refunds = Enumerable.Repeat(RefundOf("COMPLETED", "999999999999999", "JPY"), 9224).ToList();

        Assert.False(CoinbaseCommerceRefundTotals.TrySum(refunds, wholeUnit, out _));
    }
}
