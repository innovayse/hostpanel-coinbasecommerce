namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;

/// <summary>
/// The shape of the credentials of a Coinbase Developer Platform API key: a key name and the private key that signs
/// the token of each call.
/// </summary>
internal static class CoinbaseCommerceApiKeys
{
    /// <summary>
    /// The longest key name accepted; the names Coinbase writes are far shorter.
    /// </summary>
    private const int MaxNameLength = 256;

    /// <summary>
    /// The two characters that stand for a line break when the key is saved on one line.
    /// </summary>
    private const string EscapedLineBreak = "\\n";

    /// <summary>
    /// Tells whether a key name is usable in a token: visible ASCII characters only, with no space.
    /// </summary>
    /// <param name="name">The key name as saved, for example <c>organizations/{org}/apiKeys/{key}</c>.</param>
    /// <returns><see langword="true"/> for 1 to 256 visible ASCII characters.</returns>
    public static bool IsWellFormedName(string name)
    {
        return name.Length is > 0 and <= MaxNameLength && name.All(c => c is > ' ' and < '\u007f');
    }

    /// <summary>
    /// Restores the line breaks of a private key that was saved on one line. The developer portal and its examples
    /// write the key with <c>\n</c> in place of each line break, and a settings field holds one line.
    /// </summary>
    /// <param name="secret">The private key as saved; never written to a log or a message.</param>
    /// <returns>The key with real line breaks, without surrounding white space.</returns>
    public static string NormalizeSecret(string secret)
    {
        return secret.Replace(EscapedLineBreak, "\n", StringComparison.Ordinal).Trim();
    }
}
