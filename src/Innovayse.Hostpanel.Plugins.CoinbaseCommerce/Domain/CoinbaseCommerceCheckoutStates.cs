using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

/// <summary>
/// Groups the checkout statuses by what they mean for the host, in one place.
/// </summary>
internal static class CoinbaseCommerceCheckoutStates
{
    /// <summary>
    /// Tells whether the money of the payer was received. A checkout refunded since is still one that was paid, so it
    /// reads as paid and a later look never turns a settled invoice back into an unpaid one.
    /// </summary>
    /// <param name="status">The parsed checkout status.</param>
    /// <returns><see langword="true"/> for completed, partially refunded and refunded.</returns>
    public static bool IsPaid(CoinbaseCommerceCheckoutStatus status)
    {
        return status is CoinbaseCommerceCheckoutStatus.Completed
            or CoinbaseCommerceCheckoutStatus.PartiallyRefunded
            or CoinbaseCommerceCheckoutStatus.Refunded;
    }

    /// <summary>
    /// Tells whether the checkout ended without a payment, for good.
    /// </summary>
    /// <param name="status">The parsed checkout status.</param>
    /// <returns><see langword="true"/> for expired, deactivated and failed.</returns>
    public static bool IsDeclined(CoinbaseCommerceCheckoutStatus status)
    {
        return status is CoinbaseCommerceCheckoutStatus.Expired
            or CoinbaseCommerceCheckoutStatus.Deactivated
            or CoinbaseCommerceCheckoutStatus.Failed;
    }
}
