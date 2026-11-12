using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Authentication;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Infrastructure;

/// <summary>
/// The signed token that authorises one call: its three parts, what it claims, how long it lives, and that it is signed
/// with the key and with nothing else.
/// </summary>
public sealed class CoinbaseCommerceTokenSignerTests
{
    /// <summary>
    /// The moment every test starts at on the fake clock.
    /// </summary>
    private static readonly DateTimeOffset Start = new(2026, 11, 12, 10, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// Signs a token for a request on a fake clock that stands at <see cref="Start"/>.
    /// </summary>
    /// <param name="method">The method of the request.</param>
    /// <param name="path">The path of the request.</param>
    /// <returns>The token.</returns>
    private static string SignAtStart(HttpMethod method, string path)
    {
        var time = new FakeTimeProvider(Start);
        return CoinbaseCommerceTestKeys.Signer(time).Sign(method, "business.coinbase.com", path);
    }

    /// <summary>
    /// The header names the algorithm, the key and the type, and carries a nonce.
    /// </summary>
    [Fact]
    public void Sign_TheHeaderNamesTheAlgorithmTheKeyAndTheType()
    {
        var token = SignAtStart(HttpMethod.Get, "/api/v1/checkouts/x");

        using var header = JsonDocument.Parse(CoinbaseCommerceTokens.Decode(token.Split('.')[0]));
        Assert.Equal("ES256", header.RootElement.GetProperty("alg").GetString());
        Assert.Equal("JWT", header.RootElement.GetProperty("typ").GetString());
        Assert.Equal(CoinbaseCommerceTestKeys.Name, header.RootElement.GetProperty("kid").GetString());
        Assert.Matches("^[0-9a-f]{32}$", header.RootElement.GetProperty("nonce").GetString() ?? string.Empty);
    }

    /// <summary>
    /// The claims name the key, the issuer, the one request the token is for, and a life of two minutes from now.
    /// </summary>
    [Fact]
    public void Sign_TheClaimsNameTheRequestAndLastTwoMinutes()
    {
        var token = SignAtStart(HttpMethod.Post, "/sandbox/api/v1/checkouts");

        using var claims = CoinbaseCommerceTokens.Claims(token);
        var now = Start.ToUnixTimeSeconds();
        Assert.Equal(CoinbaseCommerceTestKeys.Name, claims.RootElement.GetProperty("sub").GetString());
        Assert.Equal("cdp", claims.RootElement.GetProperty("iss").GetString());
        Assert.Equal(now, claims.RootElement.GetProperty("nbf").GetInt64());
        Assert.Equal(now + 120, claims.RootElement.GetProperty("exp").GetInt64());
        Assert.Equal(
            "POST business.coinbase.com/sandbox/api/v1/checkouts",
            claims.RootElement.GetProperty("uri").GetString());
    }

    /// <summary>
    /// A later call gets a later window, because the clock of the signer is the clock it is given.
    /// </summary>
    [Fact]
    public void Sign_FollowsTheClock()
    {
        var time = new FakeTimeProvider(Start);
        var signer = CoinbaseCommerceTestKeys.Signer(time);

        time.Advance(TimeSpan.FromMinutes(10));
        var token = signer.Sign(HttpMethod.Get, "business.coinbase.com", "/api/v1/checkouts/x");

        using var claims = CoinbaseCommerceTokens.Claims(token);
        Assert.Equal(Start.AddMinutes(10).ToUnixTimeSeconds(), claims.RootElement.GetProperty("nbf").GetInt64());
    }

    /// <summary>
    /// The signature is the 64 bytes of an ES256 signature and verifies with the key over the first two parts.
    /// </summary>
    [Fact]
    public void Sign_TheSignatureVerifiesWithTheKey()
    {
        var token = SignAtStart(HttpMethod.Get, "/api/v1/checkouts/x");
        var parts = token.Split('.');

        var signature = CoinbaseCommerceTokens.Decode(parts[2]);

        Assert.Equal(64, signature.Length);
        using var key = CoinbaseCommerceTestKeys.Load();
        var signedText = Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]);
        Assert.True(key.VerifyData(
            signedText,
            signature,
            HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
    }

    /// <summary>
    /// A token is three parts of base64url with no padding and no character a header cannot carry.
    /// </summary>
    [Fact]
    public void Sign_IsThreeBase64UrlParts()
    {
        var token = SignAtStart(HttpMethod.Get, "/api/v1/checkouts/x");

        Assert.Matches("^[A-Za-z0-9_-]+\\.[A-Za-z0-9_-]+\\.[A-Za-z0-9_-]+$", token);
    }

    /// <summary>
    /// Two tokens for the same request differ, because each carries its own nonce.
    /// </summary>
    [Fact]
    public void Sign_TwoTokensForTheSameRequestDiffer()
    {
        var first = SignAtStart(HttpMethod.Get, "/api/v1/checkouts/x");
        var second = SignAtStart(HttpMethod.Get, "/api/v1/checkouts/x");

        Assert.NotEqual(first.Split('.')[0], second.Split('.')[0]);
        Assert.NotEqual(first, second);
    }

    /// <summary>
    /// The private key never appears in a token.
    /// </summary>
    [Fact]
    public void Sign_NeverCarriesThePrivateKey()
    {
        var token = SignAtStart(HttpMethod.Get, "/api/v1/checkouts/x");

        Assert.DoesNotContain("PRIVATE KEY", token, StringComparison.Ordinal);
        Assert.DoesNotContain(CoinbaseCommerceTestKeys.Pem.Split('\n')[1], token, StringComparison.Ordinal);
    }

    /// <summary>
    /// A PEM of a P-256 key can sign.
    /// </summary>
    [Fact]
    public void CanSignWith_AP256Key_IsTrue()
    {
        Assert.True(CoinbaseCommerceTokenSigner.CanSignWith(CoinbaseCommerceTestKeys.Pem));
    }

    /// <summary>
    /// A key on another curve, a key of another kind and text that is no key cannot sign.
    /// </summary>
    [Fact]
    public void CanSignWith_AnythingButAP256Key_IsFalse()
    {
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        using var rsa = RSA.Create(2048);

        Assert.False(CoinbaseCommerceTokenSigner.CanSignWith(other.ExportECPrivateKeyPem()));
        Assert.False(CoinbaseCommerceTokenSigner.CanSignWith(rsa.ExportPkcs8PrivateKeyPem()));
        Assert.False(CoinbaseCommerceTokenSigner.CanSignWith("not a key"));
        Assert.False(CoinbaseCommerceTokenSigner.CanSignWith(string.Empty));
        Assert.False(CoinbaseCommerceTokenSigner.CanSignWith(
            "-----BEGIN EC PRIVATE KEY-----\nAAAA\n-----END EC PRIVATE KEY-----"));
    }

    /// <summary>
    /// Signing with a key that cannot sign fails with a sentence that does not repeat the key.
    /// </summary>
    [Fact]
    public void Sign_WithAnUnusableKey_FailsWithoutRepeatingIt()
    {
        var signer = new CoinbaseCommerceTokenSigner(
            CoinbaseCommerceTestKeys.Name,
            "leaky-secret-text",
            TimeProvider.System);

        var ex = Assert.Throws<InvalidOperationException>(
            () => signer.Sign(HttpMethod.Get, "business.coinbase.com", "/api/v1/checkouts/x"));

        Assert.DoesNotContain("leaky-secret-text", ex.ToString(), StringComparison.Ordinal);
        Assert.Null(ex.InnerException);
    }
}
