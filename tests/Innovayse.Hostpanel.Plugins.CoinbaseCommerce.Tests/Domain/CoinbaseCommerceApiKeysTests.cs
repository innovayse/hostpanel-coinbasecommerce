using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Domain;

/// <summary>
/// The shape of the credentials of an API key.
/// </summary>
public sealed class CoinbaseCommerceApiKeysTests
{
    /// <summary>
    /// A key name of visible ASCII characters, up to 256 of them, is usable.
    /// </summary>
    /// <param name="name">The name.</param>
    [Theory]
    [InlineData("organizations/synthetic-org/apiKeys/synthetic-key")]
    [InlineData("a")]
    public void IsWellFormedName_VisibleAscii_IsAccepted(string name)
    {
        Assert.True(CoinbaseCommerceApiKeys.IsWellFormedName(name));
    }

    /// <summary>
    /// A name of 256 characters is accepted and one of 257 is not.
    /// </summary>
    [Fact]
    public void IsWellFormedName_IsBoundedAt256Characters()
    {
        Assert.True(CoinbaseCommerceApiKeys.IsWellFormedName(new string('a', 256)));
        Assert.False(CoinbaseCommerceApiKeys.IsWellFormedName(new string('a', 257)));
    }

    /// <summary>
    /// An empty name, one with a space or a control character or one outside ASCII is refused.
    /// </summary>
    /// <param name="name">The name.</param>
    [Theory]
    [InlineData("")]
    [InlineData("two words")]
    [InlineData("tab\there")]
    [InlineData("line\nbreak")]
    [InlineData("delete\u007f")]
    [InlineData("café")]
    public void IsWellFormedName_AnythingElse_IsRefused(string name)
    {
        Assert.False(CoinbaseCommerceApiKeys.IsWellFormedName(name));
    }

    /// <summary>
    /// A key saved on one line gets its line breaks back, and white space around it is dropped.
    /// </summary>
    [Fact]
    public void NormalizeSecret_RestoresTheLineBreaks()
    {
        var saved = "  -----BEGIN EC PRIVATE KEY-----\\nABC\\n-----END EC PRIVATE KEY-----\\n  ";

        var normalized = CoinbaseCommerceApiKeys.NormalizeSecret(saved);

        Assert.Equal("-----BEGIN EC PRIVATE KEY-----\nABC\n-----END EC PRIVATE KEY-----", normalized);
    }

    /// <summary>
    /// A key that already has real line breaks is left as it is.
    /// </summary>
    [Fact]
    public void NormalizeSecret_RealLineBreaks_AreLeftAlone()
    {
        var saved = "-----BEGIN EC PRIVATE KEY-----\nABC\n-----END EC PRIVATE KEY-----";

        Assert.Equal(saved, CoinbaseCommerceApiKeys.NormalizeSecret(saved));
    }
}
