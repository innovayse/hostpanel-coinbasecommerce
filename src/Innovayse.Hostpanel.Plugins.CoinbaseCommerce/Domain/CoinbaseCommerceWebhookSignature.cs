using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

/// <summary>
/// Checks the signature Coinbase puts on a webhook. The <c>X-Webhook-Signature</c> header holds comma separated fields:
/// <c>t</c>, the Unix time in seconds the event was signed at, and <c>v0</c>, the hexadecimal HMAC SHA-256 of the text
/// <c>{t}.{body}</c> keyed with the secret of the webhook subscription. A body signed longer ago than the tolerance, or
/// signed ahead of this clock by more than the tolerance, is refused, so a captured request cannot be played back later.
/// The other fields of the header (<c>v1</c> and <c>h</c>, which bind chosen request headers) are not used: the plugin
/// does not rely on the host passing on any header but this one.
/// </summary>
internal static class CoinbaseCommerceWebhookSignature
{
    /// <summary>
    /// The header that carries the signature.
    /// </summary>
    public const string HeaderName = "X-Webhook-Signature";

    /// <summary>
    /// The field of the header that holds the time the event was signed at.
    /// </summary>
    private const string TimestampField = "t";

    /// <summary>
    /// The field of the header that holds the signature of the timestamp and the body.
    /// </summary>
    private const string DigestField = "v0";

    /// <summary>
    /// The longest a signed event stays acceptable, ahead of this clock or behind it, in seconds. It is the five
    /// minutes of the verification sample Coinbase publishes.
    /// </summary>
    private const long ToleranceSeconds = 300;

    /// <summary>
    /// The length of the hexadecimal text of a SHA-256 digest.
    /// </summary>
    private const int DigestHexLength = 64;

    /// <summary>
    /// Tells whether a webhook was signed by Coinbase with the secret of the subscription, and recently.
    /// </summary>
    /// <param name="secret">The secret of the webhook subscription.</param>
    /// <param name="header">The value of the signature header; may be <see langword="null"/> when it was not sent.</param>
    /// <param name="body">The raw body exactly as it was received.</param>
    /// <param name="now">The current time.</param>
    /// <returns>
    /// <see langword="true"/> only when the header holds each field once, the timestamp is within the tolerance and the
    /// digest equals the one computed over the timestamp and the body. The digest is compared in the same time whatever
    /// the first differing byte is, without regard to the case of the hexadecimal text.
    /// </returns>
    /// <exception cref="ArgumentException"><paramref name="secret"/> is empty or white space.</exception>
    public static bool IsAuthentic(string secret, string? header, ReadOnlySpan<byte> body, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);
        if (!TryReadFields(header, out var timestampText, out var digestText))
        {
            return false;
        }

        if (!long.TryParse(timestampText, NumberStyles.None, CultureInfo.InvariantCulture, out var timestamp)
            || Math.Abs(now.ToUnixTimeSeconds() - timestamp) > ToleranceSeconds)
        {
            return false;
        }

        // Convert.TryFromHexString exists only from .NET 9 and the plugin targets net8.0, so the text is checked first.
        if (digestText.Length != DigestHexLength || !digestText.All(Uri.IsHexDigit))
        {
            return false;
        }

        var received = Convert.FromHexString(digestText);

        var prefix = Encoding.UTF8.GetBytes(timestampText + ".");
        var signed = new byte[prefix.Length + body.Length];
        prefix.CopyTo(signed, 0);
        body.CopyTo(signed.AsSpan(prefix.Length));
        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), signed);
        return CryptographicOperations.FixedTimeEquals(expected, received);
    }

    /// <summary>
    /// Reads the two fields the check needs out of the header.
    /// </summary>
    /// <param name="header">The value of the signature header.</param>
    /// <param name="timestamp">The text of the <c>t</c> field.</param>
    /// <param name="digest">The text of the <c>v0</c> field.</param>
    /// <returns>
    /// <see langword="true"/> when both fields are there and neither of them is written twice, because a header that
    /// names a field twice cannot be told which of the two Coinbase meant.
    /// </returns>
    private static bool TryReadFields(string? header, out string timestamp, out string digest)
    {
        timestamp = string.Empty;
        digest = string.Empty;
        if (string.IsNullOrWhiteSpace(header))
        {
            return false;
        }

        string? foundTimestamp = null;
        string? foundDigest = null;
        foreach (var part in header.Split(','))
        {
            var separator = part.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            var name = part[..separator].Trim();
            var value = part[(separator + 1)..].Trim();
            if (name == TimestampField)
            {
                if (foundTimestamp is not null)
                {
                    return false;
                }

                foundTimestamp = value;
            }
            else if (name == DigestField)
            {
                if (foundDigest is not null)
                {
                    return false;
                }

                foundDigest = value;
            }
        }

        if (foundTimestamp is null || foundDigest is null)
        {
            return false;
        }

        timestamp = foundTimestamp;
        digest = foundDigest;
        return true;
    }
}
