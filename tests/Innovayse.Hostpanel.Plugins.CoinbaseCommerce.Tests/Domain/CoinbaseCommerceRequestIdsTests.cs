using System.Text.RegularExpressions;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Domain;

/// <summary>
/// The idempotency keys and the refund reason: stable for a retry, different for another operation, and in the form
/// Coinbase accepts.
/// </summary>
public sealed partial class CoinbaseCommerceRequestIdsTests
{
    /// <summary>
    /// The pattern Coinbase documents for an idempotency key: a version 4 UUID in lower case.
    /// </summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(
        "^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$",
        RegexOptions.CultureInvariant)]
    private static partial Regex UuidPattern();

    /// <summary>
    /// A key is a version 4 UUID, and the same text always gives the same key.
    /// </summary>
    [Fact]
    public void ForRefund_IsAStableVersionFourUuid()
    {
        var first = CoinbaseCommerceRequestIds.ForRefund("refund-1");
        var second = CoinbaseCommerceRequestIds.ForRefund("refund-1");

        Assert.Matches(UuidPattern(), first);
        Assert.Equal(first, second);
    }

    /// <summary>
    /// Another refund id, even one that shares its beginning, gets another key: the whole id is hashed, never cut.
    /// </summary>
    [Fact]
    public void ForRefund_AnotherId_GetsAnotherKey()
    {
        var common = new string('a', 60);

        Assert.NotEqual(
            CoinbaseCommerceRequestIds.ForRefund(common + "1"),
            CoinbaseCommerceRequestIds.ForRefund(common + "2"));
    }

    /// <summary>
    /// The key of a checkout is a version 4 UUID that follows the order number, and never equals the key of a refund
    /// made from the same text.
    /// </summary>
    [Fact]
    public void ForCheckout_FollowsTheOrderNumberAndNeverEqualsARefundKey()
    {
        var key = CoinbaseCommerceRequestIds.ForCheckout("INV-1001-1");

        Assert.Matches(UuidPattern(), key);
        Assert.Equal(key, CoinbaseCommerceRequestIds.ForCheckout("INV-1001-1"));
        Assert.NotEqual(key, CoinbaseCommerceRequestIds.ForCheckout("INV-1001-2"));
        Assert.NotEqual(key, CoinbaseCommerceRequestIds.ForRefund("INV-1001-1"));
    }

    /// <summary>
    /// A blank value protects nothing, so no key is made for it.
    /// </summary>
    /// <param name="value">The value.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Keys_ForABlankValue_AreRefused(string? value)
    {
        Assert.ThrowsAny<ArgumentException>(() => CoinbaseCommerceRequestIds.ForRefund(value!));
        Assert.ThrowsAny<ArgumentException>(() => CoinbaseCommerceRequestIds.ForCheckout(value!));
    }

    /// <summary>
    /// The reason of a refund ends with the key, so a refund of a checkout can be found by it, and it is far under the
    /// 500 characters Coinbase allows.
    /// </summary>
    [Fact]
    public void RefundReason_EndsWithTheKeyAndIsShort()
    {
        var key = CoinbaseCommerceRequestIds.ForRefund("refund-1");

        var reason = CoinbaseCommerceRequestIds.RefundReason(key);

        Assert.EndsWith(key, reason, StringComparison.Ordinal);
        Assert.True(reason.Length < 100);
    }
}
