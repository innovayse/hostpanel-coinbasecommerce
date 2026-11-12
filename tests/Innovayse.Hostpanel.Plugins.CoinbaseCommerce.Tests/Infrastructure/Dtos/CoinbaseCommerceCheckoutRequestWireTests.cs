using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Infrastructure.Dtos;

/// <summary>
/// The body that creates a checkout: how the description is bounded to what Coinbase takes.
/// </summary>
public sealed class CoinbaseCommerceCheckoutRequestWireTests
{
    /// <summary>
    /// The longest description Coinbase takes, in characters.
    /// </summary>
    private const int MaxDescriptionLength = 500;

    /// <summary>
    /// Builds the request of a payment with a given description.
    /// </summary>
    /// <param name="description">The description of the payment.</param>
    /// <returns>The request body.</returns>
    private static CoinbaseCommerceCheckoutRequestWire For(string description)
    {
        var instruction = new PaymentInstruction(
            "INV-1001-1",
            2500,
            "https://billing.example.test/return",
            description,
            "en");
        return CoinbaseCommerceCheckoutRequestWire.For(instruction, CoinbaseCommerceSamples.Euro);
    }

    /// <summary>
    /// A description over the limit is cut to exactly the limit.
    /// </summary>
    [Fact]
    public void For_ALongDescription_IsCutToTheLimit()
    {
        var wire = For(new string('a', MaxDescriptionLength + 100));

        Assert.Equal(new string('a', MaxDescriptionLength), wire.Description);
    }

    /// <summary>
    /// A description within the limit is sent as it is.
    /// </summary>
    [Fact]
    public void For_ADescriptionWithinTheLimit_IsKept()
    {
        var text = new string('a', MaxDescriptionLength);

        Assert.Equal(text, For(text).Description);
    }

    /// <summary>
    /// A cut that would fall between the two halves of a surrogate pair stops before the pair, so the text sent holds
    /// no lone surrogate.
    /// </summary>
    [Fact]
    public void For_ACutInsideASurrogatePair_StopsBeforeThePair()
    {
        var wire = For(new string('a', MaxDescriptionLength - 1) + "\U0001F600" + "tail");

        Assert.Equal(new string('a', MaxDescriptionLength - 1), wire.Description);
        Assert.DoesNotContain(wire.Description, c => char.IsSurrogate(c));
    }

    /// <summary>
    /// A surrogate pair that ends exactly at the limit is kept whole.
    /// </summary>
    [Fact]
    public void For_APairEndingAtTheLimit_IsKeptWhole()
    {
        var text = new string('a', MaxDescriptionLength - 2) + "\U0001F600";

        Assert.Equal(text, For(text + "tail").Description);
    }
}
