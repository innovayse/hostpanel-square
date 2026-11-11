namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>The shape of a Square access token, checked before it is put in a header.</summary>
internal static class SquareAccessTokens
{
    /// <summary>
    /// The punctuation a bearer token may contain besides letters and digits (RFC 6750, <c>b64token</c>).
    /// </summary>
    private const string AllowedPunctuation = "-._~+/=";

    /// <summary>
    /// Tells whether a token is something a bearer header can carry. A token with a space, a line break or another
    /// control character would be refused by the HTTP stack with a message that repeats it, so it is refused here,
    /// before any call, and never written anywhere.
    /// </summary>
    /// <param name="token">The access token; never written to a log or a message.</param>
    /// <returns>
    /// <see langword="true"/> when the token is not empty and holds only ASCII letters, digits and <c>-._~+/=</c>.
    /// </returns>
    public static bool IsWellFormed(string token)
    {
        return token.Length > 0 && token.All(c => char.IsAsciiLetterOrDigit(c) || AllowedPunctuation.Contains(c));
    }
}
