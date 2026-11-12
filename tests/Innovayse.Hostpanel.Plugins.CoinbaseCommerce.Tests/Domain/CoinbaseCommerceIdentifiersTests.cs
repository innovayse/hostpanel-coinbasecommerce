using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Domain;

/// <summary>
/// The shape of the ids Coinbase writes, which decides what may reach a path.
/// </summary>
public sealed class CoinbaseCommerceIdentifiersTests
{
    /// <summary>
    /// Twenty-four lower case hexadecimal characters are an id.
    /// </summary>
    /// <param name="id">The id.</param>
    [Theory]
    [InlineData("68f7a946db0529ea9b6d3a12")]
    [InlineData("000000000000000000000000")]
    [InlineData("ffffffffffffffffffffffff")]
    public void IsWellFormed_AnId_IsAccepted(string id)
    {
        Assert.True(CoinbaseCommerceIdentifiers.IsWellFormed(id));
    }

    /// <summary>
    /// Anything else is not an id: another length, upper case, a character outside hex, a path character, white space
    /// or nothing.
    /// </summary>
    /// <param name="id">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("68f7a946db0529ea9b6d3a1")]
    [InlineData("68f7a946db0529ea9b6d3a123")]
    [InlineData("68F7A946DB0529EA9B6D3A12")]
    [InlineData("68f7a946db0529ea9b6d3a1g")]
    [InlineData("68f7a946db0529ea9b6d3a1/")]
    [InlineData("68f7a946db0529ea9b6d3a1 ")]
    [InlineData("550e8400-e29b-41d4-a716-446655440000")]
    public void IsWellFormed_AnythingElse_IsRefused(string? id)
    {
        Assert.False(CoinbaseCommerceIdentifiers.IsWellFormed(id));
    }
}
