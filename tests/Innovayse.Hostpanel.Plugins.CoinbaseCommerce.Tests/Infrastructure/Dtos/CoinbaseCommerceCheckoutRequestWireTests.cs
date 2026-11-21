using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Infrastructure.Dtos;

/// <summary>
/// The body that creates a checkout: how the description is bounded to what Coinbase takes, and when the checkout
/// expires.
/// </summary>
public sealed class CoinbaseCommerceCheckoutRequestWireTests
{
    /// <summary>
    /// The longest description Coinbase takes, in characters.
    /// </summary>
    private const int MaxDescriptionLength = 500;

    /// <summary>
    /// The moment every test treats as now.
    /// </summary>
    private static readonly DateTimeOffset Now = new(2026, 11, 21, 12, 0, 0, TimeSpan.Zero);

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
        return CoinbaseCommerceCheckoutRequestWire.For(instruction, CoinbaseCommerceSamples.Euro, Now);
    }

    /// <summary>
    /// Builds the request of a payment with a given invoice due date.
    /// </summary>
    /// <param name="dueAt">The invoice due date, or <see langword="null"/> for none.</param>
    /// <returns>The request body.</returns>
    private static CoinbaseCommerceCheckoutRequestWire ForDueAt(DateTimeOffset? dueAt)
    {
        var instruction = new PaymentInstruction(
            "INV-1001-1",
            2500,
            "https://billing.example.test/return",
            "Hosting",
            "en")
        {
            DueAt = dueAt,
        };
        return CoinbaseCommerceCheckoutRequestWire.For(instruction, CoinbaseCommerceSamples.Euro, Now);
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

    /// <summary>
    /// A due date that is still ahead becomes the expiry of the checkout, written in UTC.
    /// </summary>
    [Fact]
    public void For_ADueDateAhead_IsTheExpiryInUtc()
    {
        var dueAt = new DateTimeOffset(2026, 12, 1, 15, 30, 0, TimeSpan.FromHours(4));

        var json = JsonSerializer.Serialize(ForDueAt(dueAt));

        using var document = JsonDocument.Parse(json);
        Assert.Equal("2026-12-01T11:30:00Z", document.RootElement.GetProperty("expiresAt").GetString());
    }

    /// <summary>
    /// A due date that is not ahead of now is never sent, because Coinbase refuses an expiry that is not in the
    /// future.
    /// </summary>
    /// <param name="secondsFromNow">How far the due date is from now; zero is now itself.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-86400)]
    public void For_ADueDateNotAhead_SendsNoExpiry(int secondsFromNow)
    {
        var json = JsonSerializer.Serialize(ForDueAt(Now.AddSeconds(secondsFromNow)));

        using var document = JsonDocument.Parse(json);
        Assert.False(document.RootElement.TryGetProperty("expiresAt", out _));
    }

    /// <summary>
    /// An invoice without a due date sends no expiry, so Coinbase applies its own default.
    /// </summary>
    [Fact]
    public void For_NoDueDate_SendsNoExpiry()
    {
        var json = JsonSerializer.Serialize(ForDueAt(null));

        using var document = JsonDocument.Parse(json);
        Assert.False(document.RootElement.TryGetProperty("expiresAt", out _));
    }
}
