using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

/// <summary>
/// Knows the two environments by name and which one is the other, in one place.
/// </summary>
internal static class CoinbaseCommerceModes
{
    /// <summary>
    /// The <c>mode</c> setting value that selects the sandbox.
    /// </summary>
    public const string SandboxName = "sandbox";

    /// <summary>
    /// The <c>mode</c> setting value that selects the live environment.
    /// </summary>
    public const string LiveName = "live";

    /// <summary>
    /// Every defined mode, so a name can be looked up without a second list of names.
    /// </summary>
    private static readonly CoinbaseCommerceMode[] Defined = [CoinbaseCommerceMode.Sandbox, CoinbaseCommerceMode.Live];

    /// <summary>
    /// Gets the name of a mode as the <c>mode</c> setting writes it.
    /// </summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The name.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static string Name(CoinbaseCommerceMode mode)
    {
        return mode switch
        {
            CoinbaseCommerceMode.Sandbox => SandboxName,
            CoinbaseCommerceMode.Live => LiveName,
            _ => throw Undefined(mode),
        };
    }

    /// <summary>
    /// Reads the name of a mode as the <c>mode</c> setting writes it. The name must equal the written name exactly,
    /// case included; this is the reverse of <see cref="Name"/> and answers from it, so the two can never disagree.
    /// </summary>
    /// <param name="name">The name as saved; may be <see langword="null"/>.</param>
    /// <param name="mode">The mode the name stands for; meaningless when the name is not one.</param>
    /// <returns><see langword="true"/> when the name is the name of a mode.</returns>
    public static bool TryParse(string? name, out CoinbaseCommerceMode mode)
    {
        foreach (var candidate in Defined)
        {
            if (string.Equals(name, Name(candidate), StringComparison.Ordinal))
            {
                mode = candidate;
                return true;
            }
        }

        mode = default;
        return false;
    }

    /// <summary>
    /// Gets the other environment than the given one.
    /// </summary>
    /// <param name="mode">The mode.</param>
    /// <returns>Live for the sandbox, the sandbox for live.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static CoinbaseCommerceMode Other(CoinbaseCommerceMode mode)
    {
        return mode switch
        {
            CoinbaseCommerceMode.Sandbox => CoinbaseCommerceMode.Live,
            CoinbaseCommerceMode.Live => CoinbaseCommerceMode.Sandbox,
            _ => throw Undefined(mode),
        };
    }

    /// <summary>
    /// Builds the error every switch on a mode throws for a value that is not a defined mode.
    /// </summary>
    /// <param name="mode">The value.</param>
    /// <returns>The exception to throw.</returns>
    public static ArgumentOutOfRangeException Undefined(CoinbaseCommerceMode mode)
    {
        return new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown Coinbase Commerce mode.");
    }
}
