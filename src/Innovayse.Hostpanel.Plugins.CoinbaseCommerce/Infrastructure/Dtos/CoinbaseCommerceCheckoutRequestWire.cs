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
internal sealed record CoinbaseCommerceCheckoutRequestWire(
    [property: JsonPropertyName("amount")] string Amount,
    [property: JsonPropertyName("currency")] string Currency,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("metadata")] CoinbaseCommerceCheckoutMetadataWire Metadata,
    [property: JsonPropertyName("successRedirectUrl")] string SuccessRedirectUrl,
    [property: JsonPropertyName("failRedirectUrl")] string FailRedirectUrl)
{
    /// <summary>
    /// The longest description Coinbase takes, in characters.
    /// </summary>
    private const int MaxDescriptionLength = 500;

    /// <summary>
    /// Builds the request of a payment from the host's instruction.
    /// </summary>
    /// <param name="instruction">The host's payment instruction.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <returns>The request body.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The amount of the instruction is negative.</exception>
    public static CoinbaseCommerceCheckoutRequestWire For(
        PaymentInstruction instruction,
        CoinbaseCommerceCurrency currency)
    {
        var description = string.IsNullOrWhiteSpace(instruction.Description)
            ? instruction.OrderNumber
            : instruction.Description;
        return new CoinbaseCommerceCheckoutRequestWire(
            CoinbaseCommerceAmounts.ToText(instruction.AmountMinor, currency),
            currency.Alpha,
            Truncate(description),
            new CoinbaseCommerceCheckoutMetadataWire(instruction.OrderNumber),
            instruction.ReturnUrl,
            instruction.ReturnUrl);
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
