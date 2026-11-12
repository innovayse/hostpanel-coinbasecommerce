namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;

/// <summary>
/// The status of a checkout as the Checkouts API reports it. Read with
/// <see cref="CoinbaseCommerceStatusWords.ParseCheckout"/>; any other word reads as <see cref="Unknown"/> and is
/// treated as not finished. The member names are what the host is given as the raw status. Values start at 1 and a
/// number is never reused.
/// </summary>
internal enum CoinbaseCommerceCheckoutStatus
{
    /// <summary>
    /// A status this plugin does not know; treated as not finished.
    /// </summary>
    Unknown = 1,

    /// <summary>
    /// The checkout is open and waits for a payment.
    /// </summary>
    Active = 2,

    /// <summary>
    /// A payment was seen and is being confirmed.
    /// </summary>
    Processing = 3,

    /// <summary>
    /// The merchant deactivated the checkout, so it takes no payment any more.
    /// </summary>
    Deactivated = 4,

    /// <summary>
    /// The checkout passed its expiry without a completed payment.
    /// </summary>
    Expired = 5,

    /// <summary>
    /// The payment is confirmed: the money is received.
    /// </summary>
    Completed = 6,

    /// <summary>
    /// The payment failed.
    /// </summary>
    Failed = 7,

    /// <summary>
    /// The payment was completed and all of it was refunded since.
    /// </summary>
    Refunded = 8,

    /// <summary>
    /// The payment was completed and part of it was refunded since.
    /// </summary>
    PartiallyRefunded = 9,
}
