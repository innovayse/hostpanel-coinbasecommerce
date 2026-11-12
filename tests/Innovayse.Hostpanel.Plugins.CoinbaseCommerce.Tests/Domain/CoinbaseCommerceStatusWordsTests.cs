using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Domain;

/// <summary>
/// Reading Coinbase status words, and which checkout statuses a refund can be asked for.
/// </summary>
public sealed class CoinbaseCommerceStatusWordsTests
{
    /// <summary>
    /// A documented checkout status word reads as its member; every member but the unknown has a row.
    /// </summary>
    /// <param name="raw">The word as Coinbase writes it.</param>
    /// <param name="expected">The name of the member it names.</param>
    [Theory]
    [InlineData("ACTIVE", nameof(CoinbaseCommerceCheckoutStatus.Active))]
    [InlineData("PROCESSING", nameof(CoinbaseCommerceCheckoutStatus.Processing))]
    [InlineData("DEACTIVATED", nameof(CoinbaseCommerceCheckoutStatus.Deactivated))]
    [InlineData("EXPIRED", nameof(CoinbaseCommerceCheckoutStatus.Expired))]
    [InlineData("COMPLETED", nameof(CoinbaseCommerceCheckoutStatus.Completed))]
    [InlineData("FAILED", nameof(CoinbaseCommerceCheckoutStatus.Failed))]
    [InlineData("REFUNDED", nameof(CoinbaseCommerceCheckoutStatus.Refunded))]
    [InlineData("PARTIALLY_REFUNDED", nameof(CoinbaseCommerceCheckoutStatus.PartiallyRefunded))]
    public void ParseCheckout_KnownWord_ReadsTheMember(string raw, string expected)
    {
        var parsed = CoinbaseCommerceStatusWords.ParseCheckout(raw);

        Assert.Equal(Enum.Parse<CoinbaseCommerceCheckoutStatus>(expected), parsed);
    }

    /// <summary>
    /// A documented refund status word reads as its member.
    /// </summary>
    /// <param name="raw">The word as Coinbase writes it.</param>
    /// <param name="expected">The name of the member it names.</param>
    [Theory]
    [InlineData("PENDING", nameof(CoinbaseCommerceRefundStatus.Pending))]
    [InlineData("COMPLETED", nameof(CoinbaseCommerceRefundStatus.Completed))]
    [InlineData("FAILED", nameof(CoinbaseCommerceRefundStatus.Failed))]
    public void ParseRefund_KnownWord_ReadsTheMember(string raw, string expected)
    {
        var parsed = CoinbaseCommerceStatusWords.ParseRefund(raw);

        Assert.Equal(Enum.Parse<CoinbaseCommerceRefundStatus>(expected), parsed);
    }

    /// <summary>
    /// A documented word in another case is not the status: only Coinbase's own spelling reads, so a word Coinbase
    /// never wrote cannot read as money received.
    /// </summary>
    /// <param name="raw">The word in another case.</param>
    [Theory]
    [InlineData("completed")]
    [InlineData("Completed")]
    [InlineData("partially_refunded")]
    [InlineData("Partially_Refunded")]
    [InlineData("active")]
    public void ParseCheckout_DocumentedWordInAnotherCase_IsUnknown(string raw)
    {
        Assert.Equal(CoinbaseCommerceCheckoutStatus.Unknown, CoinbaseCommerceStatusWords.ParseCheckout(raw));
    }

    /// <summary>
    /// A word of one enum never reads as a member of another: the refund word <c>PENDING</c> is no checkout status and
    /// the checkout word <c>PROCESSING</c> is no refund status.
    /// </summary>
    [Fact]
    public void Parse_AWordOfAnotherEnum_IsUnknown()
    {
        Assert.Equal(CoinbaseCommerceCheckoutStatus.Unknown, CoinbaseCommerceStatusWords.ParseCheckout("PENDING"));
        Assert.Equal(CoinbaseCommerceRefundStatus.Unknown, CoinbaseCommerceStatusWords.ParseRefund("PROCESSING"));
    }

