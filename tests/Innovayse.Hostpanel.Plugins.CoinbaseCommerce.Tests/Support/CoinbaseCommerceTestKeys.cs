using System.Security.Cryptography;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Authentication;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

/// <summary>
/// The synthetic API key every test signs with: a name and a P-256 private key made once for the test run. It is not a
/// key of any account, so nothing here can authorise a real call.
/// </summary>
internal static class CoinbaseCommerceTestKeys
{
    /// <summary>
    /// The name of the synthetic API key.
    /// </summary>
    public const string Name = "organizations/synthetic-org/apiKeys/synthetic-key";

    /// <summary>
    /// The private key as a PEM, with real line breaks; tests assert that it never leaks.
    /// </summary>
    public static readonly string Pem = NewPem();

    /// <summary>
    /// Gets the private key as it is saved on one line, with <c>\n</c> in place of each line break.
    /// </summary>
    public static string OneLinePem => Pem.Trim().Replace("\n", "\\n", StringComparison.Ordinal);

    /// <summary>
    /// Builds a signer over the synthetic key.
    /// </summary>
    /// <param name="time">The clock the validity of a token is counted on.</param>
    /// <returns>The signer.</returns>
    public static CoinbaseCommerceTokenSigner Signer(TimeProvider time)
    {
        return new CoinbaseCommerceTokenSigner(Name, Pem, time);
    }

    /// <summary>
    /// Loads the synthetic key, so a test can check a signature made with it.
    /// </summary>
    /// <returns>The key; the caller disposes it.</returns>
    public static ECDsa Load()
    {
        var key = ECDsa.Create();
        key.ImportFromPem(Pem);
        return key;
    }

    /// <summary>
    /// Makes a new P-256 private key.
    /// </summary>
    /// <returns>The PEM of the key.</returns>
    private static string NewPem()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return key.ExportECPrivateKeyPem();
    }
}
