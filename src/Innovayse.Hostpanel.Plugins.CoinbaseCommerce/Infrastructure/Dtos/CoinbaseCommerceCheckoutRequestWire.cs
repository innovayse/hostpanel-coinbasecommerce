using System.Globalization;
using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Dtos;

/// <summary>
/// The body that creates one checkout. The payer is returned to the host's address whatever the outcome (the host reads
/// the outcome from the status, not from the address). The amount is sent in the fiat currency of the invoice and
/// Coinbase converts it to USDC when the checkout is created.
/// </summary>
/// <param name="Amount">The amount as decimal text with at most two decimals.</param>
/// <param name="Currency">The alphabetic fiat currency code.</param>
/// <param name="Description">The description shown to the payer.</param>
/// <param name="Metadata">The metadata that ties the checkout to the order.</param>
/// <param name="SuccessRedirectUrl">The address the payer returns to after paying.</param>
/// <param name="FailRedirectUrl">The address the payer returns to after a failure.</param>
/// <param name="ExpiresAt">
/// When the checkout stops taking payment, as an RFC 3339 time in UTC ending in <c>Z</c>, or <see langword="null"/> to leave it out so Coinbase applies its
/// own default.
/// </param>
internal sealed record CoinbaseCommerceCheckoutRequestWire(
    [property: JsonPropertyName("amount")] string Amount,
    [property: JsonPropertyName("currency")] string Currency,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("metadata")] CoinbaseCommerceCheckoutMetadataWire Metadata,
    [property: JsonPropertyName("successRedirectUrl")] string SuccessRedirectUrl,
    [property: JsonPropertyName("failRedirectUrl")] string FailRedirectUrl,
    [property: JsonPropertyName("expiresAt")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ExpiresAt)
{
    /// <summary>
    /// The longest description Coinbase takes, in characters.
    /// </summary>
    private const int MaxDescriptionLength = 500;

    /// <summary>
    /// The format of an expiry: RFC 3339 in UTC, which Coinbase asks for, written here once because the serializer writes
    /// a <see cref="DateTimeOffset"/> with an offset such as <c>+00:00</c> and not with <c>Z</c>.
    /// </summary>
    private const string ExpiryFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";

    /// <summary>
    /// Builds the request of a payment from the host's instruction.
    /// </summary>
    /// <param name="instruction">The host's payment instruction.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <param name="now">The current time, which decides whether the invoice due date can still be an expiry.</param>
    /// <returns>
    /// The request body. The checkout expires at the invoice due date when that date is still ahead, because Coinbase
    /// refuses an expiry that is not in the future; otherwise no expiry is sent and Coinbase applies its own default.
    /// </returns>
    public static CoinbaseCommerceCheckoutRequestWire For(
        PaymentInstruction instruction,
        CoinbaseCommerceCurrency currency,
        DateTimeOffset now)
    {
        var description = string.IsNullOrWhiteSpace(instruction.Description)
            ? instruction.OrderNumber
            : instruction.Description;
        return new CoinbaseCommerceCheckoutRequestWire(
            PluginMoney.ToDecimalText(instruction.AmountMinor, currency.Alpha),
            currency.Alpha,
            Truncate(description),
            new CoinbaseCommerceCheckoutMetadataWire(instruction.OrderNumber),
            instruction.ReturnUrl,
            instruction.ReturnUrl,
            instruction.DueAt is { } dueAt && dueAt > now
                ? dueAt.UtcDateTime.ToString(ExpiryFormat, CultureInfo.InvariantCulture)
                : null);
    }

    /// <summary>
    /// Cuts a description to the length Coinbase takes, without splitting a surrogate pair: a cut that would leave the
    /// first half of a pair at the end stops one character earlier, so the text stays valid.
    /// </summary>
    /// <param name="description">The description.</param>
    /// <returns>The description, at most <see cref="MaxDescriptionLength"/> characters.</returns>
    private static string Truncate(string description)
    {
        if (description.Length <= MaxDescriptionLength)
        {
            return description;
        }

        var length = char.IsHighSurrogate(description[MaxDescriptionLength - 1])
            ? MaxDescriptionLength - 1
            : MaxDescriptionLength;
        return description[..length];
    }
}