    /// <summary>
    /// A multi word status reads with the underscore Coinbase writes between its words, and does not read with a space
    /// or run together.
    /// </summary>
    [Fact]
    public void ParseCheckout_MultiWordStatus_NeedsItsUnderscore()
    {
        Assert.Equal(
            CoinbaseCommerceCheckoutStatus.PartiallyRefunded,
            CoinbaseCommerceStatusWords.ParseCheckout("PARTIALLY_REFUNDED"));
        Assert.Equal(
            CoinbaseCommerceCheckoutStatus.Unknown,
            CoinbaseCommerceStatusWords.ParseCheckout("PARTIALLY REFUNDED"));
        Assert.Equal(
            CoinbaseCommerceCheckoutStatus.Unknown,
            CoinbaseCommerceStatusWords.ParseCheckout("PARTIALLYREFUNDED"));
    }

    /// <summary>
    /// An empty, numeric, unknown, list-like or oddly spaced word answers the unknown member for a checkout and for a
    /// refund, never throws and never reads as success.
    /// </summary>
    /// <param name="raw">The word.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("6")]
    [InlineData("BRAND_NEW_STATUS")]
    [InlineData("COMPLETED,FAILED")]
    [InlineData("COMPLETED FAILED")]
    [InlineData(" COMPLETED")]
    [InlineData("COMPLETED ")]
    [InlineData("COMPLETED\n")]
    [InlineData("C O M P L E T E D")]
    public void Parse_UnknownWord_AnswersTheUnknownMember(string? raw)
    {
        Assert.Equal(CoinbaseCommerceCheckoutStatus.Unknown, CoinbaseCommerceStatusWords.ParseCheckout(raw));
        Assert.Equal(CoinbaseCommerceRefundStatus.Unknown, CoinbaseCommerceStatusWords.ParseRefund(raw));
    }

    /// <summary>
    /// A comma list whose values add up to a defined member, as <c>Active</c> and <c>Deactivated</c> add up to
    /// <c>Completed</c>, never reads as that member, and so never reads as a status a refund can be asked for.
    /// </summary>
    [Fact]
    public void ParseCheckout_ListThatSumsToAMember_IsNotThatMember()
    {
        var sum = (int)CoinbaseCommerceCheckoutStatus.Active | (int)CoinbaseCommerceCheckoutStatus.Deactivated;
        Assert.True(
            CoinbaseCommerceCheckoutStates.IsRefundable((CoinbaseCommerceCheckoutStatus)sum),
            "The test needs a list that sums to a refundable status.");

        var parsed = CoinbaseCommerceStatusWords.ParseCheckout("ACTIVE,DEACTIVATED");

        Assert.Equal(CoinbaseCommerceCheckoutStatus.Unknown, parsed);
        Assert.False(CoinbaseCommerceCheckoutStates.IsRefundable(parsed));
    }

    /// <summary>
    /// The statuses of a checkout whose money was received are refundable, the refunded ones included so that a retry
    /// of a refund that already succeeded still finds it, and nothing else is.
    /// </summary>
    /// <param name="status">The name of the status.</param>
    /// <param name="expected">Whether it is refundable.</param>
    [Theory]
    [InlineData(nameof(CoinbaseCommerceCheckoutStatus.Completed), true)]
    [InlineData(nameof(CoinbaseCommerceCheckoutStatus.PartiallyRefunded), true)]
    [InlineData(nameof(CoinbaseCommerceCheckoutStatus.Refunded), true)]
    [InlineData(nameof(CoinbaseCommerceCheckoutStatus.Active), false)]
    [InlineData(nameof(CoinbaseCommerceCheckoutStatus.Processing), false)]
    [InlineData(nameof(CoinbaseCommerceCheckoutStatus.Expired), false)]
    [InlineData(nameof(CoinbaseCommerceCheckoutStatus.Deactivated), false)]
    [InlineData(nameof(CoinbaseCommerceCheckoutStatus.Failed), false)]
    [InlineData(nameof(CoinbaseCommerceCheckoutStatus.Unknown), false)]
    public void IsRefundable_SeparatesReceivedMoneyFromTheRest(string status, bool expected)
    {
        Assert.Equal(
            expected,
            CoinbaseCommerceCheckoutStates.IsRefundable(Enum.Parse<CoinbaseCommerceCheckoutStatus>(status)));
    }
}
