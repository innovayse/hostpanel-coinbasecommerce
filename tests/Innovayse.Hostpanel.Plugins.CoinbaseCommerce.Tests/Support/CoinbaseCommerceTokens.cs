using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

/// <summary>
/// Reads the parts of the signed tokens the plugin sends, so a test can check what a token claims.
/// </summary>
internal static class CoinbaseCommerceTokens
{
    /// <summary>
    /// The scheme in front of the token in the <c>Authorization</c> header.
    /// </summary>
    private const string BearerPrefix = "Bearer ";

    /// <summary>
    /// Takes the token out of the value of an <c>Authorization</c> header.
    /// </summary>
    /// <param name="authorization">The header value, <c>Bearer</c> and the token.</param>
    /// <returns>The compact token.</returns>
    public static string FromHeader(string authorization)
    {
        Assert.StartsWith(BearerPrefix, authorization, StringComparison.Ordinal);
        return authorization[BearerPrefix.Length..];
    }

    /// <summary>
    /// Decodes one base64url part of a token.
    /// </summary>
    /// <param name="part">The part, without padding.</param>
    /// <returns>The bytes.</returns>
    public static byte[] Decode(string part)
    {
        var padded = part.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(padded.PadRight(padded.Length + ((4 - (padded.Length % 4)) % 4), '='));
    }

    /// <summary>
    /// Reads the claims of a token.
    /// </summary>
    /// <param name="token">The compact token.</param>
    /// <returns>The claims; the caller disposes the document.</returns>
    public static JsonDocument Claims(string token)
    {
        return JsonDocument.Parse(Decode(token.Split('.')[1]));
    }
}
