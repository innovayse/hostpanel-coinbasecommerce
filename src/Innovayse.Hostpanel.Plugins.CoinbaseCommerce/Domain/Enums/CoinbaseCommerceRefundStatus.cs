namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;

/// <summary>
/// The status of a refund as the Checkouts API reports it. Read with
/// <see cref="CoinbaseCommerceStatusWords.Parse{TEnum}"/>; any other word reads as <see cref="Unknown"/>. Values
/// start at 1 and a number is never reused.
/// </summary>
internal enum CoinbaseCommerceRefundStatus
{
    /// <summary>
    /// A status this plugin does not know.
    /// </summary>
    Unknown = 1,

    /// <summary>
    /// The refund is being processed.
    /// </summary>
    Pending = 2,

    /// <summary>
    /// The refund is completed.
    /// </summary>
    Completed = 3,

    /// <summary>
    /// The refund failed.
    /// </summary>
    Failed = 4,
}
