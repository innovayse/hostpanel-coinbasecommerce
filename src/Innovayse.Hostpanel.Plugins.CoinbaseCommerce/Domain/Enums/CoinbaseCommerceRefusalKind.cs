namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;

/// <summary>
/// Why the plugin refused to act on what Coinbase said or on what it was asked to do. The gateway and the tests decide
/// by the kind, never by the text of the message. Values start at 1 and a number is never reused.
/// </summary>
internal enum CoinbaseCommerceRefusalKind
{
    /// <summary>
    /// The checkout exists in the other environment than the one the plugin is set to.
    /// </summary>
    ModeMismatch = 1,

    /// <summary>
    /// The checkout to refund is not one that was paid.
    /// </summary>
    NotPaid = 2,

    /// <summary>
    /// The answer is for another checkout than the one that was asked for.
    /// </summary>
    AnswerForAnotherResource = 3,

    /// <summary>
    /// The paid amount or the refunds made so far are missing, or are not an amount in the configured currency.
    /// </summary>
    AmountsUnreadable = 4,

    /// <summary>
    /// A retry of a refund cannot be told from a new refund.
    /// </summary>
    RetryAmbiguous = 5,

    /// <summary>
    /// The answer to a checkout request names no checkout id, or one that is not an id Coinbase writes.
    /// </summary>
    MissingCheckoutId = 6,

    /// <summary>
    /// The answer to a checkout request names an address for the payer that is not Coinbase's own.
    /// </summary>
    ForeignRedirect = 7,

    /// <summary>
    /// The answer to a refund request names no refund id, or one that is not an id Coinbase writes.
    /// </summary>
    MissingRefundId = 8,

    /// <summary>
    /// Coinbase does not know the checkout to refund, in this environment or in the other one.
    /// </summary>
    CheckoutUnknown = 9,

    /// <summary>
    /// The refund came back failed or in a state the plugin does not know.
    /// </summary>
    RefundNotAccepted = 10,

    /// <summary>
    /// The checkout that was created does not carry the amount and currency that were asked for.
    /// </summary>
    AmountMismatch = 11,

    /// <summary>
    /// The checkout to cancel is still open after Coinbase was asked to deactivate it.
    /// </summary>
    NotCancelled = 12,
}
