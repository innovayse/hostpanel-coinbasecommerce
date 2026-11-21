using System.Text;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Domain;

/// <summary>
/// The check of the signature Coinbase puts on a webhook: the documented scheme is accepted, and everything else is
/// refused.
/// </summary>
public sealed class CoinbaseCommerceWebhookSignatureTests
{
    /// <summary>
    /// The body every test signs.
    /// </summary>
    private static readonly string Body = CoinbaseCommerceWebhookSamples.Event();

    /// <summary>
    /// The moment every test treats as now.
    /// </summary>
    private static readonly DateTimeOffset Now = CoinbaseCommerceWebhookSamples.SignedAt;

    /// <summary>
    /// Checks a header against the sample body at the sample time.
    /// </summary>
    /// <param name="header">The signature header.</param>
    /// <param name="body">The body that was received; the sample body when not given.</param>
    /// <param name="secret">The secret the plugin holds.</param>
    /// <param name="now">The current time; the sample time when not given.</param>
    /// <returns>The verdict.</returns>
    private static bool Check(
        string? header,
        string? body = null,
        string secret = CoinbaseCommerceWebhookSamples.Secret,
        DateTimeOffset? now = null)
    {
        return CoinbaseCommerceWebhookSignature.IsAuthentic(
            secret,
            header,
            Encoding.UTF8.GetBytes(body ?? Body),
            now ?? Now);
    }

    /// <summary>
    /// A body signed as documented, with the secret the plugin holds, is authentic.
    /// </summary>
    [Fact]
    public void IsAuthentic_ADocumentedSignature_IsAccepted()
    {
        Assert.True(Check(CoinbaseCommerceWebhookSamples.Sign(Body, Now)));
    }

    /// <summary>
    /// The hexadecimal digest is read without regard to case, and the fields in any order with spaces around them.
    /// </summary>
    [Fact]
    public void IsAuthentic_TheDigestInUpperCaseAndTheFieldsReordered_IsAccepted()
    {
        var header = CoinbaseCommerceWebhookSamples.Sign(Body, Now);
        var fields = header.Split(',');
        var digest = fields[1].Split('=')[1].ToUpperInvariant();

        Assert.True(Check($"{fields[3]}, v0 = {digest} , {fields[0]}, {fields[2]}"));
    }

    /// <summary>
    /// A request signed with another secret is refused.
    /// </summary>
    [Fact]
    public void IsAuthentic_AnotherSecret_IsRefused()
    {
        Assert.False(Check(CoinbaseCommerceWebhookSamples.Sign(Body, Now, "another_secret")));
    }

    /// <summary>
    /// A body that was changed after it was signed is refused.
    /// </summary>
    [Fact]
    public void IsAuthentic_ATamperedBody_IsRefused()
    {
        var header = CoinbaseCommerceWebhookSamples.Sign(Body, Now);

        Assert.False(Check(header, Body.Replace("25.00", "0.01", StringComparison.Ordinal)));
    }

    /// <summary>
    /// A timestamp that was changed after the body was signed is refused.
    /// </summary>
    [Fact]
    public void IsAuthentic_ATamperedTimestamp_IsRefused()
    {
        var header = CoinbaseCommerceWebhookSamples.Sign(Body, Now);
        var timestamp = Now.ToUnixTimeSeconds().ToString();
        var moved = header.Replace($"t={timestamp}", $"t={Now.ToUnixTimeSeconds() + 1}", StringComparison.Ordinal);

        Assert.False(Check(moved));
    }

    /// <summary>
    /// An event signed up to five minutes ago or ahead is accepted, and one signed longer ago or further ahead is
    /// refused, so a captured request cannot be played back later.
    /// </summary>
    /// <param name="offsetSeconds">How far the signing time is from now.</param>
    /// <param name="accepted">Whether the event is accepted.</param>
    [Theory]
    [InlineData(-300, true)]
    [InlineData(300, true)]
    [InlineData(-301, false)]
    [InlineData(301, false)]
    [InlineData(-86400, false)]
    public void IsAuthentic_TheTimestamp_MustBeWithinFiveMinutes(int offsetSeconds, bool accepted)
    {
        var signedAt = Now.AddSeconds(offsetSeconds);

        Assert.Equal(accepted, Check(CoinbaseCommerceWebhookSamples.Sign(Body, signedAt)));
    }

    /// <summary>
    /// A header that is missing, empty or that lacks a field the check needs is refused.
    /// </summary>
    /// <param name="header">The header.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("garbage")]
    [InlineData("t=1795262400")]
    [InlineData("v0=00")]
    [InlineData("v1=00,h=content-type")]
    public void IsAuthentic_AMissingOrIncompleteHeader_IsRefused(string? header)
    {
        Assert.False(Check(header));
    }

    /// <summary>
    /// A timestamp that is not a plain non negative whole number is refused, and so is a digest that is not 64
    /// hexadecimal characters.
    /// </summary>
    /// <param name="timestamp">The text of the timestamp field.</param>
    /// <param name="digest">The text of the digest field.</param>
    [Theory]
    [InlineData("abc", "00")]
    [InlineData("-5", "00")]
    [InlineData("+1795262400", "00")]
    [InlineData("1795262400.5", "00")]
    [InlineData("99999999999999999999", "00")]
    [InlineData("1795262400", "")]
    [InlineData("1795262400", "zz")]
    [InlineData("1795262400", "00112233")]
    public void IsAuthentic_AMalformedField_IsRefused(string timestamp, string digest)
    {
        Assert.False(Check($"t={timestamp},v0={digest}"));
    }

    /// <summary>
    /// A header that names the timestamp or the digest twice is refused, because it cannot be told which one Coinbase
    /// meant.
    /// </summary>
    [Fact]
    public void IsAuthentic_ARepeatedField_IsRefused()
    {
        var header = CoinbaseCommerceWebhookSamples.Sign(Body, Now);

        Assert.False(Check(header + ",t=" + Now.ToUnixTimeSeconds()));
        Assert.False(Check(header + ",v0=" + new string('0', 64)));
    }

    /// <summary>
    /// A secret that is empty is a mistake of the caller, not a verdict.
    /// </summary>
    /// <param name="secret">The secret.</param>
    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void IsAuthentic_ABlankSecret_IsRefusedWithAnException(string secret)
    {
        Assert.Throws<ArgumentException>(
            () => Check(CoinbaseCommerceWebhookSamples.Sign(Body, Now), secret: secret));
    }
}
