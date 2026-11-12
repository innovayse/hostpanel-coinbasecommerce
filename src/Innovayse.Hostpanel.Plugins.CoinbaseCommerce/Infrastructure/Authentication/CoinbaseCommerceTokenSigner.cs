using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Authentication;

/// <summary>
/// Signs the token that authorises one call to the Checkouts API. Every call needs its own token, good for two minutes
/// and for that one request, signed with the private key of the API key (an ECDSA key on the P-256 curve, algorithm
/// ES256). The key is read from its PEM for each token and released at once, and it never appears in an exception.
/// </summary>
internal sealed class CoinbaseCommerceTokenSigner
{
    /// <summary>
    /// The signature algorithm of the token.
    /// </summary>
    private const string Algorithm = "ES256";

    /// <summary>
    /// The issuer claim of the token.
    /// </summary>
    private const string Issuer = "cdp";

    /// <summary>
    /// The type of the token.
    /// </summary>
    private const string TokenType = "JWT";

    /// <summary>
    /// The size of the key in bits: ES256 signs with the P-256 curve and no other.
    /// </summary>
    private const int RequiredKeyBits = 256;

    /// <summary>
    /// The number of hexadecimal characters of the nonce.
    /// </summary>
    private const int NonceLength = 32;

    /// <summary>
    /// How long a token is valid, in seconds; the longest the API accepts.
    /// </summary>
    private const int LifetimeSeconds = 120;

    /// <summary>
    /// The name of the API key.
    /// </summary>
    private readonly string _keyName;

    /// <summary>
    /// The private key as a PEM; never written to a log or an exception message.
    /// </summary>
    private readonly string _privateKeyPem;

    /// <summary>
    /// The clock the validity of a token is counted on, so a test can drive it.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes the signer.
    /// </summary>
    /// <param name="keyName">The name of the API key.</param>
    /// <param name="privateKeyPem">The private key of the API key, as a PEM.</param>
    /// <param name="time">The clock the validity of a token is counted on.</param>
    public CoinbaseCommerceTokenSigner(string keyName, string privateKeyPem, TimeProvider time)
    {
        _keyName = keyName;
        _privateKeyPem = privateKeyPem;
        _time = time;
    }

    /// <summary>
    /// Tells whether a text is a private key this signer can sign with: a PEM of an ECDSA key on the P-256 curve.
    /// </summary>
    /// <param name="privateKeyPem">The text to check; never written to a log or a message.</param>
    /// <returns><see langword="true"/> when a token can be signed with the key.</returns>
    public static bool CanSignWith(string privateKeyPem)
    {
        try
        {
            LoadKey(privateKeyPem).Dispose();
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>
    /// Signs a token for one request.
    /// </summary>
    /// <param name="method">The HTTP method of the request.</param>
    /// <param name="host">The host the request goes to.</param>
    /// <param name="path">The path of the request, without a query.</param>
    /// <returns>The compact token, to be sent as a bearer credential.</returns>
    /// <exception cref="InvalidOperationException">The private key is not a usable P-256 key.</exception>
    public string Sign(HttpMethod method, string host, string path)
    {
        var now = _time.GetUtcNow().ToUnixTimeSeconds();
        var header = new CoinbaseCommerceTokenHeaderWire(
            Algorithm,
            _keyName,
            RandomNumberGenerator.GetHexString(NonceLength, lowercase: true),
            TokenType);
        var claims = new CoinbaseCommerceTokenClaimsWire(
            _keyName,
            Issuer,
            now,
            now + LifetimeSeconds,
            $"{method.Method} {host}{path}");
        var signingInput = $"{Encode(JsonSerializer.Serialize(header))}.{Encode(JsonSerializer.Serialize(claims))}";

        using var key = LoadKey(_privateKeyPem);
        var signature = key.SignData(
            Encoding.ASCII.GetBytes(signingInput),
            HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return $"{signingInput}.{Encode(signature)}";
    }

    /// <summary>
    /// Reads a private key from its PEM. The fault of the parser is dropped, not chained: its text can quote the key.
    /// </summary>
    /// <param name="privateKeyPem">The PEM text.</param>
    /// <returns>The key; the caller disposes it.</returns>
    /// <exception cref="InvalidOperationException">The text is not a PEM of a P-256 ECDSA private key.</exception>
    private static ECDsa LoadKey(string privateKeyPem)
    {
        var key = ECDsa.Create();
        try
        {
            key.ImportFromPem(privateKeyPem);
        }
        catch (Exception ex) when (ex is ArgumentException or CryptographicException)
        {
            key.Dispose();
            throw Unusable();
        }

        if (key.KeySize != RequiredKeyBits)
        {
            key.Dispose();
            throw Unusable();
        }

        return key;
    }

    /// <summary>
    /// Builds the error for a private key that cannot sign.
    /// </summary>
    /// <returns>The exception to throw.</returns>
    private static InvalidOperationException Unusable()
    {
        return new InvalidOperationException("The API key secret is not a PEM of an ECDSA private key on P-256.");
    }

    /// <summary>
    /// Encodes text as base64url without padding.
    /// </summary>
    /// <param name="text">The text, encoded as UTF-8 first.</param>
    /// <returns>The encoded text.</returns>
    private static string Encode(string text)
    {
        return Encode(Encoding.UTF8.GetBytes(text));
    }

    /// <summary>
    /// Encodes bytes as base64url without padding, as a token requires.
    /// </summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The encoded text.</returns>
    private static string Encode(byte[] bytes)
    {
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
