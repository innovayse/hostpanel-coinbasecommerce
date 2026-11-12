using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Domain;

/// <summary>
/// Reading Coinbase status words, and what each checkout status means for the host.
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
    public void Parse_KnownCheckoutWord_ReadsTheMember(string raw, string expected)
    {
        var parsed = CoinbaseCommerceStatusWords.Parse(raw, CoinbaseCommerceCheckoutStatus.Unknown);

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
    public void Parse_KnownRefundWord_ReadsTheMember(string raw, string expected)
    {
        var parsed = CoinbaseCommerceStatusWords.Parse(raw, CoinbaseCommerceRefundStatus.Unknown);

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
    public void Parse_DocumentedWordInAnotherCase_IsUnknown(string raw)
    {
        Assert.Equal(
            CoinbaseCommerceCheckoutStatus.Unknown,
            CoinbaseCommerceStatusWords.Parse(raw, CoinbaseCommerceCheckoutStatus.Unknown));
    }

    /// <summary>
    /// A word of one enum never reads as a member of another: the refund word <c>PENDING</c> is no checkout status.
    /// </summary>
    [Fact]
    public void Parse_AWordOfAnotherEnum_IsUnknown()
    {
        Assert.Equal(
            CoinbaseCommerceCheckoutStatus.Unknown,
            CoinbaseCommerceStatusWords.Parse("PENDING", CoinbaseCommerceCheckoutStatus.Unknown));
        Assert.Equal(
            CoinbaseCommerceRefundStatus.Unknown,
            CoinbaseCommerceStatusWords.Parse("PROCESSING", CoinbaseCommerceRefundStatus.Unknown));
    }

    /// <summary>
    /// A multi word status reads with the underscore Coinbase writes between its words, and does not read with a space
    /// or run together.
    /// </summary>
    [Fact]
    public void Parse_MultiWordStatus_NeedsItsUnderscore()
    {
        Assert.Equal(
            CoinbaseCommerceCheckoutStatus.PartiallyRefunded,
            CoinbaseCommerceStatusWords.Parse("PARTIALLY_REFUNDED", CoinbaseCommerceCheckoutStatus.Unknown));
        Assert.Equal(
            CoinbaseCommerceCheckoutStatus.Unknown,
            CoinbaseCommerceStatusWords.Parse("PARTIALLY REFUNDED", CoinbaseCommerceCheckoutStatus.Unknown));
        Assert.Equal(
            CoinbaseCommerceCheckoutStatus.Unknown,
            CoinbaseCommerceStatusWords.Parse("PARTIALLYREFUNDED", CoinbaseCommerceCheckoutStatus.Unknown));
    }

    /// <summary>
    /// An empty, numeric, unknown, list-like or oddly spaced word answers the unknown member, never throws and never
    /// reads as success.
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
        Assert.Equal(
            CoinbaseCommerceCheckoutStatus.Unknown,
            CoinbaseCommerceStatusWords.Parse(raw, CoinbaseCommerceCheckoutStatus.Unknown));
    }

    /// <summary>
    /// A comma list whose values add up to a defined member, as <c>Active</c> and <c>Deactivated</c> add up to
    /// <c>Completed</c>, never reads as that member, and so never reads as paid.
    /// </summary>
    [Fact]
    public void Parse_ListThatSumsToAMember_IsNotThatMember()
    {
        var sum = (int)CoinbaseCommerceCheckoutStatus.Active | (int)CoinbaseCommerceCheckoutStatus.Deactivated;
        Assert.True(
            CoinbaseCommerceCheckoutStates.IsPaid((CoinbaseCommerceCheckoutStatus)sum),
            "The test needs a list that sums to a paid status.");

        var parsed = CoinbaseCommerceStatusWords.Parse("ACTIVE,DEACTIVATED", CoinbaseCommerceCheckoutStatus.Unknown);

        Assert.Equal(CoinbaseCommerceCheckoutStatus.Unknown, parsed);
        Assert.False(CoinbaseCommerceCheckoutStates.IsPaid(parsed));
    }

    /// <summary>
    /// The statuses that mean the money was received read as paid, and nothing else does.
    /// </summary>
    /// <param name="status">The name of the status.</param>
    /// <param name="expected">Whether it reads as paid.</param>
    [Theory]
    [InlineData(nameof(CoinbaseCommerceCheckoutStatus.Completed), true)]
    [InlineData(nameof(CoinbaseCommerceCheckoutStatus.PartiallyRefunded), true)]
    [InlineData(nameof(CoinbaseCommerceCheckoutStatus.Refunded), true)]
    [InlineData(nameof(CoinbaseCommerceCheckoutStatus.Active), false)]
    [InlineData(nameof(CoinbaseCommerceCheckoutStatus.Processing), false)]
    [InlineData(nameof(CoinbaseCommerceCheckoutStatus.Failed), false)]
    [InlineData(nameof(CoinbaseCommerceCheckoutStatus.Unknown), false)]
    public void IsPaid_SeparatesReceivedMoneyFromTheRest(string status, bool expected)
    {
        Assert.Equal(
            expected,
            CoinbaseCommerceCheckoutStates.IsPaid(Enum.Parse<CoinbaseCommerceCheckoutStatus>(status)));
    }

    /// <summary>
    /// The statuses that end without a payment read as declined, and nothing else does.
    /// </summary>
    /// <param name="status">The name of the status.</param>
    /// <param name="expected">Whether it reads as declined.</param>
    [Theory]
    [InlineData(nameof(CoinbaseCommerceCheckoutStatus.Expired), true)]
    [InlineData(nameof(CoinbaseCommerceCheckoutStatus.Deactivated), true)]
    [InlineData(nameof(CoinbaseCommerceCheckoutStatus.Failed), true)]
    [InlineData(nameof(CoinbaseCommerceCheckoutStatus.Completed), false)]
    [InlineData(nameof(CoinbaseCommerceCheckoutStatus.Active), false)]
    [InlineData(nameof(CoinbaseCommerceCheckoutStatus.Processing), false)]
    [InlineData(nameof(CoinbaseCommerceCheckoutStatus.Unknown), false)]
    public void IsDeclined_SeparatesFinalFailuresFromTheRest(string status, bool expected)
    {
        var parsed = Enum.Parse<CoinbaseCommerceCheckoutStatus>(status);

        Assert.Equal(expected, CoinbaseCommerceCheckoutStates.IsDeclined(parsed));
    }
}
