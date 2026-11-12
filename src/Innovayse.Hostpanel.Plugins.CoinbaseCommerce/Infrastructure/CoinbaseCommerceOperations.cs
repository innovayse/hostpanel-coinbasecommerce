namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure;

/// <summary>
/// The names of the calls this plugin makes, as they appear in an exception message and a log line.
/// </summary>
internal static class CoinbaseCommerceOperations
{
    /// <summary>
    /// Creating a checkout.
    /// </summary>
    public const string CreateCheckout = "create checkout";

    /// <summary>
    /// Reading a checkout.
    /// </summary>
    public const string GetCheckout = "get checkout";

    /// <summary>
    /// Refunding a checkout.
    /// </summary>
    public const string RefundCheckout = "refund checkout";
}
