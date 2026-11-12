using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

/// <summary>
/// Groups the checkout statuses by what they allow, in one place.
/// </summary>
internal static class CoinbaseCommerceCheckoutStates
{
    /// <summary>
    /// Tells whether the money of the payer was received and a refund can be asked for. A checkout that is refunded in
    /// part or in full is kept in the group, so a retry of a refund that already succeeded still finds its refund and
    /// answers it. This is not the test for a payment: only a completed checkout is paid, see
    /// <c>CoinbaseCommerceCheckoutStatusMapper</c>.
    /// </summary>
    /// <param name="status">The parsed checkout status.</param>
    /// <returns><see langword="true"/> for completed, partially refunded and refunded.</returns>
    public static bool IsRefundable(CoinbaseCommerceCheckoutStatus status)
    {
        return status is CoinbaseCommerceCheckoutStatus.Completed
            or CoinbaseCommerceCheckoutStatus.PartiallyRefunded
            or CoinbaseCommerceCheckoutStatus.Refunded;
    }
}
