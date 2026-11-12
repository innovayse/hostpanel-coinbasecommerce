using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Domain;

/// <summary>
/// The names of the two environments, and which one is the other.
/// </summary>
public sealed class CoinbaseCommerceModesTests
{
    /// <summary>
    /// Each mode is written the way the <c>mode</c> setting writes it.
    /// </summary>
    [Fact]
    public void Name_IsTheValueOfTheModeSetting()
    {
        Assert.Equal("sandbox", CoinbaseCommerceModes.Name(CoinbaseCommerceMode.Sandbox));
        Assert.Equal("live", CoinbaseCommerceModes.Name(CoinbaseCommerceMode.Live));
    }

    /// <summary>
    /// A mode is read from its exact name and from nothing else: not in another case, not with white space.
    /// </summary>
    /// <param name="name">The name as saved.</param>
    /// <param name="expected">The name of the mode it must read as, or <see langword="null"/> for none.</param>
    [Theory]
    [InlineData("sandbox", nameof(CoinbaseCommerceMode.Sandbox))]
    [InlineData("live", nameof(CoinbaseCommerceMode.Live))]
    [InlineData("Sandbox", null)]
    [InlineData("LIVE", null)]
    [InlineData("production", null)]
    [InlineData("", null)]
    [InlineData(" sandbox", null)]
    [InlineData(null, null)]
    public void TryParse_ReadsTheExactNameOfAMode(string? name, string? expected)
    {
        var parsed = CoinbaseCommerceModes.TryParse(name, out var mode);

        Assert.Equal(expected is not null, parsed);
        if (expected is not null)
        {
            Assert.Equal(Enum.Parse<CoinbaseCommerceMode>(expected), mode);
        }
    }

    /// <summary>
    /// The other mode of the sandbox is live and the other way round.
    /// </summary>
    [Fact]
    public void Other_IsTheMirrorMode()
    {
        Assert.Equal(CoinbaseCommerceMode.Live, CoinbaseCommerceModes.Other(CoinbaseCommerceMode.Sandbox));
        Assert.Equal(CoinbaseCommerceMode.Sandbox, CoinbaseCommerceModes.Other(CoinbaseCommerceMode.Live));
    }

    /// <summary>
    /// An undefined mode never turns into live by default: both lookups refuse it.
    /// </summary>
    [Fact]
    public void UndefinedMode_IsRefusedNotTakenAsLive()
    {
        var undefined = (CoinbaseCommerceMode)0;

        Assert.Throws<ArgumentOutOfRangeException>(() => CoinbaseCommerceModes.Name(undefined));
        Assert.Throws<ArgumentOutOfRangeException>(() => CoinbaseCommerceModes.Other(undefined));
    }
}
