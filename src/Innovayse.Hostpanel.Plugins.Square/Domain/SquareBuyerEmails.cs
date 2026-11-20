namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>
/// Reads an e-mail address that goes to Square: the payer's, to prefill the checkout page, or the merchant's own, for
/// the support link of the page. An address is sent trimmed or not at all, never altered. The payer's one is personal
/// data and goes to Square only.
/// </summary>
internal static class SquareBuyerEmails
{
    /// <summary>The most characters an address is sent with; a longer one is left out, not cut.</summary>
    private const int MaxLength = 254;

    /// <summary>The character every address holds once.</summary>
    private const char At = '@';

    /// <summary>Takes an address, or nothing when it cannot be sent as it is.</summary>
    /// <param name="email">The address, or <see langword="null"/> when there is none.</param>
    /// <returns>
    /// The trimmed address, or <see langword="null"/> when it is missing, longer than 254 characters, holds white space
    /// or a control character, or does not have one at sign with text on both sides of it.
    /// </returns>
    public static string? Normalize(string? email)
    {
        var trimmed = email?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxLength)
        {
            return null;
        }

        if (trimmed.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
        {
            return null;
        }

        var at = trimmed.IndexOf(At);
        var wellPlaced = at > 0 && at < trimmed.Length - 1 && trimmed.IndexOf(At, at + 1) < 0;
        return wellPlaced ? trimmed : null;
    }
}
